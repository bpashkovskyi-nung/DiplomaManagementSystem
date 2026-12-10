# Feature 2 — ліміти керівника та рецензента на групу

## Мета

У межах **навчальної групи** сесії захисту адміністратор задає для кожного викладача максимальну кількість студентів цієї групи, у яких він може бути **керівником** і **рецензентом**. На сторінці сесії ліміти редагуються матрицею викладачі × групи.

## Бізнес-правила

| # | Правило |
|---|---------|
| R1 | Ліміти задає **адмін** на сторінці сесії (`/Admin/EmployeeWorkloadLimits`) у розрізі груп |
| R2 | Ліміт керівника **не встановлено** → секретар і керівник не обмежені; студент викладача без `MaxSupervisorStudents > 0` не бачить. Ліміт рецензента **не встановлено або 0** → секретар не може призначити цього викладача |
| R3 | **Студент** бачить і може обрати лише викладачів із **заданим** лімітом керівника (`MaxSupervisorStudents > 0`) і вільним місцем **у своїй групі** |
| R4 | **Керівник** не може **підтвердити** заявку, якщо після підтвердження перевищиться ліміт групи студента |
| R5 | **Секретар** не може **призначити/змінити керівника** (override), якщо перевищиться ліміт групи |
| R6 | **Секретар** призначає рецензента лише в межах ліміту рецензента групи студента, заданого на сесії. У списку лише викладачі з вільним місцем, підпис `зараз з ліміт` |
| R7 | У підрахунок керівника входять лише `SupervisorAssignmentStatus == Confirmed` серед студентів **цієї групи** |
| R8 | У підрахунок рецензента входять усі дипломи з `ReviewerId == employee` серед студентів **цієї групи** |
| R9 | Якщо у студента немає `StudyGroupId` — перевірка ліміту блокує операцію |

## Не в scope

- Ліміти поза сесією/групою (глобальні)
- Окремий UI лімітів на сторінці групи (редагування лише матрицею на сесії)

## Модель даних

`EmployeeGroupWorkloadLimit`:

- `StudyGroupId`, `EmployeeId` (unique)
- `MaxSupervisorStudents` (int?, null = без ліміту для секретаря/керівника)
- `MaxReviewerStudents` (int?, null = без ліміту)

Міграція з `EmployeeSessionWorkloadLimit`: значення сесійного ліміту копіюються в **усі** групи цієї сесії.

## План імплементації

### Domain / Application

1. `EmployeeWorkloadLimitPolicy` — pure validation
2. `IEmployeeWorkloadLimitQueries` + `EmployeeWorkloadLimitQueries` (ключ = група)
3. `IEmployeeWorkloadLimitService` — resolve групи зі студента диплома
4. Виклики в `SupervisorWorkflowService.ConfirmStudentAsync`, `SecretaryDiplomaActionService` (override + reviewer)
5. Фільтр пулу керівників і перевірка в `StudentDiplomaService`

### Admin Web

6. `IEmployeeWorkloadLimitAdminService` + upsert по `(StudyGroupId, EmployeeId)`
7. `EmployeeWorkloadLimitsController` + матриця `Index.cshtml`

### Тести

8. `EmployeeWorkloadLimitPolicyTests` (domain)
9. `EmployeeWorkloadLimitServiceTests` / queries / admin (application)
10. Integration: confirm / student / secretary blocked at group limit

## Критерії приймання

- [x] Адмін задає ліміти на групи (матриця на сесії)
- [x] Студент не бачить / не обирає керівника без вільного ліміту у своїй групі
- [x] Керівник не підтверджує понад ліміт групи
- [x] Секретар не змінює керівника понад ліміт групи
- [x] Секретар не призначає рецензента понад ліміт групи
- [x] Тести зелені (domain, application, integration, web)
