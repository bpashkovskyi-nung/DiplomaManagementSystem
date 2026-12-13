---
name: github-issue
description: Перевіряє або створює GitHub Issue та пов’язує його з комітами поточної гілки.
---

Вхід — запит, стабільний key, наявний номер і фактична гілка. Звір origin через `gh repo view --json nameWithOwner,defaultBranchRef`. Перевір наявний Issue через `gh issue view N --json number,url,state,title,body`. Для нової роботи переглянь відкриті й закриті Issues за ключовими словами та маркером `<!-- sdlc:KEY -->`. Не створюй дублікатів.

Для нового Issue заповни [.github/ISSUE_TEMPLATE/requirement.md](../../.github/ISSUE_TEMPLATE/requirement.md) без YAML. Включи контекст, мету, вимоги, початкові умови, дію, спостережуваний результат, винятки та маркер `<!-- sdlc:KEY -->`. Перевір доступні labels, milestones і issue types та застосуй лише доречні. Повтори пошук безпосередньо перед створенням. У dry-run не створюй записів.

Перед комітом передай номер Issue commit-manager. Кожне повідомлення коміту містить `Refs #N`, щоб GitHub зафіксував згадку Issue. Після коміту перевір `git show --format=fuller --stat SHA` і повідомлення через `gh api repos/OWNER/REPO/commits/SHA`. Підтверди точний SHA, перелік файлів і `Refs #N`, тоді передай commitSha незалежному reviewer. Не використовуй `Fixes` або `Closes`: Issue закриває github-issue через CLI лише після deployment, smoke tests і рішення щодо Wiki.

Закривай Issue через `gh issue close N --reason completed` лише після перевіреного виконання AC, зеленого CI для commitSha, валідної пари deployment/smoke та рішення Wiki. Валідна пара — обидва Completed з evidence або обидва Not Applicable з окремим evidence, яке починається `No production runtime/publish artifact impact:` і підтверджує відсутність впливу на production runtime/publish artifact. Змішана, неповна чи недоказова пара блокує закриття. Після цього перечитай Issue та Project. Project має бути синхронізовано; став Not Applicable лише за фактичної недоступності Project з evidence `Project unavailable (not permission): ...`. Відсутність прав, scope чи авторизації — Blocked. Не змінюй Issue за невідомого результату запису, доки не перевіриш поточний стан.

Поверни номер, URL, AC, межі, статус, номер і SHA пов’язаного коміту, Project та блокери.
