# Універсальний план аналізу вебпроєкту

## Призначення

Цей документ є методикою для агента, який аналізує будь-який вебпроєкт незалежно від мови, фреймворку, бази даних і способу розгортання.

Мета аналізу:

- зрозуміти архітектуру та межі системи;
- виявити ризики безпеки, надійності й підтримуваності;
- оцінити якість коду, тестування та процесу доставки;
- сформувати доказовий звіт і пріоритетний план покращень.

Цей файл описує лише план і формат результату. Фактична перевірка проєкту за цим планом цим документом не виконується.

## Правила для агента

1. Не змінювати код, конфігурацію, базу даних, CI/CD або зовнішні сервіси під час аудиту.
2. Не виконувати команди, що можуть змінити production-дані, створити зовнішні ресурси або опублікувати результат.
3. Не виводити секрети у звіт. Значення ключів, токенів, паролів і connection strings маскувати.
4. Кожне суттєве твердження підтверджувати доказом: шляхом і рядком коду, результатом команди, тестом або URL.
5. Якщо перевірка неможлива, писати `Не перевірено` і пояснювати причину. Не замінювати відсутні докази припущеннями.
6. Розділяти:
   - факт — безпосередньо підтверджений кодом або запуском;
   - висновок — інтерпретація фактів;
   - рекомендацію — запропонована дія.
7. Не трактувати відсутність знайденого як доказ відсутності функціональності, якщо пошук був неповним.
8. Build, lint і тести можна запускати лише якщо це не змінює джерельні файли та не взаємодіє з production.

## Вхідні дані та межі

Перед початком зафіксувати:

- корінь репозиторію;
- гілку, commit або версію;
- режим перевірки:
  - `source-only` — лише код і документація;
  - `source-and-build` — код, збірка, lint і тести;
  - `full` — додатково локальний запуск, доступні staging-ендпоїнти та конфігурація розгортання;
- цільові ролі користувачів;
- типи даних, особливо персональні, фінансові, медичні або академічні;
- відомі обмеження доступу;
- дату й тривалість аналізу.

Для університетського проєкту окремо враховувати:

- персональні дані студентів і працівників;
- ролі студент, викладач, секретар, адміністратор та суперадміністратор;
- розмежування доступу між кафедрами, факультетами та сесіями;
- академічні документи, оцінки, теми робіт і журнали дій;
- вимоги законодавства та політик університету, якщо вони відомі.

## План виконання

### Крок 1. Інвентаризація системи

1. Визначити стек:
   - мова, runtime і фреймворк;
   - тип вебзастосунку: MVC, SPA, API, SSR, worker;
   - база даних, кеш, черги, файлове сховище;
   - зовнішні сервіси та провайдери автентифікації.
2. Знайти entry points:
   - запуск застосунку;
   - маршрути, controllers, endpoints;
   - background jobs і scheduled tasks;
   - міграції та seed-логіку.
3. Побудувати карту компонентів:
   - UI;
   - application/use-case layer;
   - domain/business logic;
   - persistence;
   - infrastructure;
   - зовнішні інтеграції.
4. Зафіксувати потоки критичних даних:
   - login/logout;
   - створення й зміна основної сутності;
   - завантаження файлів;
   - надсилання email;
   - адміністративні операції.

### Крок 2. Аналіз і збір доказів

Перевірити критерії нижче. Для кожного критерію записати:

- статус: `Pass`, `Partial`, `Fail`, `Not verified`, `Not applicable`;
- оцінку від 0 до 5;
- доказ;
- вплив;
- рекомендацію;
- приблизну складність виправлення.

### Крок 3. Валідація та звіт

1. Перевірити, що findings не дублюються.
2. Підтвердити критичні й високі ризики другим доказом, якщо це можливо.
3. Відокремити security findings від загальних code-quality findings.
4. Побудувати підсумкову оцінку з урахуванням ваг.
5. Сформувати пріоритетний roadmap:
   - `P0` — негайно;
   - `P1` — до наступного релізу;
   - `P2` — планове покращення;
   - `P3` — бажане покращення.
6. Вказати обмеження аудиту та питання для ручної перевірки.

## Критерії оцінювання

### 1. Архітектура та дизайн — 15%

Перевірити:

- зрозумілі межі модулів і відповідальностей;
- напрямок залежностей між шарами;
- відсутність бізнес-логіки в UI, controllers або persistence;
- зв’язність і рівень coupling;
- узгодженість доменної моделі та use cases;
- єдиний підхід до валідації, помилок і транзакцій;
- явні контракти між модулями та зовнішніми інтеграціями;
- відсутність дублювання паралельних сервісів для тієї самої логіки;
- можливість замінити інфраструктурні залежності в тестах;
- готовність архітектури до розширення без каскадних змін.

Окремо описати:

- фактичну архітектуру;
- відхилення від заявленої архітектури;
- найбільш небезпечні циклічні залежності;
- компоненти, які є single point of failure.

### 2. Безпека — 20%

Перевірити:

#### Автентифікація та сесії

- безпечне зберігання cookie/session;
- `Secure`, `HttpOnly`, `SameSite`, термін дії та rotation;
- logout і фактичне завершення сесії;
- захист від account enumeration;
- MFA або обґрунтована причина її відсутності;
- коректна обробка зовнішнього OAuth/OIDC login;
- захист redirect URL від open redirect.

#### Авторизація

- перевірка permission на server side;
- object-level authorization для кожної сутності;
- tenant/department/session isolation;
- захист від IDOR;
- окремі права read/write/delete/admin;
- перевірка ролей не лише в UI;
- негативні тести для несанкціонованих переходів.

#### Типові вебризики

- SQL/NoSQL/LDAP/OS injection;
- XSS і небезпечний HTML;
- CSRF для mutating-запитів;
- SSRF;
- path traversal;
- небезпечне завантаження та віддача файлів;
- command injection;
- mass assignment;
- insecure deserialization;
- rate limiting і brute-force protection;
- CORS, security headers і HTTPS.

#### Секрети та дані

- секрети в git, config, logs, traces і помилках;
- connection strings та API keys;
- правильне використання secret store/environment;
- шифрування під час передачі та зберігання;
- мінімізація персональних даних;
- retention, видалення й експорт даних;
- маскування email, токенів і персональних даних у логах;
- аудит адміністративних і чутливих дій.

Для кожного security finding вказати CWE/OWASP category, якщо це можливо.

### 3. Якість коду — 15%

Перевірити:

- компіляцію та відсутність помилок lint/analyzer;
- nullable/type safety;
- обробку винятків і відсутність `catch` без логування;
- коректність async/concurrency;
- рівень дублювання;
- надмірну складність методів і класів;
- зрозумілі назви та єдиний стиль;
- відсутність dead code, TODO без власника та закоментованих блоків;
- контроль ресурсів: connections, streams, files, cancellation;
- діагностичні повідомлення без витоку даних;
- коректні HTTP status codes і validation errors.

Розрізняти blocking defect, design smell і style-only issue.

### 4. Підтримуваність — 15%

Перевірити:

- наскільки легко додати нову бізнес-дію;
- кількість місць, які треба змінити для однієї функції;
- testability і dependency injection;
- конфігурацію та розділення середовищ;
- міграції й backward compatibility;
- документацію для запуску, розгортання та відновлення;
- наявність ADR або пояснення важливих рішень;
- локалізацію та централізовані UI-тексти;
- accessibility і узгодженість UX;
- залежність від одного розробника;
- якість naming, folder structure і module boundaries.

### 5. Тестування — 10%

Перевірити:

- unit-тести доменної та application-логіки;
- integration-тести persistence та зовнішніх інтеграцій;
- functional/e2e-тести критичних user journeys;
- позитивні й негативні authorization tests;
- validation, error handling і boundary cases;
- міграції та seed сценарії;
- стабільність, ізоляцію та повторюваність тестів;
- coverage критичної логіки, а не лише загальний відсоток;
- виконання тестів у CI;
- тестування backup/restore або disaster recovery, якщо релевантно.

Високий coverage сам по собі не вважати доказом високої якості.

### 6. Дані та persistence — 8%

Перевірити:

- схему, foreign keys, unique/check constraints;
- індекси для реальних query patterns;
- транзакційні межі;
- race conditions і optimistic concurrency;
- N+1 queries і надмірне завантаження даних;
- pagination, filtering і sorting;
- безпечність міграцій;
- backup, restore та retention;
- цілісність персональних і академічних даних;
- audit trail для критичних змін.

### 7. API та UI — 5%

Перевірити:

- узгодженість routes, verbs і status codes;
- request/response contracts;
- server-side validation;
- pagination, filtering і deterministic sorting;
- повідомлення про помилки;
- keyboard navigation, labels, contrast і screen-reader support;
- responsive behavior;
- відсутність розбіжності між доступністю UI-дії та server authorization;
- CSRF і повторне надсилання mutating-запитів.

### 8. Надійність та спостережуваність — 5%

Перевірити:

- structured logs;
- correlation/request IDs;
- health/readiness checks;
- метрики й алерти;
- timeouts, retries та circuit breakers;
- idempotency для повторних операцій;
- graceful degradation зовнішніх сервісів;
- контроль фонового виконання;
- зрозумілі recovery procedures;
- відсутність залежності від ручного перезапуску.

### 9. DevOps і розгортання — 4%

Перевірити:

- відтворювану збірку;
- CI quality gates;
- розділення Development/Staging/Production;
- artifact versioning;
- database migration strategy;
- rollback і app-offline behavior;
- least privilege для deployment;
- dependency/image scanning;
- backup перед destructive migration;
- відсутність секретів у publish profiles, logs і artifacts.

### 10. Документація та governance — 3%

Перевірити:

- README із запуском з нуля;
- опис конфігурації та змінних середовища;
- таблицю ролей і доступів;
- deployment/runbook;
- threat model або security notes;
- data classification і privacy policy;
- changelog, versioning і ownership;
- ліцензії залежностей;
- відомі обмеження та технічний борг.

## Шкала оцінки

Для кожної категорії:

| Оцінка | Значення |
|---:|---|
| 0 | відсутнє або критично неприйнятне |
| 1 | працює випадково, системні ризики |
| 2 | частково реалізовано, багато суттєвих прогалин |
| 3 | прийнятний базовий рівень, є важливі покращення |
| 4 | добре реалізовано, залишилися локальні ризики |
| 5 | зрілий і системний рівень, доказово підтримується |

Для кожної оцінки додати `confidence`:

- `high` — є прямий кодовий або runtime-доказ;
- `medium` — є частковий доказ або обмежений scope;
- `low` — висновок потребує ручної перевірки.

Підсумковий бал:

```text
weighted_score = Σ(category_score / 5 × category_weight)
```

Не дозволяти високому середньому балу приховати Critical або High security finding. У звіті security gate має бути окремо:

- `PASS` — немає невирішених Critical/High;
- `CONDITIONAL` — є Medium або неперевірені важливі області;
- `FAIL` — є невирішений Critical/High або невідомий стан критичного контролю.

## Класифікація findings

| Рівень | Критерій |
|---|---|
| Critical | компрометація системи, масовий витік даних, обхід основної авторизації або незворотна втрата даних |
| High | реальний доступ до чужих даних/дій, витік секрету, істотний ризик простою або некоректних академічних даних |
| Medium | обмежений security/quality ризик, який потребує планового виправлення |
| Low | локальне покращення без значного впливу |
| Informational | спостереження, контекст або рекомендація без безпосереднього ризику |

Кожен finding має містити:

- унікальний ID, наприклад `SEC-001`;
- категорію;
- severity;
- confidence;
- назву;
- опис;
- вплив;
- докази;
- умови відтворення;
- рекомендацію;
- effort: `S`, `M`, `L`;
- залежності та порядок виправлення;
- статус: `Open`, `Accepted`, `Fixed`, `Not verified`.

## Стандартизований формат фінального репорту

Рекомендований файл:

```text
docs/reviews/YYYY-MM-DD-web-project-analysis.md
```

### 1. Заголовок і metadata

```yaml
---
title: Web Project Analysis
project: <project-name>
commit: <commit-or-version>
scope: source-only | source-and-build | full
analyst: <agent-or-team>
date: YYYY-MM-DD
security_gate: PASS | CONDITIONAL | FAIL
weighted_score: <0-100>
---
```

### 2. Executive summary

Коротко вказати:

- що це за система;
- головні сильні сторони;
- 3–5 найважливіших ризиків;
- security gate;
- рекомендовану послідовність дій.

### 3. Scope, methodology, limitations

Описати:

- що перевірялось;
- що не перевірялось;
- які команди та тести запускались;
- чи був доступ до staging/production;
- які висновки мають low confidence.

### 4. System overview

Подати:

- стек;
- component map;
- data stores;
- external integrations;
- deployment topology;
- критичні user journeys.

Для кожної схеми використовувати просту діаграму або посилання на файл, але не приховувати висновок лише в діаграмі.

### 5. Scorecard

```markdown
| Категорія | Вага | Бал 0–5 | Зважений бал | Confidence | Ключовий висновок |
|---|---:|---:|---:|---|---|
| Архітектура | 15% | — | — | — | — |
| Безпека | 20% | — | — | — | — |
| Якість коду | 15% | — | — | — | — |
| Підтримуваність | 15% | — | — | — | — |
| Тестування | 10% | — | — | — | — |
| Дані | 8% | — | — | — | — |
| API/UI | 5% | — | — | — | — |
| Надійність | 5% | — | — | — | — |
| DevOps | 4% | — | — | — | — |
| Документація | 3% | — | — | — | — |
```

### 6. Findings

Висновки сортувати за severity, потім за впливом:

```markdown
## SEC-001 — IDOR у перегляді диплома

- Category: Security / Authorization
- Severity: High
- Confidence: high
- Status: Open
- Location: `path/to/file.cs:123`
- Evidence: <конкретний код, тест або команда>
- Impact: користувач може отримати дані іншого студента.
- Reproduction: <безпечні кроки без production-записів>
- Recommendation: перевіряти object-level permission для поточного користувача.
- Effort: M
- Priority: P0
```

### 7. Recommendations for correction

Рекомендація у фінальному звіті має бути конкретною action item, а не загальною фразою на кшталт «покращити безпеку».

Для кожного finding додати:

- `Fix goal` — який ризик або дефект має бути усунуто;
- `Immediate mitigation` — тимчасове зменшення ризику до повного виправлення;
- `Root-cause fix` — зміна коду, конфігурації, схеми або процесу;
- `Prevention` — тест, lint rule, monitoring або policy, що не дозволить проблемі повернутися;
- `Acceptance criteria` — перевірювані умови завершення;
- `Verification plan` — команда, тест або сценарій після виправлення;
- `Rollback plan` — як безпечно скасувати зміну, якщо вона впливає на дані або deployment;
- `Owner`, `Effort`, `Dependencies` і `Target release`.

Рекомендований формат:

```markdown
### SEC-001 — план виправлення IDOR

- Fix goal: заборонити читання дипломів іншого студента.
- Immediate mitigation: вимкнути endpoint або обмежити його роллю до релізу.
- Root-cause fix:
  1. Додати object-level authorization перед завантаженням сутності.
  2. Перевіряти department/session boundary на server side.
  3. Не покладатися на приховування посилання в UI.
- Prevention:
  - integration tests для дозволеного і забороненого користувача;
  - regression test для іншої кафедри;
  - code-review checklist для нових resource endpoints.
- Acceptance criteria:
  - unauthorized user отримує `403` або `404` за прийнятою policy;
  - authorized user зберігає потрібний доступ;
  - усі authorization tests проходять у CI.
- Verification plan: `<test command>` + `<safe request scenario>`.
- Rollback plan: повернути попередній deployment artifact; міграція БД не потрібна.
- Owner: `<team/person>`
- Effort: M
- Dependencies: `<authorization policy>`
- Target release: `<version/date>`
```

Типи рекомендацій:

1. `Containment` — негайно обмежити експлуатацію ризику.
2. `Correction` — усунути першопричину.
3. `Hardening` — посилити захист суміжних компонентів.
4. `Regression prevention` — додати автоматичний контроль.
5. `Operational follow-up` — оновити моніторинг, документацію або runbook.

Для кожного `Critical` і `High` finding обов’язково вказати щонайменше containment, correction і verification. Якщо рекомендація не може бути виконана в межах аудиту, це треба позначити як `Not implemented`, а не як `Fixed`.

### 8. Threat model

Мінімально описати:

- assets;
- actors;
- trust boundaries;
- entry points;
- threats;
- existing controls;
- residual risk.

Для університетської системи обов’язково перевірити сценарії:

- студент читає чужу роботу;
- викладач змінює дані іншої кафедри;
- адміністратор обходить журналювання;
- повторна відправка форми створює дубль;
- зовнішня інтеграція або email-сервіс недоступні;
- завантажений файл стає вектором атаки.

### 9. Architecture and maintainability review

Описати фактичні шари, ключові залежності, hotspots і технічний борг. Не дублювати findings; посилатися на їхні ID.

### 10. Test and verification results

Таблиця:

```markdown
| Перевірка | Команда/сценарій | Результат | Обмеження |
|---|---|---|---|
| Build | `<command>` | Pass/Fail | — |
| Unit tests | `<command>` | `x/y` | — |
| Integration tests | `<command>` | Pass/Fail/Not run | — |
| Authorization checks | `<scenario>` | Pass/Fail/Not verified | — |
```

### 11. Prioritized roadmap

```markdown
| Priority | Action | Finding IDs | Outcome | Effort | Owner |
|---|---|---|---|---|---|
| P0 | — | SEC-001 | — | M | — |
| P1 | — | ARC-001, TEST-002 | — | L | — |
| P2 | — | — | — | M | — |
```

Roadmap має містити не лише назву задачі, а очікуваний результат. Для кожної задачі:

- посилання на findings;
- конкретний deliverable;
- acceptance criteria;
- спосіб перевірки;
- owner;
- effort;
- залежності;
- ризик невиконання;
- цільовий реліз або дата.

### 12. Appendix

Додати:

- список команд;
- dependency inventory;
- маршрути й ролі;
- migration/deployment notes;
- glossary;
- повний список неперевірених питань.

## Definition of Done

Аналіз вважається завершеним, якщо:

- усі десять категорій мають статус і оцінку або явний `Not verified`;
- Critical/High findings мають доказ і пріоритет;
- authorization, secrets і персональні дані перевірені окремо;
- звіт містить scope та limitations;
- кожен Critical/High finding має containment, correction, prevention і verification plan;
- рекомендації мають перевірювані acceptance criteria;
- є короткий roadmap із P0–P3;
- жоден секрет або production-ідентифікатор не потрапив у звіт;
- звіт може бути зрозумілий іншому агенту без усного пояснення.

