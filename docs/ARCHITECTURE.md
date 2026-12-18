# Архітектура AbobaRadio

Живий документ: описує, як влаштована система. Оновлюється в тому ж коміті, що й зміна, яка змінює архітектуру. Чому обрано саме так — у `DECISIONS.md` (посилання D-xxx / O-x).

**Позначки:** **[прийнято]** — є рішення D-xxx; **[запропоновано]** — пропозиція, підтвердимо на відповідному етапі.

## Загальна схема

```
Oracle Cloud Always Free, ARM VM (D-022) ─ docker compose
┌──────────────────────────────────────────────────────────────┐
│  Caddy (HTTPS, radio.auranet.social)                         │
│    ├─ /stream ──► Icecast ◄── Liquidsoap ◄── бот: «що далі?» │
│    └─ /app    ──► Mini App (статичні файли)                  │
│                                                              │
│  Бот (.NET 10) ◄──► SQLite        Аудіо: volume /media       │
└──────────────────────────────────────────────────────────────┘
      ▲ Telegram Bot API                    ▲ особисте посилання на потік
   учасники в Telegram               зовнішній плеєр (грає у фоні)
```

## Компоненти

### Бот — **[прийнято]** D-001, D-002
- C# / .NET 10, Telegram.Bot, `Microsoft.Extensions.Hosting`, DI.
- Додавання треку: аудіофайл або посилання (D-017, завантаження через yt-dlp + ffmpeg).
- Представлення: голосове або текст для ведучого, необов'язкове, перед треком або поверх початку; за замовчуванням перед треком (D-016).
- Команди: `/now` (D-021), черга, пропуск голосуванням, видалення свого треку; адмін: пропуск, видалення, перестановка (D-018, D-019).
- Видає кожному учаснику особисте посилання на потік з токеном (D-015, D-021).
- Мови: українська й англійська за налаштуваннями Telegram (D-020).
- Отримання оновлень від Telegram: long polling **[запропоновано]** (не потребує вхідного вебхука).

### Планувальник ефіру (всередині бота) — **[прийнято]** D-014, D-019
- Пул: базова добірка + активні треки друзів + чартові треки.
- Порядок: шафл по колу; адмін може переставити вручну.
- Фонові задачі: треки друзів старші за 14 днів → архів; оновлення чартів кожні 2 дні (джерело — O-10, відкладено).

### Ефір — **[прийнято]** D-012, D-013
- Liquidsoap 24/7 запитує в бота наступний елемент через внутрішній HTTP-ендпоінт **[запропоновано]**, змішує представлення з треком (приглушення музики для «поверх») і віддає потік в Icecast.
- Icecast роздає потік; доступ лише за токеном через listener authentication, події підключення/відключення йдуть у бот для статистики (D-021).
- Пропуск треку: бот дає команду Liquidsoap **[запропоновано]**.

### Синтез голосу ведучого — **[запропоновано]**
- Локальний TTS (наприклад, Piper) в окремому контейнері, щоб не платити за API. Вибір рушія — етап 4.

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
| `Play` | історія ефіру, `/now` (D-021) | `StartedAt`, `EndedAt` (null = зараз в ефірі), `EndReason`, `WithIntro`; трек з історією не видаляється (RESTRICT) |
| `SkipVote` | голос за пропуск (D-018) | ключ (`PlayId`, `MemberId`) |
| `StreamToken` | особисте посилання на потік (D-015) | `Value` унікальне; не більше одного активного (`RevokedAt IS NULL`) на учасника |
| `ListenSession` | статистика прослуховувань (D-021) | `IcecastClientId` (для події відключення), `StartedAt`, `EndedAt` |

- Ротація: планувальник грає слоти за зростанням `Position`; що грало останнім — видно з `Play`. Після останнього слота — новий шафл з кроком 1024. Адмін переставляє трек, ставлячи йому вільну позицію між сусідами; перенумерація — лише коли проміжок закінчився.
- Архівація треку друга (14 днів) і заміна чартових треків: `State = Archived`, слот видаляється. Видалення власником чи адміном: `State = Removed`, слот видаляється, файл можна прибрати з диска.

### Mini App — **[запропоновано]**
- Статична сторінка на тому ж сервері за Caddy: черга, перестановка для адміна, статистика. Відкривається кнопкою в боті. Звук грає у зовнішньому плеєрі, не в Mini App (D-012).

### Розгортання — **[прийнято]** D-004, D-005, D-022; образи й розкладка — **[запропоновано]** D-024
- `docker-compose.yml`:
  - `bot`: образ з `Dockerfile` (multi-stage, збирається під архітектуру хоста, на Oracle — arm64), працює не від root; volumes `bot-data:/data` (SQLite) і `media:/media` (аудіо);
  - `icecast`: `libretime/icecast:2.5.0`, паролі з `.env`; назовні не відкритий;
  - `liquidsoap`: `savonet/liquidsoap:v2.4.7`, скрипт `deploy/liquidsoap/radio.liq`, `media` лише для читання. Поки грає `/media/base` у шафлі (тиша, якщо порожньо) і віддає MP3 128 kbps на mount `/stream`;
  - `caddy`: `caddy:2.10-alpine`, порти 80/443, HTTPS для `RADIO_DOMAIN`; назовні проксується лише `/stream`, адмінка Icecast лишається всередині мережі compose;
  - `tts` додамо на етапі 4, коли оберемо рушій синтезу.
- Конфіг і секрети через змінні середовища та `.env` (шаблон — `.env.example`).
- Домен `radio.auranet.social` (Cloudflare DNS, без проксі), сертифікат Let's Encrypt через Caddy.

## Структура солюшена — **[запропоновано]** D-023

```
AbobaRadio.slnx
├─ src/
│  ├─ AbobaRadio.Core       доменні типи без залежностей: сутності (Domain/), опції (StorageOptions, MediaLayout), тексти бота (BotTextsCatalog, uk/en)
│  ├─ AbobaRadio.Data       EF Core + SQLite: RadioDbContext, Configurations/, Migrations/, DatabaseMigrator, AddRadioData()
│  ├─ AbobaRadio.Telegram   Telegram.Bot: TelegramOptions, BotPollingService (long polling), UpdateHandler, AddRadioTelegram()
│  └─ AbobaRadio.Server     точка входу (ASP.NET Core minimal API): склеює DI, /health, далі внутрішні ендпоінти для Liquidsoap/Icecast
├─ tests/AbobaRadio.Tests   xUnit v3 на Microsoft Testing Platform, WebApplicationFactory для Server
└─ deploy/                  конфіги сервісів compose: liquidsoap/radio.liq, caddy/Caddyfile
```

- Залежності: `Server → Data, Telegram → Core`. Кожен проєкт реєструє свої сервіси методом-розширенням `Add…()`, `Program.cs` лише їх викликає.
- Спільні налаштування збірки в `Directory.Build.props` (net10.0, nullable, попередження = помилки, аналізатори), версії пакетів — централізовано в `Directory.Packages.props`.
- Конфіг: секції `Telegram`, `Storage` з `appsettings.json` і змінних середовища (`Telegram__BotToken`, `Storage__DatabasePath`, `Storage__MediaPath`). Опції перевіряються на старті (`ValidateOnStart`): без токена бот не запуститься.
- Порядок старту: `StorageInitializer` створює теку БД і `/media/base`, потім `DatabaseMigrator` застосовує міграції, потім бот починає polling.
- Тексти бота: усі в `BotTextsCatalog`; мова `uk*` → українська, решта → англійська **[запропоновано]**.
- `/health` перевіряє, що процес живий і БД відповідає (`AddDbContextCheck`).
- Міграції: `dotnet-ef` — локальний інструмент (`dotnet-tools.json`); `RadioDbContextDesignTimeFactory` дає змогу створювати міграції без токена бота. Згенеровані файли в `Migrations/` позначені в `.editorconfig` як generated code.
