# Розробка з Codex у DiplomaManagementSystem

## Запуск

Відкрий довірений корінь цієї гілки в новій сесії Codex, перевір вибір `gpt-6-luna` і сформулюй потрібну зміну звичайною українською. [AGENTS.md](../AGENTS.md) задає маршрут за замовчуванням. Для перевірки без записів можна прямо попросити «Виконай dry-run налаштування, переліч передумови кожного етапу та нічого не змінюй». Для продовження вкажи наявний номер Issue або ключ журналу.

Процес працює в активній сесії Codex. Сам GitHub не запускає оркестратора у відповідь на події. Поки локальний коміт не включений у main, інші клони та нові worktree від main цих інструкцій не отримують. Для повсякденного використання у всіх гілках спершу потрібне окреме включення налаштувань після перевірки.

[Конфігурація](../.codex/config.toml) задає модель для основного чату, review та субагентів. Усі вісім TOML містять явну модель. Одночасно відкривай до трьох дочірніх контекстів. Користувацькі перевизначення клієнта можуть мати вищий пріоритет. У разі невідповідності зупини процес. Джерела синтаксису — [агенти Codex](https://learn.chatgpt.com/docs/agent-configuration/subagents), [схема конфігурації](https://developers.openai.com/codex/config-schema.json), [навички](https://learn.chatgpt.com/docs/build-skills) та [AGENTS.md](https://learn.chatgpt.com/docs/agent-configuration/agents-md).

| Роль | Зусилля | Навички у `.agents/skills/` | Що отримує оркестратор |
|---|---|---|---|
| Головний агент | high | feature-workflow | Журнал, передача між етапами та звіт |
| requirements | xhigh | github-issue, github-project | Специфікація, URL, критерії приймання (AC), поля |
| git-manager | medium | git-branching | Гілка, база й каталог |
| developer | high | implementation | Реалізація, файли, первинна збірка |
| test-developer | high | test-writing | Зіставлення AC з тестами, прогалини |
| code-reviewer | xhigh | code-review | Вердикт для конкретного дерева та окремий для PR |
| qa | xhigh | quality-gate | Команди, коди, TRX, покриття, регресії |
| release-manager | high | pull-request, github-project | PR, CI, схвалення, SHA злиття |
| deployment | high | deployment, rollback, github-project | Версія, підтвердження роботи сайту або блокер |

## Робочий журнал

Потрібні Git та PowerShell 7. Журнал спільний для worktree цієї копії. Файли розташовані в `<git-common-dir>/codex-sdlc/<key>.json`, їх не комітять. З іншої машини відновлюй за GitHub та фактичними записами релізів. Для одного ключа має бути один автор журналу. Використовуй той самий slug протягом усього циклу. Запис через тимчасовий файл зберігає попередній стан у разі помилки до заміни. У Evidence залишай тільки безпечні посилання, ідентифікатори, підсумок та наступну дію.

```powershell
# Побачити всі ідентифікатори й стани без запису
pwsh -NoProfile -File scripts/workflow-state.ps1 -Key bootstrap -DryRun
# Ізольована самоперевірка журналу у тимчасовому Git-репозиторії
pwsh -NoProfile -File scripts/test-workflow-state.ps1
```

Для робочого запуску передай фактичний ключ без -DryRun. Без -Step команда створить журнал, якщо він відсутній, або прочитає попередній. Параметри `-Step ID -Status STATUS -Evidence TEXT` змінюють один стан. Вказуй `-Revision TREE_SHA` з результату git write-tree після цільового індексування. Для PR звір дерево через `git rev-parse 'HEAD^{tree}'`. Окремо зберігай headSha, базу та SHA злиття у доказах. Перед кожним повтором одного дефекту збільшуй лічильник через `-Blocker SLUG`. Четверта спроба відхиляється. Стани й коди повернення не слід змінювати для обходу блокера.

| -Gate | Необхідні підтвердження на додачу до попередніх |
|---|---|
| develop | Issue та робоча гілка |
| prepare | Реалізація, тести, незалежне рев’ю, локальна QA |
| merge | PR, зв’язок з Issue, CI, фінальне рев’ю та потрібні GitHub Approval |
| deploy | Фактичне злиття в головну гілку |
| done | Deployment, перевірка сайту і синхронізація Project |

Усі перевірки, крім develop, потребують -Revision. Для merge, deploy та done обов’язкові також `-HeadSha HEAD_SHA -BaseSha BASE_SHA`. Пару з `gh pr view N --json headRefOid,baseRefOid` записуй окремим викликом без -Gate до фіксації результатів CI. Перевірка перед merge потребує актуальних SHA з GitHub. Після злиття використовуй перевірену пару на момент merge. Новий head або база скидають CI, остаточне рев’ю та схвалення, навіть коли зміст файлів не змінився. Зміна бази додатково скидає первинне рев’ю і QA.

Команда перевіряє записи локально й нічого не публікує. Журнал самостійно не визначає достовірність доказів. Перед діями звіряй їх із джерелами за відповідною навичкою. Можна обґрунтувати незастосовність окремого виду тестів, GitHub Approval або Project. Відсутність прав на наявний Project не є такою підставою.

## Аудит на 13 грудня 2026 року

- [Публічний репозиторій](https://github.com/bpashkovskyi-nung/DiplomaManagementSystem), origin через HTTPS, main на `6e773c2`. Наявні назви feature/…, англійські коміти з дієсловом. Формальної політики назв не знайдено. Для наступних змін діє git-branching. Початкове встановлення має окрему гілку без номера Issue. Раніше в репозиторії не було AGENTS.md, проєктних агентів, навичок чи GitHub-шаблонів.
- На момент читання 0 відкритих Issue, 0 відкритих PR, немає milestones. Типи Task, Bug, Feature. Labels bug, documentation, duplicate, enhancement, good first issue, help wanted, invalid, question, wontfix. Шаблони — [.github/ISSUE_TEMPLATE/requirement.md](../.github/ISSUE_TEMPLATE/requirement.md) і [.github/pull_request_template.md](../.github/pull_request_template.md).
- GitHub MCP підтвердив доступ до репозиторію, CLI авторизований через keyring. Для Projects CLI повернув INSUFFICIENT_SCOPES. Читання потребує read:project, запис — project та відповідних прав на дошку. Дозволи не змінювались. У браузері видно приватний [Project №1](https://github.com/orgs/bpashkovskyi-nung/projects/1), Status з Backlog, Ready, In progress, In review, Done, а також Sub-issues progress, Size, Estimate. До полів Issue належать Priority (Urgent, High, Medium, Low), Start date і Target date. Доступ на запис не перевірявся.
- Для main GitHub повернув protected=false, 0 rulesets і 0 активних правил гілки. Дозволені merge commit, squash, rebase. Оновлюй дані перед PR. Рішення Codex є правилами робочого процесу, без серверного захисту GitHub не примушує інших авторів їх виконувати.
- .NET 10, ASP.NET Core MVC (Admin, Employee, Secretary, Student), Application, Domain, Infrastructure, EF Core, PostgreSQL 16, Google OAuth і Drive. Для локальної розробки дивись [README](../README.md), `docker compose up -d postgres` і `dotnet run --project src/DiplomaManagementSystem.Web` тільки з ізольованими налаштуваннями. Не копіюй виробничі секрети. xUnit 2, три модульні проєкти та Integration.Tests (WebApplicationFactory і Testcontainers). Окремого браузерного набору E2E й спеціального security job не виявлено.
- [CI](../.github/workflows/ci.yml) запускається на push та PR до main/master. Команди наведено в [quality-gate](../.agents/skills/quality-gate/SKILL.md). Код перевіряють .editorconfig, Roslyn, Directory.Build.props, dotnet format, додатково доступний локальний Sonar. Coverlet і ReportGenerator перевіряють об’єднане покриття рядків від 90%. На базовому [запуску CI](https://github.com/bpashkovskyi-nung/DiplomaManagementSystem/actions/runs/48554502983) впали Format та Integration Test + Coverage, coverage пропущено. Це результат бази, а не перевірка гілки встановлення.
- У GitHub відсутні environments та записи deployments. Автоматичного CD й окремого staging не виявлено. Локально є ігнорований профіль IIS Web Deploy для [сайту](https://diploma.ksm.if.ua), попередня спроба отримала HTTP 401. Причину не підтверджено. Для релізу потрібна успішна авторизація Web Deploy. Прапорець резервування увімкнено, але доступна копія і процедура відновлення не підтверджені. У Program.cs налаштовано [/healthchecks](https://diploma.ksm.if.ua/healthchecks) з перевіркою ApplicationDbContext. Після випуску потрібна також перевірка конкретного сценарію за AC.

## Перевірка встановлення

Основну конфігурацію перевірено за офіційною JSON Schema. У восьми TOML перевірено синтаксис, імена, обов’язкові поля, модель і зусилля. Усі 11 навичок пройшли quick_validate зі skill-creator. Перевірено YAML шаблону Issue. Ізольована самоперевірка журналу пройшла 41 перевірку, зокрема відмову на четвертій спробі, скидання застарілих результатів при зміні SHA та відмову зливати зміни після невдалого CI. Для повторення перевірок журналу достатньо PowerShell 7 і Git.

Сухий прогін у Desktop виконав окремий оркестратор Luna з вісьмома окремими нативними субагентами Luna. API сесії приймав модель і зусилля, інструкції кожної ролі агент читав зі свого TOML явно. Вимоги та Git передали відсутність продуктового Issue, тому розробка й QA не переходили до реальних операцій. Реліз і розгортання зафіксували відсутність перевіреного PR, CI та злиття. Під час перевірки локальних файлів рецензент виявив дві прогалини в обліку SHA. Для них додані звірка бази PR та перевірки журналу. Автоматичне підхоплення ролей у новій сесії CLI не підтверджено.

Локальний codex-cli 0.153.0 з авторизацією через ChatGPT повернув model_not_in_accessible_catalog на запуск із gpt-6-luna. Для цього клієнта потрібен доступ до моделі. Перемикання на іншу модель не передбачено. Наявність моделі в іншому клієнті перевіряй окремо. У режимі dry-run агент аналізує навіть недоступні стадії як умовні переходи. Не трактуй такий аналіз як результат реального QA, схвалення PR чи підтвердження production.
