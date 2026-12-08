namespace SosuBot.Localization.Languages;

public sealed class Deutsch : ILocalization
{
    public string settings => "Einstellungen:";
    public string settings_language_changedSuccessfully => "Die Sprache wurde auf Deutsch umgestellt.";
    public string settings_language_ru => "Русский";
    public string settings_language_en => "English";
    public string settings_language_de => "Deutsch";

    public string start_welcome =>
        "Hallo! Ich bin ein Hilfsbot für osu!-Spieler 👋\n" +
        "\n" +
        "Was ich kann:\n" +
        "👤 Spielerprofile mit ihren besten und letzten Scores zeigen\n" +
        "🎯 pp auf jeder Beatmap berechnen, auch für FC und SS\n" +
        "🗺 eine Beatmap über ihren Link und ein Replay über seine .osr-Datei beschreiben\n" +
        "🎬 Replays als Video rendern\n" +
        "💬 eine Bestenliste des Chats führen und neue Top-Scores posten\n" +
        "   und vieles mehr!\n" +
        "\n" +
        "Beantworte vor dem Start ein paar Fragen, damit ich so arbeite, wie es dir passt.\n" +
        "\n" +
        "Einen Fehler gefunden oder eine Idee? Schreib meinem Entwickler — @Shoukkoo";

    public string start_continue => "Weiter ▶️";

    public string start_replyStyleQuestion =>
        "<b>Frage 1 von 2.</b> Wie soll ich auf Befehle antworten, die Profile und Scores aus dem Spiel zeigen: als Text oder als Bild?\n" +
        "\n" +
        "Links siehst du eine Textantwort, rechts ein Bild. Du kannst es jederzeit ändern, indem du /start erneut aufrufst.";

    public string start_replyStyle_text => "📝 Text";
    public string start_replyStyle_pictures => "🖼 Bilder";
    public string start_example_text => "Text";
    public string start_example_pictures => "Bild";
    public string start_replyStyleChosen_text => "✅ Fertig: /user und /score antworten mit <b>Text</b>.";
    public string start_replyStyleChosen_pictures => "✅ Fertig: /user und /score antworten mit <b>Bildern</b>.";

    public string start_nicknameQuestion =>
        "Frage 2 von 2. Wie lautet dein osu!-Name? Antworte mit ihm auf diese Nachricht, und ich merke ihn mir. " +
        "Keine Lust? Überspring es einfach, du kannst deinen Namen später mit /set verknüpfen.";

    public string start_nicknamePlaceholder => "osu!-Name";
    public string start_alreadyLinked => "Dein Name ist schon verknüpft: <b>{}</b>. Ändern kannst du ihn mit /set.";
    public string start_done => "Alles bereit! 🎉 Die Befehle mit Beispielen findest du unter /help.";

    public string help_intro =>
        "<b>Befehle des Bots</b>\n" +
        "\n" +
        "Wähle unten einen Bereich, um seine Befehle und Beispiele zu sehen.\n" +
        "\n" +
        "Ohne Namen nimmt der Bot deinen aus /set. Statt eines Namens kannst du jemanden erwähnen oder mit dem Befehl " +
        "auf seine Nachricht antworten. Ersetze Leerzeichen im Namen durch \"_\": Blue_Archive.";

    public string help_back => "⬅️ Zurück";
    public string help_example => "Beispiel";

    public IReadOnlyList<HelpCategory> help_categories { get; } =
    [
        new("profile", "👤 Profil",
        [
            new("/set Name", "Deinen osu!-Namen mit dem Bot verknüpfen. Befehle ohne Namen zeigen dann dich.", "/set mrekk"),
            new("/mode Modus", "Standard-Spielmodus für deine Befehle: osu, taiko, catch oder mania.", "/mode mania"),
            new("/user [Name] [mode=Modus], /u", "Kurzes Spielerprofil: pp, Ränge, Genauigkeit, Spielanzahl.", "/user mrekk mode=mania"),
            new("/userid ID, /ui", "Spielerprofil über die numerische ID.", "/userid 7562902"),
            new("/userbest [Name] [Modus], /best", "Die besten Scores des Spielers nach pp, 5 pro Seite mit Knöpfen. Sind in /start Bilder gewählt, antwortet er mit einem Bild, wie das Profil auf der osu!-Website.", "/userbest mrekk"),
            new("/osucard [Name] [Modus]", "Eine Karte mit den Fähigkeiten des Spielers: Aim, Speed, Genauigkeit und mehr, aus seinen besten Scores.", "/osucard mrekk"),
            new("/compare Name1 [Name2] [Modus], /cmp", "Zwei Spieler vergleichen. Mit einem Namen vergleicht der Bot dich mit ihm.", "/compare mrekk whitecat"),
            new("/info, /update, /up", "Was der Bot über dein Konto weiß: verfolgte Scores, der letzte Score und die Top-Scores dieses Monats.")
        ]),
        new("scores", "🎯 Scores",
        [
            new("/last [Name] [Anzahl], /l", "Letzte Spiele, auch Fails, mit pp. Sind in /start Bilder gewählt, schickt er eine Score-Karte, mehrere Scores als ein Bild, höchstens 10.", "/last mrekk 3"),
            new("/lastpassed [Name] [Anzahl], /lp", "Nur die letzten bestandenen Spiele.", "/lp mrekk 5"),
            new("/lastbest [Name] [Anzahl], /lb", "Die neuesten Scores aus dem Top des Spielers. Sind in /start Bilder gewählt, antwortet er mit einem Bild, wie /userbest.", "/lb mrekk"),
            new("/score [Beatmap-Link] [Name], /s", "Scores auf einer Beatmap, 5 pro Seite mit Knöpfen. Statt eines Links kannst du auf eine Nachricht mit der Beatmap antworten.", "/score https://osu.ppy.sh/b/1500550"),
            new(".osr-Datei", "Schick eine Replay-Datei, und der Bot antwortet mit einer Karte: Beatmap, Genauigkeit, Combo, pp, Rang und Treffer.")
        ]),
        new("beatmaps", "🗺 Beatmaps",
        [
            new("/calc [Link] [Treffer oder Genauigkeit] [Mods]", "pp-Rechner. Ohne Link nimmt er die Beatmap aus der Nachricht, auf die du antwortest, oder die letzte Beatmap des Chats.", "/calc 98.5 HDDT"),
            new("/rnd [Modus]", "Eine zufällige Ranked-Beatmap des Modus.", "/rnd mania"),
            new("/beatmap_leaderboard [Link], /bl", "Bestenliste der Chatmitglieder auf einer Beatmap.", "/bl https://osu.ppy.sh/b/1500550"),
            new("Beatmap-Link", "Schick einen Link, und der Bot zeigt die Beatmap mit pp. Ein Minus am Ende des Links schaltet die Antwort ab. Score- und Profil-Links gehen auch. Sind in /start Bilder gewählt, antwortet der Bot mit einer Karte.", "https://osu.ppy.sh/b/1500550")
        ]),
        new("render", "🎬 Rendern",
        [
            new("/render [auto +Mods]", "Ein Video aus einem Replay: antworte auf eine .osr-Datei, einen Score-Link oder einen Beatmap-Link (dann Autoplay).", "/render auto +HDDT"),
            new("/settings", "Render-Einstellungen per Knopf: Auflösung, Lautstärke, Hintergrund-Dimmung, Skin, drei Presets und mehr. Nur im privaten Chat mit dem Bot."),
            new("/setskin", "Deinen Skin hochladen: schick eine .osk-Datei mit der Beschriftung /setskin."),
            new("/cursor Zahl", "Cursorgröße im Render, von 0.1 bis 2.0.", "/cursor 1.3"),
            new("/scroll Zahl", "Scrollgeschwindigkeit in mania-Renders, von 1 bis 40.", "/scroll 25")
        ]),
        new("chat", "💬 Chat",
        [
            new("/chatstats [Modus], /stats", "Top 10 Spieler dieses Chats nach pp.", "/chatstats mania"),
            new("/exclude Name, /include Name", "Einen Spieler aus /chatstats entfernen oder zurückholen.", "/exclude mrekk"),
            new("/track [Name1 Name2 Name3]", "Benachrichtigungen über neue Top-Scores von bis zu drei Spielern. /track rm leert die Liste.", "/track mrekk whitecat"),
            new("/ranking [Ländercode]", "Top 20 Spieler eines Landes, ohne Code die Weltrangliste.", "/ranking UZ"),
            new("/daily_stats, /weekly_stats, /monthly_stats [Modus]", "Score-Statistik der Spieler aus Usbekistan für einen Tag, eine Woche oder einen Monat.", "/daily_stats osu"),
            new("/topicbot deny|allow [Themen-ID], /topicbot list", "Den Bot in einem Forenthema aus- oder einschalten. Nur für Gruppenadmins.", "/topicbot deny")
        ]),
        new("bot", "⚙️ Bot",
        [
            new("/start", "Begrüßung und Einrichtung: Antworten als Text oder Bild, Verknüpfung deines Namens."),
            new("/help", "Dieses Befehlsmenü."),
            new("/botlang", "Die Sprache des Bots in diesem Chat: Russisch, Englisch oder Deutsch.")
        ])
    ];

    public string command_lang => "Wähle die Bot-Sprache:";

    public string command_last => Shared.CommandLast + " abgeschlossen";
    public string last_ppIfFc => "{}pp bei FC mit {}%";
    public string last_globalRank => "Global #{}";

    public string command_set =>
        "Du bist jetzt <b>{}</b>, {}pp💪\n" +
        "Dein Spielmodus: <b>{}</b>🎮\n" +
        "\n" +
        "Zum Ändern deines Standardmodus nutze:\n" +
        "<b>/mode</b> osu/taiko/mania/catch";

    public string command_setMode => "Dein Standardmodus: <b>{}</b>🎮";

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


    public string command_set_usage => "Beispiele:\n<b>/set [Name]</b>\n<b>/set mrekk</b>\n<b>/set Blue_Archive</b>";
    public string command_mode_usage => "Beispiele:\n<b>/mode [Modus]</b>\n<b>/mode osu</b>\n<b>/mode mania</b>";
    public string command_user_usage => "Beispiele:\n<b>/user [Name] [mode=Modus]</b>\n<b>/user mrekk</b>\n<b>/user mrekk mode=mania</b>";
    public string command_userPicture_usage => "Beispiele:\n<b>/userp [Name] [mode=Modus]</b>\n<b>/userp mrekk</b>\n<b>/userp mrekk mode=mania</b>";
    public string command_userId_usage => "Beispiele:\n<b>/userid [ID]</b>\n<b>/userid 12345678</b>";
    public string command_userbest_usage => "Beispiele:\n<b>/userbest [Name] [Modus]</b>\n<b>/userbest mrekk</b>\n<b>/userbest mrekk mania</b>";
    public string userbest_title => "Beste Performance";
    public string lastBest_title => "Neueste beste Performance";
    public string last_title => "Letzte Spiele";
    public string userbest_artist => "von {}";
    public string userbest_weighted => "{}% gewichtet";
    public string command_compare_usage => "Beispiele:\n<b>/compare [Name1] [Name2] [Modus]</b>\n<b>/compare mrekk whitecat</b>\n<b>/compare - HateP - | whitecat</b>\n<b>/compare mrekk whitecat osu</b>";
    public string command_score_usage => "Beispiele:\n<b>/score [Beatmap-Link] [Name]</b>\n<b>/score https://osu.ppy.sh/beatmaps/123456</b>\n<b>/score</b> als Antwort auf eine Nachricht mit Beatmap-Link";
    public string command_scorePicture_usage => "Beispiele:\n<b>/scorep [Beatmap-Link] [Name]</b>\n<b>/scorep https://osu.ppy.sh/beatmaps/123456</b>\n<b>/scorep</b> als Antwort auf eine Nachricht mit Beatmap-Link";
    public string command_exclude_usage => "Beispiele:\n<b>/exclude [Name]</b>\n<b>/exclude mrekk</b>";
    public string command_include_usage => "Beispiele:\n<b>/include [Name]</b>\n<b>/include mrekk</b>";
    public string command_lastPassed_usage => "Beispiele:\n<b>/lastpassed [Name] [Anzahl]</b>\n<b>/lastpassed mrekk 5</b>";
    public string command_lastBest_usage => "Beispiele:\n<b>/lastbest [Name] [Anzahl]</b>\n<b>/lastbest mrekk 5</b>";

    public string randomBeatmap_noCachedBeatmaps => "Im lokalen Speicher wurden keine <b>{}</b>-Beatmaps gefunden.";
    public string randomBeatmap_usage => "/rnd [osu/mania/taiko/catch]";
    public string osuCard_usage => "/osucard [nickname] [osu/mania/taiko/catch]\n" +
                                   "Der Modus kann auch als <b>mode=mania</b> angegeben werden.";
    public string osuCard_caption => "<b>{}</b> | <b>{}</b>\nBerechnete Best-Scores: <b>{}/{}</b>.";
    public string osuCard_calculationFailed =>
        $"{error_baseMessage}\nDie Fähigkeiten konnten nicht aus den Best-Scores berechnet werden.";
    public string videoPreview_usage =>
        "/videopreview &lt;Text&gt; muss als Antwort auf eine Nachricht mit einem osu!-Score-Link gesendet werden.\n" +
        "BB-Codes: <code>[color=#FF4D8D]Text[/color]</code> und " +
        "<code>[glow=18]Text[/glow]</code>. Tags können verschachtelt werden.";
    public string videoPreview_invalidText =>
        "Ungültiger Text oder BB-Codes. Farbe: Name oder #RGB/#RRGGBB; Glow: 0–40; " +
        "maximal 120 Zeichen.";
    public string videoPreview_scoreNotFound => "Der Score aus diesem Link wurde nicht gefunden.";
    public string videoPreview_generationFailed =>
        $"{error_baseMessage}\nFür diesen Score konnte keine Vorschau erstellt werden.";

    public string command_chatstats_title => "Top-10 osu-Spieler (<b>{}</b>) in dieser Gruppe:\n\n";
    public string command_chatstats_row => "<b>{}. {}</b>: <i>{}pp💪</i>\n";
    public string command_chatstats_end => "\nNutze <b>/user</b>, um dein <b>pp</b> in dieser Liste zu aktualisieren.";
    public string command_excluded => "<b>{}</b> wurde aus /chatstats ausgeschlossen";
    public string command_included => "<b>{}</b> erscheint wieder in /chatstats";

    public string send_mapInfo => Shared.MapInfo;

    public string send_dailyStatistic =>
        "<b>🇺🇿 Bericht seit {}:</b>\n\n" +
        "<b>Aktive Spieler:</b> {}\n" +
        "<b>Bestandene Scores:</b> {}\n" +
        "<b>Einzigartig gespielte Maps:</b> {}\n\n" +
        "<b>💅 Top-5 Farmer:</b>\n" +
        "{}\n" +
        "<b>🔥 Top-5 Aktivste Spieler:</b>\n" +
        "{}\n" +
        "<b>🎯 Top-5 Gespielte Maps:</b>\n" +
        "{}";
    public string daily_stats_count_scores => "Scores";
    public string daily_stats_max_pp => "max.";
    public string daily_stats_tashkent_time => "(Taschkent-Zeit)";

    public string waiting => "Bitte kurz warten...";

    public string error_baseMessage => "Ups... etwas ist schiefgelaufen.";
    public string error_userNotSetHimself => "Wer bist du? Nutze\n/set nickname";
    public string error_hintReplaceSpaces => "<b>Hinweis: </b>Enthält ein Nickname Leerzeichen, ersetze sie durch '_'. (Blue Archive => Blue_Archive)";
    public string error_nameIsEmpty => "Dieser Befehl kann nicht ohne Parameter verwendet werden.\nNutze <b>/set</b> dein_nickname";
    public string error_modeIsEmpty => "Dieser Befehl kann nicht ohne Parameter verwendet werden.\nNutze <b>/mode</b> osu/mania/taiko/catch";
    public string error_modeIncorrect => "Ungültiger Spielmodus.\nVerfügbare Modi: <b>osu/mania/taiko/catch</b>";
    public string error_userNotFound => $"{error_baseMessage}\nBenutzer nicht gefunden";
    public string error_specificUserNotFound => $"{error_baseMessage}\n" + "Benutzer {} nicht gefunden";
    public string error_userNotFoundInBotsDatabase => $"{error_baseMessage}\nBenutzer nicht in der Bot-Datenbank gefunden";
    public string error_noRecords => $"{error_baseMessage}\nKeine Records gefunden";
    public string error_noRankings => $"{error_baseMessage}\nKeine Rangliste für diese Anfrage gefunden";
    public string error_argsLength => $"{error_baseMessage}\nUngültige Anzahl von Argumenten";
    public string error_noPreviousScores => $"{error_baseMessage}\nDieser Benutzer hat in den letzten 24 Stunden keine Plays in {{}}";
    public string error_noBestScores => $"{error_baseMessage}\nDieser Benutzer hat noch keine Best-Scores";
    public string error_excludeListAlreadyContainsThisId => "Dieser Benutzer ist bereits aus /chatstats ausgeschlossen";
    public string error_userWasNotExcluded => "Dieser Benutzer war nicht aus /chatstats ausgeschlossen";
    public string error_beatmapNotFound => "Beatmap nicht gefunden";
    public string error_mentionNotLinked =>
        "Ich weiß nicht, welcher osu!-Account zu {} gehört. Er lässt sich mit /set verknüpfen, oder gib den Benutzernamen des osu!-Spielers ein.";
    public string error_osuServerUnavailable =>
        $"{error_baseMessage}\nDie osu!-Server sind vorübergehend nicht erreichbar. Bitte später erneut versuchen.";

    public string common_rateLimitSlowDown => "Etwas langsamer bitte!";
    public string common_back => "Zurück";

    public string callback_songPreviewNotFound => "Song-Vorschau wurde nicht gefunden";
    public string callback_songPreviewRequestedBy => "Angefordert von: {}";
    public string callback_renderRequestNotFound => "Render-Anfrage wurde in der Datenbank nicht gefunden";
    public string callback_rendererDownloadingReplay => "Renderer lädt das Replay herunter...";
    public string callback_rendererDownloadingBeatmap => "Renderer lädt das Beatmap herunter...";
    public string callback_rendererInitializing => "Initialisierung. Warte auf freien Renderer...";
    public string callback_renderFinishedPercent => "Render ist zu {} abgeschlossen";
    public string callback_rendererUploadingVideo => "Renderer lädt Video hoch...";

    public string command_dailyStats_usage => "/daily_stats osu/catch/taiko/mania [dd.MM.yyyy[-dd.MM.yyyy]]\n/weekly_stats osu/catch/taiko/mania\n/monthly_stats osu/catch/taiko/mania\nBeispiel: /daily_stats osu 31.08.2026-06.09.2026";
    public string command_dailyStats_validDateRange => "Verfügbarer Datumsbereich: {} — {}";
    public string command_ranking_title => "Top-Spieler in {}:\n\n";

    public string render_settings_title => "Render-Einstellungen";
    public string render_settings_generalVolume => "Gesamtlautstärke";
    public string render_settings_musicVolume => "Musiklautstärke";
    public string render_settings_effectsVolume => "Effektlautstärke";
    public string render_settings_backgroundDim => "Hintergrundabdunklung";
    public string render_settings_pickSkin => "Skin auswählen";
    public string render_settings_pickCustomSkin => "Eigenen Skin auswählen";
    public string render_settings_useSetSkin => "Nutze /setskin";
    public string render_settings_serverOfflineUseSetSkin => "Bot-Server ist offline. Nutze /setskin für eigenen Skin";
    public string render_settings_privateOnly => "Nutze diesen Befehl nur im privaten Chat mit dem Bot.";
    public string render_settings_useScrollSpeed => "Gib dem Bot /scroll deine_Zahl ein. Zum Beispiel /scroll 25.0";
    public string render_settings_useCursorChange => "Gib dem Bot /cursor deine_Zahl ein. Zum Beispiel /cursor 1.3";
    public string render_settings_motionBlurOnlyDanser => "Motion Blur ist an. Es wirkt nur in danser: Der Experimental Renderer nutzt diese Einstellung nicht.";
    public string render_settings_invalidScrollSpeed => "Das scheint nicht die richtige Bildlaufgeschwindigkeit zu sein. Bereich: 1.0 bis 40.0";
    public string render_settings_invalidCursorSize => "Das scheint nicht die richtige Größe des Cursors zu sein. Bereich: 0.1 bis 2.0";
    public string render_settings_scrollSpeedUpdated => "Deine Scroll-Geschwindigkeit wurde auf {} geändert.";
    public string render_settings_cursorSizeUpdated => "Deine Cursor-Größe wurde auf {} geändert.";

    public string render_skin_replyToOskFile => "Dieser Befehl muss zusammen mit einer Skin-Datei oder als Reaktion darauf verwendet werden";
    public string render_skin_maxSize => "Skin-Größe muss unter 150 MB liegen";
    public string render_skin_uploadError => "Skin-Upload fehlgeschlagen. Der Skin ist möglicherweise zu groß.\nBitte melde den Fehler dem Bot-Ersteller.";
    public string render_skin_uploadSuccess => "Skin erfolgreich hochgeladen und als Standard gesetzt.";

    public string track_usage => "/track [user1..3]\n/track rm";
    public string track_cleared => "Tracking-Liste wurde geleert.";
    public string track_maxPlayersPerGroup => "Maximal {} Spieler pro Gruppe";
    public string track_nowTrackingPlayers => "Diese Gruppe verfolgt jetzt neue Top-Scores (aus Top50) für:\n{}";

    public string update_rateLimit => "Dieser Befehl kann maximal 5-mal pro 24h verwendet werden. Bitte warte kurz.";
    public string update_onlyInfoAllowed => "Nur /info ist erlaubt";
    public string update_info_header => "Letzte Infos zu <b>{}</b>";
    public string update_info_lastUpdate => "Letzte Aktualisierung dieser Statistik: {} {}";
    public string update_info_trackingSince => "- <b>Der Bot</b> verfolgt deine Scores seit <b><u>{}</u></b> {}";
    public string update_info_trackedScoresSince => "- <b>Seitdem</b> kennt der Bot <b><u>{}</u></b> deiner Scores (alle Mods)";
    public string update_info_lastScoreAt => "- <a href=\"{}\"><b>Dein letzter Score</b></a> wurde am <b><u>{}</u></b> {} gesetzt";
    public string update_info_scoresThisMonth => "- <b>Diesen Monat</b> hast du <b><u>{}</u></b> Scores gesetzt";
    public string update_info_newTopPlaysThisMonth => "- <b>Diesen Monat</b> hast du <b><u>{}</u></b> neue Top-Plays gesetzt (<i>{}</i>)";
    public string update_info_detailedStats => "- <b>Detaillierte Statistik:</b> <a href=\"{}\">Link</a>";
    public string update_info_lastTopScoresTitle => "<b>{} deiner neuesten Top-Scores:</b>";
    public string update_info_lastTopScoresEntry => "<b>#{}</b> - {} - {} {}";

    public string calc_onlySupportsModeMaps => "Dieser Befehl unterstützt nur {} Maps";
    public string calc_tooManyObjects => "Beatmap hat zu viele Objekte.";
    public string calc_usage => "<b>Jeder Modus:</b> /calc &lt;accuracy%&gt; [mods]\n" +
                                "<b>osu!std:</b> /calc &lt;x100&gt; &lt;x50&gt; &lt;xMiss&gt; [mods]\n" +
                                "<b>osu!taiko:</b> /calc &lt;x100&gt; &lt;xMiss&gt; [mods]\n" +
                                "<b>osu!catch:</b> /calc &lt;xMiss&gt; [mods]\n" +
                                "<b>osu!mania:</b> /calc &lt;x300&gt; &lt;x200&gt; &lt;x100&gt; &lt;x50&gt; &lt;xMiss&gt; [mods]\n" +
                                "Zum Beispiel: /calc 99.5% +DTHD\n" +
                                "oder (als Antwort auf einen Link zu einer std-Beatmap) /calc 0 0 5 +DTHD";

    public string last_usage => "/last [Name] [Anzahl]\n/last Shoukko 5";
    public string last_tooManyObjectsLimitedInfo => "Die Beatmap hat zu viele Objekte; verfügbare Infos sind eingeschränkt.";
    public string last_humanizerCulture => "de-DE";

    public string group_onlyForGroups => "Nur für Gruppen.";
    public string group_onlyForAdmins => "Nur für Admins.";
    public string group_settingsOnlyForAdmins =>
        "Du bist kein Admin dieser Gruppe, daher ändern deine Anfragen die Sprache und den Antwortmodus des Bots in dieser Gruppe nicht.";
    public string topicBot_usage =>
        "Verwendung: <code>/topicbot deny [topic_id]</code>, <code>/topicbot allow [topic_id]</code> oder <code>/topicbot list</code>.\n" +
        "Ohne ID gilt der Befehl für das aktuelle Thema.";
    public string topicBot_topicRequired => "Gib eine Themen-ID an oder sende den Befehl in einem Thema.";
    public string topicBot_invalidTopicId => "Die Themen-ID muss eine positive ganze Zahl sein.";
    public string topicBot_blocked => "Der Bot ist im Thema deaktiviert";
    public string topicBot_allowed => "Der Bot antwortet wieder im Thema";
    public string topicBot_alreadyBlocked => "Der Bot ist im Thema bereits deaktiviert";
    public string topicBot_notBlocked => "Dieses Thema ist nicht eingeschränkt";
    public string topicBot_noBlockedTopics => "Der Bot antwortet in allen Themen dieses Chats.";
    public string topicBot_blockedTopics => "Der Bot ist in Themen mit diesen IDs deaktiviert:";

    public string beatmapLeaderboard_lastBeatmapNotFound => "Der Bot konnte die letzte Beatmap in diesem Chat nicht finden";
    public string beatmapLeaderboard_failedBeatmapInfo => "Beatmap-Informationen konnten nicht geladen werden.";
    public string beatmapLeaderboard_progress => "{} Spieler im Chat gefunden...\nPrüfe die Scores jedes Spielers auf der Map.\n\nDas dauert ca. {}s...";
    public string beatmapLeaderboard_noScoresFromChat => "Keine Scores auf dieser Map von Spielern aus diesem Chat.";

    public string admin_accessDenied => "Zugriff verweigert.";
    public string admin_unknownCommand => "Unbekannter Befehl";
    public string admin_countFormat => "{}: {}";
    public string admin_chatsSummary => "chats: {}/{}";

    public string score_noRecords => $"{error_baseMessage}\n" + "Keine Records auf der Map {} für den Spieler {} gefunden";
    public string score_noLeaderboardNoOnlineScores => "Wenn die Map kein Leaderboard hat, hat niemand Online-Scores darauf.";
    public string score_replayAvailable => "Um diesen Score zu rendern, sende bitte /render als Antwort auf diese Nachricht.";
    
    public string replayRender_rateLimit => "Langsamer! Maximal 10 Renderings pro Stunde sind erlaubt, ein Rendering in 1080p zählt doppelt.";
    public string replayRender_serverDown => "Sieht aus, als wäre der Server gerade offline. Versuch es später erneut.";
    public string replayRender_noRenderers => "Derzeit keine freien Renderer verfügbar. Bitte später erneut versuchen.";
    public string replayRender_scoreNotFound => "<a href=\"{}\">Score</a> wurde nicht gefunden";
    public string replayRender_scoreHasNoReplay => "<a href=\"{}\">Dieser Score</a> hat kein Replay";
    public string replayRender_usage => "Antworte mit /render auf eine .osr-Datei, einen Score-Link oder osu!-Beatmap-Link für Autoplay.\nDu kannst auch /render auto +[Mods] verwenden, zum Beispiel /render auto +DTHD.";
    public string replayRender_invalidReplay => "Die hochgeladene Datei ist kein gültiges osu!-Replay (.osr) oder beschädigt.";
    public string replayRender_skinNotFound => "Dein gewählter Skin wurde auf dem Server vermutlich nicht gefunden. Wähle einen anderen.";
    public string replayRender_beatmapNotFound => "Die angeforderte Beatmap ist weder auf den Spiegelseiten noch auf der osu!-Website zu finden. Vielleicht handelt es sich um eine lokale Karte?";
    public string replayRender_statusButton => "Status";
    public string replayRender_cancelButton => "Abbrechen";
    public string replayRender_settingsAd => "Benutze /settings, um deinen Renderer einzustellen.";
    public string replayRender_usingExperimentalRenderer => "Da es sich nicht um osu!std handelt, wird fürs Rendern ein experimenteller Renderer verwendet.";
    public string replayRender_onlineQueueSearching => "Aktuell online Renderer: {}\n\nWarteschlange: {}\nSuche freien Renderer...\n\n" + replayRender_settingsAd;
    public string replayRender_noRenderersLeft => "Gerade sind keine freien Renderer mehr da, versuch es später :(";
    public string replayRender_onlineQueueSearchingAgain => "Aktuell online Renderer: {}\n\nWarteschlange: {}\nSuche freien Renderer...\n\n" + replayRender_settingsAd;
    public string replayRender_onlineRendererInProcess => "Aktuell online Renderer: {}\n\n<b>Renderer:</b> {}\n<b>GPU</b>: {}\nRendering läuft...\n\n" + replayRender_settingsAd;
    public string replayRender_onlineSearchingNewRenderer => "Aktuell online Renderer: {}\n\nSuche neuen Renderer...\n\n" + replayRender_settingsAd;
    public string replayRender_timeout => "Timeout. Rendering wurde nicht in {} Sekunden abgeschlossen. Bitte erneut versuchen.";
    public string replayRender_onlyOsuStd => "Rendering ist nur für osu!std verfügbar";
    public string replayRender_errorWithReason => "Render fehlgeschlagen.\n{}";
    public string replayRender_finishedWithLink => "Render abgeschlossen.\n<a href=\"{}\">Videolink</a>";
    public string replayRender_cancelled => "Render abgebrochen.";
    public string replayRender_beatmapLengthTooLong => "Die Karte in diesem Replay dauert zu lange. Probiere eine Karte aus, die weniger als 30 Minuten dauert. Für den experimentellen Renderer ist die Obergrenze auf 20 Minuten festgelegt. In 1080p gilt die Hälfte: 15 und 10 Minuten.";

    public string postVideo_usage => "Verwende /postvideo mit einem osu!-Score-Link oder antworte mit diesem Befehl auf eine Score-Nachricht.";
    public string postVideo_youtubeQuestion => "Möchtest du das Video auf den Kanal {} hochladen?";
    public string postVideo_youtubeUpload => "Hochladen";
    public string postVideo_youtubeNo => "Nein";
    public string postVideo_youtubeDeclined => "Das Video wurde nicht auf YouTube hochgeladen.";
    public string postVideo_youtubeUploading => "Lade das Video auf YouTube hoch…";
    public string postVideo_youtubeUploaded => "Das Video ist hochgeladen: {}";
    public string postVideo_youtubeThumbnailFailed => "YouTube hat das Vorschaubild nicht angenommen: {}";
    public string postVideo_youtubeAlreadyUploaded => "Dieses Video ist schon hochgeladen: {}";
    public string postVideo_youtubeInProgress => "Dieses Video wird schon hochgeladen.";
    public string postVideo_youtubeFilesMissing => "Die Dateien dieses Videos wurden nicht gefunden. Führe /postvideo erneut aus.";
    public string postVideo_youtubeNotConfigured => "YouTube ist nicht eingerichtet: Fülle YouTubeConfiguration in appsettings.json aus.";
    public string postVideo_youtubeFailed => "Das Video konnte nicht auf YouTube hochgeladen werden: {}";
    
    public string text_songPreviewButton => "Song preview";
    public string text_tooManyObjectsNoPp => "Beatmap hat zu viele Objekte; pp-Berechnung wird übersprungen.";
    public string text_beatmapLinkSkipLog => "Beatmap-Link endet auf '-', pp-Berechnung wird übersprungen. Link: {Link}";

    public string render_menu_generalVolume => "Gesamtlautstärke";
    public string render_menu_music => "Musik";
    public string render_menu_effects => "Effekte";
    public string render_menu_background => "Hintergrund";
    public string render_menu_skipIntro => "Intro überspringen";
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
    public string render_menu_resetSettings => "Einstellungen zurücksetzen";
    public string render_menu_resolution => "Auflösung";
    public string render_menu_preset => "Preset";
    public string render_menu_scrollSpeed => "Scroll Speed";
    public string render_menu_scrollDirection => "Scroll Direction";
    public string render_menu_cursorSize => "Cursor Size";
    public string render_cancel_success => "Der Render-Vorgang wurde erfolgreich abgebrochen";

    public string userWidget_privateOnly => "Telegram-Widgets funktionieren derzeit nur im privaten Chat mit dem Bot. Sende /userw direkt an mich: {}";
    public string userWidget_failed => "Das Widget konnte nicht gesendet werden. Versuche /user.";
    public string userWidget_rank => "Rang";
    public string userWidget_accuracy => "Genauigkeit";
    public string userWidget_playCount => "Spiele";
    public string userWidget_playTime => "Spielzeit";
    public string userWidget_registered => "Registriert";
    public string userWidget_achievements => "Erfolge";
    public string userWidget_maxCombo => "Max. Combo";
    public string userWidget_openProfile => "Profil öffnen";
    public string userWidget_hoursShort => "Std.";
    public string richLast_scoreButton => "Score";
    public string richLast_beatmapButton => "Beatmap";
    public string richLast_completion => "abgeschlossen";
    public string ai_busy => "sekunde, ich schreib noch meine letzte nachricht fertig";
    public string ai_failed => "oh, bei mir hängt gerade was( schreib mir später nochmal";
    public string ai_inDevelopment => "Der Befehl /ai ist noch in Entwicklung. Bald verfügbar!";
    public string custom_usage =>
        "Beispiele:\n/c [Befehl] [Argumente]\n/c markdown\n/c rich\n/c json\n/c ai Text (oder /ai Text)\n/c kick (als Antwort auf eine Nachricht)";
    public string custom_richFailed => "Telegram hat die Rich-Nachricht abgelehnt: <code>{}</code>";
    public string replayCard_caption =>
        "🎬 Replay von <a href=\"{}\"><b>{}</b></a>\n🗺 <a href=\"{}\">{}</a>\n\nFür ein Video antworte auf die Datei mit /render";
    public string replayCard_invalid => "Diese .osr-Datei konnte nicht gelesen werden: Sie scheint beschädigt zu sein.";
    public string replayCard_beatmapNotFound =>
        "Ein Replay von <b>{}</b>, aber die Beatmap gibt es nicht auf osu!: Vielleicht wurde sie nicht hochgeladen oder aktualisiert.";
}
