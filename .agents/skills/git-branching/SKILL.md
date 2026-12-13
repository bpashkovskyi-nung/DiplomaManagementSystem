---
name: git-branching
description: Перевіряє, що робота виконується лише в main, без створення чи перемикання гілок.
---

Вхід — repo, Issue N, гілка `main`, worktree і межі роботи. Прочитай `git status --short --branch`, `git branch --show-current`, `git remote get-url origin`, `git worktree list --porcelain`, `git rev-parse HEAD`, `git rev-parse --abbrev-ref --symbolic-full-name '@{u}'` та звір `main` через `git ls-remote --symref origin HEAD` і `git ls-remote origin refs/heads/main`.

Працюй лише коли активна гілка дорівнює `main`, upstream — `origin/main`, а `main` існує на origin. Не створюй, не перейменовуй, не перемикай гілки й не додавай worktree. Не використовуй stash, reset, clean чи force. Передай developer HEAD, Issue та дозволені шляхи. Незв'язані локальні зміни залишай як є. Якщо активна гілка не `main`, main відсутня на origin, upstream інший або є неоднозначні чужі зміни, поверни Blocked.

Перед записом результатів перевір, що remote відповідає очікуваному репозиторію. Поверни шлях worktree, branch, HEAD, upstream, dirty paths і status. Успіх — активна гілка та точні межі коміту підтверджені.
