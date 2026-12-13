---
name: feature-workflow
description: Оркеструє задачі від GitHub Issue через локальні перевірки та коміт у main до CI і перевіреного розгортання.
---

Вхід — запит, live або dry-run, repo і сталий key. Дотримуйся AGENTS.md. Перед кожною передачею перевір активну модель і наявність окремого нативного агента. Не вигадуй результатів. У dry-run усі переходи лише читають стан і нічого не записують.

1. Прочитай журнал, Git і пов’язані Issues. requirements визначає AC; issue-manager → github-issue знаходить або створює Issue через CLI. Зафіксуй `-IssueNumber N`. Без підтвердженого Issue робота не починається. Звір Project через CLI/API, якщо доступний.
2. git-manager → git-branching продовжує тільки в активній `main` з upstream `origin/main`. Не створюй і не перемикай гілки. Якщо відкрита інша гілка, поверни Blocked без checkout. developer → implementation і test-developer → test-writing працюють лише з дозволеними шляхами.
3. Зафіксуй дозволені шляхи та `git write-tree`. code-reviewer → code-review перевіряє AC і diff; qa → quality-gate готує локальну перевірку. Не індексуй сторонні файли. За зміни повтори review і локальну перевірку.
4. До коміту оркестратор запускає `pwsh -NoProfile -File scripts/run-local-ci.ps1`. Коміт дозволений лише після успішних Restore, Build, Format, unit та integration tests. Якщо будь-який крок падає, передай помилку developer, виправ причину та запусти всю команду повторно. commit-manager перевіряє `-Gate commit` і комітить тільки дозволені шляхи з `Refs #N` у `main`. PR і merge не створюй.
5. Після коміту code-reviewer перевіряє SHA й Issue ref. Оркестратор повторно перевіряє стан `origin/main`, проходить `-Gate push` і надсилає звичайний push без force. Після успішного push сформуй користувачу повний звіт за AGENTS.md і docs/ai-workflow.md: Issue, статус кожної ролі, SHA, push, локальні лічильники тестів/coverage і запуск CI. qa перевіряє GitHub CI для того самого commitSha; вкажи run URL, ID, статус job і фінальні підсумки. Якщо CI ще виконується, спершу звітуй In Progress, потім онови. За відсутності чи помилки CI поверни Blocked.
6. deployment розгортає лише commitSha з `main`, який пройшов CI та відповідає штатному шляху релізу. Перевір health і smoke за AC. Якщо `main` не є підтвердженою deployment-ціллю, поверни Blocked; не створюй PR чи гілку як обхід.
7. Після успішного розгортання wiki-publisher через wiki-publication вирішує, чи треба оновити інструкції або Roadmap. Потім github-issue закриває завершене Issue з посиланням на commit, а github-project синхронізує підтверджений стан. Запиши результати й перевір `-Gate done`.

Оновлюй журнал під час кожного етапу. Для повторної перевірки того самого дефекту збільшуй лічильник через `-Blocker SLUG` один раз за цикл. Після трьох невдалих циклів поверни Blocked. Для неясних зовнішніх записів спочатку перечитай GitHub. Не повторюй операцію наосліп.
