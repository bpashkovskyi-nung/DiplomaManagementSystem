---
name: test-writing
description: Створює незалежні xUnit тести за критеріями Issue та регресійні сценарії для дефектів.
---

Вхід — номер Issue, робочий шлях, дозволені тести. Прочитай `gh issue view N --json body` або GitHub MCP, docs/test-plan.md і наявні fixtures. Виведи очікування безпосередньо з AC. Для правил, сервісів, контролерів і мапперів використовуй відповідні Domain.Tests, Application.Tests, Web.Tests у tests/DiplomaManagementSystem.*. Для EF, транзакцій, ролей та HTTP використовуй Integration.Tests із PostgreSqlFixture та WebApplicationFactory. Дотримуйся Method_Scenario_Expected. Обери позитивні, негативні, граничні випадки, винятки й регресію. Контролюй час, ізолюй дані, прибери залежності від порядку. Для браузерних сценаріїв за потреби підготуй E2E на ізольованому середовищі, обґрунтуй пропуски.

Заборонено надсилати реальні листи чи викликати зовнішні SMTP/email API в integration tests. Усі email-сценарії мають використовувати test sender/sink із фіктивними адресами. Додай або перевір assertion, що WebApplicationFactory і прямий DI-провайдер резолвлять тестовий sender та що повідомлення перехоплене; якщо production/live sender лишився активним або відсутнє підтвердження ізоляції — зупини тест до мережевого виклику.

Запусти `dotnet test PATH_TO_TEST_PROJECT -c Release --filter FullyQualifiedName~CLASS` з підготовкою БД за quality-gate. Перевір, що виконані потрібні тести й твердження виявляють дефект. Поверни AC → назва тесту, файли, результат, причини Not Applicable і прогалини. За помилки продукту передай мінімальне відтворення developer. Не змінюй очікувань для маскування дефектів.
