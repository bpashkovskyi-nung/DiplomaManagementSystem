---
name: deployment
description: Розгортає конкретний перевірений merged commit через чинний CD або IIS Web Deploy та підтверджує працездатність.
---

Вхід — MERGED PR, mergeSha, AC, ціль, стан попереднього релізу. Перевір `git fetch origin`, `git rev-parse origin/main`, `gh run list --commit SHA`, `gh api repos/bpashkovskyi-nung/DiplomaManagementSystem/deployments?sha=SHA`, environments і штатні журнали. Якщо main просунулася, узгодь чергу, не відкотись на старішу версію. Переконайся в успішному CI саме mergeSha та відсутності паралельного релізу. Якщо CD уже запущено, відстежуй його. За відсутності певності спочатку звір повторно. Перевір staging перед production, коли його передбачено.

Для ручного IIS використовуй чистий окремий worktree на mergeSha, звір HEAD та відсутність сторонніх файлів. Візьми затверджений профіль `diploma.ksm.if.ua - Web Deploy` і належну конфігурацію середовища лише з авторизованого сховища. Вони не входять у Git. Звір IIS site, endpoint, режим backup, перелік файлів і вплив на серверні налаштування. Не публікуй локальний appsettings.json або секрети. Переконайся, що є план відновлення. Лише для підтвердженої цілі та авторизації виконай штатну публікацію через Visual Studio або наведеною командою.
```powershell
dotnet publish src/DiplomaManagementSystem.Web/DiplomaManagementSystem.Web.csproj -c Release '/p:PublishProfile=Properties/PublishProfiles/diploma.ksm.if.ua - Web Deploy.pubxml' /p:LaunchSiteAfterPublish=false
```
Вимагай exit 0 та підтвердження завершеної синхронізації IIS. Локальний publish-каталог недостатній. За 401 припини повтори, повідом про потребу перевірити передачу облікових даних та права профілю. Не запитуй пароль у чаті.

Перевір HTTPS `Invoke-RestMethod https://diploma.ksm.if.ua/healthchecks` (200, Healthy, перевірка БД), доступність головної, змінений сценарій за AC з легітимною сесією та безпечними даними. Редирект на вхід не доводить роботу захищеної сторінки. Звір SHA за метаданими артефакту або CD, доступні журнали IIS/застосунку на нові критичні збої. Поверни URL, середовище, ID, час, докази й межі перевірки. Передай фактичний результат у Issue та Project. Залиш In review до рішення wiki-publisher, поверни оркестратору докази для перевірки Wiki. За часткового збою застосуй rollback за умовами навички. Не позначай виконаним непідтверджений реліз.
