# План змістовного покриття модульними тестами

## Мета та вихідний стан

Issue [#20](https://github.com/bpashkovskyi-nung/DiplomaManagementSystem/issues/20).
Мета — перевірити рішення, доступ і побічні ефекти у критичних сценаріях.
Вихідний звіт `artifacts/coverage/local/20261219T103931926Z-6f672d4c/separate/unit`
містить 14 946 із 16 603 рядків (90,0199%) і 3 791 із 5 946 гілок (63,7571%).
Це вихідний вимір до нового проходу.
Не змінювати фільтри покриття та поведінку застосунку заради відсотка.

## Заплановані перевірки

### 1. Доступ до відомостей про роботу

Ціль — `DepartmentDiplomaReadService.GetTimelineAsync` і `CanReadAsync`.
У тестовому проєкті Application створити окрему групу тестів сервісу.

- Для активного працівника кафедри, адміністратора цієї кафедри, суперадміністратора
  та секретаря відповідної сесії перевірити повернення даних.
- Для стороннього працівника, адміністратора іншої кафедри та секретаря іншої
  сесії очікувати null і відсутність завантаження документів та коментарів.
- Для призначеного керівника й рецензента перевірити відповідні прапорці
  завантаження. Архівна сесія або допуск вимикають обидва прапорці.
- Для відсутньої роботи перевірити null без запитів до залежних сервісів.

### 2. Перехід між етапами

Ціль — `StudentWorkflowProgressBuilder.Build`, розширити
`StudentWorkflowProgressBuilderTests`.

- Для останньої відхиленої теми перевірити підказки студента й секретаря
  про нову версію. Для очікування керівника та завідувача перевірити різні підказки.
- Після затвердження теми без рецензента перевірити поточний етап призначення;
  архівна сесія має повідомляти про недоступність нових дій.
- Для повернення на виправлення перевірити підказки обох аудиторій,
  стан поточного кроку та відображення результату спроби.
- Для завершеної рецензії й фінального допуску перевірити кількість виконаних
  кроків, 100% і повідомлення з датою та без дати.

### 3. Документи й компенсація

Ціль — `DiplomaDocumentService`, розширити
`DiplomaDocumentServiceValidationTests` або додати окрему групу сценаріїв завантаження.

- Заборонити завантаження роботи без затвердженої теми, до призначення
  рецензента у відповідній фазі та після допуску. Сховище не викликається.
- Для відсутньої чи невідповідної спроби перевірки очікувати доменну помилку
  без завантаження файла. Перевірити також непідтримуваний крок.
- Після успішного запису у фальшиве сховище змоделювати помилку збереження
  документа. Перевірити видалення завантаженого файла й передачу первинної
  помилки. Якщо видалення також не вдалося, первинна помилка зберігається.
- Для успішного запису перевірити прив’язку до спроби й відсутність компенсації.

### 4. Маршрути сповіщень

Ціль — `DiplomaStatusNotificationPublisher`, розширити
`DiplomaStatusNotificationPublisherTests`.

- Для призначення рецензента й підтвердження керівника перевірити адресатів
  за подією та відсутність повторних адресатів з однаковим ідентифікатором.
- Для відсутнього ідентифікатора або порожньої адреси перевірити пропуск
  адресата. За відсутності всіх адресатів виклику sender немає.
- Для виправлення без зазначеного кроку перевірити безпечний текст повідомлення.
  Використовувати лише тестовий sender і вигадані адреси.

### 5. Режими перегляду та меню

Цілі — `AdminPreviewModeRules` і `EmployeeRoleNavigationBuilder`.
Розширити тести Web, зокрема `AdminPreviewModeRulesTests`.

- Невідоме збережене значення режиму має давати Admin. Перевірити дозволені
  області для режиму та перегляд користувача з доступом до відповідних областей.
- Для працівника з кількома ролями перевірити групування, усунення дубля
  посилань, лічильники і активний пункт на сторінці деталей керівника.
- Невідомий ключ ролі має викликати явну помилку, щоб не приховувати помилку конфігурації.

## Межі та порядок

Виконувати пункти 1–5 послідовно або незалежними групами тестів. Перевіряти
результат і значущі виклики залежностей, використовуючи вигадані дані.
Реальні SQL-запити, транзакції, блокування, маршрути HTTP та реєстрацію
залежностей перевіряти інтеграційними тестами з ізольованою базою і test sender.
Модульні підміни не доводять коректності цих меж.

Не додавати тести лише для простих властивостей, тривіальних конструкторів
або всіх комбінацій переліків. Зміни файлової безпеки потребують окремого
аналізу й виправлення, тому їх не маскувати додатковими тестами.
Після проходу виконати повний локальний gate, записати кількість тестів,
рядкове та гілкове покриття окремо. Якщо сценарій виявить дефект застосунку,
зафіксувати його для окремого виправлення.

## Відповідність реалізованим тестам

Назви нижче відповідають методам у нових файлах тестів. Цільові запуски пройшли за звітом виконавців. Результати повного запуску наведено нижче.

| Пункт | Файл і метод | Перевірене очікування |
| --- | --- | --- |
| 1 | `DepartmentDiplomaAccessMatrixTests.GetTimelineAsync_AllowedByScopedRole_ReturnsOnlyAssignedActiveUploadActions` | Доступ за роллю та сесією, прапорці призначених осіб, блокування після допуску чи архівації. |
| 1 | `DepartmentDiplomaForeignScopeTests.GetTimelineAsync_RolesInOtherScope_DeniesWithoutLoadingDocuments` | Чужа область доступу повертає null без читання документів. |
| 2 | `StudentWorkflowTransitionTests.Build_WhenLatestTopicNeedsAction_ShowsAudienceSpecificHint` | Поточний крок та підказка для відхиленої теми або очікування завідувача. |
| 2 | `StudentWorkflowTransitionTests.Build_WhenApprovedTopicHasNoReviewerInArchivedSession_ExplainsUnavailableActions` | Призначення рецензента та попередження про архів. |
| 2 | `StudentWorkflowTransitionTests.Build_WhenFinalAdmissionHasNoDate_ExplainsDateIsUnconfirmed` | Усі кроки завершені, 100%, дата не підтверджена. |
| 3 | `StudentUploadEligibilityTests.UploadStudentWorkAsync_IneligibleState_RejectsBeforeStorage` | Відмова за відсутності затвердженої теми, рецензента або за недозволеного стану. |
| 3 | `CheckpointAuditFailureTests.UploadCheckpointDocumentAsync_AuditFails_DeletesUploadAndPreservesOriginalError` | Порядок upload, audit, delete та збереження первинної помилки навіть за збою видалення. |
| 4 | `NotificationRoutingScopeTests.Publish_CorrectionMissingResponsibleActor_DoesNotSend` | Без відповідального виконавця повідомлення не надсилається. |
| 4 | `NotificationRoutingScopeTests.Publish_SupervisorApproval_UsesHeadFromRequestedSessionAndDeduplicatesStudent` | Завідувач відповідної сесії та відсутність дубля студента. |
| 4 | `NotificationRoutingScopeTests.Publish_ReviewerAssignedWithSharedSupervisor_SendsOncePerUser` | Спільний адресат отримує одне повідомлення. |
| 4 | `NotificationRoutingScopeTests.Publish_PassedAntiPlagiarism_UsesRequestedSessionSecretaryWhenReviewerUnassigned` | Повідомлення секретарю відповідної сесії за відсутності рецензента. |
| 5 | `AdminPreviewNavigationBoundaryTests` | Безпечний режим для невідомих значень, доступні області й перевірка return URL. |
| 5 | `EmployeeRoleNavigationBoundaryTests` | Групування ролей, активний пункт, лічильники та відхилення невідомих ключів. |

Реальні транзакції, блокування та DI перевіряються на інтеграційному рівні.
Окремі тести простих властивостей і всіх комбінацій переліків не додаються,
оскільки вони повторюють реалізацію без додаткової перевірки ризику.
Відповідність підпунктів уточнено в наступній таблиці.


### Уточнення за початковими підпунктами

| Підпункт | Доказ або прогалина |
| --- | --- |
| Доступ за ролями, чужа область, прапорці | `DepartmentDiplomaAccessMatrixTests`, `DepartmentDiplomaForeignScopeTests` перевіряють ролі, область, архів і допуск. `DepartmentDiplomaReadBoundaryTests.GetTimelineAsync_MissingDiploma_DoesNotCheckPermissions` перевіряє відсутню роботу без перевірки прав. |
| Відхилена тема й очікування | `StudentWorkflowTransitionTests.Build_WhenLatestTopicNeedsAction_ShowsAudienceSpecificHint` перевіряє відхилення та PendingHead. PendingSupervisor перевіряють `SecretaryProgressHintsTests` і `SecretaryTopicProgressTests`. |
| Рецензент і архів | `StudentWorkflowTransitionTests.Build_WhenApprovedTopicHasNoReviewerInArchivedSession_ExplainsUnavailableActions` перевіряє поточний крок і підказки. |
| Повернення на виправлення | `AdmissionCorrectionHintTests.Build_AwaitingCorrection_ExplainsWhoRechecks` перевіряє підказки обох аудиторій. `StudentWorkflowTransitionTests.Build_WhenFormattingRejected_ShowsCorrectionAndRecordedReason` та `Build_WhenCorrectionPasses_ShowsSuccessfulAttemptAndAdvances` перевіряють результат, коментар і перехід. |
| Фінальний допуск і дата | `StudentWorkflowTransitionTests.Build_WhenFinalAdmissionHasNoDate_ExplainsDateIsUnconfirmed` перевіряє 100% і відсутню дату. `StudentTimelineBuilderTests.WithDefenceDate_WhenPreferenceAndConfirmationExist_AddsOrderedEvents` перевіряє події дати. `StudentWorkflowTransitionTests.Build_WhenStudentAdmitted_IncludesConfirmedDefenceDate` перевіряє дату в підказці та кроці. |
| Заборона завантаження | `StudentUploadEligibilityTests.UploadStudentWorkAsync_IneligibleState_RejectsBeforeStorage` перевіряє тему, рецензента, допуск і фазу. |
| Спроба та непідтримуваний крок | `DocumentAttemptBoundaryCoverageTests.UploadCheckpointDocument_UnsupportedStep_RejectsBeforeDependencies` і `CheckpointStorageBoundaryTests.UploadCheckpointDocumentAsync_InvalidAttempt_RejectsBeforeStorage` перевіряють відмову. |
| Компенсація та успіх | `CheckpointAuditFailureTests` перевіряє видалення і первинну помилку. `CheckpointDocumentStorageTests.UploadCheckpointDocumentAsync_PersistenceOutcome_CompensatesOnlyOnFailure` та `ReviewDocumentTransactionTests.UploadReviewDocumentAsync_ValidStep_LinksPassingAttemptAndSavesVersion` перевіряють успіх і прив’язку. |
| Адресати й виправлення | `NotificationRoutingScopeTests` перевіряє область, дедуплікацію, відсутнього виконавця та секретаря. `DiplomaStatusNotificationPublisherTests.Publish_AdmissionCorrectionSubmitted_NotifiesCurrentActor` перевіряє адресата виправлення. `NotificationRoutingScopeTests.Publish_CorrectionWithoutStep_HasNoResponsibleActorAndDoesNotSend` перевіряє відсутність надсилання без кроку. Текст у цьому сценарії недосяжний через PublishAsync. `Publish_ReviewerAssignedWithMissingAndBlankEmails_SendsOnlyToValidRecipient` перевіряє пропуск адрес. |
| Режими та меню | `AdminPreviewNavigationBoundaryTests` і `EmployeeRoleNavigationBoundaryTests` перевіряють режими, області, групування, лічильники й невідомі ключі. `AreaNavigationTests.EmployeeRoleNavigation_BuildSidebar_DetailsHighlightsStudentsWithoutDuplicateRoutes` перевіряє активний пункт деталей керівника. |


Додавати дублікати вже перевірених правил заради відсотка не потрібно.

## Вимір повного локального gate

Запуск `20261219T112205247Z-8e490fdc`. Unit — 1794 passed
(Domain 194, Application 995, Web 605). Integration — 238 passed.
Для обох наборів failed/skipped — 0.

| Набір | Рядки | Гілки |
| --- | --- | --- |
| Unit | 14971/16603 | 3840/5946 |
| Integration | 13645/16603 | 3449/5946 |
| Об’єднаний | 16028/16603 | 4831/5946 |

Поріг об’єднаного рядкового покриття — 90%. Це вимір зазначеного запуску.
Після зміни документа повний gate буде повторено.
