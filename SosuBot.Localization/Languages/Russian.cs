namespace SosuBot.Localization.Languages;

public sealed class Russian : ILocalization
{
    public string settings => "Настройки:";
    public string settings_language_changedSuccessfully => "Язык успешно изменен на русский.";
    public string settings_language_ru => "Русский";
    public string settings_language_en => "English";
    public string settings_language_de => "Deutsch";

    public string start_welcome =>
        "Привет! Я бот-помощник для игроков osu! 👋\n" +
        "\n" +
        "Что я умею:\n" +
        "👤 показывать профили игроков, их лучшие и последние скоры\n" +
        "🎯 считать pp на любой карте, в том числе за FC и SS\n" +
        "🗺 рассказывать о карте по ссылке и о реплее по .osr файлу\n" +
        "🎬 рендерить реплеи в видео\n" +
        "💬 вести топ игроков чата и присылать новые топ-скоры\n" +
        "   и многое другое!\n" +
        "\n" +
        "Перед тем как начать, ответь на пару вопросов, чтобы я работал так, как тебе удобно.\n" +
        "\n" +
        "Нашёл ошибку или есть идея? Пиши моему создателю — @Shoukkoo";

    public string start_continue => "Продолжить ▶️";

    public string start_replyStyleQuestion =>
        "<b>Вопрос 1 из 2.</b> Как мне отвечать на команды для отображения профилей, скоров из игры: текстом или картинкой?\n" +
        "\n" +
        "Слева — пример текстового ответа, справа — ответ картинкой. Поменять можно в любой момент, снова вызвав /start.";

    public string start_replyStyle_text => "📝 Текстом";
    public string start_replyStyle_pictures => "🖼 Картинками";
    public string start_example_text => "Текстом";
    public string start_example_pictures => "Картинкой";
    public string start_replyStyleChosen_text => "✅ Готово: /user и /score будут отвечать <b>текстом</b>.";
    public string start_replyStyleChosen_pictures => "✅ Готово: /user и /score будут отвечать <b>картинками</b>.";

    public string start_nicknameQuestion =>
        "Вопрос 2 из 2. Какой у тебя ник в osu!? Ответь на это сообщение своим ником, и я его запомню. " +
        "Не хочешь — просто пропусти, привязать ник можно позже командой /set.";

    public string start_nicknamePlaceholder => "Ник в osu!";
    public string start_alreadyLinked => "Твой ник уже привязан: <b>{}</b>. Поменять его можно командой /set.";
    public string start_done => "Всё готово! 🎉 Список команд с примерами — в /help.";

    public string help_intro =>
        "<b>Команды бота</b>\n" +
        "\n" +
        "Выбери раздел кнопкой ниже: там описание команд и примеры.\n" +
        "\n" +
        "Если ник не указан, бот берёт твой ник из /set. Вместо ника можно упомянуть человека или ответить командой " +
        "на его сообщение. Пробелы в нике заменяй на «_»: Blue_Archive.";

    public string help_back => "⬅️ Назад";
    public string help_example => "Пример";

    public IReadOnlyList<HelpCategory> help_categories { get; } =
    [
        new("profile", "👤 Профиль",
        [
            new("/set ник", "Привязать свой ник osu! к боту. Тогда команды без ника будут показывать тебя.", "/set mrekk"),
            new("/mode режим", "Режим игры по умолчанию для твоих команд: osu, taiko, catch или mania.", "/mode mania"),
            new("/user [ник] [mode=режим], /u", "Краткий профиль игрока: pp, ранги, точность, плейкаунт.", "/user mrekk mode=mania"),
            new("/userid id, /ui", "Профиль игрока по его числовому id.", "/userid 7562902"),
            new("/userbest [ник] [режим], /best", "Лучшие скоры игрока по pp, по 5 на страницу с кнопками. Если в /start выбраны картинки, отвечает картинкой, как профиль на сайте osu!.", "/userbest mrekk"),
            new("/osucard [ник] [режим]", "Карточка с навыками игрока: аим, скорость, точность и другие, по его лучшим скорам.", "/osucard mrekk"),
            new("/compare ник1 [ник2] [режим], /cmp", "Сравнить двух игроков. С одним ником бот сравнит тебя с ним.", "/compare mrekk whitecat"),
            new("/info, /update, /up", "Что бот знает о твоём аккаунте: сколько скоров отследил, последний скор и топ-скоры за месяц.")
        ]),
        new("scores", "🎯 Скоры",
        [
            new("/last [ник] [количество], /l", "Последние сыгранные игры, включая фейлы, с pp. Если в /start выбраны картинки, присылает карточку скора, а несколько скоров — одной картинкой, не больше 10.", "/last mrekk 3"),
            new("/lastpassed [ник] [количество], /lp", "Только последние пройденные игры.", "/lp mrekk 5"),
            new("/lastbest [ник] [количество], /lb", "Самые свежие скоры из топа игрока. Если в /start выбраны картинки, отвечает картинкой, как /userbest.", "/lb mrekk"),
            new("/score [ссылка на карту] [ник], /s", "Рекорды на карте, по 5 на страницу с кнопками. Ссылку можно не писать, а ответить командой на сообщение с картой.", "/score https://osu.ppy.sh/b/1500550"),
            new(".osr файл", "Отправь реплей файлом, и бот ответит карточкой: карта, точность, комбо, pp, ранг и попадания.")
        ]),
        new("beatmaps", "🗺 Карты",
        [
            new("/calc [ссылка] [статистика или точность] [моды]", "Калькулятор pp. Без ссылки берёт карту из сообщения, на которое отвечаешь, или последнюю карту чата.", "/calc 98.5 HDDT"),
            new("/rnd [режим]", "Случайная ранкнутая карта выбранного режима.", "/rnd mania"),
            new("/beatmap_leaderboard [ссылка], /bl", "Таблица лидеров участников чата на карте.", "/bl https://osu.ppy.sh/b/1500550"),
            new("Ссылка на карту", "Отправь ссылку, и бот покажет карту и pp. Минус в конце ссылки отключает ответ. Ссылки на скор и профиль тоже работают. Если в /start выбраны картинки, бот отвечает карточкой.", "https://osu.ppy.sh/b/1500550")
        ]),
        new("render", "🎬 Рендер",
        [
            new("/render [auto +моды]", "Видео из реплея: ответь на .osr файл, на ссылку на скор или на карту (тогда будет autoplay).", "/render auto +HDDT"),
            new("/settings", "Настройки рендера кнопками: разрешение, громкость, затемнение фона, скин, три пресета и другое. Только в личке с ботом."),
            new("/setskin", "Загрузить свой скин: отправь .osk файл с подписью /setskin."),
            new("/cursor число", "Размер курсора в рендере, от 0.1 до 2.0.", "/cursor 1.3"),
            new("/scroll число", "Скорость прокрутки в mania, от 1 до 40.", "/scroll 25")
        ]),
        new("chat", "💬 Чат",
        [
            new("/chatstats [режим], /stats", "Топ-10 игроков этого чата по pp.", "/chatstats mania"),
            new("/exclude ник, /include ник", "Убрать игрока из /chatstats или вернуть обратно.", "/exclude mrekk"),
            new("/track [ник1 ник2 ник3]", "Уведомления о новых топ-скорах до трёх игроков. /track rm очищает список.", "/track mrekk whitecat"),
            new("/ranking [код страны]", "Топ-20 игроков страны, без кода — мировой топ.", "/ranking UZ"),
            new("/daily_stats, /weekly_stats, /monthly_stats [режим]", "Статистика скоров игроков Узбекистана за день, неделю или месяц.", "/daily_stats osu"),
            new("/topicbot deny|allow [id темы], /topicbot list", "Выключить или включить бота в теме форума. Только для админов группы.", "/topicbot deny")
        ]),
        new("bot", "⚙️ Бот",
        [
            new("/start", "Приветствие и настройка: ответы текстом или картинками, привязка ника."),
            new("/help", "Это меню с командами."),
            new("/botlang", "Язык бота в этом чате: русский, английский или немецкий.")
        ])
    ];

    public string command_lang => "Выбери язык бота:";

    public string command_last => Shared.CommandLast + " пройдено";
    public string last_ppIfFc => "{}pp при FC с {}%";
    public string last_globalRank => "Мировой топ #{}";

    public string command_set =>
        "Теперь ты <b>{}</b>, {}pp💪\n" +
        "Твой игровой режим: <b>{}</b>🎮\n" +
        "\n" +
        "Для смены режима по умолчанию используй:\n" +
        "<b>/mode</b> osu/taiko/mania/catch";

    public string command_setMode => "Твой режим игры по умолчанию: <b>{}</b>🎮";

    public string command_score => Shared.CommandScore;

    public string command_user => Shared.CommandUser;

    public string command_compare =>
        "<pre>" +
        "{}\n\n" +
        "🐺{}  🐺{}\n" +
        "🌐{}   🌐{}\n" + //rank
        "🌐{}   🌐{}\n" +
        "💪{}  💪{}\n" +
        "🎯{}  🎯{}\n" +
        "⏱️{}  ⏱️{}\n" +
        "</pre>";


    public string command_set_usage => "Примеры:\n<b>/set [ник]</b>\n<b>/set mrekk</b>\n<b>/set Blue_Archive</b>";
    public string command_mode_usage => "Примеры:\n<b>/mode [режим]</b>\n<b>/mode osu</b>\n<b>/mode mania</b>";
    public string command_user_usage => "Примеры:\n<b>/user [ник] [mode=режим]</b>\n<b>/user mrekk</b>\n<b>/user mrekk mode=mania</b>";
    public string command_userPicture_usage => "Примеры:\n<b>/userp [ник] [mode=режим]</b>\n<b>/userp mrekk</b>\n<b>/userp mrekk mode=mania</b>";
    public string command_userId_usage => "Примеры:\n<b>/userid [id]</b>\n<b>/userid 12345678</b>";
    public string command_userbest_usage => "Примеры:\n<b>/userbest [ник] [режим]</b>\n<b>/userbest mrekk</b>\n<b>/userbest mrekk mania</b>";
    public string userbest_title => "Лучшие скоры";
    public string lastBest_title => "Свежие лучшие скоры";
    public string last_title => "Последние игры";
    public string userbest_artist => "от {}";
    public string userbest_weighted => "засчитано {}%";
    public string command_compare_usage => "Примеры:\n<b>/compare [ник1] [ник2] [режим]</b>\n<b>/compare mrekk whitecat</b>\n<b>/compare - HateP - | whitecat</b>\n<b>/compare mrekk whitecat osu</b>";
    public string command_score_usage => "Примеры:\n<b>/score [ссылка на карту] [ник]</b>\n<b>/score https://osu.ppy.sh/beatmaps/123456</b>\n<b>/score</b> ответом на сообщение со ссылкой на карту";
    public string command_scorePicture_usage => "Примеры:\n<b>/scorep [ссылка на карту] [ник]</b>\n<b>/scorep https://osu.ppy.sh/beatmaps/123456</b>\n<b>/scorep</b> ответом на сообщение со ссылкой на карту";
    public string command_exclude_usage => "Примеры:\n<b>/exclude [ник]</b>\n<b>/exclude mrekk</b>";
    public string command_include_usage => "Примеры:\n<b>/include [ник]</b>\n<b>/include mrekk</b>";
    public string command_lastPassed_usage => "Примеры:\n<b>/lastpassed [ник] [количество]</b>\n<b>/lastpassed mrekk 5</b>";
    public string command_lastBest_usage => "Примеры:\n<b>/lastbest [ник] [количество]</b>\n<b>/lastbest mrekk 5</b>";

    public string randomBeatmap_noCachedBeatmaps => "В локальном хранилище не найдено карт режима <b>{}</b>.";
    public string randomBeatmap_usage => "/rnd [osu/mania/taiko/catch]";
    public string osuCard_usage => "/osucard [nickname] [osu/mania/taiko/catch]\n" +
                                   "Режим также можно указать как <b>mode=mania</b>.";
    public string osuCard_caption => "<b>{}</b> | <b>{}</b>\nРассчитано лучших скоров: <b>{}/{}</b>.";
    public string osuCard_calculationFailed =>
        $"{error_baseMessage}\nНе удалось рассчитать навыки по лучшим скорам игрока.";
    public string videoPreview_usage =>
        "/videopreview &lt;текст&gt; нужно отправить ответом на сообщение со ссылкой на скор.\n" +
        "BB-коды: <code>[color=#FF4D8D]текст[/color]</code> и " +
        "<code>[glow=18]текст[/glow]</code>. Теги можно вкладывать.";
    public string videoPreview_invalidText =>
        "Некорректный текст или bb-коды. Цвет: имя либо #RGB/#RRGGBB; glow: 0–40; " +
        "максимум 120 символов.";
    public string videoPreview_scoreNotFound => "Скор по этой ссылке не найден.";
    public string videoPreview_generationFailed =>
        $"{error_baseMessage}\nНе удалось создать превью для этого скора.";

    public string command_chatstats_title => "Топ-10 осеров (<b>{}</b>) в группе:\n\n";
    public string command_chatstats_row => "<b>{}. {}</b>: <i>{}pp💪</i>\n";
    public string command_chatstats_end => "\nИспользуйте <b>/user</b>, чтобы обновить ваш <b>pp</b> в данном списке.";
    public string command_excluded => "<b>{}</b> был успешно исключен из /chatstats";
    public string command_included => "<b>{}</b> снова будет появляться в /chatstats";

    public string send_mapInfo => Shared.MapInfo;

    public string send_dailyStatistic =>
        "<b>🇺🇿 Отчёт {}:</b>\n\n" +
        "<b>Активных игроков:</b> {}\n" +
        "<b>Пасснутых скоров:</b> {}\n" +
        "<b>Сыгранных уникальных карт:</b> {}\n\n" +
        "<b>💅 Топ-5 фармеров:</b>\n" +
        "{}\n" +
        "<b>🔥 Топ-5 активных игроков:</b>\n" +
        "{}\n" +
        "<b>🎯 Топ-5 сыгранных карт:</b>\n" +
        "{}";
    public string daily_stats_count_scores => "скоров";
    public string daily_stats_max_pp => "макс.";
    public string daily_stats_tashkent_time => "(по тшк.)";

    public string waiting => "Подожди немного...";

    public string error_baseMessage => "Произошел троллинг...";
    public string error_userNotSetHimself => "Ты кто? Юзай\n/set nickname";

    public string error_hintReplaceSpaces =>
        "<b>Подсказка: </b>если в нике есть пробелы, заменяйте их на '_'. (Blue Archive => Blue_Archive)";

    public string error_nameIsEmpty =>
        "Эта команда не может быть использована без параметров.\nВведи <b>/set</b> твой_никнейм";

    public string error_modeIsEmpty =>
        "Эта команда не может быть использована без параметров.\nВведи <b>/mode</b> osu/mania/taiko/catch";

    public string error_modeIncorrect => "Неверный режим игры.\nДоступные режимы игры: <b>osu/mania/taiko/catch</b>";
    public string error_userNotFound => $"{error_baseMessage}\nИгрок не найден";
    public string error_specificUserNotFound => $"{error_baseMessage}\n" + "Игрок {} не найден";
    public string error_userNotFoundInBotsDatabase => $"{error_baseMessage}\nИгрок не найден в базе данных бота";
    public string error_noRecords => $"{error_baseMessage}\nРекорды не найдены";
    public string error_noRankings => $"{error_baseMessage}\nТаблица рейтинга по данному запросу не найдена";
    public string error_argsLength => $"{error_baseMessage}\nНеверное количество аргументов";
    public string error_noPreviousScores => $"{error_baseMessage}\nЭтот пользователь не играл последние 24 часа в {{}}";
    public string error_noBestScores => $"{error_baseMessage}\nУ этого пользователя еще нету лучших рекордов";
    public string error_excludeListAlreadyContainsThisId => "Этот пользователь уже был исключен из /chatstats";
    public string error_userWasNotExcluded => "Этот пользователь и так не был исключен из /chatstats";
    public string error_beatmapNotFound => "Карта не найдена";
    public string error_mentionNotLinked =>
        "Не знаю, какой аккаунт osu! у {}. Его можно привязать командой /set, или впиши ник игрока osu!";
    public string error_osuServerUnavailable =>
        $"{error_baseMessage}\nСервера osu! временно недоступны. Попробуй ещё раз позже.";

    public string common_rateLimitSlowDown => "Давай не так быстро!";
    public string common_back => "Назад";

    public string callback_songPreviewNotFound => "Превью песни не найдено";
    public string callback_songPreviewRequestedBy => "Запрос от: {}";
    public string callback_renderRequestNotFound => "Запрос на рендер не найден в базе данных";
    public string callback_rendererDownloadingReplay => "Рендерер загружает реплей...";
    public string callback_rendererDownloadingBeatmap => "Рендерер загружает карту...";
    public string callback_rendererInitializing => "Инициализация. Ждем свободного рендерера...";
    public string callback_renderFinishedPercent => "Рендер завершен на {}";
    public string callback_rendererUploadingVideo => "Рендерер загружает видео...";

    public string command_dailyStats_usage => "/daily_stats osu/catch/taiko/mania [dd.MM.yyyy[-dd.MM.yyyy]]\n/weekly_stats osu/catch/taiko/mania\n/monthly_stats osu/catch/taiko/mania\nПример: /daily_stats osu 31.08.2026-06.09.2026";
    public string command_dailyStats_validDateRange => "Доступный диапазон дат: {} — {}";
    public string command_ranking_title => "Топ игроков в {}:\n\n";

    public string render_settings_title => "Настройки рендера";
    public string render_settings_generalVolume => "Общая громкость";
    public string render_settings_musicVolume => "Громкость музыки";
    public string render_settings_effectsVolume => "Громкость эффектов";
    public string render_settings_backgroundDim => "Затемнение экрана";
    public string render_settings_pickSkin => "Выбрать скин";
    public string render_settings_pickCustomSkin => "Выбрать свой скин";
    public string render_settings_useSetSkin => "Используйте /setskin";
    public string render_settings_serverOfflineUseSetSkin => "Сервер бота оффлайн. Для кастомного скина используй /setskin";
    public string render_settings_privateOnly => "Только в личке с ботом.";
    public string render_settings_useScrollSpeed => "Напиши боту /scroll твое_число. Например /scroll 25.0";
    public string render_settings_useCursorChange => "Напиши боту /cursor твое_число. Например /cursor 1.3";
    public string render_settings_motionBlurOnlyDanser => "Motion Blur включён. Он применяется только в danser: Experimental Renderer эту настройку не использует.";
    public string render_settings_invalidScrollSpeed => "Это не похоже на правильный scroll speed. Диапазон: от 1.0 до 40.0";
    public string render_settings_invalidCursorSize => "Это не похоже на правильный размер курсора. Диапазон: от 0.1 до 2.0";
    public string render_settings_scrollSpeedUpdated => "Твой scroll speed был изменен на {}";
    public string render_settings_cursorSizeUpdated => "Твой размер курсора был изменен на {}";

    public string render_skin_replyToOskFile => "Эту команду нужно использовать с файлом скина или в ответ на него";
    public string render_skin_maxSize => "Скины не больше 150мб!";
    public string render_skin_uploadError => "Ошибка загрузки скина. Возможно, скин весит слишком много.\nПожалуйста, сообщи создателю об ошибке.";
    public string render_skin_uploadSuccess => "Скин успешно загружен и будет использован по умолчанию!";

    public string track_usage => "/track [user1..3]\n/track rm";
    public string track_cleared => "Лист был очищен.";
    public string track_maxPlayersPerGroup => "Допустимо макс. {} игрока на группу";
    public string track_nowTrackingPlayers => "Теперь в этой группе отслеживаются новые топ скоры (из топ50) следующих игроков:\n{}";

    public string update_rateLimit => "Эту команду можно применять макс. 5 раз за 24 часа. Подожди немного.";
    public string update_onlyInfoAllowed => "Разрешено только /info";
    public string update_info_header => "Последняя информация о <b>{}</b>";
    public string update_info_lastUpdate => "Последнее обновление этой статистики: {} {}";
    public string update_info_trackingSince => "- <b>Бот</b> отслеживает твои скоры с <b><u>{}</u></b> {}";
    public string update_info_trackedScoresSince => "- <b>С тех пор</b> бот знает о <b><u>{}</u></b> твоих скорах (все моды)";
    public string update_info_lastScoreAt => "- <a href=\"{}\"><b>Твой последний скор</b></a> был сделан <b><u>{}</u></b> {}";
    public string update_info_scoresThisMonth => "- <b>За этот месяц</b> ты поставил <b><u>{}</u></b> скоров";
    public string update_info_newTopPlaysThisMonth => "- <b>За этот месяц</b> ты поставил <b><u>{}</u></b> новых топ плеев (<i>{}</i>)";
    public string update_info_detailedStats => "- <b>Подробная статистика:</b> <a href=\"{}\">ссылка</a>";
    public string update_info_lastTopScoresTitle => "<b>{} твоих последних новых топ скоров:</b>";
    public string update_info_lastTopScoresEntry => "<b>#{}</b> - {} - {} {}";

    public string calc_onlySupportsModeMaps => "Эта команда поддерживает только {} карты";
    public string calc_tooManyObjects => "В карте слишком много объектов.";
    public string calc_usage => "<b>Универсально:</b> /calc &lt;accuracy%&gt; [mods]\n" +
                                "<b>osu!std:</b> /calc &lt;x100&gt; &lt;x50&gt; &lt;xMiss&gt; [mods]\n" +
                                "<b>osu!taiko:</b> /calc &lt;x100&gt; &lt;xMiss&gt; [mods]\n" +
                                "<b>osu!catch:</b> /calc &lt;xMiss&gt; [mods]\n" +
                                "<b>osu!mania:</b> /calc &lt;x300&gt; &lt;x200&gt; &lt;x100&gt; &lt;x50&gt; &lt;xMiss&gt; [mods]\n" +
                                "Например: /calc 99.5% +DTHD\n" +
                                "или (В ответ на ссылку на std карту) /calc 0 0 5 +DTHD";

    public string last_usage => "/last [ник] [количество]\n/last Shoukko 5";
    public string last_tooManyObjectsLimitedInfo => "В карте слишком много объектов, доступная информация будет ограничена.";
    public string last_humanizerCulture => "ru-RU";

    public string group_onlyForGroups => "Только для групп.";
    public string group_onlyForAdmins => "Только для админов.";
    public string group_settingsOnlyForAdmins =>
        "Ты не являешься администратором этой группы, поэтому настройки языка и режима ответов бота не будут изменены в этой группе твоими запросами.";
    public string topicBot_usage =>
        "Использование: <code>/topicbot deny [topic_id]</code>, <code>/topicbot allow [topic_id]</code> или <code>/topicbot list</code>.\n" +
        "Если ID не указан, команда применяется к текущей теме.";
    public string topicBot_topicRequired => "Укажите ID темы или отправьте команду внутри темы.";
    public string topicBot_invalidTopicId => "ID темы должен быть положительным целым числом.";
    public string topicBot_blocked => "Бот отключен в теме";
    public string topicBot_allowed => "Бот снова отвечает в теме";
    public string topicBot_alreadyBlocked => "Бот уже отключен в теме";
    public string topicBot_notBlocked => "Для этой темы ограничений нет";
    public string topicBot_noBlockedTopics => "Бот отвечает во всех темах этого чата.";
    public string topicBot_blockedTopics => "Бот отключен в темах с ID:";

    public string beatmapLeaderboard_lastBeatmapNotFound => "Бот не смог найти последнюю карту в чате";
    public string beatmapLeaderboard_failedBeatmapInfo => "Не удалось получить информацию о карте.";
    public string beatmapLeaderboard_progress => "Найдено {} игроков в чате...\nПроверяем скоры каждого на карте.\n\nЭто займет примерно {}сек...";
    public string beatmapLeaderboard_noScoresFromChat => "На этой карте нет скоров от игроков из этого чата.";

    public string admin_accessDenied => "Пшол вон!";
    public string admin_unknownCommand => "Неизвестная команда";
    public string admin_countFormat => "{}: {}";
    public string admin_chatsSummary => "chats: {}/{}";

    public string score_noRecords => $"{error_baseMessage}\n" + "Рекорды не найдены на карте {} для игрока {}";
    public string score_noLeaderboardNoOnlineScores => "Если на карте нет лидерборда, то онлайн скоров на ней нет ни у кого.";
    public string score_replayAvailable => "Чтобы отрендерить этот скор, отправьте /render в ответ на это сообщение.";

    public string replayRender_rateLimit => "Давай не так быстро! Разрешено максимум 10 рендеров за 1 час, рендер в 1080p считается за два.";
    public string replayRender_serverDown => "Кажется, сервер сейчас не запущен. Попробуй в другой раз";
    public string replayRender_noRenderers => "Нету ни одного доступного рендерера для рендера реплеев. Попробуй в другой раз";
    public string replayRender_scoreNotFound => "<a href=\"{}\">Скор</a> не найден";
    public string replayRender_scoreHasNoReplay => "<a href=\"{}\">Этот скор</a> не имеет реплея";
    public string replayRender_usage => "Ответь /render на сообщение с .osr, ссылкой на скор или картой osu! для autoplay.\nТакже можно: /render auto +[моды], например /render auto +DTHD.";
    public string replayRender_invalidReplay => "Отправленный файл не является корректным osu! реплеем (.osr) или повреждён.";
    public string replayRender_skinNotFound => "Вероятно, твой выбранный скин не был найден на сервере - выбери другой.";
    public string replayRender_beatmapNotFound => "Указанная карта не найдена ни на зеркалах, ни на сайте osu!. Возможно, это локальная карта?";
    public string replayRender_statusButton => "Статус";
    public string replayRender_cancelButton => "Отменить";
    public string replayRender_settingsAd => "Используй /settings для настройки рендерера.";
    public string replayRender_usingExperimentalRenderer => "Так как это не osu!std, для рендера будет использоваться экспериментальный рендерер.";
    public string replayRender_onlineQueueSearching => "Текущее количество онлайн рендереров: {}\n\nОчередь: {}\nИщем свободный рендерер...\n\n" + replayRender_settingsAd;
    public string replayRender_noRenderersLeft => "Сейчас свободных рендереров не осталось, попробуй позже :(";
    public string replayRender_onlineQueueSearchingAgain => "Текущее количество онлайн рендереров: {}\n\nОчередь: {}\nИщем свободный рендерер...\n\n" + replayRender_settingsAd;
    public string replayRender_onlineRendererInProcess => "Текущее количество онлайн рендереров: {}\n\n<b>Рендерер:</b> {}\n<b>Видеокарта</b>: {}\nРендер в процессе...\n\n" + replayRender_settingsAd;
    public string replayRender_onlineSearchingNewRenderer => "Текущее количество онлайн рендереров: {}\n\nИщем новый рендерер...\n\n" + replayRender_settingsAd;
    public string replayRender_timeout => "Таймаут. Рендеринг не был завершен за {} секунд, повторите попытку.";
    public string replayRender_onlyOsuStd => "Рендер доступен только для osu!std";
    public string replayRender_errorWithReason => "Ошибка рендера.\n{}";
    public string replayRender_finishedWithLink => "Рендер завершен.\n<a href=\"{}\">Ссылка на видео</a>";
    public string replayRender_cancelled => "Рендер был отменен.";
    public string replayRender_beatmapLengthTooLong => "Карта в этом реплее длится слишком долго. Попробуй карту, которая длится менее 30 минут. Для экспериментального рендерера лимит — 20 минут. В 1080p лимиты вдвое меньше: 15 и 10 минут.";

    public string postVideo_usage => "Используй /postvideo со ссылкой на скор osu! или ответь этой командой на сообщение со ссылкой на скор.";
    public string postVideo_youtubeQuestion => "Вы хотите загрузить видео в канал {}?";
    public string postVideo_youtubeUpload => "Загрузить";
    public string postVideo_youtubeNo => "Нет";
    public string postVideo_youtubeDeclined => "Видео не загружено на YouTube.";
    public string postVideo_youtubeUploading => "Загружаю видео на YouTube…";
    public string postVideo_youtubeUploaded => "Видео загружено: {}";
    public string postVideo_youtubeThumbnailFailed => "Обложку YouTube не принял: {}";
    public string postVideo_youtubeAlreadyUploaded => "Это видео уже загружено: {}";
    public string postVideo_youtubeInProgress => "Это видео уже загружается.";
    public string postVideo_youtubeFilesMissing => "Файлы этого видео не найдены. Сделай /postvideo заново.";
    public string postVideo_youtubeNotConfigured => "YouTube не настроен: заполни YouTubeConfiguration в appsettings.json.";
    public string postVideo_youtubeFailed => "Не удалось загрузить видео на YouTube: {}";

    public string text_songPreviewButton => "Song preview";
    public string text_tooManyObjectsNoPp => "В карте слишком много объектов, пп расчет не будет проведен.";
    public string text_beatmapLinkSkipLog => "Beatmap link ends with '-', skipping pp calculation. Link: {Link}";

    public string render_menu_generalVolume => "Общая громкость";
    public string render_menu_music => "Музыка";
    public string render_menu_effects => "Эффекты";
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
    public string render_menu_resetSettings => "Сбросить настройки";
    public string render_menu_resolution => "Разрешение";
    public string render_menu_preset => "Пресет";
    public string render_menu_scrollSpeed => "Scroll Speed";
    public string render_menu_scrollDirection => "Scroll Direction";
    public string render_menu_cursorSize => "Cursor Size";
    public string render_cancel_success => "Рендер успешно отменен.";

    public string userWidget_privateOnly => "Виджеты Telegram пока работают только в личном чате с ботом. Отправь /userw мне в личку: {}";
    public string userWidget_failed => "Не удалось отправить виджет. Попробуй /user.";
    public string userWidget_rank => "Ранг";
    public string userWidget_accuracy => "Точность";
    public string userWidget_playCount => "Игр";
    public string userWidget_playTime => "Время в игре";
    public string userWidget_registered => "Регистрация";
    public string userWidget_achievements => "Достижения";
    public string userWidget_maxCombo => "Макс. комбо";
    public string userWidget_openProfile => "Открыть профиль";
    public string userWidget_hoursShort => "ч";
    public string richLast_scoreButton => "Скор";
    public string richLast_beatmapButton => "Карта";
    public string richLast_completion => "пройдено";
    public string ai_busy => "секу, я ещё прошлое дописываю";
    public string ai_failed => "ой, у меня что-то зависло( напиши чуть позже";
    public string ai_inDevelopment => "Команда /ai ещё в разработке. Скоро будет доступна!";
    public string custom_usage =>
        "Примеры:\n/c [команда] [аргументы]\n/c markdown\n/c rich\n/c json\n/c ai текст (или /ai текст)\n/c kick (ответом на сообщение)";
    public string custom_richFailed => "Telegram не принял rich-сообщение: <code>{}</code>";
    public string replayCard_caption =>
        "🎬 Реплей игрока <a href=\"{}\"><b>{}</b></a>\n🗺 <a href=\"{}\">{}</a>\n\nЧтобы сделать видео, ответь на файл командой /render";
    public string replayCard_invalid => "Не получилось прочитать этот .osr файл: похоже, он повреждён.";
    public string replayCard_beatmapNotFound =>
        "Реплей игрока <b>{}</b>, но его карты нет на osu!: возможно, она не загружена на сайт или была обновлена.";
}
