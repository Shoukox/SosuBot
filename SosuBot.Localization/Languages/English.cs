namespace SosuBot.Localization.Languages;

public sealed class English : ILocalization
{
    public string settings => "Settings:";
    public string settings_language_changedSuccessfully => "Language has been changed to English.";
    public string settings_language_ru => "Русский";
    public string settings_language_en => "English";
    public string settings_language_de => "Deutsch";

    public string start_welcome =>
        "Hi! I'm a helper bot for osu! players 👋\n" +
        "\n" +
        "What I can do:\n" +
        "👤 show player profiles with their best and recent scores\n" +
        "🎯 calculate pp on any beatmap, including FC and SS\n" +
        "🗺 describe a beatmap from its link and a replay from its .osr file\n" +
        "🎬 render replays into videos\n" +
        "💬 keep a chat leaderboard and post new top scores\n" +
        "   and much more!\n" +
        "\n" +
        "Before we start, answer a couple of questions so I work the way you like.\n" +
        "\n" +
        "Found a bug or have an idea? Write to my creator — @Shoukkoo";

    public string start_continue => "Continue ▶️";

    public string start_replyStyleQuestion =>
        "<b>Question 1 of 2.</b> How should I answer commands that show profiles and in-game scores: with text or with a picture?\n" +
        "\n" +
        "On the left is a text answer, on the right a picture. You can change it any time by calling /start again.";

    public string start_replyStyle_text => "📝 Text";
    public string start_replyStyle_pictures => "🖼 Pictures";
    public string start_example_text => "Text";
    public string start_example_pictures => "Picture";
    public string start_replyStyleChosen_text => "✅ Done: /user and /score will answer with <b>text</b>.";
    public string start_replyStyleChosen_pictures => "✅ Done: /user and /score will answer with <b>pictures</b>.";

    public string start_nicknameQuestion =>
        "Question 2 of 2. What's your osu! nickname? Reply to this message with it and I'll remember it. " +
        "Don't want to? Just skip it, you can link your nickname later with /set.";

    public string start_nicknamePlaceholder => "osu! nickname";
    public string start_alreadyLinked => "Your nickname is already linked: <b>{}</b>. Change it with /set.";
    public string start_done => "All set! 🎉 The commands with examples are in /help.";

    public string help_intro =>
        "<b>Bot commands</b>\n" +
        "\n" +
        "Pick a section below to see its commands and examples.\n" +
        "\n" +
        "Without a nickname the bot takes yours from /set. Instead of a nickname you can mention someone or reply " +
        "to their message with the command. Replace spaces in nicknames with \"_\": Blue_Archive.";

    public string help_back => "⬅️ Back";
    public string help_example => "Example";

    public IReadOnlyList<HelpCategory> help_categories { get; } =
    [
        new("profile", "👤 Profile",
        [
            new("/set nickname", "Link your osu! nickname to the bot. Commands without a nickname then show you.", "/set mrekk"),
            new("/mode mode", "Default game mode for your commands: osu, taiko, catch or mania.", "/mode mania"),
            new("/user [nickname] [mode=mode], /u", "Short player profile: pp, ranks, accuracy, play count.", "/user mrekk mode=mania"),
            new("/userid id, /ui", "Player profile by numeric id.", "/userid 7562902"),
            new("/userbest [nickname] [mode], /best", "The player's best scores by pp, 5 per page with buttons. With pictures chosen in /start it answers with a picture, like the profile on the osu! website.", "/userbest mrekk"),
            new("/osucard [nickname] [mode]", "A card with the player's skills: aim, speed, accuracy and more, from their best scores.", "/osucard mrekk"),
            new("/compare nickname1 [nickname2] [mode], /cmp", "Compare two players. With one nickname the bot compares you with them.", "/compare mrekk whitecat"),
            new("/info, /update, /up", "What the bot knows about your account: tracked scores, the last score and this month's top scores.")
        ]),
        new("scores", "🎯 Scores",
        [
            new("/last [nickname] [count], /l", "Recent plays, fails included, with pp. With pictures chosen in /start it sends a score card, or one picture with several scores, 10 at most.", "/last mrekk 3"),
            new("/lastpassed [nickname] [count], /lp", "Only recent passed plays.", "/lp mrekk 5"),
            new("/lastbest [nickname] [count], /lb", "The newest scores from the player's top. With pictures chosen in /start it answers with a picture, like /userbest.", "/lb mrekk"),
            new("/score [beatmap link] [nickname], /s", "Scores on a beatmap, 5 per page with buttons. Instead of a link you can reply to a message with the beatmap.", "/score https://osu.ppy.sh/b/1500550"),
            new(".osr file", "Send a replay file and the bot answers with a card: beatmap, accuracy, combo, pp, rank and hits.")
        ]),
        new("beatmaps", "🗺 Beatmaps",
        [
            new("/calc [link] [hits or accuracy] [mods]", "pp calculator. Without a link it takes the beatmap from the message you reply to, or the chat's last beatmap.", "/calc 98.5 HDDT"),
            new("/rnd [mode]", "A random ranked beatmap of the mode.", "/rnd mania"),
            new("/beatmap_leaderboard [link], /bl", "Leaderboard of this chat's members on a beatmap.", "/bl https://osu.ppy.sh/b/1500550"),
            new("Beatmap link", "Send a link and the bot shows the beatmap with pp. A minus at the end of the link turns the answer off. Score and profile links work too. With pictures chosen in /start the bot answers with a card.", "https://osu.ppy.sh/b/1500550")
        ]),
        new("render", "🎬 Render",
        [
            new("/render [auto +mods]", "A video of a replay: reply to an .osr file, a score link or a beatmap link (then it's autoplay).", "/render auto +HDDT"),
            new("/settings", "Render settings with buttons: resolution, volume, background dim, skin, three presets and more. Only in a private chat with the bot."),
            new("/setskin", "Upload your skin: send an .osk file with the caption /setskin."),
            new("/cursor number", "Cursor size in renders, from 0.1 to 2.0.", "/cursor 1.3"),
            new("/scroll number", "Scroll speed in mania renders, from 1 to 40.", "/scroll 25")
        ]),
        new("chat", "💬 Chat",
        [
            new("/chatstats [mode], /stats", "Top 10 players of this chat by pp.", "/chatstats mania"),
            new("/exclude nickname, /include nickname", "Remove a player from /chatstats or bring them back.", "/exclude mrekk"),
            new("/track [nickname1 nickname2 nickname3]", "Notifications about new top scores of up to three players. /track rm clears the list.", "/track mrekk whitecat"),
            new("/ranking [country code]", "Top 20 players of a country, or of the world without a code.", "/ranking UZ"),
            new("/daily_stats, /weekly_stats, /monthly_stats [mode]", "Score statistics of players from Uzbekistan for a day, week or month.", "/daily_stats osu"),
            new("/topicbot deny|allow [topic id], /topicbot list", "Turn the bot off or on in a forum topic. Group admins only.", "/topicbot deny")
        ]),
        new("bot", "⚙️ Bot",
        [
            new("/start", "Welcome and setup: text or picture answers, linking your nickname."),
            new("/help", "This menu of commands."),
            new("/botlang", "The bot's language in this chat: Russian, English or German.")
        ])
    ];

    public string command_lang => "Choose bot language:";

    public string command_last => Shared.CommandLast + " passed";
    public string last_ppIfFc => "{}pp if {}% FC";
    public string last_globalRank => "Global #{}";

    public string command_set =>
        "Now you are <b>{}</b>, {}pp💪\n" +
        "Your game mode: <b>{}</b>🎮\n" +
        "\n" +
        "To change your default mode use:\n" +
        "<b>/mode</b> osu/taiko/mania/catch";

    public string command_setMode => "Your default mode: <b>{}</b>🎮";

    public string command_score => Shared.CommandScore;

    public string command_user => Shared.CommandUser;

    public string command_compare =>
        "<pre>" +
        "{}\n\n" +
        "🐺{}  🐺{}\n" +
        "🌐{}   🌐{}\n" +
        "🌐{}   🌐{}\n" +
        "💪{}  💪{}\n" +
        "🎯{}  🎯{}\n" +
        "⏱️{}  ⏱️{}\n" +
        "</pre>";


    public string command_set_usage => "Examples:\n<b>/set [nickname]</b>\n<b>/set mrekk</b>\n<b>/set Blue_Archive</b>";
    public string command_mode_usage => "Examples:\n<b>/mode [mode]</b>\n<b>/mode osu</b>\n<b>/mode mania</b>";
    public string command_user_usage => "Examples:\n<b>/user [nickname] [mode=mode]</b>\n<b>/user mrekk</b>\n<b>/user mrekk mode=mania</b>";
    public string command_userPicture_usage => "Examples:\n<b>/userp [nickname] [mode=mode]</b>\n<b>/userp mrekk</b>\n<b>/userp mrekk mode=mania</b>";
    public string command_userId_usage => "Examples:\n<b>/userid [id]</b>\n<b>/userid 12345678</b>";
    public string command_userbest_usage => "Examples:\n<b>/userbest [nickname] [mode]</b>\n<b>/userbest mrekk</b>\n<b>/userbest mrekk mania</b>";
    public string userbest_title => "Best Performance";
    public string lastBest_title => "Latest Best Performance";
    public string last_title => "Recent Plays";
    public string userbest_artist => "by {}";
    public string userbest_weighted => "weighted {}%";
    public string command_compare_usage => "Examples:\n<b>/compare [nickname1] [nickname2] [mode]</b>\n<b>/compare mrekk whitecat</b>\n<b>/compare - HateP - | whitecat</b>\n<b>/compare mrekk whitecat osu</b>";
    public string command_score_usage => "Examples:\n<b>/score [beatmap link] [nickname]</b>\n<b>/score https://osu.ppy.sh/beatmaps/123456</b>\n<b>/score</b> as a reply to a message with a beatmap link";
    public string command_scorePicture_usage => "Examples:\n<b>/scorep [beatmap link] [nickname]</b>\n<b>/scorep https://osu.ppy.sh/beatmaps/123456</b>\n<b>/scorep</b> as a reply to a message with a beatmap link";
    public string command_exclude_usage => "Examples:\n<b>/exclude [nickname]</b>\n<b>/exclude mrekk</b>";
    public string command_include_usage => "Examples:\n<b>/include [nickname]</b>\n<b>/include mrekk</b>";
    public string command_lastPassed_usage => "Examples:\n<b>/lastpassed [nickname] [count]</b>\n<b>/lastpassed mrekk 5</b>";
    public string command_lastBest_usage => "Examples:\n<b>/lastbest [nickname] [count]</b>\n<b>/lastbest mrekk 5</b>";

    public string randomBeatmap_noCachedBeatmaps => "No <b>{}</b> beatmaps were found in local storage.";
    public string randomBeatmap_usage => "/rnd [osu/mania/taiko/catch]";
    public string osuCard_usage => "/osucard [nickname] [osu/mania/taiko/catch]\n" +
                                   "The mode can also be specified as <b>mode=mania</b>.";
    public string osuCard_caption => "<b>{}</b> | <b>{}</b>\nCalculated best scores: <b>{}/{}</b>.";
    public string osuCard_calculationFailed =>
        $"{error_baseMessage}\nCould not calculate skills from the player's best scores.";
    public string videoPreview_usage =>
        "/videopreview &lt;text&gt; must be sent as a reply to a message containing an osu! score link.\n" +
        "BB codes: <code>[color=#FF4D8D]text[/color]</code> and " +
        "<code>[glow=18]text[/glow]</code>. Tags can be nested.";
    public string videoPreview_invalidText =>
        "Invalid text or BB codes. Color: a name or #RGB/#RRGGBB; glow: 0–40; " +
        "maximum 120 characters.";
    public string videoPreview_scoreNotFound => "The score from this link was not found.";
    public string videoPreview_generationFailed =>
        $"{error_baseMessage}\nCould not generate a preview for this score.";

    public string command_chatstats_title => "Top-10 osu players (<b>{}</b>) in this group:\n\n";
    public string command_chatstats_row => "<b>{}. {}</b>: <i>{}pp💪</i>\n";
    public string command_chatstats_end => "\nUse <b>/user</b> to update your <b>pp</b> in this list.";
    public string command_excluded => "<b>{}</b> has been excluded from /chatstats";
    public string command_included => "<b>{}</b> will appear in /chatstats again";

    public string send_mapInfo => Shared.MapInfo;

    public string send_dailyStatistic =>
        "<b>🇺🇿 Report since {}:</b>\n\n" +
        "<b>Active players:</b> {}\n" +
        "<b>Passed scores:</b> {}\n" +
        "<b>Unique played maps:</b> {}\n\n" +
        "<b>💅 Top-5 farmers:</b>\n" +
        "{}\n" +
        "<b>🔥 Top-5 active players:</b>\n" +
        "{}\n" +
        "<b>🎯 Top-5 played maps:</b>\n" +
        "{}";
    public string daily_stats_count_scores => "scores";
    public string daily_stats_max_pp => "max.";
    public string daily_stats_tashkent_time => "(Tashkent time)";

    public string waiting => "Please wait a bit...";

    public string error_baseMessage => "Oops... something went wrong.";
    public string error_userNotSetHimself => "Who are you? Use\n/set nickname";

    public string error_hintReplaceSpaces =>
        "<b>Hint: </b>if a nickname contains spaces, replace them with '_'. (Blue Archive => Blue_Archive)";

    public string error_nameIsEmpty =>
        "This command cannot be used without parameters.\nType <b>/set</b> your_nickname";

    public string error_modeIsEmpty =>
        "This command cannot be used without parameters.\nType <b>/mode</b> osu/mania/taiko/catch";

    public string error_modeIncorrect => "Invalid game mode.\nAvailable modes: <b>osu/mania/taiko/catch</b>";
    public string error_userNotFound => $"{error_baseMessage}\nUser not found";
    public string error_specificUserNotFound => $"{error_baseMessage}\n" + "User {} not found";
    public string error_userNotFoundInBotsDatabase => $"{error_baseMessage}\nUser not found in bot database";
    public string error_noRecords => $"{error_baseMessage}\nRecords not found";
    public string error_noRankings => $"{error_baseMessage}\nRanking table for this query was not found";
    public string error_argsLength => $"{error_baseMessage}\nInvalid number of arguments";
    public string error_noPreviousScores => $"{error_baseMessage}\nThis user has no plays in the last 24 hours in {{}}";
    public string error_noBestScores => $"{error_baseMessage}\nThis user has no best scores yet";
    public string error_excludeListAlreadyContainsThisId => "This user is already excluded from /chatstats";
    public string error_userWasNotExcluded => "This user was not excluded from /chatstats";
    public string error_beatmapNotFound => "Beatmap not found";
    public string error_mentionNotLinked =>
        "I don't know which osu! account {} has. It can be linked with /set, or type the osu! player's username";
    public string error_osuServerUnavailable =>
        $"{error_baseMessage}\nosu! servers are temporarily unavailable. Please try again later.";

    public string common_rateLimitSlowDown => "Slow down a bit!";
    public string common_back => "Back";

    public string callback_songPreviewNotFound => "Song preview was not found";
    public string callback_songPreviewRequestedBy => "Requested by: {}";
    public string callback_renderRequestNotFound => "Render request was not found in the database";
    public string callback_rendererDownloadingReplay => "Renderer is downloading the replay...";
    public string callback_rendererDownloadingBeatmap => "Renderer is downloading the beatmap...";
    public string callback_rendererInitializing => "Initializing. Waiting for a free renderer...";
    public string callback_renderFinishedPercent => "Render is {} complete";
    public string callback_rendererUploadingVideo => "Renderer is uploading video...";

    public string command_dailyStats_usage => "/daily_stats osu/catch/taiko/mania [dd.MM.yyyy[-dd.MM.yyyy]]\n/weekly_stats osu/catch/taiko/mania\n/monthly_stats osu/catch/taiko/mania\nExample: /daily_stats osu 31.08.2026-06.09.2026";
    public string command_dailyStats_validDateRange => "Available date range: {} — {}";
    public string command_ranking_title => "Top players in {}:\n\n";

    public string render_settings_title => "Render settings";
    public string render_settings_generalVolume => "General volume";
    public string render_settings_musicVolume => "Music volume";
    public string render_settings_effectsVolume => "Effects volume";
    public string render_settings_backgroundDim => "Background dim";
    public string render_settings_pickSkin => "Choose skin";
    public string render_settings_pickCustomSkin => "Choose custom skin";
    public string render_settings_useSetSkin => "Use /setskin";
    public string render_settings_serverOfflineUseSetSkin => "Bot server is offline. Use /setskin for custom skin";
    public string render_settings_privateOnly => "Use this command only in a private chat with the bot.";
    public string render_settings_useScrollSpeed => "Type /scroll your_number in the bot. For example, /scroll 25.0";
    public string render_settings_useCursorChange => "Type /cursor your_number in the bot. For example, /cursor 1.3";
    public string render_settings_motionBlurOnlyDanser => "Motion Blur is on. It only applies to danser: the Experimental Renderer does not use this setting.";
    public string render_settings_invalidScrollSpeed => "That doesn't seem like the correct scroll speed. Range: 1.0 to 40.0";
    public string render_settings_invalidCursorSize => "That doesn't seem like the correct cursor size. Range: 0.1 to 2.0";
    public string render_settings_scrollSpeedUpdated => "Your scroll speed has been changed to {}.";
    public string render_settings_cursorSizeUpdated => "Your cursor size has been changed to {}.";

    public string render_skin_replyToOskFile => "This command should be used with a skin file or in response to one";
    public string render_skin_maxSize => "Skin size must be below 150 MB";
    public string render_skin_uploadError => "Skin upload failed. The skin may be too large.\nPlease report this issue to the bot creator.";
    public string render_skin_uploadSuccess => "Skin uploaded successfully and set as default.";

    public string track_usage => "/track [user1..3]\n/track rm";
    public string track_cleared => "Tracking list has been cleared.";
    public string track_maxPlayersPerGroup => "Maximum {} players per group";
    public string track_nowTrackingPlayers => "This group now tracks new top scores (from top50) for:\n{}";

    public string update_rateLimit => "This command can be used at most 5 times per 24 hours. Please wait a bit.";
    public string update_onlyInfoAllowed => "Only /info is allowed";
    public string update_info_header => "Latest info about <b>{}</b>";
    public string update_info_lastUpdate => "Last update of this stats snapshot: {} {}";
    public string update_info_trackingSince => "- <b>The bot</b> tracks your scores since <b><u>{}</u></b> {}";
    public string update_info_trackedScoresSince => "- <b>Since then</b> the bot knows about <b><u>{}</u></b> of your scores (all mods)";
    public string update_info_lastScoreAt => "- <a href=\"{}\"><b>Your latest score</b></a> was set at <b><u>{}</u></b> {}";
    public string update_info_scoresThisMonth => "- <b>This month</b> you set <b><u>{}</u></b> scores";
    public string update_info_newTopPlaysThisMonth => "- <b>This month</b> you set <b><u>{}</u></b> new top plays (<i>{}</i>)";
    public string update_info_detailedStats => "- <b>Detailed stats:</b> <a href=\"{}\">link</a>";
    public string update_info_lastTopScoresTitle => "<b>{} your latest new top scores:</b>";
    public string update_info_lastTopScoresEntry => "<b>#{}</b> - {} - {} {}";

    public string calc_onlySupportsModeMaps => "This command supports only {} maps";
    public string calc_tooManyObjects => "Beatmap has too many objects.";
    public string calc_usage => "<b>Any mode:</b> /calc &lt;accuracy%&gt; [mods]\n" +
                                "<b>osu!std:</b> /calc &lt;x100&gt; &lt;x50&gt; &lt;xMiss&gt; [mods]\n" +
                                "<b>osu!taiko:</b> /calc &lt;x100&gt; &lt;xMiss&gt; [mods]\n" +
                                "<b>osu!catch:</b> /calc &lt;xMiss&gt; [mods]\n" +
                                "<b>osu!mania:</b> /calc &lt;x300&gt; &lt;x200&gt; &lt;x100&gt; &lt;x50&gt; &lt;xMiss&gt; [mods]\n" +
                                "For example: /calc 99.5% +DTHD\n" +
                                "or (in reply to a link to an std beatmap) /calc 0 0 5 +DTHD";

    public string last_usage => "/last [nickname] [count]\n/last Shoukko 5";
    public string last_tooManyObjectsLimitedInfo => "Beatmap has too many objects; available info will be limited.";
    public string last_humanizerCulture => "en-US";

    public string group_onlyForGroups => "Only for groups.";
    public string group_onlyForAdmins => "Only for admins.";
    public string group_settingsOnlyForAdmins =>
        "You are not an admin of this group, so your requests won't change the bot's language or reply style in this group.";
    public string topicBot_usage =>
        "Usage: <code>/topicbot deny [topic_id]</code>, <code>/topicbot allow [topic_id]</code>, or <code>/topicbot list</code>.\n" +
        "Without an ID, the command applies to the current topic.";
    public string topicBot_topicRequired => "Specify a topic ID or send the command inside a topic.";
    public string topicBot_invalidTopicId => "The topic ID must be a positive integer.";
    public string topicBot_blocked => "The bot is disabled in topic";
    public string topicBot_allowed => "The bot now responds in topic";
    public string topicBot_alreadyBlocked => "The bot is already disabled in topic";
    public string topicBot_notBlocked => "This topic is not restricted";
    public string topicBot_noBlockedTopics => "The bot responds in all topics in this chat.";
    public string topicBot_blockedTopics => "The bot is disabled in topics with these IDs:";

    public string beatmapLeaderboard_lastBeatmapNotFound => "Bot could not find the last beatmap in this chat";
    public string beatmapLeaderboard_failedBeatmapInfo => "Failed to get beatmap information.";
    public string beatmapLeaderboard_progress => "Found {} players in the chat...\nChecking each player's scores on the map.\n\nThis will take around {}s...";
    public string beatmapLeaderboard_noScoresFromChat => "No scores on this map from players in this chat.";

    public string admin_accessDenied => "Access denied.";
    public string admin_unknownCommand => "Unknown command";
    public string admin_countFormat => "{}: {}";
    public string admin_chatsSummary => "chats: {}/{}";

    public string score_noRecords => $"{error_baseMessage}\n" + "No records found on the beatmap {} for the player {}";
    public string score_noLeaderboardNoOnlineScores => "If the map has no leaderboard, nobody has online scores on it.";
    public string score_replayAvailable => "To render this score, reply to this message with /render.";

    public string replayRender_rateLimit => "Slow down! Maximum 10 renders per hour are allowed, a 1080p render counts as two.";
    public string replayRender_serverDown => "Looks like the server is currently down. Try again later.";
    public string replayRender_noRenderers => "No available renderers right now. Please try again later.";
    public string replayRender_scoreNotFound => "<a href=\"{}\">Score</a> was not found";
    public string replayRender_scoreHasNoReplay => "<a href=\"{}\">This score</a> has no replay";
    public string replayRender_usage => "Reply with /render to a .osr file, score link, or osu! beatmap link for autoplay.\nYou can also use: /render auto +[mods], for example /render auto +DTHD.";
    public string replayRender_invalidReplay => "The uploaded file is not a valid osu! replay (.osr) or is corrupted.";
    public string replayRender_skinNotFound => "Your selected skin was likely not found on the server. Choose another one.";
    public string replayRender_beatmapNotFound => "The requested beatmap can't be found on any mirrors or on the osu! website. Maybe it's a local map?";
    public string replayRender_statusButton => "Status";
    public string replayRender_cancelButton => "Cancel";
    public string replayRender_settingsAd => "Use /settings to configure your renderer.";
    public string replayRender_usingExperimentalRenderer => "Since this isn't osu!std, an experimental renderer will be used.";
    public string replayRender_onlineQueueSearching => "Current online renderers: {}\n\nQueue: {}\nLooking for a free renderer...\n\n" + replayRender_settingsAd;
    public string replayRender_noRenderersLeft => "No free renderers left right now, try again later :(";
    public string replayRender_onlineQueueSearchingAgain => "Current online renderers: {}\n\nQueue: {}\nLooking for a free renderer...\n\n" + replayRender_settingsAd;
    public string replayRender_onlineRendererInProcess => "Current online renderers: {}\n\n<b>Renderer:</b> {}\n<b>GPU</b>: {}\nRendering in progress...\n\n" + replayRender_settingsAd;
    public string replayRender_onlineSearchingNewRenderer => "Current online renderers: {}\n\nLooking for a new renderer...\n\n" + replayRender_settingsAd;
    public string replayRender_timeout => "Timeout. Rendering was not completed in {} seconds. Please retry.";
    public string replayRender_onlyOsuStd => "Rendering is available only for osu!std";
    public string replayRender_errorWithReason => "Render failed.\n{}";
    public string replayRender_finishedWithLink => "Render completed.\n<a href=\"{}\">Video link</a>";
    public string replayRender_cancelled => "Render was cancelled.";
    public string replayRender_beatmapLengthTooLong => "The map in this replay is too long. Try a map that lasts less than 30 minutes. The limit for the experimental renderer is 20 minutes. In 1080p the limits are half as long: 15 and 10 minutes.";

    public string postVideo_usage => "Use /postvideo with an osu! score link, or reply to a score message with this command.";
    public string postVideo_youtubeQuestion => "Do you want to upload the video to the channel {}?";
    public string postVideo_youtubeUpload => "Upload";
    public string postVideo_youtubeNo => "No";
    public string postVideo_youtubeDeclined => "The video was not uploaded to YouTube.";
    public string postVideo_youtubeUploading => "Uploading the video to YouTube…";
    public string postVideo_youtubeUploaded => "The video is uploaded: {}";
    public string postVideo_youtubeThumbnailFailed => "YouTube did not accept the thumbnail: {}";
    public string postVideo_youtubeAlreadyUploaded => "This video is already uploaded: {}";
    public string postVideo_youtubeInProgress => "This video is already being uploaded.";
    public string postVideo_youtubeFilesMissing => "The files of this video were not found. Run /postvideo again.";
    public string postVideo_youtubeNotConfigured => "YouTube is not set up: fill in YouTubeConfiguration in appsettings.json.";
    public string postVideo_youtubeFailed => "Could not upload the video to YouTube: {}";

    public string text_songPreviewButton => "Song preview";
    public string text_tooManyObjectsNoPp => "Beatmap has too many objects; pp calculation is skipped.";
    public string text_beatmapLinkSkipLog => "Beatmap link ends with '-', skipping pp calculation. Link: {Link}";

    public string render_menu_generalVolume => "General volume";
    public string render_menu_music => "Music";
    public string render_menu_effects => "Effects";
    public string render_menu_background => "Background";
    public string render_menu_skipIntro => "Skip Intro";
    public string render_menu_skin => "Skin";
    public string render_menu_urBar => "UR Bar";
    public string render_menu_aimErrorCircle => "Aim Error Circle";
    public string render_menu_motionBlur => "Motion Blur";
    public string render_menu_hpBar => "HP Bar";
    public string render_menu_showPp => "Show PP";
    public string render_menu_hitCounter => "Hit Counter";
    public string render_menu_ignoreFails => "Ignore Fails";
    public string render_menu_video => "Video";
    public string render_menu_storyboard => "Storyboard";
    public string render_menu_mods => "Mods";
    public string render_menu_keys => "Keys";
    public string render_menu_combo => "Combo";
    public string render_menu_leaderboard => "Leaderboard";
    public string render_menu_strainGraph => "Strain Graph";
    public string render_menu_beatmapColors => "Beatmap Colours";
    public string render_menu_beatmapHitsounds => "Beatmap Hitsounds";
    public string render_menu_useExperimentalRenderer => "Use Experimental Renderer";
    public string render_menu_resetSettings => "Reset settings";
    public string render_menu_resolution => "Resolution";
    public string render_menu_preset => "Preset";
    public string render_menu_scrollSpeed => "Scroll Speed";
    public string render_menu_scrollDirection => "Scroll Direction";
    public string render_menu_cursorSize => "Cursor Size";
    public string render_cancel_success => "The render was successfully cancelled.";

    public string userWidget_privateOnly => "Telegram widgets currently work only in a private chat with the bot. Send /userw to me directly: {}";
    public string userWidget_failed => "Couldn't send the widget. Try /user instead.";
    public string userWidget_rank => "Rank";
    public string userWidget_accuracy => "Accuracy";
    public string userWidget_playCount => "Play count";
    public string userWidget_playTime => "Play time";
    public string userWidget_registered => "Joined";
    public string userWidget_achievements => "Achievements";
    public string userWidget_maxCombo => "Max combo";
    public string userWidget_openProfile => "Open profile";
    public string userWidget_hoursShort => "h";
    public string richLast_scoreButton => "Score";
    public string richLast_beatmapButton => "Beatmap";
    public string richLast_completion => "completed";
    public string ai_busy => "sec, still finishing my last message";
    public string ai_failed => "oops, something froze on my end( try again a bit later";
    public string ai_inDevelopment => "The /ai command is still in development. Coming soon!";
    public string custom_usage =>
        "Examples:\n/c [command] [arguments]\n/c markdown\n/c rich\n/c json\n/c ai text (or /ai text)\n/c kick (in reply to a message)";
    public string custom_richFailed => "Telegram refused the rich message: <code>{}</code>";
    public string replayCard_caption =>
        "🎬 Replay by <a href=\"{}\"><b>{}</b></a>\n🗺 <a href=\"{}\">{}</a>\n\nTo make a video, reply to the file with /render";
    public string replayCard_invalid => "Couldn't read this .osr file: it looks corrupted.";
    public string replayCard_beatmapNotFound =>
        "A replay by <b>{}</b>, but its beatmap isn't on osu!: it may not be uploaded or it was updated.";
}
