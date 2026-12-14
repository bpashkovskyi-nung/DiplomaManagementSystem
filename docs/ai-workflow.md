# Робочий процес Codex

## Правила

Для запиту на реалізацію чи виправлення головний агент читає [feature-workflow](../.agents/skills/feature-workflow/SKILL.md) і проходить усі етапи автоматично. Робочий цикл починається з GitHub Issue і завершується комітом із посиланням `Refs #N` лише в `main`, його push, перевірки CI та підтвердження релізу. Агент не створює і не перемикає гілок, Pull Request чи merge. Якщо активна гілка не `main`, він повертає Blocked, не перемикаючись. Вебінтерфейс GitHub у процесі не використовують. Запитання, аудит і аналіз без реалізації не запускають цикл. У dry-run GitHub, Git, файли, середовища, CI та публікації не змінюються.

Використовуй лише `gpt-6-luna` для оркестратора й усіх спеціалізованих агентів. Перевір доступність моделі та ролі до передачі роботи; не перемикай модель автоматично. Агент читає `.codex/agents/<role>.toml` та тільки призначені навички. Передавай Issue URL і AC, key, branch, commitSha, revision, дозволені шляхи, докази та блокери. Передавати відсутні значення треба як null. Незалежне рев’ю виконується в новому контексті. Лише оркестратор оновлює журнал.

## Ролі

| Роль | Зусилля | Навички | Результат |
|---|---|---|---|
| Головний агент | high | feature-workflow | Журнал, передачі й підсумок |
| requirements | xhigh | — | AC та межі; Project перевіряє лише за прямим запитом користувача |
| issue-manager | high | github-issue | Знайдений або створений Issue через CLI |
| git-manager | medium | git-branching | `main`, upstream і дозволені шляхи |
| developer | high | implementation | Реалізація в погоджених файлах |
| test-developer | high | test-writing | Матриця AC та потрібні тести |
| code-reviewer | xhigh | code-review | Незалежний висновок для дерева або коміту |
| qa | xhigh | quality-gate | Один повний локальний gate на ревізію з логами, лічильниками й прогалинами |
| commit-manager | high | github-issue | Коміт у `main` після успішного локального gate |
| deployment | high | deployment, rollback | Підтверджений реліз або блокер; Project sync лише за прямим запитом |
| wiki-publisher | high | wiki-publication | Посилання на оновлені сторінки або рішення про пропуск |

Послідовність — requirements → issue-manager → git-manager → developer → test-developer → code-reviewer та qa → один повний локальний Restore/Build/Format/Tests/coverage gate від QA → commit-manager → перевірка commitSha і `Refs #N` → push `main` → CI → deployment і smoke або обґрунтована N/A-пара → wiki-publisher → закриття Issue. Project не входить до обов’язкового циклу; синхронізуй його лише за прямим запитом користувача та з уже наявними правами. До CI формуй `TREE_SHA` окремим тимчасовим індексом через `GIT_INDEX_FILE`, скопійованим зі стану HEAD; додавай до нього лише точні allowed paths і не змінюй реальний `.git/index`. Після успішного локального gate stage ті самі шляхи у звичайний індекс та перевір збіг `git write-tree` з перевіреним `TREE_SHA`; при розбіжності повтори review і весь gate. Якщо активна гілка не `main`, `origin/main` відсутня, є неузгоджені зміни або `main` не є ціллю релізу, поверни Blocked. Не виконуй stash, reset, clean чи force push. Кожен коміт цього циклу містить trailer `Refs #N`; не використовуй `Fixes` або `Closes`.

## Журнал і gates

Потрібні Git і PowerShell 7. Журнал спільний для worktree цього репозиторію та зберігається в `<git-common-dir>/codex-sdlc/<key>.json`; його не комітять. Для одного key має бути один автор журналу. Evidence містить лише безпечні посилання, SHA, підсумок і наступну дію.

```powershell
# Переглянути кроки без запису
pwsh -NoProfile -File scripts/workflow-state.ps1 -Key example -DryRun

# Ізольована перевірка переходів і міграції
pwsh -NoProfile -File scripts/test-workflow-state.ps1

# Обов’язкова локальна перевірка перед комітом
pwsh -NoProfile -File scripts/run-local-ci.ps1
```

Цю команду один раз для незміненої ревізії запускає QA. Оркестратор перевіряє повернені логи й точні лічильники перед Gate commit; дубльований запуск на тому самому дереві не потрібен. Після виправлення, зміни дерева або неповного/непідтвердженого evidence QA запускає повний gate повторно.

Кроки оновлюй через `-Step ID -Status STATUS -Evidence TEXT`. Для `issue-created` передай `-IssueNumber N`; для `current-branch-verified` — `-Branch BRANCH`. До CI обчислюй `TREE_SHA` через окремий тимчасовий `GIT_INDEX_FILE`, скопійований з HEAD і наповнений лише allowed paths; не змінюй реальний `.git/index`. Після успішного повного gate stage ці самі шляхи до реального індексу й звір дерево. Перед кожним повтором одного дефекту збільшуй лічильник через `-Blocker SLUG`; четверта спроба відхиляється. Статуси — Pending, In Progress, Completed, Failed, Blocked і Not Applicable. Останній завжди потребує пояснення.

| Gate | Що має бути підтверджено |
|---|---|
| develop | Issue і активна `main` |
| commit | Issue, `main`, реалізація, review і успішний локальний gate |
| push | commitSha, `Refs #N`, незалежний review точного коміту |
| deploy | push і зелений CI для того самого commitSha |
| wiki | валідна пара deployment/smoke: обидва Completed з evidence або обидва обґрунтовано Not Applicable |
| done | виконані AC, зелений CI, валідна пара deployment/smoke, рішення щодо Wiki та закрите Issue; Project не є передумовою |

Кожен Gate викликається з `-Branch main -IssueNumber N -Revision TREE_SHA`. Для push, deploy, wiki та done передавай також `-CommitSha SHA`. Кожен Gate, крім develop, вимагає актуальний `-Revision`. Для Gate commit QA передає звіт одного повного `pwsh -NoProfile -File scripts/run-local-ci.ps1`; оркестратор перевіряє логи, exit codes і лічильники, а повторний запуск на тому самому дереві не робить. Ненульовий код блокує коміт. Після виправлення/зміни дерева або неповного чи непідтвердженого evidence QA запускає повний gate повторно. Якщо змінено `scripts/workflow-state.ps1` або `scripts/test-workflow-state.ps1`, QA додатково виконує `pwsh -NoProfile -File scripts/test-workflow-state.ps1` до коміту. Після успішного CI stage ті самі allowed paths у реальний індекс і звір `git write-tree` з `TREE_SHA`; ненульовий код або розбіжність блокує коміт, а після розбіжності повтори review і весь gate. Журнал звіряє стан, але не замінює перевірок GitHub, origin, CI чи сайту. Зміна дерева скидає review, тести та похідні підтвердження; зміна commitSha скидає Issue link, незалежний review, push, CI, deployment і наступні етапи.

Deployment і smoke допускають Not Applicable тільки як пару, коли перевірений diff не впливає на production runtime або publish artifact. Для ОБОХ кроків evidence окреме та починається точним префіксом `No production runtime/publish artifact impact:` з конкретною підставою. Змішана Completed/N/A пара, Pending/Failed, порожній доказ або відсутність префікса блокує Gate wiki, Gate done, крок `wiki-updated` і закриття Issue. Wiki Not Applicable дозволено після валідної N/A-пари без deployment. Закриття Issue додатково вимагає підтвердженого зеленого `ci-passed` і рішення Wiki. Project є необов’язковим: не читай і не синхронізуй його в основному циклі та не запитуй scope. За прямого запиту користувача виконуй синхронізацію лише з поточною авторизацією; без потрібного scope познач її Blocked або Not Run без N/A і не блокуй Issue/Gate done. N/A для Project дозволено лише за доведеної фактичної недоступності, не через відсутність прав.

CI запускається на push у будь-яку гілку та на Pull Request до main/master. Агентський цикл змінює та пушить лише `main` і перевіряє CI для того самого commitSha. За недоступного або неповного CI робота лишається Blocked. Розгортай лише commitSha з `origin/main`, який пройшов CI. Якщо активна гілка не `main` або `main` не є підтвердженою deployment-ціллю, поверни Blocked без перемикання.

## Повний звіт після push

Після кожного успішного push оркестратор обов’язково надсилає користувачу звіт, щойно перевірив факт push і запуск CI. Звіт охоплює весь поточний цикл, а не лише повідомлення Git:

- **Issue:** номер, URL, назва, state, чи створено його в цьому циклі або використано наявний, і як його пов’язано з commit.
- **Агенти:** кожна роль із фактичним статусом `Completed`, `Failed`, `Blocked` або `Not Run`; короткий результат та артефакт/доказ. Окремо позначай роботу оркестратора. Не приписуй агенту етап, який він не виконував.
- **Коміт і push:** branch, повний SHA, subject, `Refs #N`, підтвердження SHA на `origin/main`, статус push.
- **Перевірки:** локально окремо Restore, Build, Format, Unit, Integration і coverage; для тестів — `passed/failed/skipped` за кожним проєктом, для coverage — виміряне line coverage і поріг. GitHub CI — окремо, із run ID/URL, статусом кожного job і підтвердженням того самого SHA.
- **Наступні етапи:** deployment, smoke, Wiki та Project зі статусом і доказом або причиною, чому етап не запускався.
- **Залишок:** блокери та наступна дія. Якщо кількість тестів не можна підтвердити з логу, напиши «не зафіксовано», а не оцінку.

Якщо CI ще виконується, надішли повний звіт із `CI: In Progress`, а після завершення — оновлений підсумок. Не чекай deployment, щоб повідомити про вже успішний push. Усі значення мають стосуватися одного `commitSha`.

## Міграція журналу

Схема v2 має 18 кроків, серед них `current-branch-verified`, `commit-created`, `issue-linked-to-commit`, `push-completed` та `issue-closed`. Кроки PR, approvals і merge вилучені з поточного циклу. Старий v1 журнал dry-run переглядається без запису. Перша звичайна операція переводить його у v2: зберігаються Issue, статус реалізації, планування тестів, час створення й лічильники блокерів; попередні PR SHA та пов’язані кроки лишаються в `legacyPullRequest`. Активну гілку, Issue number, commit link, review, push, CI, deployment, smoke та Wiki треба підтвердити в новому циклі. Синхронізацію Project підтверджуй лише якщо її прямо запитали. Dry-run і Gate не записують міграцію.

## Умовне оновлення Wiki

Після підтвердженої пари deployment/smoke агент `wiki-publisher` зіставляє commit із фактичними сценаріями, [посібником і Roadmap](https://github.com/bpashkovskyi-nung/DiplomaManagementSystem/wiki). Якщо змінилися дії, права чи назви елементів або реалізовано описану позицію Roadmap — потрібне оновлення. Для внутрішніх змін без впливу на описану поведінку поверни Not Applicable з причиною; валідна N/A-пара не вимагає розгортання. Публікуй лише потрібні сторінки українською та підтверди Wiki commitSha і URL. Закривай Issue через `gh` CLI лише після AC, зеленого CI, валідної пари та рішення щодо Wiki. Синхронізуй Project лише за прямим запитом користувача через CLI/API та тільки з уже наявними правами; якщо доступу немає, поверни Blocked/Not Run без N/A, не запитуй додатковий scope і не блокуй основний workflow. Не використовуй вебінтерфейс.

## Контекст репозиторію

- Репозиторій — [DiplomaManagementSystem](https://github.com/bpashkovskyi-nung/DiplomaManagementSystem). У шаблоні [GitHub Issue](../.github/ISSUE_TEMPLATE/requirement.md) зберігай мету, вимоги, дії, спостережувані результати, винятки й маркер задачі.
- На час аудиту 13 грудня 2026 року main мав `protected=false`, правил гілок не виявлено. Це спостереження, а не гарантія незмінності; оновлюй його через CLI/API перед діями, що залежать від налаштувань GitHub.
- Стек — .NET 11, ASP.NET Core MVC, EF Core та PostgreSQL 16. Орієнтуйся на [README](../README.md), [coding style](coding-style.md) і наближені проєктні приклади. Для integration tests потрібна одноразова PostgreSQL БД; не використовуй production-дані.
- [CI](../.github/workflows/ci.yml) містить build, format, unit та integration тести й aggregate coverage gate. Під час первинного аудиту базова гілка мала помилки Format та Integration Test + Coverage; це не є результатом перевірки поточного commitSha.
- Integration tests ніколи не надсилають реальні листи й не викликають зовнішні SMTP/API. Вони використовують тестовий sender/sink із фіктивними адресами. Перед запуском перевір його DI-реєстрацію у WebApplicationFactory і прямому провайдері; `EmailSenderIsolationTests` або рівнозначна перевірка має довести перехоплення листів і відсутність зовнішнього виклику. Якщо live sender лишився активним або безпека не підтверджена, не запускай цей сценарій.
- Сайт — [diploma.ksm.if.ua](https://diploma.ksm.if.ua), health endpoint — [/healthchecks](https://diploma.ksm.if.ua/healthchecks). Під час початкового аудиту Web Deploy повернув HTTP 401, а підтверджений deployment pipeline та окремий staging не були знайдені. Перед реальним релізом звір поточний авторизований профіль, ціль і план відновлення; не виводь секрети.
- GitHub Project №1 синхронізується лише за прямим запитом користувача. Не вимагай і не запитуй `read:project` або `project` scope для звичайного циклу; за окремого запиту використовуй лише наявні права, інакше повідом Blocked/Not Run без зміни авторизації.

## Історія початкового налаштування

Початковий аудит також перевіряв шаблон Pull Request, статус захисту default branch, конфігурацію CI та доступність Wiki. Попередня версія процесу містила гілки, PR і merge. На прохання власника процес змінено на Issue, поточну гілку, коміти з `Refs #N` і прямий push. Файл PR-шаблону може лишатися для ручних дій, але агентський цикл його не використовує.

Початковий workflow-state мав схему v1 і 17 кроків, пізніше тимчасово отримав Wiki як 18-й крок. Схема v2 замінює ті етапи на Issue-to-commit. Попередні результати dry-run, CI та review описують лише початкову конфігурацію і не є доказом для конкретного коміту.
