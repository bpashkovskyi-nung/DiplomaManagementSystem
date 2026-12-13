---
name: git-branching
description: Перевіряє й використовує поточну гілку без створення або перемикання гілок.
---

Вхід — repo, Issue N, поточна гілка, worktree і межі роботи. Прочитай `git status --short --branch`, `git branch --show-current`, `git remote get-url origin`, `git worktree list --porcelain`, `git rev-parse HEAD`, `git rev-parse --abbrev-ref --symbolic-full-name '@{u}'` та звір гілку через `git ls-remote --symref origin HEAD` і `git ls-remote origin refs/heads/BRANCH`.

Працюй тільки в уже активній гілці й наявному worktree. Не створюй, не перейменовуй і не перемикай гілки. Не додавай worktree, не використовуй stash, reset, clean чи force. Передай developer фактичну гілку, HEAD, Issue та дозволені шляхи. Незв'язані локальні зміни залишай як є. Якщо гілка відсутня на origin, від'єднана, не має очікуваного upstream або містить неоднозначні чужі зміни, поверни Blocked і не створюй віддалену гілку.

Перед записом результатів перевір, що remote відповідає очікуваному репозиторію. Поверни шлях worktree, branch, HEAD, upstream, dirty paths і status. Успіх — активна гілка та точні межі коміту підтверджені.
