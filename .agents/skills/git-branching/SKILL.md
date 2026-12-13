---
name: git-branching
description: Готує або відновлює робочу гілку та worktree за номером підтвердженого Issue.
---

Вхід — repo, Issue N, тип і коротка англійська назва, збережені branch/path. Прочитай `git status --short --branch`, `git remote get-url origin`, `git worktree list --porcelain`, `git fetch origin`, `git ls-remote --symref origin HEAD`. Перевір SHA віддаленої основної гілки. Переглянь `git branch -a --list "*/N-*"` (заміни N числом), збережену гілку та всі пов’язані PR, включно зі злитими.

Повторно використовуй відповідний worktree, локальну гілку або відстежуй наявну origin/BRANCH. Після merge передай керування етапу перевірки релізу. Для нової гілки вибери `feature/N-slug`, `fix/N-slug`, `refactor/N-slug`, `chore/N-slug` або `docs/N-slug`. У чистому дереві виконай `git switch --no-track -c BRANCH origin/main` з фактичною базою. За наявності сторонніх змін використовуй `git worktree add --no-track -b BRANCH PATH origin/main` в окремому шляху Codex за правилами середовища й прикріпи worktree до чату. Не перенось локальні налаштування чи зміни автоматично.

Поверни абсолютний шлях, branch, baseSha, HEAD та стан. Успіх вимагає перевірки `git -C PATH status --short --branch` і бази. За розбіжності історій, зайнятого шляху, чужих змін у цільовій гілці чи помилки fetch зупинись без reset, stash, clean або force push.
