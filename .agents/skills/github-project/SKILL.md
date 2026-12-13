---
name: github-project
description: Знаходить пов’язаний GitHub Project та синхронізує поля Issue або PR під час зміни стану.
---

Для [Diploma Management System №1](https://github.com/orgs/bpashkovskyi-nung/projects/1) звір перед записом фактичні значення. Початковий стан Backlog, узгоджені критерії Ready, розробка In progress, рев’ю й очікування випуску In review, перевірений реліз із підтвердженим оновленням Wiki або обґрунтованим Not Applicable для неї — Done. Якщо немає окремої колонки для блокера, залиш останній підтверджений стан та опиши проблему в Issue. Priority — поле Issue організації (Urgent, High, Medium, Low). Для нього використовуй доступний редактор полів Issue, не змінюй схему. Size, Estimate, Start date, Target date заповнюй лише за наявності підстав.

Вхід — репозиторій, URL Issue або PR, ключ, підтверджений етап і попередні ID. Спершу прочитай пов’язані дошки (у PowerShell одинарні лапки зберігають GraphQL).
```powershell
gh api graphql -f query='query {repository(owner:"bpashkovskyi-nung",name:"DiplomaManagementSystem"){projectsV2(first:50){nodes{id number title url closed} pageInfo{hasNextPage endCursor}}}}'
gh project field-list NUMBER --owner bpashkovskyi-nung --format json
gh project item-list NUMBER --owner bpashkovskyi-nung --limit 100 --format json
```
Дочитай усі сторінки через GraphQL after/endCursor, у тому числі для items і fields. У разі кількох активних проєктів використовуй підтверджений зв’язок із задачею або вибір власника. Зістав за URL або node ID. Лише якщо запис відсутній і тип підтримується, виконай `gh project item-add NUMBER --owner bpashkovskyi-nung --url URL --format json`. Лише для власних single-select полів дошки, зокрема Status, застосуй `gh project item-edit --id ITEM --project-id PROJECT --field-id FIELD --single-select-option-id OPTION` за ID з фактичних options. Для вбудованого типу Issue використовуй наявний тип організації через Issues API. Не вигадуй пріоритетів, колонок і полів. Змінюй тільки відмінні значення. Після автоматичного закриття Issue через Closes звір статус, не залишай Done до перевірки сайту та рішення щодо Wiki.

Успіх — повторне читання підтвердило item ID, URL, поля і стан. Поверни їх оркестратору. Доведена відсутність Project або непідтримуваний тип дає Not Applicable з причиною. Якщо немає API-доступу, перевір поточну авторизовану сесію GitHub у браузері й використовуй доступні дії Project в тих самих межах. Якщо доступу все ще немає чи є неоднозначність, поверни Blocked, потрібний доступ (read:project для читання, project для запису), збережи відкладену синхронізацію. Не розширюй права. Після тайм-ауту повтори читання перед записом.
