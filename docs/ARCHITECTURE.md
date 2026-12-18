# Архітектура AbobaRadio

Живий документ: описує, як влаштована система. Оновлюється в тому ж коміті, що й зміна, яка змінює архітектуру. Чому обрано саме так — у `DECISIONS.md` (посилання D-xxx / O-x).

**Позначки:** **[прийнято]** — є рішення D-xxx; **[запропоновано]** — пропозиція, підтвердимо на відповідному етапі.

## Загальна схема

```
Oracle Cloud Always Free, ARM VM (D-022) ─ docker compose
┌──────────────────────────────────────────────────────────────┐
│  Caddy (HTTPS, radio.auranet.social)                         │
│    ├─ /stream ──► Icecast ◄── Liquidsoap ◄──► бот: «що далі?»│
│        (токен перевіряє бот)        «почалось» / «пропусти» │
│    ├─ /app/*  ──► бот: Mini App (статичні файли)             │
│    └─ /api/*  ──► бот: API Mini App (підпис Telegram)        │
│                                                              │
│  Бот (.NET 10) ◄──► SQLite        Аудіо: volume /media       │
│     └─► tts (Piper, голос ведучого)                          │
└──────────────────────────────────────────────────────────────┘
      ▲ Telegram Bot API                    ▲ особисте посилання на потік
   учасники в Telegram               зовнішній плеєр (грає у фоні)
```

## Компоненти

### Бот — **[прийнято]** D-001, D-002; устрій — **[запропоновано]** D-029
- C# / .NET 10, Telegram.Bot, `Microsoft.Extensions.Hosting`, DI. Працює лише в особистих чатах; оновлення через long polling.
- Кожне оновлення: `UpdateHandler` відкриває DI-scope → `RadioBot` реєструє/оновлює учасника (`MemberService`) і виконує команду. Тексти — `BotTextsCatalog` (uk/en за мовою Telegram, D-020), меню команд ставиться на старті (`SetMyCommands`).
- **Додавання треку** (D-017, D-029):
  - аудіофайл (mp3, m4a, aac, ogg, opus, flac, wav; до 20 МБ — ліміт Bot API) → `/media/friends/{id}.{ext}`, одразу в ротацію;
  - посилання (лише дозволені хости, за замовчуванням YouTube і SoundCloud) → трек `Pending`, фонова черга `TrackDownloadWorker` запускає yt-dlp (MP3, до 15 хв, без плейлистів) → `Ready` + слот або `Failed`; бот пише учаснику результат (`ITrackEvents` → `TelegramTrackEvents`).
- **Представлення** (D-016): після додавання кнопки «Голосове / Текст для ведучого / Без представлення», потім «Перед треком / Поверх початку». Голосове → `/media/intros/{id}-voice.ogg`; текст → Piper → `/media/intros/{id}-host.wav` (якщо TTS недоступний, текст зберігається й озвучиться пізніше). Крок діалогу «чекаю голосове / текст» — у пам'яті (`ConversationState`).
- **Команди:** `/start` (з кнопкою Mini App), `/app` (відкрити Mini App, D-030), `/help`, `/listen` (особисте посилання з токеном), `/newlink` (новий токен), `/now`, `/queue` (наступні 10 з номерами треків), `/skip`, `/my` (свої треки з кнопками видалення), `/stats` (за 7 днів і за весь час). Адмін: `/skip` одразу, `/delete <№>`, `/move <№> <місце>`, `/shuffle`; власник: `/admin`, `/unadmin` (D-018, D-019, D-026).
- **Пропуск** (D-026): поріг — половина поточних слухачів, округлення вгору, мінімум 1; голос один на учасника за відтворення; адмін пропускає одразу. Команда плеєру — `IPlayoutControl` → `LiquidsoapPlayoutControl` (`POST /skip`, D-031).

### Планувальник ефіру (всередині бота) — **[прийнято]** D-014, D-019
- Пул: базова добірка + активні треки друзів + чартові треки.
- Порядок: шафл по колу; адмін може переставити вручну. `PlaylistService` (D-031): `QueueNextAsync` бере наступний слот після курсора й створює `Play` у стані `Queued` (після останнього слота — новий шафл, який не починається з щойно зіграного треку); `StartAsync` ставить його в ефір і закриває старіші відкриті записи (той, що грав, — `Completed`, взяті, але не зіграні — `Failed`); `AdvanceAsync` = обидва кроки одразу. Новий трек — у випадкове місце серед ще не зіграних (D-029).
- Базова добірка: `BaseLibrary` синхронізує `/media/base` з БД (нові файли → треки `Base` у ротації, зниклі → `Removed`), назва й тривалість — `IAudioProbe` (ffprobe), інакше з імені файлу.
- Фонові задачі: `ArchiveWorker` щогодини переводить треки друзів старші за 14 днів в архів; `PlayoutWorker` сканує базу на старті й кожні `Playout__BaseScanMinutes` (10) хв і кожні 15 с готує репліки ведучого (`HostAnnouncements`); оновлення чартів кожні 2 дні (джерело — O-10, відкладено).

### Ефір — **[прийнято]** D-012, D-013; устрій — **[запропоновано]** D-031
- **Liquidsoap** (`deploy/liquidsoap/radio.liq`) 24/7:
  - `request.dynamic` питає бота `GET /internal/playout/next` → текстовий запит `annotate:kind="intro|track",play_id="…",title="…",artist="…"[,over_intro="…"]:/media/…` (204 — грати нічого). Liquidsoap бере наступний елемент наперед, поки грає поточний;
  - на початку кожного елемента (`on_track`) шле `POST /internal/playout/started?play=ID`; лише тоді бот ставить відтворення в ефір. Відповідь `skip` означає, що відтворення вже пропущене, і Liquidsoap його перескакує;
  - `over_intro` → голос у черзі `voice`, змішується з музикою через `smooth_add` (музика приглушується до 20 %);
  - бот недоступний → `fallback` на `/media/base` з диска, повернення до бота одразу, як він відповість; зовсім порожньо → тиша (`mksafe`);
  - керування для бота: harbor `POST /skip` на порту 8080 (лише в мережі compose);
  - MP3 128 kbps на mount `/stream`, назви треків в Icecast у UTF-8.
- **Бот** (`Playout/`): `PlayoutService.NextAsync` бере наступне відтворення й вирішує, що віддати: представлення «перед треком» або готову репліку ведучого — окремим елементом (трек — наступною відповіддю, `PlayoutState` у пам'яті), «поверх початку» — разом з треком; трек без файлу → `Failed` і наступний. `HostAnnouncements` озвучує репліки для наступних `Playout__AnnounceAhead` (5) треків без представлення в `intros/announce-{id}.wav` і прибирає їх після ефіру.
- **Icecast** (`deploy/icecast`: образ `libretime/icecast:2.5.0` + `icecast.xml` + entrypoint, що вписує пароль джерела в mount): на `/stream` діє URL auth — `listener_add` / `listener_remove` ідуть на `POST /internal/icecast/auth` бота (перевірка `?token=`, відповідь `icecast-auth-user: 1`; сесії для статистики, D-021), анонімні слухачі не пускаються.

### Синтез голосу ведучого — **[прийнято]** D-027, D-028
- Piper HTTP-сервер у контейнері `tts` (`deploy/tts/Dockerfile`), голос `uk_UA-ukrainian_tts-medium` вшитий в образ, спікер `mykyta` (D-031). Бот: `ISpeechSynthesizer` → `PiperSpeechSynthesizer` (`POST /synthesize` з `Content-Length`, WAV).
- Модель читає лише малі українські літери й базову пунктуацію, тому кожен текст спершу проходить `SpeechText.Prepare`: нижній регістр, транслітерація латиниці «на слух», числа словами, апостроф `'`.
- Ведучий завжди говорить українською з суржиком і сленгом; репліки для треків без представлення — `HostLines` (Core). Текст учасника читається як є.

### Дані — **[запропоновано]** D-003, D-025
- SQLite + EF Core, файл на volume `bot-data`. Аудіо на диску (`/media`), у БД — метадані й шляхи відносно `/media`.
- Час — UTC `DateTime`, enum-и — текстом. Міграції застосовуються під час старту, `/health` перевіряє БД.

```
Member 1─* Track 1─0..1 Intro
   │          ├─0..1 PlaylistSlot (Position, MovedBy → Member)
   │          └─* Play 1─* SkipVote *─1 Member
   └─* StreamToken 1─* ListenSession *─1 Member
```

| Сутність | Призначення | Ключові поля й обмеження |
|---|---|---|
| `Member` | учасник (D-011) | `TelegramUserId` унікальний, `LanguageCode`, `IsAdmin` (D-018) |
| `Track` | трек плейлиста | `Source` база/друг/чарт (D-014), `Origin` файл/посилання (D-017), `State` Pending → Ready / Failed → Archived / Removed, `FilePath`, `SourceUrl`, `TelegramFileId`, `ChartRank`, `AddedBy`, `AddedAt`, `ArchivedAt`, `RemovedAt`; індекс (`Source`, `State`, `AddedAt`) для архівації й оновлення чартів |
| `Intro` | представлення (D-016) | одне на трек; `Kind` голос/TTS, `Placement` (за замовчуванням `BeforeTrack`), `Text`, `FilePath` |
| `PlaylistSlot` | місце в шафлі (D-019) | ключ — `TrackId`; `Position` унікальна, крок 1024; `MovedBy`/`MovedAt` для ручної перестановки адміном |
| `Play` | історія ефіру, `/now` (D-021) | `Queued` (Liquidsoap узяв, але ще не почав, D-031), `StartedAt`, `EndedAt` (null = в черзі або в ефірі), `EndReason`, `WithIntro`, `Position` (позиція слота — курсор ротації, D-029); трек з історією не видаляється (RESTRICT) |
| `SkipVote` | голос за пропуск (D-018) | ключ (`PlayId`, `MemberId`) |
| `StreamToken` | особисте посилання на потік (D-015) | `Value` унікальне; не більше одного активного (`RevokedAt IS NULL`) на учасника |
| `ListenSession` | статистика прослуховувань (D-021) | `IcecastClientId` (для події відключення), `StartedAt`, `EndedAt` |

- Ротація: планувальник грає слоти за зростанням `Position`; курсор — `Play.Position` останнього відтворення. Після останнього слота — новий шафл з кроком 1024. Адмін переставляє трек, ставлячи йому вільну позицію між сусідами; перенумерація — лише коли проміжок закінчився.
- Архівація треку друга (14 днів) і заміна чартових треків: `State = Archived`, слот видаляється. Видалення власником чи адміном: `State = Removed`, слот видаляється, файл можна прибрати з диска.

### Mini App (веб-інтерфейс) — **[прийнято]** D-030
- Головний інтерфейс радіо, відкривається в Telegram: кнопка меню бота (`SetChatMenuButton`), кнопка під `/start`, команда `/app`. Адреса — `WebApp__Url`; якщо порожня, кнопок немає.
- **Сторінка:** `src/AbobaRadio.Server/wwwroot/app/` — `index.html`, `app.css`, `app.js` (ES-модуль, без збирання), `i18n.js` (усі тексти uk/en). Підключає `telegram-web-app.js`, бере кольори з теми Telegram, роздає Kestrel (`UseDefaultFiles` + `UseStaticFiles`, `Cache-Control: no-cache`).
- Вкладки: «Ефір» (що грає, прогрес, слухачі, кнопка «Слухати» — потік грає на сторінці, поки вона відкрита; особисте посилання для фону; пропуск; черга, для адміна — «наступним», вище / нижче, видалити, перемішати), «Додати» (файл або посилання, представлення голосом — запис через `MediaRecorder` чи файл — або текстом, місце звучання), «Мої», «Статистика» (+ адміни для власника). Ефір оновлюється опитуванням `/api/state` кожні 5 с.
- **API** (`WebApp/WebAppEndpoints.cs`, група `/api`): фільтр перевіряє `Authorization: tma <initData>` через `InitDataValidator` (HMAC-SHA256, ключ = HMAC("WebAppData", токен бота), термін `WebApp__InitDataLifetimeHours`) і викликає `MemberService.EnsureAsync`. Далі ті самі сервіси станції, що й у бота:

| Метод і шлях | Що робить |
|---|---|
| `GET /api/me` | учасник, права, особисте посилання, ліміти |
| `GET /api/state` | що грає, голоси за пропуск, слухачі, наступні 100 треків |
| `POST /api/skip` | голос / пропуск адміном (D-026) |
| `POST /api/stream-link` | нове особисте посилання |
| `GET /api/stats` | статистика за 7 днів і за весь час |
| `GET /api/tracks/mine` | мої треки (у ротації й ті, що завантажуються) |
| `POST /api/tracks/file` | multipart: `file`, `title`, `artist`; до `WebApp__MaxUploadMegabytes` (50) |
| `POST /api/tracks/link` | `{ url }`, ті самі правила хостів, що в боті |
| `DELETE /api/tracks/{id}` | видалити (автор або адмін) |
| `PUT /api/tracks/{id}/intro/text` | `{ text, placement }` → Piper |
| `PUT /api/tracks/{id}/intro/voice` | multipart: `file`, `placement`; до `WebApp__MaxVoiceMegabytes` (10); формат з імені або типу (webm, mp4, ogg, …) |
| `PUT /api/tracks/{id}/intro/placement`, `DELETE /api/tracks/{id}/intro` | змінити місце / прибрати представлення |
| `POST /api/queue/{id}/move`, `POST /api/queue/shuffle` | лише адмін (D-019) |
| `GET /api/members`, `PUT /api/members/{telegramId}/admin` | лише власник (D-026) |

- Помилки — `{ "error": "<код>" }` з HTTP-статусом; сторінка перекладає код у текст. Enum-и в JSON — рядками.

### Розгортання — **[прийнято]** D-004, D-005, D-022; образи й розкладка — **[запропоновано]** D-024, сервер — **[запропоновано]** D-032
- `docker-compose.yml`:
  - `bot`: образ з `Dockerfile` (multi-stage, збирається під архітектуру хоста, на Oracle — arm64), працює не від root; volumes `bot-data:/data` (SQLite) і `media:/media` (аудіо);
  - `icecast`: образ з `deploy/icecast` (на основі `libretime/icecast:2.5.0`), паролі з `.env`; назовні не відкритий;
  - `liquidsoap`: `savonet/liquidsoap:v2.4.7`, скрипт `deploy/liquidsoap/radio.liq`, `media` лише для читання, `BOT_URL=http://bot:8080`; бере елементи в бота, віддає MP3 128 kbps на mount `/stream`;
  - `caddy`: `caddy:2.10-alpine`, порти 80/443, HTTPS для `RADIO_DOMAIN`; назовні проксуються `/stream` (Icecast), `/app/*` і `/api/*` (бот, D-030); адмінка Icecast і внутрішні ендпоінти бота (`/health`, `/internal/*`) лишаються всередині мережі compose;
  - `bot` містить ffmpeg і yt-dlp (окремий бінарник релізу під архітектуру, версія — build arg `YT_DLP_VERSION`, оновлення = rebuild);
  - `tts`: образ з `deploy/tts/Dockerfile` (Piper, D-028), назовні не відкритий, бот звертається на `http://tts:5000`.
- Конфіг і секрети через змінні середовища та `.env` (шаблон — `.env.example`).
- Домен `radio.auranet.social` (Cloudflare DNS, без проксі), сертифікат Let's Encrypt через Caddy.
- **Сервер** (D-032): Oracle `VM.Standard.A1.Flex` 2 OCPU / 12 ГБ, Ubuntu 24.04 aarch64, диск 100 ГБ. Репозиторій склоновано в `~/abobaradio` через deploy key (лише читання), образи збираються на сервері. `.env` створює `deploy/server/init-env.sh`, оновлення — `deploy/server/update.sh` (`git pull` + `docker compose up -d --build`). Інструкція — `docs/DEPLOY.md`.

## Структура солюшена — **[запропоновано]** D-023

```
AbobaRadio.slnx
├─ src/
│  ├─ AbobaRadio.Core       доменні типи без залежностей: сутності (Domain/), опції (StorageOptions, MediaLayout), тексти бота (BotTextsCatalog, uk/en)
│  ├─ AbobaRadio.Data       EF Core + SQLite: RadioDbContext, Configurations/, Migrations/, DatabaseMigrator, AddRadioData()
│  ├─ AbobaRadio.Station    логіка станції: Members/, Tracks/ (yt-dlp, ffprobe, базова добірка, фонові воркери), Intros/ (Piper, SpeechText), Playlist/, Playout/ (Liquidsoap, репліки ведучого), Skips/, Listening/, Media/; AddRadioStation()
│  ├─ AbobaRadio.Telegram   Telegram.Bot: BotPollingService (long polling, меню команд), UpdateHandler, RadioBot (команди й діалоги), ConversationState, TelegramTrackEvents; AddRadioTelegram()
│  └─ AbobaRadio.Server     точка входу (ASP.NET Core minimal API): склеює DI, /health, /internal/icecast/auth, /internal/playout/*, Mini App (WebApp/ — API, wwwroot/app — сторінка)
├─ tests/AbobaRadio.Tests   xUnit v3 на Microsoft Testing Platform, WebApplicationFactory для Server
└─ deploy/                  конфіги сервісів compose: liquidsoap/radio.liq, icecast/ (Dockerfile, icecast.xml), caddy/Caddyfile, tts/Dockerfile; server/ — скрипти розгортання на Oracle (D-032)
```

- Залежності: `Server → Telegram → Station → Data → Core`. Кожен проєкт реєструє свої сервіси методом-розширенням `Add…()`, `Program.cs` лише їх викликає.
- Спільні налаштування збірки в `Directory.Build.props` (net10.0, nullable, попередження = помилки, аналізатори), версії пакетів — централізовано в `Directory.Packages.props`.
- Конфіг: секції з `appsettings.json` і змінних середовища, опції перевіряються на старті (`ValidateOnStart`):
  - `Telegram__BotToken`;
  - `Storage__DatabasePath`, `Storage__MediaPath`;
  - `Radio__OwnerTelegramId` (власник = перший адмін, D-026), `Radio__StreamUrl`, `Radio__FriendTrackLifetimeDays`;
  - `Downloader__YtDlpPath`, `Downloader__MaxDurationMinutes`, `Downloader__AllowedHosts__0…`;
  - `Tts__BaseUrl`, `Tts__Speaker` (за замовчуванням `mykyta`), `Tts__MaxTextLength`;
  - `Playout__LiquidsoapUrl`, `Playout__MediaRoot` (шлях медіа в Liquidsoap), `Playout__AnnounceAhead`, `Playout__BaseScanMinutes`, `Playout__FfprobePath` (D-031);
  - `WebApp__Url`, `WebApp__InitDataLifetimeHours`, `WebApp__MaxUploadMegabytes`, `WebApp__MaxVoiceMegabytes` (D-030).
- Порядок старту: `StorageInitializer` створює теку БД і `/media/{base,friends,intros}`, потім `DatabaseMigrator` застосовує міграції, потім фонові воркери станції (зокрема перше сканування базової добірки) й polling бота.
- Тексти бота: усі в `BotTextsCatalog`; мова `uk*` → українська, решта → англійська **[запропоновано]**.
- `/health` перевіряє, що процес живий і БД відповідає (`AddDbContextCheck`).
- Міграції: `dotnet-ef` — локальний інструмент (`dotnet-tools.json`); `RadioDbContextDesignTimeFactory` дає змогу створювати міграції без токена бота. Згенеровані файли в `Migrations/` позначені в `.editorconfig` як generated code.
