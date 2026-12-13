[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($PSVersionTable.PSVersion.Major -lt 7) {
    throw 'Потрібен PowerShell 7 або новіший.'
}

$sourceScript = Join-Path $PSScriptRoot 'workflow-state.ps1'
if (-not (Test-Path -LiteralPath $sourceScript -PathType Leaf)) {
    throw "Не знайдено скрипт: $sourceScript"
}

$tempParent = [IO.Path]::GetFullPath($PSScriptRoot)
$tempRoot = Join-Path $tempParent ("workflow-state-test-" + [guid]::NewGuid().ToString('N'))
$repoRoot = Join-Path $tempRoot 'repo'
$scriptsDirectory = Join-Path $repoRoot 'scripts'
$passed = 0

function Assert([bool] $Condition, [string] $Message) {
    if (-not $Condition) { throw "Самоперевірка не пройдена: $Message" }
    $script:passed++
}

function Invoke-Workflow([string[]] $Arguments, [switch] $AllowFailure) {
    $startInfo = [Diagnostics.ProcessStartInfo]::new((Get-Command pwsh).Source)
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    foreach ($argument in @('-NoLogo', '-NoProfile', '-NonInteractive', '-File', $script:copiedScript) + $Arguments) {
        [void]$startInfo.ArgumentList.Add([string]$argument)
    }
    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    [void]$process.Start()
    $stdoutTask = $process.StandardOutput.ReadToEndAsync()
    $stderrTask = $process.StandardError.ReadToEndAsync()
    $process.WaitForExit()
    $text = $stdoutTask.GetAwaiter().GetResult().Trim()
    $stderr = $stderrTask.GetAwaiter().GetResult().Trim()
    $exitCode = $process.ExitCode
    $process.Dispose()
    if (-not $AllowFailure -and $exitCode -ne 0) {
        throw "workflow-state.ps1 завершився з кодом $exitCode для аргументів [$($Arguments -join ' ') ]`n$text`n$stderr"
    }
    [pscustomobject]@{ ExitCode = $exitCode; Text = $text; Error = $stderr }
}

function Read-JsonOutput([string] $Text) {
    try { return ($Text | ConvertFrom-Json -AsHashtable -ErrorAction Stop) }
    catch { throw "Очікувався лише JSON у stdout, отримано: $Text" }
}

function Read-State([string] $Key) {
    $path = Join-Path $script:stateDirectory "$Key.json"
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Немає файлу стану: $path" }
    Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
}

function Set-Step([string] $Key, [string] $Id, [string] $State, [string] $Proof, [string[]] $Extra = @()) {
    $arguments = @('-Key', $Key, '-Step', $Id, '-Status', $State, '-Evidence', $Proof) + $Extra
    if ($Id -eq 'tests-executed') {
        $beforeStep = Read-State $Key
        if (-not $beforeStep.revision) { throw "Немає Revision до tests-executed. Аргументи: $($arguments -join ' ')" }
    }
    $result = Invoke-Workflow $arguments
    [void](Read-JsonOutput $result.Text)
    if ($Id -in @('code-review-passed', 'unit-tests-written', 'integration-tests-written', 'tests-executed', 'commit-created') -and
        -not (Read-State $Key).revision) {
        throw "Revision не зберігся після кроку $Id. Передані аргументи: $($arguments -join ' ')"
    }
}

function Initialize-PushedCiState([string] $Key, [string] $CommitSha) {
    $initialize = Invoke-Workflow @('-Key', $Key)
    [void](Read-JsonOutput $initialize.Text)
    Set-Step $Key 'issue-created' 'Completed' 'https://github.com/example/repo/issues/42' @('-IssueNumber', "$issueNumber")
    Set-Step $Key 'issue-added-to-project' 'Completed' 'Issue додано до Project у тестовому fixture'
    Set-Step $Key 'current-branch-verified' 'Completed' "Активна гілка $branch підтверджена" @('-Branch', $branch)
    Set-Step $Key 'implementation-completed' 'Completed' 'Виконані критерії Issue'
    Set-Step $Key 'code-review-passed' 'Completed' 'Зміни перевірені' @('-Revision', $revisionA)
    Set-Step $Key 'unit-tests-written' 'Not Applicable' 'Для цих змін окремі unit tests недоречні' @('-Revision', $revisionA)
    Set-Step $Key 'integration-tests-written' 'Not Applicable' 'Для цих змін окремі integration tests недоречні' @('-Revision', $revisionA)
    Set-Step $Key 'tests-executed' 'Completed' 'Локальні перевірки успішні' @('-Revision', $revisionA)
    Set-Step $Key 'commit-created' 'Completed' $CommitSha @('-Revision', $revisionA, '-CommitSha', $CommitSha)
    Set-Step $Key 'issue-linked-to-commit' 'Completed' 'commit message містить Refs #42' @('-CommitSha', $CommitSha)
    Set-Step $Key 'independent-review-completed' 'Completed' 'Перевірено точний commitSha' @('-CommitSha', $CommitSha)
    Set-Step $Key 'push-completed' 'Completed' 'Commit знайдено в origin' @('-CommitSha', $CommitSha)
    Set-Step $Key 'ci-passed' 'Completed' 'CI успішний саме для commitSha' @('-CommitSha', $CommitSha)
}

try {
    [void](New-Item -ItemType Directory -Path $scriptsDirectory -Force)
    $script:copiedScript = Join-Path $scriptsDirectory 'workflow-state.ps1'
    Copy-Item -LiteralPath $sourceScript -Destination $script:copiedScript
    & git -C $repoRoot init --quiet
    if ($LASTEXITCODE -ne 0) { throw 'Не вдалося виконати git init у тимчасовому репозиторії.' }
    $branch = [string](& git -C $repoRoot branch --show-current | Select-Object -Last 1)
    $branch = $branch.Trim()
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($branch)) { throw 'Не вдалося визначити тестову гілку.' }
    $gitDir = (& git -C $repoRoot rev-parse --git-common-dir | Select-Object -Last 1).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Не вдалося визначити git-common-dir у тимчасовому репозиторії.' }
    if (-not [IO.Path]::IsPathRooted($gitDir)) { $gitDir = Join-Path $repoRoot $gitDir }
    $script:stateDirectory = Join-Path $gitDir 'codex-sdlc'

    $key = 'current-branch-flow'
    $issueNumber = 42
    $revisionA = 'a' * 40
    $revisionB = 'b' * 40
    $commitA = 'c' * 40
    $commitB = 'd' * 40

    $dry = Invoke-Workflow @('-Key', $key, '-Step', 'tests-executed', '-Status', 'Completed', '-Evidence', 'dry-run', '-Revision', $revisionA, '-DryRun')
    $dryState = Read-JsonOutput $dry.Text
    Assert (@($dryState.steps).Count -eq 18) 'схема має містити 18 кроків'
    Assert ($dryState.schemaVersion -eq 2) 'нова схема має версію 2'
    Assert (($dryState.steps | Where-Object id -eq 'current-branch-verified').status -eq 'Pending') 'замість branch-created перевіряється активна гілка'
    Assert (($dryState.steps | Where-Object id -eq 'issue-linked-to-commit').status -eq 'Pending') 'замість PR перевіряється посилання Issue у коміті'
    Assert (@($dryState.steps | Where-Object id -in @('pull-request-created', 'merge-completed')).Count -eq 0) 'у схемі відсутні кроки PR та merge'
    Assert (-not (Test-Path -LiteralPath $script:stateDirectory)) 'dry-run не створює файл чи директорію журналу'

    $blockedStart = Invoke-Workflow @('-Key', $key, '-Gate', 'develop', '-Branch', $branch, '-IssueNumber', "$issueNumber") -AllowFailure
    Assert ($blockedStart.ExitCode -ne 0) 'розробка блокується до підтвердження Issue та гілки'
    Assert (-not (Test-Path -LiteralPath $script:stateDirectory)) 'перевірка Gate не створює журнал'

    $initial = Invoke-Workflow @('-Key', $key)
    [void](Read-JsonOutput $initial.Text)
    Assert ((Read-State $key).steps.Count -eq 18) 'звичайний запуск створює повну схему'

    $missingEvidence = Invoke-Workflow @('-Key', $key, '-Step', 'implementation-completed', '-Status', 'Completed') -AllowFailure
    Assert ($missingEvidence.ExitCode -ne 0) 'завершення без evidence відхиляється'
    Set-Step $key 'issue-created' 'Completed' 'https://github.com/example/repo/issues/42' @('-IssueNumber', "$issueNumber")
    $projectPermissionMisclassifiedOnAdd = Invoke-Workflow @('-Key', $key, '-Step', 'issue-added-to-project', '-Status', 'Not Applicable', '-Evidence', 'Project недоступний через відсутність read:project scope') -AllowFailure
    Assert ($projectPermissionMisclassifiedOnAdd.ExitCode -ne 0 -and $projectPermissionMisclassifiedOnAdd.Error -match 'Брак прав або scope — Blocked') 'відсутність дозволу не можна маскувати як Not Applicable під час додавання Issue до Project'
    Set-Step $key 'issue-added-to-project' 'Completed' 'Issue додано до Project у тестовому fixture'
    Set-Step $key 'current-branch-verified' 'Completed' "Активна гілка $branch підтверджена" @('-Branch', $branch)

    $developGate = Invoke-Workflow @('-Key', $key, '-Gate', 'develop', '-Branch', $branch, '-IssueNumber', "$issueNumber")
    Assert ((Read-JsonOutput $developGate.Text).ready -eq $true) 'Gate develop приймає Issue і поточну гілку'

    Set-Step $key 'implementation-completed' 'Completed' 'Виконані критерії Issue'
    Set-Step $key 'code-review-passed' 'Completed' 'Зміни перевірені' @('-Revision', $revisionA)
    Set-Step $key 'unit-tests-written' 'Not Applicable' 'Для цих змін окремі unit tests недоречні' @('-Revision', $revisionA)
    Set-Step $key 'integration-tests-written' 'Not Applicable' 'Для цих змін окремі integration tests недоречні' @('-Revision', $revisionA)
    Set-Step $key 'tests-executed' 'Completed' 'Перевірки workflow виконані' @('-Revision', $revisionA)

    $preCommitDeploymentNa = Invoke-Workflow @('-Key', $key, '-Step', 'deployment-completed', '-Status', 'Not Applicable', '-Evidence', 'No production runtime/publish artifact impact: pre-commit fixture') -AllowFailure
    Assert ($preCommitDeploymentNa.ExitCode -ne 0 -and $preCommitDeploymentNa.Error -match 'спершу зафіксуй перевірений commitSha') 'Deployment Not Applicable до commit відхиляється'

    $commitGateArgs = @('-Key', $key, '-Gate', 'commit', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA)
    $commitGate = Invoke-Workflow $commitGateArgs
    Assert ((Read-JsonOutput $commitGate.Text).ready -eq $true) 'Gate commit потребує завершених перевірок коду'
    $oldMergeGate = Invoke-Workflow @('-Key', $key, '-Gate', 'merge', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA) -AllowFailure
    Assert ($oldMergeGate.ExitCode -ne 0) 'старий Gate merge більше не підтримується'

    $missingCommitSha = Invoke-Workflow @('-Key', $key, '-Step', 'commit-created', '-Status', 'Completed', '-Evidence', 'commit', '-Revision', $revisionA) -AllowFailure
    Assert ($missingCommitSha.ExitCode -ne 0) 'крок commit-created вимагає commitSha'
    Set-Step $key 'commit-created' 'Completed' $commitA @('-Revision', $revisionA, '-CommitSha', $commitA)
    $badLink = Invoke-Workflow @('-Key', $key, '-Step', 'issue-linked-to-commit', '-Status', 'Completed', '-Evidence', 'commit message: update', '-CommitSha', $commitA) -AllowFailure
    Assert ($badLink.ExitCode -ne 0) 'посилання на Issue без Refs #N відхиляється'
    Set-Step $key 'issue-linked-to-commit' 'Completed' 'commit message містить Refs #42' @('-CommitSha', $commitA)
    Set-Step $key 'independent-review-completed' 'Completed' 'Перевірено точний commitSha' @('-CommitSha', $commitA)

    $pushGateArgs = @('-Key', $key, '-Gate', 'push', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA, '-CommitSha', $commitA)
    $pushGate = Invoke-Workflow $pushGateArgs
    Assert ((Read-JsonOutput $pushGate.Text).ready -eq $true) 'Gate push вимагає посилання на Issue та незалежну перевірку'
    Set-Step $key 'push-completed' 'Completed' 'Commit знайдено в наявній гілці origin' @('-CommitSha', $commitA)
    Set-Step $key 'ci-passed' 'Failed' 'Перевірочний CI fixture впав' @('-CommitSha', $commitA)
    $failedCi = Invoke-Workflow (@('-Key', $key, '-Gate', 'deploy', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA, '-CommitSha', $commitA)) -AllowFailure
    Assert ($failedCi.ExitCode -ne 0) 'невдалий CI блокує deployment'
    Set-Step $key 'ci-passed' 'Completed' 'CI успішний саме для commitSha' @('-CommitSha', $commitA)

    $deployGateArgs = @('-Key', $key, '-Gate', 'deploy', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA, '-CommitSha', $commitA)
    $deployGate = Invoke-Workflow $deployGateArgs
    Assert ((Read-JsonOutput $deployGate.Text).ready -eq $true) 'Gate deploy вимагає push та успішний CI'
    Set-Step $key 'deployment-completed' 'Completed' 'Розгорнуто commitSha' @('-CommitSha', $commitA)
    $wikiEarly = Invoke-Workflow @('-Key', $key, '-Step', 'wiki-updated', '-Status', 'Not Applicable', '-Evidence', 'fixture', '-CommitSha', $commitA) -AllowFailure
    Assert ($wikiEarly.ExitCode -ne 0) 'Wiki вимагає smoke tests'
    Set-Step $key 'smoke-tests-passed' 'Completed' 'Health та сценарій за AC перевірено' @('-CommitSha', $commitA)
    $wikiGateArgs = @('-Key', $key, '-Gate', 'wiki', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA, '-CommitSha', $commitA)
    $wikiGate = Invoke-Workflow $wikiGateArgs
    Assert ((Read-JsonOutput $wikiGate.Text).ready -eq $true) 'Gate wiki вимагає deployment і smoke tests'
    Set-Step $key 'wiki-updated' 'Not Applicable' 'Інструкції та Roadmap не змінюються' @('-CommitSha', $commitA)
    Set-Step $key 'issue-closed' 'Completed' 'AC завершені, Issue закрито' @('-CommitSha', $commitA)
    Set-Step $key 'github-project-updated' 'Not Applicable' 'Project unavailable (not permission): endpoint фактично недоступний у тестовому середовищі, підтверджено fixture.' @('-CommitSha', $commitA)
    $doneGateArgs = @('-Key', $key, '-Gate', 'done', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA, '-CommitSha', $commitA)
    $doneGate = Invoke-Workflow $doneGateArgs
    Assert ((Read-JsonOutput $doneGate.Text).ready -eq $true) 'Gate done приймає обґрунтовані Not Applicable'

    $invalidProjectKey = 'invalid-project-na'
    $invalidProjectState = Read-State $key | ConvertTo-Json -Depth 12 | ConvertFrom-Json -AsHashtable
    $invalidProjectState.key = $invalidProjectKey
    $invalidProjectStep = $invalidProjectState.steps | Where-Object id -eq 'issue-added-to-project'
    $invalidProjectStep.status = 'Not Applicable'
    $invalidProjectStep.evidence = 'Project недоступний через відсутність read:project scope'
    $invalidProjectPath = Join-Path $script:stateDirectory "$invalidProjectKey.json"
    [IO.File]::WriteAllText($invalidProjectPath, (ConvertTo-Json -InputObject $invalidProjectState -Depth 12), [Text.UTF8Encoding]::new($false))
    $doneWithPersistedInvalidProject = Invoke-Workflow @('-Key', $invalidProjectKey, '-Gate', 'done', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA, '-CommitSha', $commitA) -AllowFailure
    Assert ($doneWithPersistedInvalidProject.ExitCode -ne 0 -and $doneWithPersistedInvalidProject.Error -match 'Відсутність прав або scope має статус Blocked') 'Gate done повторно перевіряє persisted Project N/A evidence і блокує маскування відсутніх прав'

    $naKey = 'no-production-impact-release'
    Initialize-PushedCiState $naKey $commitB
    $deploymentNaNoSha = Invoke-Workflow @('-Key', $naKey, '-Step', 'deployment-completed', '-Status', 'Not Applicable', '-Evidence', 'No production runtime/publish artifact impact: fixture without commitSha') -AllowFailure
    Assert ($deploymentNaNoSha.ExitCode -ne 0 -and $deploymentNaNoSha.Error -match 'передай актуальний -CommitSha') 'Deployment Not Applicable без актуального -CommitSha відхиляється'
    $smokeNaNoSha = Invoke-Workflow @('-Key', $naKey, '-Step', 'smoke-tests-passed', '-Status', 'Not Applicable', '-Evidence', 'No production runtime/publish artifact impact: fixture without commitSha') -AllowFailure
    Assert ($smokeNaNoSha.ExitCode -ne 0 -and $smokeNaNoSha.Error -match 'передай актуальний -CommitSha') 'Smoke Not Applicable без актуального -CommitSha відхиляється'
    $wikiNaNoSha = Invoke-Workflow @('-Key', $naKey, '-Step', 'wiki-updated', '-Status', 'Not Applicable', '-Evidence', 'Wiki без змін у fixture') -AllowFailure
    Assert ($wikiNaNoSha.ExitCode -ne 0 -and $wikiNaNoSha.Error -match 'передай актуальний -CommitSha') 'Wiki Not Applicable без актуального -CommitSha відхиляється'
    $ciMissing = Invoke-Workflow @('-Key', $naKey, '-Step', 'ci-passed', '-Status', 'Pending', '-Evidence', 'Очікує CI', '-CommitSha', $commitB)
    [void](Read-JsonOutput $ciMissing.Text)
    $closeWithoutCi = Invoke-Workflow @('-Key', $naKey, '-Step', 'issue-closed', '-Status', 'Completed', '-Evidence', 'Issue закрито', '-CommitSha', $commitB) -AllowFailure
    Assert ($closeWithoutCi.ExitCode -ne 0 -and $closeWithoutCi.Error -match 'зеленого CI') 'Issue не закривається без успішного CI'
    Set-Step $naKey 'ci-passed' 'Completed' 'CI успішний саме для commitSha' @('-CommitSha', $commitB)
    $closeWithoutPair = Invoke-Workflow @('-Key', $naKey, '-Step', 'issue-closed', '-Status', 'Completed', '-Evidence', 'Issue закрито', '-CommitSha', $commitB) -AllowFailure
    Assert ($closeWithoutPair.ExitCode -ne 0 -and $closeWithoutPair.Error -match 'узгоджена пара deployment/smoke') 'Issue не закривається без валідної пари deployment/smoke'

    $deploymentNaEvidence = 'No production runtime/publish artifact impact: зміни стосуються лише workflow-state та документації; production artifact не змінюється.'
    $smokeNaEvidence = 'No production runtime/publish artifact impact: немає нового deployable artifact чи runtime для smoke перевірки.'
    Set-Step $naKey 'deployment-completed' 'Not Applicable' $deploymentNaEvidence @('-CommitSha', $commitB)
    $missingNaEvidence = Invoke-Workflow @('-Key', $naKey, '-Step', 'smoke-tests-passed', '-Status', 'Not Applicable', '-CommitSha', $commitB) -AllowFailure
    Assert ($missingNaEvidence.ExitCode -ne 0 -and $missingNaEvidence.Error -match 'потрібно вказати -Evidence') 'Not Applicable без evidence відхиляється'
    Set-Step $naKey 'smoke-tests-passed' 'Not Applicable' 'Без префікса evidence' @('-CommitSha', $commitB)
    $invalidNaPair = Invoke-Workflow @('-Key', $naKey, '-Gate', 'wiki', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA, '-CommitSha', $commitB) -AllowFailure
    Assert ($invalidNaPair.ExitCode -ne 0 -and $invalidNaPair.Error -match 'evidence кожного має починатися') 'пара N/A без потрібного evidence блокує Gate wiki'
    $wikiWithoutValidPair = Invoke-Workflow @('-Key', $naKey, '-Step', 'wiki-updated', '-Status', 'Not Applicable', '-Evidence', 'Wiki не потребує оновлення', '-CommitSha', $commitB) -AllowFailure
    Assert ($wikiWithoutValidPair.ExitCode -ne 0 -and $wikiWithoutValidPair.Error -match 'evidence кожного має починатися') 'Wiki-рішення не записується з невалідною N/A парою'
    Set-Step $naKey 'smoke-tests-passed' 'Not Applicable' $smokeNaEvidence @('-CommitSha', $commitB)
    $wikiGateNa = Invoke-Workflow @('-Key', $naKey, '-Gate', 'wiki', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA, '-CommitSha', $commitB)
    Assert ((Read-JsonOutput $wikiGateNa.Text).ready -eq $true) 'Gate wiki приймає обґрунтовану N/A пару deployment/smoke'
    $closeWithoutWiki = Invoke-Workflow @('-Key', $naKey, '-Step', 'issue-closed', '-Status', 'Completed', '-Evidence', 'Issue закрито', '-CommitSha', $commitB) -AllowFailure
    Assert ($closeWithoutWiki.ExitCode -ne 0 -and $closeWithoutWiki.Error -match 'рішення щодо Wiki') 'Issue не закривається без рішення щодо Wiki'
    Set-Step $naKey 'wiki-updated' 'Not Applicable' 'Зміни не вимагають оновлення Wiki' @('-CommitSha', $commitB)
    Set-Step $naKey 'implementation-completed' 'Pending' 'Критерії приймання ще не підтверджено'
    $closeBeforeAcceptance = Invoke-Workflow @('-Key', $naKey, '-Step', 'issue-closed', '-Status', 'Completed', '-Evidence', 'Issue закрито', '-CommitSha', $commitB) -AllowFailure
    Assert ($closeBeforeAcceptance.ExitCode -ne 0 -and $closeBeforeAcceptance.Error -match 'виконання критеріїв приймання') 'Issue не закривається, поки критерії приймання Pending'
    Set-Step $naKey 'implementation-completed' 'Completed' 'Критерії приймання Issue виконані й підтверджені'
    Set-Step $naKey 'issue-closed' 'Completed' 'AC, CI, release assessment та Wiki-рішення підтверджені; Issue закрито' @('-CommitSha', $commitB)
    $projectPermissionMisclassified = Invoke-Workflow @('-Key', $naKey, '-Step', 'github-project-updated', '-Status', 'Not Applicable', '-Evidence', 'Project недоступний через відсутність read:project scope', '-CommitSha', $commitB) -AllowFailure
    Assert ($projectPermissionMisclassified.ExitCode -ne 0 -and $projectPermissionMisclassified.Error -match 'Брак прав або scope — Blocked') 'відсутність дозволу на Project не можна класифікувати як Not Applicable'
    Set-Step $naKey 'github-project-updated' 'Blocked' 'Немає scope read:project у GitHub CLI' @('-CommitSha', $commitB)
    $doneBlockedProject = Invoke-Workflow @('-Key', $naKey, '-Gate', 'done', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA, '-CommitSha', $commitB) -AllowFailure
    Assert ($doneBlockedProject.ExitCode -ne 0 -and $doneBlockedProject.Error -match 'github-project-updated') 'Gate done залишається заблокованим, доки синхронізація Project має статус Blocked'
    Set-Step $naKey 'github-project-updated' 'Not Applicable' 'Project unavailable (not permission): Project API не доступний у цьому середовищі, підтверджено помилкою endpoint.' @('-CommitSha', $commitB)
    $doneNa = Invoke-Workflow @('-Key', $naKey, '-Gate', 'done', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA, '-CommitSha', $commitB)
    Assert ((Read-JsonOutput $doneNa.Text).ready -eq $true) 'Gate done приймає валідну N/A пару та Project N/A з фактичним evidence'

    $mixedKey = 'mixed-deployment-smoke'
    Initialize-PushedCiState $mixedKey $commitA
    Set-Step $mixedKey 'deployment-completed' 'Completed' 'Artifact розгорнуто для commitSha' @('-CommitSha', $commitA)
    Set-Step $mixedKey 'smoke-tests-passed' 'Not Applicable' $smokeNaEvidence @('-CommitSha', $commitA)
    $mixedWikiGate = Invoke-Workflow @('-Key', $mixedKey, '-Gate', 'wiki', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA, '-CommitSha', $commitA) -AllowFailure
    Assert ($mixedWikiGate.ExitCode -ne 0 -and $mixedWikiGate.Error -match 'deployment=Completed, smoke=Not Applicable') 'змішана пара Completed/Not Applicable блокує Gate wiki'
    $mixedWikiStep = Invoke-Workflow @('-Key', $mixedKey, '-Step', 'wiki-updated', '-Status', 'Not Applicable', '-Evidence', 'Wiki без змін', '-CommitSha', $commitA) -AllowFailure
    Assert ($mixedWikiStep.ExitCode -ne 0 -and $mixedWikiStep.Error -match 'deployment=Completed, smoke=Not Applicable') 'змішана пара блокує запис рішення Wiki'
    $mixedDoneGate = Invoke-Workflow @('-Key', $mixedKey, '-Gate', 'done', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA, '-CommitSha', $commitA) -AllowFailure
    Assert ($mixedDoneGate.ExitCode -ne 0 -and $mixedDoneGate.Error -match 'deployment=Completed, smoke=Not Applicable') 'змішана пара блокує Gate done'
    $closeMixedPair = Invoke-Workflow @('-Key', $mixedKey, '-Step', 'issue-closed', '-Status', 'Completed', '-Evidence', 'Issue закрито', '-CommitSha', $commitA) -AllowFailure
    Assert ($closeMixedPair.ExitCode -ne 0 -and $closeMixedPair.Error -match 'узгоджена пара deployment/smoke') 'Issue не закривається зі змішаною deployment/smoke парою'

    $mixedReverseKey = 'mixed-smoke-deployment'
    Initialize-PushedCiState $mixedReverseKey $commitB
    Set-Step $mixedReverseKey 'deployment-completed' 'Not Applicable' $deploymentNaEvidence @('-CommitSha', $commitB)
    Set-Step $mixedReverseKey 'smoke-tests-passed' 'Completed' 'Smoke перевірка production успішна' @('-CommitSha', $commitB)
    $mixedReverseGate = Invoke-Workflow @('-Key', $mixedReverseKey, '-Gate', 'wiki', '-Branch', $branch, '-IssueNumber', "$issueNumber", '-Revision', $revisionA, '-CommitSha', $commitB) -AllowFailure
    Assert ($mixedReverseGate.ExitCode -ne 0 -and $mixedReverseGate.Error -match 'deployment=Not Applicable, smoke=Completed') 'змішана пара Not Applicable/Completed також блокує Gate wiki'

    $wrongBranch = Invoke-Workflow @('-Key', $key, '-Step', 'tests-executed', '-Status', 'Completed', '-Evidence', 'wrong branch', '-Branch', 'codex/other') -AllowFailure
    Assert ($wrongBranch.ExitCode -ne 0) 'після фіксації workflow забороняє іншу гілку'
    $wrongIssue = Invoke-Workflow @('-Key', $key, '-Step', 'tests-executed', '-Status', 'Completed', '-Evidence', 'wrong issue', '-IssueNumber', '43') -AllowFailure
    Assert ($wrongIssue.ExitCode -ne 0) 'після фіксації workflow забороняє інше Issue'

    Set-Step $key 'commit-created' 'Completed' $commitB @('-Revision', $revisionA, '-CommitSha', $commitB)
    $afterCommitChange = Read-State $key
    foreach ($id in @('issue-linked-to-commit', 'independent-review-completed', 'push-completed', 'ci-passed', 'deployment-completed', 'wiki-updated', 'issue-closed', 'github-project-updated')) {
        Assert (($afterCommitChange.steps | Where-Object id -eq $id).status -eq 'Pending') "зміна commitSha скидає $id"
    }
    Assert ($afterCommitChange.commitSha -eq $commitB.ToLowerInvariant()) 'новий commitSha збережено'

    $revisionResult = Invoke-Workflow @('-Key', $key, '-Revision', $revisionB)
    $afterRevisionChange = Read-JsonOutput $revisionResult.Text
    Assert ($null -eq $afterRevisionChange.commitSha) 'зміна дерева анулює commitSha'
    foreach ($id in @('code-review-passed', 'unit-tests-written', 'integration-tests-written', 'tests-executed', 'commit-created')) {
        Assert (($afterRevisionChange.steps | Where-Object id -eq $id).status -eq 'Pending') "зміна revision скидає $id"
    }
    Assert (($afterRevisionChange.steps | Where-Object id -eq 'implementation-completed').status -eq 'Completed') 'зміна revision зберігає завершений обсяг реалізації'

    foreach ($attempt in 1..3) {
        $result = Invoke-Workflow @('-Key', $key, '-Blocker', 'fix-needed')
        [void](Read-JsonOutput $result.Text)
    }
    $fourth = Invoke-Workflow @('-Key', $key, '-Blocker', 'fix-needed') -AllowFailure
    Assert ($fourth.ExitCode -ne 0) 'четверта спроба одного блокера відхиляється'
    Assert ((Read-State $key).blockers[0].attempts -eq 3) 'журнал зберігає ліміт у три спроби'

    $legacyKey = 'legacy-v1'
    $legacyIds = @(
        'issue-created', 'issue-added-to-project', 'branch-created', 'implementation-completed',
        'code-review-passed', 'unit-tests-written', 'integration-tests-written', 'tests-executed',
        'pull-request-created', 'issue-linked-to-pr', 'ci-passed', 'independent-review-completed',
        'github-approvals-received', 'merge-completed', 'deployment-completed', 'smoke-tests-passed',
        'wiki-updated', 'github-project-updated'
    )
    $legacySteps = foreach ($id in $legacyIds) {
        [ordered]@{ id = $id; title = $id; status = 'Completed'; evidence = "legacy-$id"; revision = $revisionA; updatedAt = '2026-12-01T00:00:00Z' }
    }
    $legacyState = [ordered]@{
        schemaVersion = 1; key = $legacyKey; createdAt = '2026-12-01T00:00:00Z'; updatedAt = '2026-12-01T00:01:00Z'
        revision = $revisionA; headSha = $commitA; baseSha = $commitB; steps = @($legacySteps)
        blockers = @([ordered]@{ slug = 'old-blocker'; attempts = 2; updatedAt = '2026-12-01T00:00:00Z' })
    }
    $legacyPath = Join-Path $script:stateDirectory "$legacyKey.json"
    [IO.File]::WriteAllText($legacyPath, (ConvertTo-Json -InputObject $legacyState -Depth 12), [Text.UTF8Encoding]::new($false))
    $legacyBefore = [Convert]::ToBase64String([IO.File]::ReadAllBytes($legacyPath))
    $legacyDryRun = Invoke-Workflow @('-Key', $legacyKey, '-DryRun')
    $migratedPreview = Read-JsonOutput $legacyDryRun.Text
    Assert ($migratedPreview.schemaVersion -eq 2 -and $migratedPreview.steps.Count -eq 18) 'dry-run відтворює нову схему'
    Assert ($migratedPreview.issueNumber -eq $null -and $migratedPreview.branchName -eq $null -and $migratedPreview.commitSha -eq $null) 'міграція вимагає повторно підтвердити Issue, гілку та коміт'
    Assert (($migratedPreview.steps | Where-Object id -eq 'implementation-completed').evidence -eq 'legacy-implementation-completed') 'міграція зберігає evidence реалізації'
    Assert (($migratedPreview.steps | Where-Object id -eq 'issue-linked-to-commit').status -eq 'Pending') 'нове посилання Issue-коміт очікує перевірки'
    Assert (($migratedPreview.steps | Where-Object id -eq 'wiki-updated').status -eq 'Pending') 'рішення Wiki має бути повторно підтверджене'
    Assert ($migratedPreview.legacyPullRequest.headSha -eq $commitA) 'старі SHA PR збережено в історії міграції'
    Assert ([Convert]::ToBase64String([IO.File]::ReadAllBytes($legacyPath)) -ceq $legacyBefore) 'dry-run міграції не змінює файл'
    $migrateWrite = Invoke-Workflow @('-Key', $legacyKey)
    [void](Read-JsonOutput $migrateWrite.Text)
    $migratedSaved = Read-State $legacyKey
    Assert ($migratedSaved.schemaVersion -eq 2 -and $migratedSaved.steps.Count -eq 18) 'звичайне читання зберігає міграцію схеми v2'
    Assert ($migratedSaved.blockers[0].attempts -eq 2) 'міграція зберігає лічильник блокера'

    $traversal = Invoke-Workflow @('-Key', '../escape') -AllowFailure
    Assert ($traversal.ExitCode -ne 0) 'небезпечний key шляху відхиляється'

    [pscustomobject]@{ result = 'passed'; checks = $passed } | ConvertTo-Json -Compress
}
finally {
    $fullTempParent = [IO.Path]::GetFullPath($tempParent).TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    $fullTempRoot = [IO.Path]::GetFullPath($tempRoot)
    if ($fullTempRoot.StartsWith($fullTempParent, [StringComparison]::OrdinalIgnoreCase) -and
        (Test-Path -LiteralPath $fullTempRoot -PathType Container)) {
        Remove-Item -LiteralPath $fullTempRoot -Recurse -Force
    }
    elseif (Test-Path -LiteralPath $fullTempRoot) {
        throw "Відмова від очищення шляху поза тимчасовою директорією: $fullTempRoot"
    }
}
