---
name: github-project
description: На прямий запит користувача знаходить пов’язаний GitHub Project та синхронізує Issue.
---

Ця навичка застосовується лише коли користувач прямо попросив перевірити або синхронізувати GitHub Project. Вона не є частиною звичайного workflow та її scope не можна запитувати чи оновлювати задля звичайної задачі. За окремого запиту працюй лише з поточними правами; якщо їх бракує, поверни Blocked/Not Run, не позначай N/A та не блокуй інші етапи основної задачі.

Для [Diploma Management System №1](https://github.com/orgs/bpashkovskyi-nung/projects/1) звір перед записом фактичні значення. Початковий стан Backlog, узгоджені критерії Ready, реалізація In progress, перевірка коду та очікування CI/release In review, завершена робота з підтвердженим deployment і Wiki-рішенням Done. Якщо немає окремої колонки для блокера, залиш останній підтверджений стан та опиши проблему в Issue. Priority — поле Issue організації (Urgent, High, Medium, Low). Для нього використовуй доступний редактор полів Issue, не змінюй схему. Size, Estimate, Start date, Target date заповнюй лише за наявності підстав.

Вхід — репозиторій, URL Issue, ключ, підтверджений етап і попередні ID. Спершу прочитай пов’язані дошки (у PowerShell одинарні лапки зберігають GraphQL).
```powershell
gh api graphql -f query='query {repository(owner:"bpashkovskyi-nung",name:"DiplomaManagementSystem"){projectsV2(first:50){nodes{id number title url closed} pageInfo{hasNextPage endCursor}}}}'
gh project field-list NUMBER --owner bpashkovskyi-nung --format json
gh project item-list NUMBER --owner bpashkovskyi-nung --limit 100 --format json
```
Дочитай усі сторінки через GraphQL after/endCursor, у тому числі для items і fields. У разі кількох активних проєктів використовуй підтверджений зв’язок із задачею або вибір власника. Зістав Issue за URL або node ID. Лише якщо запис відсутній і тип підтримується, виконай `gh project item-add NUMBER --owner bpashkovskyi-nung --url ISSUE_URL --format json`. Лише для власних single-select полів дошки, зокрема Status, застосуй `gh project item-edit --id ITEM --project-id PROJECT --field-id FIELD --single-select-option-id OPTION` за ID з фактичних options. Для вбудованого типу Issue використовуй наявний тип організації через Issues API. Не вигадуй пріоритетів, колонок і полів. Змінюй тільки відмінні значення. Не виставляй Done до підтверджених CI, deployment, smoke, Issue close та рішення щодо Wiki.

Успіх — повторне читання підтвердило item ID, URL, поля і стан. Поверни їх оркестратору. Доведена відсутність Project або непідтримуваний тип дає Not Applicable з причиною. Працюй лише через `gh` CLI та GitHub API. Якщо доступу немає чи є неоднозначність, поверни Blocked/Not Run і причину, без N/A через брак прав. Не проси та не розширюй scope і не блокуй основний workflow. Не відкривай вебінтерфейс. Після тайм-ауту повтори читання перед записом.
