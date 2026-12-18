# План змістовного тестування

## Мета і правила

Розширюємо перевірки бізнес-правил, відмов, ізоляції та побічних ефектів. Не додаємо тести простих властивостей, DTO чи згенерованого коду заради відсотка. Перед кожним кейсом перевіряємо наявні тести. Unit перевіряють правила з підставними залежностями, integration перевіряють PostgreSQL та HTTP у тестовому середовищі.

Базове локальне покриття коміту `d252373` становить 54,24% рядків і 43,50% гілок unit, 82,19% і 58,00% integration, 92,09% і 74,89% разом. Відсотки наборів не додаються.

Позначки нижче означають заплановану перевірку залишкової гілки. Частина базових сценаріїв уже існує, тому повторно реалізуємо лише відсутні твердження та гілки.

## 1. Документи — P0

- [x] Успішне завантаження студентської роботи та створення нової версії.
- [x] Чужа робота, архівна сесія, неправильний формат і межі розміру.
- [x] Відсутня папка, помилка сховища та скасування до або під час запису.
- [x] Помилка БД після upload, компенсаційне видалення та помилка очищення зі збереженням первинного винятку.
- [x] Відгук і рецензія пов’язані з потрібною спробою; попередні версії збережені.

## 2. Секретарський процес — P0

- [x] Призначення рецензента, повторне призначення, неактивний працівник і перевищення ліміту.
- [x] Заміна керівника з причиною, заборонений стан та архівна сесія.
- [x] Примусова зміна доступного етапу, причина, заборона недоступного етапу.
- [x] Фінальний допуск із документами, відмова без відгуку або рецензії.
- [x] Власність і межі сесії; audit, save, notification у належному порядку та відсутність записів після відмови.

## 3. Студент — P1

- [x] Вибір керівника, неактивний працівник, ліміт і повторний вибір після відмови.
- [x] Подання теми після підтвердження та повторне подання після відхилення.
- [x] Заборона зміни чужої роботи й змін в архівній сесії.
- [x] Готовність до захисту з повними даними та блокування за відсутності теми чи файла.
- [x] Запит дати захисту, недопустима дата та відсутність побічних ефектів після відмови.

## 4. Керівник і завідувач — P1

- [x] Переповнення ліміту, автоматичне відхилення заявок тієї самої групи та незмінність інших груп.
- [x] Повторне підтвердження, відхилення з причиною і без неї.
- [x] Погодження й відхилення теми керівником та завідувачем, наступна версія.
- [x] Заборона дій іншої кафедри й архівної сесії.
- [x] Аудит кожної зміни, збереження та сповіщення.

## 5. Етапи допуску — P1

- [x] Зовнішній відгук, відхилення та повторна спроба зі збереженням історії.
- [x] Форматоконтроль до й після попереднього етапу.
- [x] Антиплагіат без файла та з файлом, неправильна роль для кожного етапу.
- [x] Відсутні документи, правильний наступний етап і помилка збереження без сповіщення.

## 6. Читання і звіти — P2

- [x] `DepartmentDiplomaReadService` — кафедра, фільтри, порожні результати.
- [x] `EmployeeHomeService` — ролі, pending, відсутні призначення.
- [x] `SupervisorProgressService` — власні студенти, сортування.
- [x] `DefenceDateRequestService` — запити, підтвердження, конфлікти дат.
- [x] `SecretaryDashboardService` і `DepartmentProgressReportService` — агрегати та межі сесії.
- [x] `DiplomaDetailsAssembler` — відсутні користувачі, файли й спроби.

## 7. Зовнішні залежності — P3

- [x] Google Drive — підставний HTTP-клієнт, успіх, помилки API, скасування, видалення.
- [x] SMTP — підставний transport, помилки без реальних листів.
- [x] Повторні спроби сповіщень із контрольованим часом і помилки черги.
- [x] SQL і транзакції перевіряти на PostgreSQL integration-рівні. За потреби додавати мінімальні точки підміни залежностей окремо.

## 8. Web unit — P2

- [x] `SuperAdmin.DepartmentsController` — вибір факультету, валідація, відмови.
- [x] `SupervisorController` і `Secretary.DiplomasController` — доступні дії, помилки форм і перенаправлення.
- [x] Маппери — порожні колекції, відсутні значення, статуси.
- [x] Навігація — ролі, доступні дії, pending-лічильники.

## 9. Integration — P3

- [x] Конкурентне призначення керівника на останнє місце та рецензента.
- [x] Відкат після часткового запису workflow.
- [x] Повний цикл відхилення та повторного допуску.
- [x] Ізоляція документів і дипломів між кафедрами.
- [x] HTTP-операції адміністратора з перевіркою стану PostgreSQL.
- [x] Тестовий email sender у WebApplicationFactory і прямому DI, перехоплення повідомлень без зовнішніх викликів.

## Виконання і приймання

Порядок хвиль — P0, P1, P2, P3. У кожній хвилі фіксуємо назви тестів, перевірені наслідки й залишкові прогалини. Позначаємо пункт виконаним лише після проходження відповідних тестів. Не змінюємо production-логіку заради відсотка.

Перед комітом запускаємо `pwsh -NoProfile -File scripts/run-local-ci.ps1`. Після успіху передаємо каталог результатів у `pwsh -NoProfile -File scripts/report-test-coverage.ps1 -ResultsPath <каталог>`. Зіставляємо unit та integration окремо, перевіряємо line і branch coverage та кількість passed/failed/skipped. Production-міграції й реальна пошта заборонені. Для integration дозволено лише одноразову тестову PostgreSQL.

## Матриця перевірок

Назви нижче відповідають класам тестів у `tests`. Частина сценаріїв перевіряється на рівні PostgreSQL або HTTP, коли результат залежить від запитів, транзакцій чи маршрутизації.

| Напрям | Перевірки |
| --- | --- |
| P0, документи | `StudentUploadBoundaryTests`, `DocumentReadFailureTests`, `DiplomaDocumentServiceValidationTests`, `CheckpointDocumentStorageTests`, `DocumentAttemptLinkScenarioTests`, `FinalAdmissionDocumentsScenarioTests`, `StudentDataIsolationScenarioTests`, `ArchivedSessionScenarioTests` |
| P0, секретар | `SecretaryAdmissionTests`, `SecretaryActionTransitionTests`, `SecretaryDiplomaActionBoundaryTests`, `SecretaryOverrideAdmissionStepScenarioTests`, `SecretaryOverrideAuditScenarioTests`, `ConcurrentReviewerCapacityTests` |
| P1, студент | `StudentDiplomaTransitionTests`, `StudentReadinessBoundaryTests`, `WorkflowBoundaryTests`, `StudentDataIsolationScenarioTests`, `ArchivedSessionScenarioTests`, `Feature8ProgressAndDefenceDateScenarioTests` |
| P1, керівник і завідувач | `SupervisorWorkflowTransitionTests`, `SupervisorOverflowTests`, `SupervisorRejectStudentScenarioTests`, `SupervisorTopicSubmissionScenarioTests`, `TopicApprovalScenarioTests`, `TopicRejectionScenarioTests`, `DepartmentHeadTopicRejectionScenarioTests`, `ConcurrentSupervisorCapacityTests` |
| P1, допуск | `AdmissionReviewTransitionTests`, `AdmissionCheckpointEdgeScenarioTests`, `CheckpointRejectionScenarioTests`, `FullAdmissionScenarioTests`, `FinalAdmissionDocumentsScenarioTests`, `AntiPlagiarismCheckpointEndpointTests`, `FormattingCheckpointEndpointTests` |
| P2, читання | `DepartmentReportScopeTests`, `SupervisorProgressScopeTests`, `DefenceDateReadScopeTests`, `EmployeeHomeScenarioTests`, `EmployeeHomeQueriesScenarioTests`, `Feature8ProgressAndDefenceDateScenarioTests`, `SecretaryDashboardScenarioTests`, `DiplomaDetailsAssemblerTests` |
| P2, Web | `DepartmentsControllerTests`, `SupervisorControllerTests`, `DiplomasSessionBoundaryTests`, `WorkflowAndDocumentMapperTests`, `SecretaryDiplomaDetailsMapperTests`, `EmployeeAndAdminMapperTests`, `AreaNavigationTests`, `AppNavigationTests` |
| P3, зовнішні залежності | `GoogleDriveHttpTests`, `GoogleDriveFailureTests`, `SmtpEmailSenderGuardTests`, `DiplomaStatusNotificationWorkerTests` |
| P3, PostgreSQL і HTTP | `ConcurrentSupervisorCapacityTests`, `ConcurrentReviewerCapacityTests`, `DiplomaTransactionScenarioTests`, `CheckpointRejectionScenarioTests`, `AdminDataIsolationEndpointTests`, `StudentDataIsolationScenarioTests`, `EmailSenderIsolationTests`, `StudentWorkVersionScenarioTests` |

Перевірки конкурентних призначень запускають дві операції в окремих scopes і перевіряють кінцевий стан PostgreSQL. Стартовий бар’єр збільшує перекриття операцій, але не гарантує відтворення кожного можливого порядку виконання.
