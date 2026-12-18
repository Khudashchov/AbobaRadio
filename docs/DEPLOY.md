# Розгортання на Oracle Cloud

Покрокова інструкція: від порожнього акаунта Oracle до радіо, яке грає на `https://radio.auranet.social`. Чому саме так — D-022 і D-032 у `DECISIONS.md`. Скрипти для сервера лежать у `deploy/server/`.

Команди з `PS>` виконуються на своєму ПК у PowerShell, з `$` — на сервері після входу по SSH.

## 1. Акаунт Oracle Cloud

1. Зареєструватися на <https://signup.cloud.oracle.com>. Потрібна банківська картка для перевірки (Oracle блокує і повертає невелику суму, Always Free нічого не коштує).
2. **Home region** обирається один раз і назавжди, безкоштовні ARM-машини є лише в ньому. Близько до України: **Germany Central (Frankfurt)**, **Netherlands Northwest (Amsterdam)**, **Italy Northwest (Milan)**, **Sweden Central (Stockholm)**. Франкфурт найпопулярніший, і там найчастіше бракує вільних ARM-машин (див. крок 3), а змінити регіон потім не вийде. Тому краще обрати менш завантажений, наприклад Мілан чи Стокгольм: для радіо зайві 20–30 мс затримки непомітні.
3. Тип акаунта лишається **Free Tier**. Про перехід на Pay As You Go див. розділ «Ризики» внизу.

## 2. SSH-ключ на ПК

Якщо ключа ще немає:

```powershell
PS> ssh-keygen -t ed25519 -C "abobaradio"
PS> Get-Content $HOME\.ssh\id_ed25519.pub
```

Рядок, що починається з `ssh-ed25519`, знадобиться на наступному кроці. Файл без `.pub` — приватний ключ, його нікому не показуємо.

## 3. Віртуалка

Меню ☰ → **Compute → Instances → Create instance**.

| Поле | Значення |
|---|---|
| Name | `abobaradio` |
| Image | **Canonical Ubuntu 24.04** (звичайна, не Minimal). Oracle сам підставить збірку під ARM (aarch64) |
| Shape | **Change shape → Ampere → VM.Standard.A1.Flex**, **2 OCPU**, **12 GB** (більше вже не безкоштовно) |
| Networking | **Create new virtual cloud network** і **public subnet**, галочка **Assign a public IPv4 address** |
| Add SSH keys | **Paste public keys** → вставити рядок `ssh-ed25519 …` з кроку 2 |
| Boot volume | **Specify a custom boot volume size** → **100 GB** (безкоштовно до 200 ГБ на все разом; музика займає місце) |

**Create**. Через 1–2 хвилини стан стане **Running**, на сторінці машини видно **Public IP address**.

Якщо пише **Out of capacity / Out of host capacity**: у полі Placement спробуй інший **Availability domain** (AD-1, AD-2, AD-3) або повтори пізніше (вночі чи зранку місце звільняється частіше).

### Постійна IP-адреса (бажано)

Тимчасова адреса зникає, якщо машину видалити й створити наново. Щоб вона не змінювалась: сторінка машини → **Attached VNICs** → VNIC → **IPv4 Addresses** → ⋮ → **Edit** → **No public IP** → Update, потім знову **Edit** → **Reserved public IP** → **Create a new reserved IP**. Одна зарезервована адреса входить у безкоштовний ліміт.

## 4. Відкрити порти в Oracle

Сторінка машини → посилання на **Subnet** → **Security Lists** → **Default Security List** → **Add Ingress Rules**. Три правила, у кожному **Source CIDR** `0.0.0.0/0`:

| IP Protocol | Destination Port Range | Навіщо |
|---|---|---|
| TCP | `80` | Let's Encrypt видає сертифікат через цей порт |
| TCP | `443` | сайт, Mini App і потік |
| UDP | `443` | HTTP/3 (необов'язково, але не завадить) |

Порт 22 (SSH) там уже відкритий.

## 5. Домен у Cloudflare

Cloudflare → `auranet.social` → **DNS → Records → Add record**:

| Type | Name | IPv4 address | Proxy status |
|---|---|---|---|
| A | `radio` | публічна IP з кроку 3 | **DNS only** (сіра хмарка) |

Проксі Cloudflare вимкнений навмисно: він обриває довгі з'єднання, а потік — це одне довге з'єднання (D-022).

## 6. Підготувати сервер

Скопіювати скрипт підготовки на сервер і запустити його (замість `<IP>` — адреса сервера):

```powershell
PS> scp D:\AbobaRadio\server\setup.sh ubuntu@<IP>:~
PS> ssh ubuntu@<IP>
```

```sh
$ bash setup.sh
```

Скрипт оновлює систему, ставить Docker, вмикає автоматичні оновлення безпеки, додає swap на 2 ГБ, відкриває порти 80/443 у фаєрволі самої Ubuntu (в образах Oracle вони закриті) і створює ключ доступу до репозиторію. У кінці він друкує публічний ключ.

## 7. Доступ сервера до репозиторію

Репозиторій приватний, тому сервер читає його через **deploy key** (лише читання, лише цей репозиторій):

1. GitHub → `Khudashchov/AbobaRadio` → **Settings → Deploy keys → Add deploy key**.
2. Title: `oracle-server`, Key: рядок, який надрукував `setup.sh`. Галочку **Allow write access** не ставити.
3. На сервері вийти й зайти знову (щоб запрацювала група `docker`) і склонувати репозиторій:

```sh
$ exit
PS> ssh ubuntu@<IP>
$ git clone github-abobaradio:Khudashchov/AbobaRadio.git ~/abobaradio
$ cd ~/abobaradio
```

## 8. Секрети (.env)

```sh
$ bash deploy/server/init-env.sh
```

Скрипт питає домен (Enter = `radio.auranet.social`), токен бота (від @BotFather, під час введення не видно) і твій Telegram ID (від @userinfobot), а паролі Icecast генерує сам. Файл `.env` лишається тільки на сервері й доступний лише твоєму користувачу. Токен не треба ніде пересилати, зокрема в чат.

## 9. Перший запуск

```sh
$ bash deploy/server/update.sh
```

Перший раз збираються всі образи, разом з голосом ведучого (Piper тягне модель з huggingface.co). На 2 OCPU це займає 10–20 хвилин. Потім видно таблицю сервісів, усі мають бути `running`.

Перевірка:

1. Відкрити <https://radio.auranet.social> у браузері: має бути напис `AbobaRadio` і замочок (сертифікат Let's Encrypt).
2. У Telegram написати боту `/start`: з'явиться кнопка Mini App, а ти будеш адміном.
3. `/listen` дає особисте посилання на потік. Відкрити його в плеєрі на телефоні (VLC, браузер) і послухати.

Логи: `bash deploy/server/logs.sh` (усі сервіси) або `bash deploy/server/logs.sh bot liquidsoap`. Вихід — Ctrl+C.

## 10. Базова добірка музики

Поки друзі нічого не додали, ефір грає базову добірку з `/media/base` (D-014). Назва береться з тегів, а якщо їх немає — з імені файлу `Виконавець - Назва.mp3`.

```powershell
PS> scp -r "D:\Music\AbobaRadio" ubuntu@<IP>:~/music
```

```sh
$ bash ~/abobaradio/deploy/server/add-music.sh ~/music
```

Бот підхопить файли протягом 10 хвилин. Щоб прибрати трек з бази, файл видаляють з `/media/base` (`docker compose exec -u root bot rm "/media/base/<файл>"`).

## 11. Оновлення

Після кожного злиття в `main`:

```sh
$ bash ~/abobaradio/deploy/server/update.sh
```

Скрипт робить `git pull`, перезбирає лише змінені образи й перезапускає їх. Дані (БД, музика, сертифікати) лежать у volumes і не зникають.

## Ризики й нюанси

- **Oracle може забрати «простоюючу» машину.** Для акаунтів Free Tier Oracle вважає машину простоюючою, якщо 7 днів поспіль завантаження процесора, мережі й пам'яті нижче 20 %. Радіо тримає мережу й процесор зайнятими, поки хтось слухає, але вночі навантаження мале. Якщо машину зупинять, її можна запустити знову, дані на диску лишаються. Цілком цього позбутися можна переходом на **Pay As You Go**: правило простою на нього не діє, і нові ARM-машини там створюються легше. Плати немає, поки не виходиш за ліміти Always Free, але треба поставити бюджетне сповіщення (Billing → Budgets, наприклад на 1 $), щоб випадково не створити платний ресурс.
- **Ліміти Always Free змінюються.** У 2026 році Oracle урізав ARM з 4 OCPU / 24 ГБ до 2 OCPU / 12 ГБ, тому машина одразу створюється в новому розмірі. Якщо Oracle урізатиме далі, compose переїжджає на будь-який VPS як є (D-022).
- **Резервна копія.** Найцінніше — volume `bot-data` (SQLite: учасники, треки, статистика) і `media`. Безкоштовно доступно 5 бекапів диска: сторінка машини → **Boot volume** → **Create manual backup**.
