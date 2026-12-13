---
name: github-issue
description: Формалізує запит і знаходить або створює GitHub Issue для реалізації в цьому репозиторії.
---

Вхід — текст користувача, ключ задачі, наявний номер, посилання на код. Звір origin через `gh repo view --json nameWithOwner,defaultBranchRef`. Перевір збережений номер через `gh issue view N --json number,url,state,title,body`. Для нового запиту переглянь `gh issue list --state open --limit 100 --json number,title,body,url`, продовж пагінацію через API за потреби. Шукай також закриті Issue за ключем і змістом. Зістав роль, сценарій, очікування й межі, а не лише назву.

Заповни тіло з .github/ISSUE_TEMPLATE/requirement.md без YAML, познач припущення окремо, додай стабільний маркер `<!-- sdlc:KEY -->`. Для кожного AC вкажи початкові умови, дію та спостережуваний результат. Перевір `gh label list`, `gh api repos/bpashkovskyi-nung/DiplomaManagementSystem/milestones` і `gh api orgs/bpashkovskyi-nung/issue-types` (Task, Bug, Feature). Застосовуй лише наявні доречні значення. Повтори пошук перед записом. Використай GitHub MCP create_issue або один раз `gh issue create --title "…" --body-file FILE` з потрібними labels. Для наявного збігу збережи авторський текст, доповнюй лише узгоджені частини. Синхронізуй через github-project.

Вихід — підтверджені читанням номер, URL, AC, обсяг, обмеження, стан Project. Без однозначного збігу між кількома кандидатами, за помилки читання чи невизначеного результату запису зупини створення, звір маркер через API. Не дублюй закриту задачу після merge.
