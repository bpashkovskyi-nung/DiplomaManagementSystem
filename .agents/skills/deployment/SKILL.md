---
name: deployment
description: Розгортає конкретний перевірений commit із main через чинний CD або IIS Web Deploy та підтверджує працездатність.
---

Вхід — Issue, гілка `main`, commitSha, AC, ціль, стан попереднього релізу. Переконайся, що активна гілка і upstream — `main` та `origin/main`, потім перевір `git fetch origin main`, `git rev-parse origin/main`, `gh run list --commit COMMIT_SHA`, `gh api repos/bpashkovskyi-nung/DiplomaManagementSystem/deployments?sha=COMMIT_SHA`, environments і штатні журнали. Переконайся, що origin/main містить цей commit, CI успішний саме для нього, а паралельного релізу немає. Не перемикай гілки й не розгортай старіший commit. Якщо CD уже запущено, відстежуй його. За відсутності певності спочатку звір повторно. Перевір staging перед production, коли його передбачено.

Для ручного IIS працюй із наявного worktree, попередньо звір commitSha та індексуй лише погоджені шляхи. Візьми затверджений профіль `diploma.ksm.if.ua - Web Deploy` і належну конфігурацію середовища лише з авторизованого сховища. Вони не входять у Git. Звір IIS site, endpoint, режим backup, перелік файлів і вплив на серверні налаштування. Не публікуй локальний appsettings.json або секрети. Переконайся, що є план відновлення. Лише для підтвердженої цілі та авторизації виконай штатну публікацію через Visual Studio або наведеною командою.
```powershell
dotnet publish src/DiplomaManagementSystem.Web/DiplomaManagementSystem.Web.csproj -c Release '/p:PublishProfile=Properties/PublishProfiles/diploma.ksm.if.ua - Web Deploy.pubxml' /p:LaunchSiteAfterPublish=false
```
Вимагай exit 0 та підтвердження завершеної синхронізації IIS. Локальний publish-каталог недостатній. За 401 припини повтори, повідом про потребу перевірити передачу облікових даних та права профілю. Не запитуй пароль у чаті.

Перевір HTTPS `Invoke-RestMethod https://diploma.ksm.if.ua/healthchecks` (200, Healthy, перевірка БД), доступність головної, змінений сценарій за AC з легітимною сесією та безпечними даними. Редирект на вхід не доводить роботу захищеної сторінки. Звір commitSha за метаданими артефакту або CD, доступні журнали IIS/застосунку на нові критичні збої. Поверни URL, середовище, ID, час, докази й межі перевірки. Передай фактичний результат у Issue та Project. Після успішних smoke tests поверни оркестратору докази для перевірки Wiki. За часткового збою застосуй rollback за умовами навички. Не позначай виконаним непідтверджений реліз.

Якщо diff не змінює production runtime і не створює/змінює publish artifact (наприклад, змінено лише документацію або тести), deployment і smoke разом можуть мати статус Not Applicable. Передай окреме evidence для кожного кроку, що починається `No production runtime/publish artifact impact:` та називає перевірені шляхи/артефакти і причину відсутності впливу. Не використовуй N/A, якщо вплив неясний, є зміни застосунку чи конфігурації, або evidence неповне. Не позначай лише один із двох кроків N/A. За відсутності доказу чи змішаних статусів поверни Blocked; саме ці стани мають залишити Wiki й закриття Issue заблокованими.
