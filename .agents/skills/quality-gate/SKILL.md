---
name: quality-gate
description: Виконує незалежну QA-перевірку .NET, форматування, xUnit, PostgreSQL, покриття та критеріїв перед релізом.
---

Вхід — точна ревізія, шлях, Issue та матриця тестів. До коміту обов’язково виконай `pwsh -NoProfile -File scripts/run-local-ci.ps1` із кореня репозиторію. Скрипт послідовно запускає Restore, Build, Format, Unit Tests, Integration Tests і aggregate coverage threshold як у CI. Успіх — усі етапи завершилися з кодом 0. Перед integration tests переконайся, що email sender ізольований тестовою реалізацією: жодного живого SMTP/email API, мережевого виклику провайдера або реального одержувача. Перевір `EmailSenderIsolationTests` або рівнозначний доказ для WebApplicationFactory і прямого DI-провайдера. Якщо live transport активний або ізоляцію не підтверджено, зупини integration tests до зовнішнього виклику. Після будь-якого виправлення повтори повний скрипт. Перечитай .github/workflows/ci.yml, Directory.Build.props, coverlet.runsettings. Перевір доступність Docker і що DIPLOMA_INTEGRATION_PG не задана; не виводь її значення. Fixture виконує міграції та seed. За невідомого призначення тестової БД зупини integration. За замовчуванням використовуй Testcontainers postgres:16-alpine. Звіти кожного запуску ізольовані в новій директорії.

```powershell
pwsh -NoProfile -File scripts/run-local-ci.ps1
```
Запускай перелічені кроки тільки через `scripts/run-local-ci.ps1`, який зупиняється на першій помилці, запускає unit та integration tests і формує aggregate coverage з порогом 90%. Якщо змінено `scripts/workflow-state.ps1` або `scripts/test-workflow-state.ps1`, окремо запусти `pwsh -NoProfile -File scripts/test-workflow-state.ps1` до коміту. Перевір чинні security checks, NuGet audit під час restore і за потреби scripts/run-sonar-report.ps1. Для UI перевір відповідні E2E, регресії й помилки ролей на тестових даних.

Вихід — ревізія, команди, коди, TRX passed/failed/skipped окремо для наборів, coverage, AC, дефекти і неперевірені сценарії. Нуль тестів, пропущені обов’язкові сценарії, недоступна БД, помилки чи незрозумілі пропуски блокують успіх. Не вимикай перевірки. Визнач власника дефекту та після змін повтори потрібні набори. Для завершення потрібні застосовні локальні перевірки й зелений CI саме для надісланого commitSha.
