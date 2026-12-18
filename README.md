# AbobaRadio

Telegram-бот «радіо» для компанії друзів: спільний плейлист, треки з представленнями, як у радіоведучого.

- Рішення: [docs/DECISIONS.md](docs/DECISIONS.md)
- Прогрес: [docs/PROGRESS.md](docs/PROGRESS.md)
- Архітектура: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)
- Розгортання на сервері: [docs/DEPLOY.md](docs/DEPLOY.md)
- Інструкції для Claude: [CLAUDE.md](CLAUDE.md)

## Запуск

Потрібні .NET 10 SDK і Docker.

**Увесь ефір у Docker** (бот, Icecast, Liquidsoap, Caddy):

```sh
cp .env.example .env   # заповнити токен бота, домен і паролі Icecast
docker compose up -d --build
```

Потік: `https://<RADIO_DOMAIN>/stream`. Для локального запуску `RADIO_DOMAIN=localhost` (Caddy видасть локальний сертифікат). Базову добірку музики кладемо в `/media/base` volume `media`, наприклад: `docker compose cp ./my-music/. bot:/media/base` (у Liquidsoap цей volume лише для читання).

**Лише бот, без Docker:**

```sh
export Telegram__BotToken=<токен>
dotnet run --project src/AbobaRadio.Server
```

**Збірка й тести:** `dotnet build`, `dotnet test`.
