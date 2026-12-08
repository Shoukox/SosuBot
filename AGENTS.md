# SosuBot: заметки для ИИ-агентов

Telegram-бот для игроков osu! на .NET 10 (`net10.0`, C#, nullable включён). Пользовательская документация: `README.md`
(настройка, команды, деплой, мониторинг). Здесь описано то, что нельзя быстро понять из кода.

## Карта решения (`SosuBot.sln`)

| Проект | Роль |
|---|---|
| `SosuBot` | Сам бот: Generic Host, long polling, команды, фоновые доставки уведомлений. |
| `SosuBot.ScoresObserver` | Отдельный процесс. Опрашивает osu! API и пишет события и доставки в PostgreSQL. Telegram не использует. |
| `SosuBot.Database` | `BotContext` (EF Core + Npgsql), модели, **все миграции**, `Modes` (разбор и названия режима). Используется обоими процессами. |
| `SosuBot.Shared` | Код, который бот и observer обязаны выполнять одинаково: скоры дня (`DailyScores`), ташкентское время (`TashkentTime`), рейтинг страны и кэш её игроков, ретраи (`Http/PollyPolicies`), лимитер запросов, логгер консоли, сервер метрик, ошибки osu! API. Dockerfile обоих процессов копируют его `.csproj` перед `restore`. |
| `SosuBot.YouTube` | Загрузка видео на YouTube (Data API v3 по refresh token, без Google SDK) для `/postvideo`. Dockerfile бота копирует его `.csproj` перед `restore`. |
| `SosuBot.Localization` | `ILocalization` и реализации `Russian` / `English` / `Deutsch`. |
| `SosuBot.Graphics` | Генерация картинок (ImageSharp): `/osucard`, превью видео. |
| `SosuBot.PerformanceCalculator` | **Git-сабмодуль** (отдельный репозиторий). Расчёт PP: официальные rulesets `ppy.osu.*` и нативная обёртка над rosu-pp на Rust. |
| `tests/*` | xunit-тесты калькулятора, графики и лимитов Telegram-контента, а также smoke-исполняемый файл для нативной библиотеки. |

Поток данных для отслеживания скоров: `osu! API -> ScoresObserver -> PostgreSQL (outbox) -> SosuBot -> Telegram`.
Доставка работает по схеме at-least-once (lease + `FOR UPDATE SKIP LOCKED`). Активен только один observer, это
обеспечивает advisory lock PostgreSQL.

## Как устроена обработка апдейтов

- `PollingBackgroundService` складывает апдейты в `UpdateQueueService`, а `UpdateHandlerBackgroundService` разбирает
  их через scoped `UpdateHandler`.
- Команды хранятся в статических словарях `UpdateHandler.Commands` / `Callbacks` (фабрики от провайдера апдейта) и
  регистрируются в `Services/StartupServices/ConfigureBotService.cs`. Команду запускает `CommandPipeline`: проверяет
  объявленный лимит частоты и отвечает текстом политики, если лимит исчерпан. После каждой команды `UpdateHandler` сам
  вызывает `SaveChangesAsync`.
- Команда отвечает через `Context.Reply` (`ICommandReply`, термин «Ответ команды» в `CONTEXT.md`): первый ответ
  заменяет «подождите…» или отвечает на сообщение, следующие правят то же сообщение. Ответ кнопки правит сообщение
  под кнопкой. `Context.Reply.WaitAsync()` показывает «подождите…» не меньше
  `TelegramCommandReply.MinimumWaitingTime`. Отдельные сообщения (рассылка, несколько файлов, другие чаты, rich,
  виджет) идут через `Context.BotClient`. `TextHandler` отвечает на каждую ссылку отдельным сообщением, поэтому
  `Context.Reply` не использует.
- Сообщения без команды обрабатывает `TelegramHandlers/Text/TextHandler.cs` (ссылки на карты, AI-ответы и т.п.).
- Ошибки ловятся на границе апдейта. `message is not modified` от Telegram ожидаема и игнорируется. Если команда
  упала, пока показывала «подождите…», текст ошибки заменяет его.

### Добавление команды

1. Создать `TelegramHandlers/Commands/XxxCommand.cs`, унаследовав `CommandBase<Message>`. Нужны
   `public static readonly string[] Commands` (первый элемент становится каноническим именем для метрик) и
   `Description` (по-русски, попадает в меню Telegram).
2. Зависимости получать через конструктор (primary constructor), как в `OsuCompareCommand.cs`. Команда создаётся
   из провайдера апдейта, поэтому scoped-сервисы (`BotContext`, `PlayerLookup`, `BeatmapLookup`) приходят те же,
   что у `UpdateHandler`. Лимит объявлять свойством
   `public override RateLimiterFactory.RateLimitPolicy? RateLimit => RateLimiterFactory.RateLimitPolicy.Command;`,
   сам не проверять.
3. Отвечать через `Context.Reply.SendAsync(text)` (`SendPhotoAsync`, `SendDocumentAsync`, для кнопок `AnswerAsync`).
   Перед долгой работой вызвать `await Context.Reply.WaitAsync()`; ошибки аргументов отвечать до него. Тексты по
   умолчанию в HTML. Команду целиком можно проверить без Telegram: `RecordingCommandReply` и пример в
   `CommandTests` (`/calc`, `/compare`).
4. Зарегистрировать в `ConfigureBotService`: `RegisterCommand<T>` и, если команда публичная, добавить её в массив
   `BotCommands`. Для callback'ов: `CommandBase<CallbackQuery>` + `RegisterCallback<T>`, где ключ равен первому слову
   `callback_data`.
5. Все пользовательские строки добавлять в `ILocalization` **и во все три языка**, иначе сборка не пройдёт.
   Получать через `Context.GetLocalization()`.
6. Обновить список команд в `README.md` и добавить команду в подходящий раздел `help_categories` (меню `/help`)
   во всех трёх языках: команда, описание и пример. `StartAndHelpTests` падает, если команда из меню Telegram
   (`BotCommands`) не описана в `/help` или туда попала скрытая.
7. Описать команду в `SosuBot/ai-bot-commands.txt`: это справочник, который ИИ-персона Соня читает через
   инструмент `get_bot_help`. Тест `AiToolsTests` падает, если публичная команда там не описана. Скрытые и
   админские команды перечислены в тесте и в справочник не попадают. Исключение — `/c`: её владелец описал там сам.

### `/start`, `/help` и стиль ответов

- `/start` приветствует и по кнопке «Продолжить» задаёт вопросы (`StartOnboarding`, `StartCallback`). Сначала он
  спрашивает, отвечать ли на `/user` и `/score` текстом или картинками. Это `TelegramChat.ReplyStyle`, настройка чата,
  как язык: в группе её меняют только админы. Потом в личке бот спрашивает ник osu!. Вопрос отправляется простым
  текстом с `ForceReply`, и `TextHandler` узнаёт ответ на него по тексту вопроса на любом из языков
  (`StartOnboarding.IsNicknameAnswer`) раньше Сони, а привязывает ник так же, как `/set` (`PlayerLinking`).
- В вопросе о стиле одна картинка: два примера рядом (`ReplyStyleExamplesGenerator`), потому что у альбома не бывает
  кнопок. Примеры лежат в `SosuBot/Resources/Start/text.png` и `pictures.png`. Сначала бот пробует превратить
  приветствие в фото (`editMessageMedia`), а если Bot API не умеет делать фото из текста, присылает вопрос новым
  сообщением.
- Где чат выбрал картинки, `UpdateHandler` подменяет команду картиночной (`UpdateHandler.PictureCommands`,
  `RegisterPictureVariant`): `/user` отвечает как `/userp`, `/score` как `/scorep`, `/last`, `/ll` и `/lastpassed`
  присылают карточку скора, а несколько скоров — одной картинкой-списком (`OsuLastPictureCommand`, не больше
  `OsuLastPictureCommand.MaxListedScores`). `TextHandler` так же
  отвечает на ссылки (`ReplyStyleOfAsync`): карта — `BeatmapCardGenerator` (шапка общая с карточкой реплея), скор —
  карточка `/scorep`, профиль — картинка `/userp` с кнопками режимов. Подпись карточки скора одна: `ScoreCardService.Caption`.
- Картинки-списки `/userbest`, `/lb` и `/last N` рисуют `ScoreListCardService` и `ScoreListCardGenerator` по образцу
  Best Performance сайта: размер один (2166x1080: высота как у карточки скора, ширина следует из колонок, см. `InfoWidth`), строки
  делят его между собой; цвета и сетка из osu-web, pp целые (`ScoreFormat.WholePp`), время в единицах сайта
  (`LocalizationMessageHelper.WebsiteTimeAgo`), моды и ранги — как в osu!lazer (`LazerIcons`, см. «Показ скора»). Слева
  от pp — звёзды с модами над статусом карты (`LazerIcons.DrawStars`/`DrawStatus`). За каждой строкой `/last N`,
  `/userbest` и `/lastbest` затемнённая обложка карты. Звёзды лучших скоров `ScoreListCardService` берёт с сайта
  (`OsuStarRatings`), если моды могут их изменить. Подпись под списком — `ScoreListCardService.Caption`. Кнопки
  `/userbest` те же, что у текста: `OsuUserBestCallback` рисует картинку, если сообщение под кнопкой — фото.
- Карточка скора справа сверху показывает звёзды, под ними статус карты, а у F ещё completion. Подпись карточки `/last`
  пишет режим после ника, как текст `/last`.
- Картинка каждой команды всегда одного размера: он задан константами генератора и не зависит от фона карты или числа
  скоров. Фон другой формы обрезается.
- Картиночный вариант переопределяет отправку команды (`SendAsync`, `SendPictureAsync`). Не передавай рисующий сервис
  необязательным параметром конструктора: `ActivatorUtilities` подставит его и в текстовую команду.
- Текстовый `/score` разбит на страницы по 5 скоров (`ScorePages`, кнопки `OsuScoreCallback`). Кнопка несёт карту, игрока,
  режим и ник и получает страницу заново из osu! API.
- `/help` — короткое сообщение с кнопками разделов (`HelpMenu`, `HelpCallback`). Тексты разделов лежат в
  `ILocalization.help_categories`, ключи разделов одинаковы во всех языках. `/videopreview`, `/userp`, `/ll` и `/scorep`
  работают, но по решению владельца в `/help` и меню Telegram не показываются.

### ИИ-персона (Соня)

- Промпт лежит в `SosuBot/developer-prompt.txt`, инструменты — в `Services/Ai/Tools/` (файлы по темам). Инструмент —
  это класс `AiTool<TArgs>` с атрибутом `[AiTool(имя, описание)]` и record аргументов рядом. Схему для strict mode
  и разбор `AiToolArguments` строит из record: `[Description]`, `[Range]`, `[AllowedValues]`, enum пишутся строками
  в snake_case (режим: `"osu"`/`"taiko"`/`"catch"`/`"mania"`), необязательный аргумент — nullable. Проверки между
  полями — `IValidatableArguments.Validate()`. Схему руками не пиши.
- Новый инструмент: класс + record и строка в `AiTools.Types`. Порядок в этом списке входит в кешируемое начало
  запроса к OpenAI, поэтому новые добавляй в конец. Инструмент нужно упомянуть в промпте, иначе упадёт
  `AiToolsTests.ThePromptNamesOnlyToolsThatExist`.
- Модель видит три вида ошибок: `invalid arguments: …` (разбор или проверка), `{"error": …}` из самого инструмента
  («не найдено») и `the osu! request failed` (исключение, пишется в лог). Значения вне `[Range]` не обрезаются, а
  считаются неверными аргументами.
- Новые эндпоинты osu! API вызываются как сырой JSON через `AiOsu.GetAsync<JsonObject>`, игрок ищется через
  `AiOsu.FindUserAsync` (это `PlayerLookup`). Длинные тексты (вики, новости) проходят через `AiText` и обрезаются до
  `AiText.MaxLongText`, чтобы не тратить токены.
- Ответ пишет `AiReplyGenerator`: раунды модели (не больше `MaxRounds`, последний без инструментов), вызовы
  инструментов, склейка текста через `|||`, частичный текст при отмене. Модель скрыта за `IAiModel`/`IAiModelSession`
  (`Services/Ai/AiModel.cs`): единственный адаптер к провайдеру — `OpenAiModel`, где живут клиент, настройки, кеш
  префикса, хеш id и формат истории OpenAI. Типы OpenAI вне адаптера не используй. Цикл тестируется сценарием
  (`AiReplyGeneratorTests`), без сети.
- Что Соня видит при ответе, собирает `AiConversation.Build` (чистая функция, тесты `AiConversationTests`): последние
  `AiChatMemory.MessagesPerChat` сообщений чата, а перед ними более ранние сообщения собеседника и её ответы ему (память
  хранит `StoredMessagesPerChat`). Сообщение, на которое отвечают, идёт целиком (до `MaxRepliedTextLength`) вместе с
  цитатой, автором пересланного и тем, на что отвечало оно само. Текст берётся через `AiChatMemory.TextWithLinks`:
  у ссылок-слов (`<a href>` в выводе команд) адрес дописывается после слова, иначе он теряется.
- Сленг, термины и паттерны osu! для Сони лежат в промпте (раздел «Сленг и термины osu!»). Там же правило
  спряжения: «фкшнуть/фкшнул», не «фкнуть».
- Соня откликается только на команды (`/ai`, `/c ai`) и на упоминание бота через `@username` (`AiTriggers`), в личке
  тоже. Имя в тексте и ответ на сообщение бота её не зовут.
- Кто может говорить с Соней, решает только `AiChatResponder.MayTalkAsync` (создатель или админ), проверка внутри
  `RespondAsync`. Он возвращает `AiResponseOutcome.Denied`, а что ответить, решает вызывающий: `/ai` пишет
  «в разработке», `TextHandler` молча обрабатывает сообщение дальше.
- Инструменты — singleton (как `AiToolbox` и `AiReplyGenerator`). Если инструменту нужна база, он открывает свой scope
  через `IServiceScopeFactory`.
- `/ai` (`AiCommand`) делает то же, что `/c ai`, но пока работает только для админов, остальным отвечает
  «в разработке». Она **намеренно** не добавлена в `/help`, `BotCommands`, README и справочник ИИ. Не открывай её
  без решения владельца.

### Виджеты и rich-сообщения (Bot API 10.2+ / 10.4)

- `/userw` (`OsuUserWidgetCommand`) отправляет HTML-виджет через `SendWidget`. HTML лежит в
  `SosuBot/Widgets/user-profile.html` (embedded resource) и не меняется после отправки, данные игрока передаются в
  `public_data` (JSON, `UserProfileWidget`). Ограничения: не больше 4096 байт HTML после zlib-9, не больше 1024 байт
  на состояние, никакой сети и внешних картинок (только `data:`/inline SVG), JS работает в песочнице QuickJS. Пока
  что в проде виджеты работают **только в личке с ботом**. Справочник: https://core.telegram.org/bots/widgets.
  Лимиты проверяют тесты `TelegramRichContentTests`. Порядок полей в массиве статистики должен совпадать в C# и JS.
- Аватар и баннер игрока бот скачивает по `avatar_url`/`cover_url` (`OsuProfileImageService`, общий с `/osucard`) и
  встраивает в HTML как WebP `data:` URL (`WidgetArtwork`). `UserProfileWidget.BuildHtml` подбирает самый чёткий
  аватар, при котором виджет укладывается в `MaxCompressedHtmlBytes`. Фон карточки — размытый баннер, без баннера —
  градиент в акцентный цвет аватара, без обоих — цвета темы. Каждый байт кода в `user-profile.html` уменьшает
  разрешение аватара.
- `/lw` (`OsuLastRichCommand` → `OsuLastCommand(richMessage: true)`) строит Rich HTML в `RichLastScores`. Медиа
  можно указывать только как отдельный блок с https-URL. Если rich-сообщение не отправилось, команда отвечает
  обычным текстом `/last`.
- Бот ходит в собственный Bot API server. Пока сервер не обновлён до версии с этими методами, команды будут
  срабатывать через fallback.
- `/userw` и `/lw` зарегистрированы, но **намеренно скрыты** из `/help`, меню `BotCommands` и README: с 13.11.2026
  Telegram запретил обычным ботам `sendWidget` (`INPUT_MEDIA_WIDGET_NOT_ALLOWED`, tdlib/telegram-bot-api#947).
  Не возвращай их туда без решения владельца.
- Админские команды (`/c`, `/msg`, `/postvideo`) не отвечают тем, у кого нет доступа, чтобы не выдавать своё существование.

### Рендер реплеев

- Лимиты рендера задаёт только `Services/RenderLimits`: сколько из 10 рендеров в час он тратит, допустимая длина и
  время ожидания. Рендер выше 720p тяжёлый: считается за два, длина вдвое меньше. Время ожидания не должно быть больше таймаута
  процесса в ClientRenderer (2000 с). Сколько тратит вызов, команда говорит в `GetRateLimitCostAsync`.
- `/postvideo` — скрытая команда админов без лимита частоты: рендерит 2560x1440, длина как у обычного рендера. Всё
  сделанное лежит в `PostVideoArtifactService.DirectoryOf(scoreId)`. Если заполнен `YouTubeConfiguration`, после
  артефактов бот спрашивает, загрузить ли видео в канал; кнопки (`PostVideoUploadCallback`, данные `ytupload <id> yes|no`)
  работают только у админов. `PostVideoUploadService` грузит `video.mp4` с `title.txt`, `description.txt` и превью как
  обложкой (JPEG до 2 МБ, `Thumbnails`), ссылку пишет в `youtube.txt` и второй раз то же видео не грузит. Настройка
  ключей — в README.
- `OsuUser.RenderSettings` — всегда настройки активного пресета. `RenderPresets` хранит только остальные, переключает
  `OsuUser.SwitchRenderPreset`.
- Список скинов строит `Services/RenderSkinList`: выбранный, свои (`OsuUser.UploadedSkins`, их пишет `/setskin`),
  `default`, остальные по имени. Имя скина — `default` или с `.osk` на конце, `default.osk` сервер не знает.

### Поиск игрока (`PlayerLookup`)

- Все команды, которые принимают игрока (`/user` и наследники, `/osucard`, `/last`, `/lastbest`, `/userbest`, `/score`,
  `/compare`, кнопки режимов под профилем, инструменты Сони), находят его через `SosuBot/Players/PlayerLookup`. Порядок
  выбора игрока и режима описан в `CONTEXT.md` («Поиск игрока»). Не ищи игрока в обход модуля.
- Запрос (`PlayerRequest`) не содержит типов Telegram: его собирает `Message.ToPlayerRequest(...)`, а текст ошибки
  даёт `PlayerLookupResult.ErrorText(...)`. Где ответ на сообщение означает карту (`/score`), передавай
  `replyPicksPlayer: false`.
- Привязанного игрока модуль ищет по `OsuUserId`: ник мог смениться или достаться другому. Кнопки хранят `#id`,
  старые кнопки с ником тоже работают (`UserHelper.ParseUserButtonPlayer`).
- Швы: `IOsuPlayerDirectory` (osu! API, в тестах in-memory) и `ILinkedPlayers` (`BotContext`, в тестах in-memory).
  `PlayerLookup` scoped: команда получает его через конструктор.
- Снимок профиля (`UserHelper.GetProfileDifferenceTextsAsync`/`UpdateOsuUsers`) в модуль не входит.

### Поиск карты (`BeatmapLookup`)

- Команды о карте (`/score`, `/scorep`, `/calc`, `/bl`) и карточка по ссылке находят карту через
  `SosuBot/Beatmaps/BeatmapLookup`: ссылка в команде, затем ссылка в сообщении, на которое отвечают, затем последняя
  карта чата (`CONTEXT.md`, «Поиск карты»). Ссылку разбирает только `BeatmapLink.Parse`. Из ссылки на набор без
  сложности `BeatmapLookup.PickDifficulty` берёт самую сложную в режиме ссылки; рендер использует то же правило.
- `Message.ToBeatmapRequest(parameters)` отделяет ссылку от остальных аргументов (ник, режим, accuracy), а
  `BeatmapLookupResult.ErrorText(...)` даёт текст ошибки.
- `TelegramChat.LastBeatmapId` пишет только `BeatmapLookup.RememberAsync`, и только после того, как команда показала
  карту. Сам поиск её не меняет. Исключение — импорт старой базы в `CustomCommand`.
- Швы: `IOsuBeatmaps` (`CachingHelper` + osu! API, в тестах in-memory) и `IChatBeatmaps` (`BotContext`, в тестах
  in-memory). `BeatmapLookup` scoped: команда получает его через конструктор.

### Оценка игры (`PlayEvaluator`)

- Все места, где бот показывает pp (`/last`, `/scorep`, карточка реплея, `/osucard`, `/calc`, ссылка на карту,
  инструмент Сони `calculate_pp`), идут через `SosuBot/Calculators/PlayEvaluator`. Игру строят фабрики `Play.FromScore`,
  `Play.FromReplay`, `Play.Hypothetical`; оценка возвращает pp игры (с сайта, если он их дал), if-FC (каждый промах
  становится лучшим попаданием), SS, максимальный комбо и счёт. Термины — в `CONTEXT.md`. Не считай pp в обход модуля.
- Ниже порога режима (`PlayEvaluator.OfficialObjectLimit`) считает официальный `PPCalculator`, выше — rosu-pp из форка
  `Shoukox/rosu-pp`: см. `docs/adr/0001-long-beatmaps-use-rosu-pp.md` и `SosuBot.PerformanceCalculator/ROSU-PP-UPDATE.txt`.
  Тест `PlayEvaluatorTests.LongBeatmapsGetTheSamePpFromRosu` проверяет, что оба пути дают одни pp.
- CS/AR/OD/HP, BPM и длину карты с модами даёт `Calculators/ModdedBeatmap.Of` через `GetAdjustedDisplayDifficulty` и
  `ModUtils.CalculateRateWithMods` самого osu!, как экран выбора карты. Своих формул (HR ×1.4, DT ×1.5 и т. п.) не
  пиши. `PPCalculationResult.AR/OD` — это значения **до** скорости (DT/HT их не меняют), а CS в mania там внутренний,
  поэтому для показа пользователю они не годятся.
- Файлы карт модуль берёт через `IBeatmapFileSource` (в боте `BeatmapsService`, в тестах
  `tests/…/testdata/beatmaps/<id>.osu`).

### Показ скора: одно правило на каждое значение

Раньше каждое из этих значений считалось в нескольких местах по-своему, и текст расходился с картинками. Не пиши
своих копий: если нужен новый вариант, добавь его в модуль.

- **Режим** — `Modes` (`SosuBot.Database`): `Modes.Parse` понимает слова и буквы (`std`, `ctb`, `t`, `mode=m`), но не
  числа (в команде число — ник или id); id рулсета — `Modes.FromId`, строка и id из API — `Modes.FromOsu`. Названия:
  `ToRuleset()` (для API) и `ToGamemode()` (для людей). Рулсет osu! — `OsuRulesets.Of`.
- **Попадания** — `Calculators/Hits`: перевод между `HitResult` osu! и счётчиками 300/100/50/geki/katu/miss
  (`LegacyHits`), подписи для карточек (`Labelled`) и текст «2032/98/1» (`Text`). В catch 100 — это дропы
  (`LargeTickHit`), 50 — капли (`SmallTickHit`).
- **Accuracy, звёзды, pp, ранг** — `SosuBot.Graphics/ScoreFormat`, общий для текста и картинок, всегда invariant culture.
  Accuracy отсекается как в osu!, но API отдаёт её `float`-ом, поэтому перед отсечением сотые округляются на 3-м
  знаке (0.9137f → 91.37). Проваленная игра показывается как F (`RankOf`), XH и X — SS (`Grade`).
- **Моды и ранги на картинках** — только `SosuBot.Graphics/LazerIcons`, во всех карточках: иконка мода как `ModIcon`
  osu!lazer (шестиугольник цвета типа мода, значок мода, плашка с нестандартной скоростью, шестерёнка у изменённой
  настройки), ранг как `DrawableRank` (плашка цвета ранга с треугольниками и буквами Venera). Текстуры и шрифты берутся
  из пакета `ppy.osu.Game.Resources`, шрифты osu! там в формате BMFont и читаются `BitmapFont`. Значок мода с цветом
  собирает `ModBadges` в боте (из модов API, объектов osu! или акронимов реплея). Картинки игнорируют transform
  контекста, поэтому координаты и размер передаются в пикселях. Превью видео (`ScorePreviewGenerator`) нарисовано в
  стиле stable и сюда не входит.
- **Моды** — `Helpers/OutputText/ModsText`: CL никогда не пишется (это система подсчёта, `ScoredOnStable`), скорость —
  после мода (`DT(1.2x)`), без модов — `NM`. Для хэштегов и плашек — `Acronyms`.
- **Строка скора** — `ScoreText.Of` для `/score`, `/lastbest`, `/userbest` с кнопками (`UserBestPages`) и ссылки на
  скор; `/last` берёт оттуда же ранг, попадания и ссылку. Шаблон — `command_score`.
- **Звёзды с модами без своей оценки** — `OsuStarRatings.GetAsync`: всегда в режиме скора (у конверта другие звёзды),
  422 означает «osu! не умеет оценить эти моды».
- **Профиль** — текст `UserProfileText.Of`; изменение с прошлого раза и новый снимок — только
  `UserHelper.CompareWithLastViewAsync` (по id osu!), при любом показе профиля: текст, картинка, виджет, кнопка, ссылка.
- **Картинки osu! и скоры по id** — только через `CachingHelper` (HybridCache в Redis): `GetOrCacheBeatmapCover`,
  `GetOrCacheBeatmapBackground`, `GetOrCacheAvatar`, `GetOrCacheBanner`, `GetOrCacheScore`. Скачивает их
  `OsuProfileImageService`, напрямую его зовёт только `CachingHelper` (и флаг страны в превью видео). Неудачная загрузка
  не кешируется. Обложку в ответ на ссылку или `/lc` бот отправляет байтами, а не ссылкой. Лимит записи кеша —
  `CachingHelper.MaximumImageBytes` (`HybridCacheOptions.MaximumPayloadBytes`). URL обложек строит
  `OsuConstants.BeatmapCover`, ссылки на osu! — константы `OsuConstants`.
- **Telegram** — присланный файл скачивает `DownloadDocumentAsync`; повторный клик по кнопке («message is not
  modified») обрабатывает `UpdateHandler` для всех callback'ов, сами callback'и 400 не ловят.

### Официальный расчёт pp (`PPCalculator`)

- Версия `ppy.osu.Game.Rulesets.*` должна совпадать с той, что указана в
  `ppy/osu-queue-score-statistics` (`osu.Server.Queues.ScoreStatisticsProcessor.csproj`): именно этот сервис
  начисляет pp на сайте. Сервис по умолчанию считает сложность в реальном времени той же версией пакетов.
- Для реального прошедшего счёта `Play.FromScore` передаёт полную `statistics`, `maximum_statistics` и
  `legacy_total_score`. Тогда движок не оценивает попадания, а берёт статистику как есть и считает accuracy так же,
  как osu! (`StandardisedScoreMigrationTools.ComputeAccuracy`). Без `legacy_total_score` pp stable-счётов osu!
  расходится с сайтом на десятки pp. Для гипотетических игр (`/calc`, пресеты 99%/98%, Соня) статистика генерируется
  в `AccuracyTools` так же, как в osu-tools `simulate` (коммит 8ce45b3): accuracy относится к попаданиям без промахов,
  поэтому итоговая accuracy с промахами ниже запрошенной. rosu-pp генерирует так же (генератор `OsuTools`).
- `LoadedBeatmap` конвертирует карту один раз на рулсет и моды: калькулятор сложности конвертирует её сам, и раньше
  в памяти жили две копии (−38% пика).
- Сверено на 288 реальных счётах всех режимов: расхождение с сайтом не больше 0.1pp. Сервер не перезаписывает pp
  счёта, если тот изменился меньше чем на 0.1, так что старые счёты на сайте могут отставать на эту величину.
- Макс комбо карты для скора из API считает `Score.BeatmapMaxCombo()` через osu!
  (`ScoreInfoExtensions.GetMaximumAchievableCombo`) по `maximum_statistics`, без запроса карты. Для stable-скора
  это равно `max_combo` карты на сайте благодаря `legacy_combo_increase`, поэтому `OsuTypesHelper.ToStatistics` его не
  теряет. В lazer mania long note даёт ровно 2 комбо, и максимум ниже (4983215: 5834 в stable, 5597 в lazer).
  Сверено на 12 картах всех режимов и 238 лучших скорах; pp после этого не изменились.
- `PPCalculationCache` хранит только подготовленные данные (атрибуты сложности и счётчики объектов, 1–2 КБ),
  ограничен `PPCalculationCacheOptions.MaxEntries` и вытесняет по LRU. Ключ строится из SHA-256 файла, а не из ID
  карты. **Не кешируй `WorkingBeatmap`/`IBeatmap`**: они весят мегабайты, и прошлый неограниченный кеш занимал около
  2 ГБ на 236 карт.
- `BeatmapsService.DownloadOrCacheBeatmapAsync(id, checksum, …)` скачивает файл заново, если MD5 кешированного
  `.osu` не совпадает с `checksum` из API. Так бот подхватывает обновлённые неранкнутые карты.

## База данных и миграции

- Миграции лежат в `SosuBot.Database/Migrations`, стартовый проект `SosuBot`:
  `dotnet ef migrations add <Name> --project SosuBot.Database --startup-project SosuBot`.
- В Compose миграции применяет одноразовый сервис `database-migrator` (`Database:MigrateOnly=true`). У реплик бота
  `MigrateOnStartup=false`. Локально по умолчанию миграции применяются при старте.
- `PendingModelChangesWarning` намеренно подавлен. Некоторые миграции написаны вручную без `.Designer.cs`
  (например, `AddBlockedTopicIdsToTelegramChats`), поэтому после `migrations add` проверяй, что снапшот и SQL
  не содержат лишних изменений.
- Включены `Npgsql.EnableLegacyTimestampBehavior` и lazy-loading proxies, поэтому навигационные свойства должны быть
  `virtual`. Сложные объекты (`User`, `Score`, `RenderSettings`) хранятся в `jsonb` через `ValueConverter`.
- `BotContext` содержит seed первого админа (`OsuUser.IsAdmin`).

## Сборка, тесты, конфиги

- `SosuBot` и `SosuBot.ScoresObserver` собираются с `TreatWarningsAsErrors=true`. Это касается и NuGet Audit:
  пакет с известной уязвимостью (NU1902/NU1903) **ломает restore**. Если сборка внезапно упала, первым делом проверь
  `dotnet list package --vulnerable --include-transitive`.
- Тесты: `dotnet test SosuBot.sln -c Release`. Smoke-тест нативного калькулятора:
  `dotnet run --project tests/SosuBot.PerformanceCalculator.Smoke -c Release`. Для него нужен собранный
  `librosu_pp_native.so` в `SosuBot.PerformanceCalculator/Calculators/Rosu/runtimes/<rid>/native/`.
- `appsettings*.json` есть в `.gitignore` и не попадают в образ (`.dockerignore`). Их монтирует Compose. Реальные
  секреты лежат в этих файлах и в `.secrets/`: **не читай их вывод в ответы и не коммить**. Шаблон конфига есть
  в `README.md`.
- Локальный запуск бота опрашивает Telegram тем же токеном, что и прод. Пока работает `sosubot-service`, бота
  локально не запускай.

## Деплой

На хостинге всё работает через `docker compose` (`compose.yaml`): bot, observer, `database-migrator`, PostgreSQL 17,
Redis 7.4, Prometheus и Grafana. Бот ходит в Telegram через собственный Bot API server (`BotConfiguration:ApiServerUrl`,
см. `SosuBot/tg-server.txt`). Образ бота собирает Rust-стейдж (`rust:1.94.0-bookworm`, версия совпадает с `rust-toolchain.toml` обёртки и CI) для rosu-pp. Порядок выпуска
релиза описан в разделе README про production releases.

## Известные подводные камни

- **Сабмодуль `SosuBot.PerformanceCalculator`**: правки в нём (включая `.csproj`) нужно коммитить в репозиторий
  сабмодуля, а потом обновлять указатель сабмодуля в основном репозитории.
- **Регистр путей.** Rust-проект лежит в `Calculators/Rosu/Native/rosu-pp-native/` (заглавная `N`, рядом с C#
  interop-кодом), а готовые библиотеки — в `Calculators/Rosu/runtimes/<rid>/native/` (строчная). Dockerfile, CI,
  `.gitignore` и `.csproj` должны писать путь именно так. Держи `core.ignorecase=false` в обоих репозиториях: при
  `true` на Linux git молча связывает `native/` с `Native/`, и в коммит попадает не тот путь.
- **ImageSharp 3.2.0 / Drawing 2.2.0 требуют лицензию Six Labors.** Без ключа Release-сборка `SosuBot.Graphics`
  и `SosuBot.PerformanceCalculator` (проектов с прямой ссылкой на ImageSharp; калькулятор ссылается на неё, чтобы
  перекрыть уязвимую транзитивную 3.1.x из `ppy.osu.Game`) падает на таргете `SixLabors_ValidateLicense`. Ключ не
  коммитится: `Directory.Build.props` берёт его из `$(SixLaborsLicenseKey)` (свойство или переменная окружения) или
  из `.secrets/sixlabors.lic`. Docker-сборка бота монтирует файл как BuildKit secret `sixlabors_license` (Compose:
  `build.secrets`, CI: секрет репозитория `SIXLABORS_LICENSE_KEY`). Остаёмся на линейке 3.x, потому что `ppy.osu.Game`
  собран под ImageSharp 3.1.x. Декодирование изображений всё равно идёт только через `SafeImageDecoding.Load`
  (только PNG/JPEG/GIF/WebP, без метаданных и ICC).
- **Шрифты в `SosuBot.Graphics/Fonts`.** В Quicksand и Aller нет кириллицы. Для картинок с русским текстом бери
  Nunito (`Fonts/Nunito`, SIL OFL, `OFL.txt` лежит рядом). На нём сделаны карточка реплея (`ReplayCardGenerator`,
  ответ на присланный `.osr`), `/userp` (`UserProfileCardGenerator`) и `/scorep` (`ScoreCardGenerator`). Полоса скора и
  ряды статистики общие (`ScoreStatsPainter`). SixLabors.Fonts не умеет вариативные шрифты, поэтому нужны статические
  TTF. Превью видео нарисовано Quicksand, а недостающие символы берёт из `CardFonts.Fallbacks`: кириллицу из Nunito,
  символы (★, стрелки) из `Fonts/NotoSansSymbols2` (урезан до блоков символов, OFL). Меряй текст с теми же fallback
  (`Font.Options()`), иначе ширина посчитается по квадратикам. ⭐ на превью рисуется как ★.
- **Множители скора модов.** В `ppy.osu.Game` 2026.x у каждого мода `Mod.ScoreMultiplier` равен 1. Настоящий
  множитель считает `ruleset.CreateScoreMultiplierCalculator(new ScoreMultiplierContext(difficulty, scoreInfo))
  .CalculateFor(mods)`, и он зависит от рулсета и сложности карты (пример — `PlayEvaluator.MaxStandardisedScore`).
- **Файл реплея.** `.osr` читается только через `SosuBot/Replays/ReplayFile.Read`: он возвращает прочитанный реплей
  (режим, моды, статистика по рулсету, система подсчёта, online id, полный результат, длина) или причину, почему файл
  не читается. Типы OsuParsers за пределы `Replays/` не выпускай. Файлы присылают чужие люди, поэтому размер файла
  (`ReplayFile.MaximumBytes`), словаря LZMA и распакованных данных ограничен.
- **Статистика реплея.** Обычные счётчики `.osr` не содержат концов слайдеров и тиков, поэтому pp по ним расходится с
  сайтом. osu!lazer хранит полный результат в LZMA-блоке после кадров, для остальных реплеев `ReplayCardService`
  берёт его из API (`GET /scores/{ruleset}/{legacy id}`), а `ReplayFile.MatchOnlineScore` проверяет, что это тот же
  скор (та же карта и комбо). Игру для оценки собирает `ReplayFile.ToPlay`.
- `Directory.Build.props` в корне действует на все проекты, включая сабмодуль. Dockerfile копируют его перед
  `dotnet restore`. При добавлении нового Dockerfile сделай так же.
- Остаёмся на .NET 10 LTS: EF Core 11 требует `net11.0`, а стабильного `Npgsql.EntityFrameworkCore.PostgreSQL` 11 пока
  нет. Пакеты `Microsoft.*` / `System.*` держим на одной патч-версии 10.0.x.
- Лимиты частоты (`RateLimiterFactory`) хранятся в Redis. Ключ бакета — `token_bucket:{имя политики}:{ключ}`.
  У новой политики должно быть своё имя, иначе она разделит бакет с другой. Бакет хранит дробные токены и живёт
  столько, сколько нужно на полное пополнение, поэтому медленные лимиты вроде «10 в час» работают.
- `AutoMapper` подключён в `SosuBot` напрямую, только чтобы перекрыть уязвимую транзитивную 13.0.1 из `ppy.osu.Game`.
  В коде он не используется, но ссылку нужно сохранить.
