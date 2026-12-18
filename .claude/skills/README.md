# Скіли Claude (D-010)

Скіли скопійовано з першоджерел разом з ліцензіями (`LICENSE.txt` у теці скіла). Оновлення: заново скопіювати теку скіла з потрібного коміту й оновити таблицю.

| Скіл | Джерело | Коміт | Ліцензія |
|------|---------|-------|----------|
| csharp-expert, csharp-refactoring, dotnet-breaking-changes, msbuild, setup-local-sdk | [dotnet/skills](https://github.com/dotnet/skills) `plugins/dotnet` | `fba1556` | MIT |
| dotnet-webapi | dotnet/skills `plugins/dotnet-aspnetcore` | `fba1556` | MIT |
| optimizing-ef-core-queries | dotnet/skills `plugins/dotnet-data` | `fba1556` | MIT |
| dotnet-test-runner, dotnet-testability, test-authoring, test-evidence, test-review | dotnet/skills `plugins/dotnet-test` | `fba1556` | MIT |
| analyzing-dotnet-performance | dotnet/skills `plugins/dotnet-diag` | `fba1556` | MIT |
| design-taste-frontend, taste-copywriting | [leonxlnx/taste-skill](https://github.com/leonxlnx/taste-skill) `skills/` | `bada7b7` | MIT |
| web-design-guidelines | [vercel-labs/agent-skills](https://github.com/vercel-labs/agent-skills) `skills/` | `18e8440` | MIT (README репозиторію) |
| awesome-design-md | [VoltAgent/awesome-design-md](https://github.com/VoltAgent/awesome-design-md) `design-md/*/DESIGN.md` | `f263c87` | MIT |
| playwright-cli | [microsoft/playwright-cli](https://github.com/microsoft/playwright-cli) `skills/` | `d699ce8` | Apache-2.0 |

Примітки:
- `design-taste-frontend` (тека `taste-skill` в оригіналі) перейменовано за полем `name`, щоб його Stop-хук знаходив `scripts/gate.mjs`. Стокові фото `assets/photos/img/` (~66 МБ) не скопійовано: режим `--media photo` без них не працює.
- `awesome-design-md` в оригіналі не є скілом: `SKILL.md` написано тут, а файли DESIGN.md лежать у `designs/<сайт>.md`.
- З dotnet/skills взято лише плагіни, потрібні цьому стеку (C#, ASP.NET Core, EF Core, тести, MSBuild, продуктивність). MAUI, Blazor, WinForms, міграції тестових фреймворків тощо не копіювались.
