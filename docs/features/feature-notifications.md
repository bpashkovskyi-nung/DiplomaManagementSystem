# Feature — email-нотифікації на зміни статусів

## Мета

Після ключових змін у дипломному workflow надсилати email зацікавленим особам через SMTP (Gmail Workspace). Помилка SMTP не відкочує бізнес-дію.

## Матриця MVP

| Подія | Кому |
|-------|------|
| Студент обрав керівника | керівник |
| Керівник підтвердив / відхилив | студент |
| Студент подав або змінив тему (до погодження керівником) | керівник |
| Керівник погодив тему або подав її замість студента | студент + зав. кафедри |
| Керівник відхилив тему | студент |
| Зав. кафедри затвердив тему | студент + керівник (+ секретар ДЕК, якщо рецензента ще немає) |
| Зав. кафедри відхилив тему | студент + керівник |
| Секретар призначив рецензента | студент + рецензент + керівник |
| Секретар override керівника | студент + новий (+ старий) керівник |
| Студент «готовий до допуску» | керівник |
| Крок допуску пройдено | студент + той, хто діє далі (нормоконтроль, антиплагіат, рецензент або секретар ДЕК) |
| Крок допуску не пройдено | студент + керівник; робота виходить із черги до нової версії файлу |
| Студент завантажив виправлення | той, хто перевіряє поточний крок |
| Диплом Admitted | студент + керівник + секретар ДЕК |
| Запит дати захисту | секретар ДЕК |

## Конфіг `Mail`

```json
"Mail": {
  "Enabled": true,
  "SmtpHost": "smtp.gmail.com",
  "SmtpPort": 587,
  "Username": "almamater@nung.edu.ua",
  "Password": "",
  "FromEmail": "almamater@nung.edu.ua",
  "FromName": "Система управління випусковими роботами — ІФНТУНГ",
  "AppBaseUrl": "https://your-host",
  "BccAdmin": true,
  "BccAdminEmail": "",
  "MaxRetryAttempts": 5,
  "InitialRetryDelaySeconds": 5,
  "MaxRetryDelaySeconds": 300
}
```

- Пароль — лише через `dotnet user-secrets` / env `Mail__Password` (не в git).
- `BccAdmin=true` (за замовчуванням): кожен лист також BCC на `BccAdminEmail` або, якщо порожньо, на `Bootstrap:AdminEmail`.
- `Enabled=false` у `appsettings.json` за замовчуванням; увімкнути локально/на сервері після налаштування SMTP.
- Після бізнес-дії лист потрапляє в неблокуючу in-process queue, тому SMTP не затримує reject/confirm.
- `MaxRetryAttempts`, `InitialRetryDelaySeconds` і `MaxRetryDelaySeconds` задають exponential backoff. Після останньої невдалої спроби помилка записується в лог.

## Setup (локально)

```powershell
cd src/DiplomaManagementSystem.Web
dotnet user-secrets set "Mail:Password" "<app-password>"
dotnet user-secrets set "Mail:Enabled" "true"
dotnet user-secrets set "Mail:AppBaseUrl" "https://localhost:7xxx"
```

Рекомендовано ротувати app password, якщо він колись потрапив у чат/логи.
