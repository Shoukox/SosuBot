using SosuBot.Helpers.OutputText;
using SosuBot.Graphics;
using osu.Game.Rulesets.Catch.Mods;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko.Mods;
using OsuApi.BanchoV2.Users.Models;
using SosuBot.Beatmaps;
using SosuBot.Calculators;
using SosuBot.Database.Models;
using SosuBot.Extensions;
using SosuBot.Helpers;
using SosuBot.Localization;
using SosuBot.PerformanceCalculator;
using SosuBot.Services;
using SosuBot.Services.Synchronization;
using SosuBot.TelegramHandlers.Abstract;
using Telegram.Bot.Types;

namespace SosuBot.TelegramHandlers.Commands;

public class OsuCalcCommand(ScoreHelper scoreHelper, PlayEvaluator playEvaluator, BeatmapLookup beatmapLookup) : CommandBase<Message>
{
    public static readonly string[] Commands = ["/calc"];
    public static readonly string Description = "[ссылка на карту] [статистика или accuracy] [моды] рассчитать PP по карте";
    public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;

    private readonly ScoreHelper _scoreHelper = scoreHelper;
    private readonly PlayEvaluator _playEvaluator = playEvaluator;

    public override async Task ExecuteAsync()
    {
        ILocalization language = Context.GetLocalization();

        await Context.Reply.WaitAsync();

        (BeatmapRequest beatmapRequest, IReadOnlyList<string> rest) =
            Context.Update.ToBeatmapRequest(OsuCommandArguments.GetParameters(Context.Update.Text!));
        string[] parameters = rest.ToArray();
        BeatmapLookupResult beatmapResult = await beatmapLookup.FindAsync(beatmapRequest, Context.CancellationToken);
        if (beatmapResult.Beatmap is not { } beatmap)
        {
            await Context.Reply.SendAsync(beatmapResult.ErrorText(language, language.error_beatmapNotFound + $"\n{language.calc_usage}"));
            return;
        }

        if (beatmap.ModeInt is null)
        {
            await Context.Reply.SendAsync(language.error_beatmapNotFound);
            return;
        }
        if (Modes.FromId(beatmap.ModeInt) is not { } playmode)
        {
            await Context.Reply.SendAsync(LocalizationMessageHelper.CalcOnlySupportsModeMaps(language, "osu!std, osu!taiko, osu!catch, osu!mania"));
            return;
        }

        if (!TryParseInput(parameters, playmode, beatmap, out double? accuracy, out Dictionary<HitResult, int>? statistics,
                out Mod[] mods))
        {
            await Context.Reply.SendAsync(language.error_baseMessage + $"\n{language.calc_usage}");
            return;
        }

        PlayEvaluation lazer = await _playEvaluator.EvaluateAsync(
            Play.Hypothetical(playmode, mods, ScoringSystem.Lazer, accuracy, statistics), beatmap,
            Context.CancellationToken);
        PlayEvaluation stable = await _playEvaluator.EvaluateAsync(
            Play.Hypothetical(playmode, mods, ScoringSystem.Stable, accuracy, statistics), beatmap,
            Context.CancellationToken);

        if (!lazer.IsEvaluated || !stable.IsEvaluated)
        {
            bool tooLong = lazer.Outcome == PlayEvaluationOutcome.BeatmapTooLong ||
                           stable.Outcome == PlayEvaluationOutcome.BeatmapTooLong;
            await Context.Reply.SendAsync(tooLong ? language.error_baseMessage + $"\n{language.calc_tooManyObjects}" : language.error_baseMessage);
            return;
        }

        // For long beatmaps rosu-pp evaluates the play and does not report the hit results it generated.
        Dictionary<HitResult, int>? displayedStatistics = statistics ?? lazer.Official?.ScoreStatistics;
        string statsLine = displayedStatistics is null
            ? ""
            : $"{Hits.Text(displayedStatistics, playmode)}/{displayedStatistics.GetValueOrDefault(HitResult.Miss, 0)}❌\n";
        string textToSend = $"<b>{playmode.ToGamemode()}</b>\n<b>[{beatmap.Version.EncodeHtml()}]</b>\n\n" +
            $"<b>+{ModsText.Of(mods)}</b> {ScoreFormat.Stars(stable.StarRating)}⭐️\n" +
            statsLine +
            $"Lazer: {ScoreFormat.AccuracyOfFraction(lazer.Accuracy)}% - <b><u>{ScoreFormat.Pp(lazer.Pp)}pp</u></b>\n" +
            $"Stable: {ScoreFormat.AccuracyOfFraction(stable.Accuracy)}% - <b><u>{ScoreFormat.Pp(stable.Pp)}pp</u></b>";
        await Context.Reply.SendAsync(textToSend);
        await beatmapLookup.RememberAsync(Context.Update.Chat.Id, beatmap.Id!.Value, Context.CancellationToken);
    }

    private static bool TryParseInput(string[] parameters, Playmode playmode, BeatmapExtended beatmap,
        out double? accuracy,
        out Dictionary<HitResult, int>? statistics, out Mod[] mods)
    {
        accuracy = null;
        statistics = null;
        mods = [];
        if (parameters.Length == 0)
            return false;

        if (TryParseAccuracy(parameters[0], out double parsedAccuracy))
        {
            if (parameters.Length > 2)
                return false;
            accuracy = parsedAccuracy;
            return parameters.Length != 2 || parameters[1].TryParseMods(playmode, out mods);
        }

        int statCount = playmode switch
        {
            Playmode.Osu => 3,
            Playmode.Taiko => 2,
            Playmode.Catch => 1,
            Playmode.Mania => 5,
            _ => 0
        };
        if (parameters.Length != statCount && parameters.Length != statCount + 1)
            return false;

        int[] values = new int[statCount];
        for (var i = 0; i < values.Length; i++)
        {
            if (!TryParseCount(parameters[i], out values[i]) || values[i] < 0)
                return false;
        }
        if (parameters.Length == statCount + 1 && !parameters[^1].TryParseMods(playmode, out mods))
            return false;

        statistics = new Dictionary<HitResult, int>();
        int maximumTopJudgement = GetMaximumTopJudgement(beatmap, playmode);
        switch (playmode)
        {
            case Playmode.Osu:
                if (values[0] + values[1] + values[2] > maximumTopJudgement)
                    return false;
                statistics[HitResult.Great] = maximumTopJudgement - values[0] - values[1] - values[2];
                statistics[HitResult.Ok] = values[0];
                statistics[HitResult.Meh] = values[1];
                statistics[HitResult.Miss] = values[2];
                break;
            case Playmode.Taiko:
                if (values[0] + values[1] > maximumTopJudgement)
                    return false;
                statistics[HitResult.Great] = maximumTopJudgement - values[0] - values[1];
                statistics[HitResult.Ok] = values[0];
                statistics[HitResult.Meh] = 0;
                statistics[HitResult.Miss] = values[1];
                break;
            case Playmode.Catch:
                if (values[0] > maximumTopJudgement)
                    return false;
                statistics[HitResult.Great] = maximumTopJudgement - values[0];
                statistics[HitResult.LargeTickHit] = 0;
                statistics[HitResult.SmallTickHit] = 0;
                statistics[HitResult.SmallTickMiss] = 0;
                statistics[HitResult.Miss] = values[0];
                break;
            case Playmode.Mania:
                if (values.Sum() > maximumTopJudgement)
                    return false;
                statistics[HitResult.Perfect] = maximumTopJudgement - values.Sum();
                statistics[HitResult.Great] = values[0];
                statistics[HitResult.Good] = values[1];
                statistics[HitResult.Ok] = values[2];
                statistics[HitResult.Meh] = values[3];
                statistics[HitResult.Miss] = values[4];
                break;
        }
        return true;
    }

    private static int GetMaximumTopJudgement(BeatmapExtended beatmap, Playmode playmode)
    {
        return playmode switch
        {
            Playmode.Osu => beatmap.CountCircles!.Value + beatmap.CountSliders!.Value + beatmap.CountSpinners!.Value,
            Playmode.Mania => beatmap.CountCircles!.Value + 2 * beatmap.CountSliders!.Value + beatmap.CountSpinners!.Value,
            Playmode.Taiko or Playmode.Catch => beatmap.MaxCombo ??
                (beatmap.CountCircles!.Value + beatmap.CountSliders!.Value + beatmap.CountSpinners!.Value),
            _ => 0
        };
    }

    private static bool TryParseAccuracy(string text, out double accuracy)
    {
        string normalized = text.Trim().TrimEnd('%');
        if (!double.TryParse(normalized, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double percentage) ||
            (!text.EndsWith('%') && !text.Contains('.')))
        {
            accuracy = 0;
            return false;
        }
        accuracy = text.EndsWith('%') || percentage > 1 ? percentage / 100 : percentage;
        return accuracy is >= 0 and <= 1;
    }

    private static bool TryParseCount(string text, out int count)
    {
        return int.TryParse(text.Trim().TrimStart('x', 'X'), out count);
    }

}
