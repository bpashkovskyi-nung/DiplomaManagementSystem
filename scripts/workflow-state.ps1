[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $Key,

    [string] $Step,

    [ValidateSet('Pending', 'In Progress', 'Completed', 'Failed', 'Blocked', 'Not Applicable', IgnoreCase = $false)]
    [string] $Status,

    [string] $Evidence,

    [string] $Blocker,

    [string] $Revision,

    [string] $Branch,

    [ValidateRange(1, 2147483647)]
    [int] $IssueNumber,

    [ValidatePattern('^[0-9a-fA-F]{40}$')]
    [string] $CommitSha,

    [ValidateSet('develop', 'commit', 'push', 'deploy', 'wiki', 'done')]
    [string] $Gate,

    [switch] $DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($PSVersionTable.PSVersion.Major -lt 7) {
    throw 'Потрібен PowerShell 7 або новіший.'
}

$slugPattern = '^[a-z0-9]+(?:-[a-z0-9]+)*$'
if ($Key -cnotmatch $slugPattern) {
    throw 'Параметр -Key має бути безпечним slug: малі латинські літери, цифри та дефіси.'
}
if ($PSBoundParameters.ContainsKey('Blocker') -and $Blocker -cnotmatch $slugPattern) {
    throw 'Параметр -Blocker має бути безпечним slug: малі латинські літери, цифри та дефіси.'
}
if ($PSBoundParameters.ContainsKey('Step') -and [string]::IsNullOrWhiteSpace($Step)) {
    throw 'Параметр -Step не може бути порожнім.'
}
if ($PSBoundParameters.ContainsKey('Status') -and -not $PSBoundParameters.ContainsKey('Step')) {
    throw '-Status можна вказати лише разом із -Step.'
}
if ($PSBoundParameters.ContainsKey('Step') -and -not $PSBoundParameters.ContainsKey('Status')) {
    throw 'Для оновлення кроку потрібно вказати -Status.'
}
if ($Status -in @('Completed', 'Failed', 'Blocked', 'Not Applicable') -and
    [string]::IsNullOrWhiteSpace($Evidence)) {
    throw 'Для статусу Completed, Failed, Blocked або Not Applicable потрібно вказати -Evidence.'
}
if ($PSBoundParameters.ContainsKey('Evidence') -and -not $PSBoundParameters.ContainsKey('Step')) {
    throw '-Evidence можна вказати лише разом із -Step.'
}
if ($PSBoundParameters.ContainsKey('Revision') -and $Revision -notmatch '^(?i:[0-9a-f]{7,64})$') {
    throw '-Revision має містити 7–64 шістнадцяткові символи SHA дерева.'
}
if ($PSBoundParameters.ContainsKey('Branch')) {
    if ([string]::IsNullOrWhiteSpace($Branch) -or $Branch.Length -gt 128 -or $Branch.StartsWith('-')) {
        throw '-Branch має бути назвою наявної гілки Git.'
    }
}
if ($PSBoundParameters.ContainsKey('IssueNumber') -and $IssueNumber -le 0) {
    throw '-IssueNumber має бути додатним номером GitHub Issue.'
}

$stepDefinitions = @(
    @{ id = 'issue-created'; title = 'GitHub Issue створено або підтверджено' },
    @{ id = 'issue-added-to-project'; title = 'Issue додано до GitHub Project' },
    @{ id = 'current-branch-verified'; title = 'Активну гілку підтверджено' },
    @{ id = 'implementation-completed'; title = 'Реалізацію завершено' },
    @{ id = 'code-review-passed'; title = 'Code Review пройдено' },
    @{ id = 'unit-tests-written'; title = 'Unit Tests написано або визнано незастосовними' },
    @{ id = 'integration-tests-written'; title = 'Integration Tests написано або визнано незастосовними' },
    @{ id = 'tests-executed'; title = 'Тести виконано' },
    @{ id = 'commit-created'; title = 'Коміт створено у поточній гілці' },
    @{ id = 'issue-linked-to-commit'; title = 'Коміт містить посилання на Issue' },
    @{ id = 'independent-review-completed'; title = 'Незалежне рецензування коміту завершено' },
    @{ id = 'push-completed'; title = 'Коміт надіслано до наявної гілки origin' },
    @{ id = 'ci-passed'; title = 'CI пройдено для commitSha' },
    @{ id = 'deployment-completed'; title = 'Deployment виконано для commitSha' },
    @{ id = 'smoke-tests-passed'; title = 'Smoke Tests пройдено' },
    @{ id = 'wiki-updated'; title = 'GitHub Wiki оновлено або не потребує змін' },
    @{ id = 'issue-closed'; title = 'Завершене Issue закрито' },
    @{ id = 'github-project-updated'; title = 'GitHub Project оновлено або недоступний' }
)
$knownSteps = @($stepDefinitions | ForEach-Object { $_.id })
if ($PSBoundParameters.ContainsKey('Step') -and $Step -cnotin $knownSteps) {
    throw "Невідомий -Step '$Step'. Доступні ідентифікатори: $($knownSteps -join ', ')."
}

$repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$currentBranchOutput = & git -C $repoRoot branch --show-current 2>$null
if ($LASTEXITCODE -ne 0) { throw 'Не вдалося визначити активну гілку Git.' }
$currentBranch = [string]($currentBranchOutput | Select-Object -Last 1)
$currentBranch = $currentBranch.Trim()
if ([string]::IsNullOrWhiteSpace($currentBranch)) { throw 'Detached HEAD не підходить для журналу задачі.' }
if ($PSBoundParameters.ContainsKey('Branch')) {
    & git -C $repoRoot check-ref-format --branch $Branch 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) { throw '-Branch не є коректною назвою гілки Git.' }
    if ($Branch -cne $currentBranch) { throw "-Branch '$Branch' не збігається з активною Git-гілкою '$currentBranch'." }
}
$gitCommonDirOutput = & git -C $repoRoot rev-parse --git-common-dir 2>$null
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace(($gitCommonDirOutput -join ''))) {
    throw 'Не вдалося визначити спільну директорію Git через git rev-parse --git-common-dir.'
}
$gitCommonDir = ($gitCommonDirOutput | Select-Object -Last 1).Trim()
if (-not [IO.Path]::IsPathRooted($gitCommonDir)) {
    $gitCommonDir = Join-Path $repoRoot $gitCommonDir
}
$stateDirectory = Join-Path $gitCommonDir 'codex-sdlc'
$statePath = Join-Path $stateDirectory "$Key.json"
$now = [DateTime]::UtcNow.ToString('o')

function New-WorkflowStepState($Definition) {
    [ordered]@{
        id = $Definition.id
        title = $Definition.title
        status = 'Pending'
        evidence = $null
        revision = $null
        updatedAt = $null
    }
}

function Reset-WorkflowSteps([string[]] $Ids) {
    foreach ($entry in $state.steps) {
        if ($entry.id -cnotin $Ids) { continue }
        $entry.status = 'Pending'
        $entry.evidence = $null
        $entry.revision = $null
        $entry.updatedAt = $now
    }
}

function Get-ReleasePairError {
    $deployment = $state.steps | Where-Object id -eq 'deployment-completed' | Select-Object -First 1
    $smoke = $state.steps | Where-Object id -eq 'smoke-tests-passed' | Select-Object -First 1
    if ($deployment.status -ceq 'Completed' -and $smoke.status -ceq 'Completed' -and
        -not [string]::IsNullOrWhiteSpace($deployment.evidence) -and
        -not [string]::IsNullOrWhiteSpace($smoke.evidence)) {
        return $null
    }
    if ($deployment.status -ceq 'Not Applicable' -and $smoke.status -ceq 'Not Applicable') {
        $evidencePrefix = '(?is)^\s*No production runtime/publish artifact impact:\s*\S'
        if ($deployment.evidence -match $evidencePrefix -and $smoke.evidence -match $evidencePrefix) {
            return $null
        }
        return "Deployment і smoke позначені Not Applicable, але evidence кожного має починатися з 'No production runtime/publish artifact impact:' і містити конкретну підставу."
    }
    return "Потрібна узгоджена пара deployment/smoke: обидва Completed з evidence або обидва Not Applicable з окремим evidence про відсутність впливу на production runtime/publish artifact. Поточні статуси: deployment=$($deployment.status), smoke=$($smoke.status)."
}

$migrated = $false
if (Test-Path -LiteralPath $statePath -PathType Leaf) {
    try {
        $state = Get-Content -LiteralPath $statePath -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
    }
    catch {
        throw "Не вдалося прочитати стан '$statePath': $($_.Exception.Message)"
    }
    if ($state.key -cne $Key) {
        throw "Файл стану '$statePath' належить іншому ключу; попередні дані не змінено."
    }
    $storedStepIds = @($state.steps | ForEach-Object { $_.id })
    if ($state.schemaVersion -eq 2) {
        if (($storedStepIds -join ',') -cne ($knownSteps -join ',')) {
            throw "Файл стану '$statePath' має неочікувану структуру; попередні дані не змінено."
        }
    }
    elseif ($state.schemaVersion -eq 1) {
        $legacyV1 = @(
            'issue-created', 'issue-added-to-project', 'branch-created', 'implementation-completed',
            'code-review-passed', 'unit-tests-written', 'integration-tests-written', 'tests-executed',
            'pull-request-created', 'issue-linked-to-pr', 'ci-passed', 'independent-review-completed',
            'github-approvals-received', 'merge-completed', 'deployment-completed', 'smoke-tests-passed',
            'github-project-updated'
        )
        $legacyV1WithWiki = @(
            'issue-created', 'issue-added-to-project', 'branch-created', 'implementation-completed',
            'code-review-passed', 'unit-tests-written', 'integration-tests-written', 'tests-executed',
            'pull-request-created', 'issue-linked-to-pr', 'ci-passed', 'independent-review-completed',
            'github-approvals-received', 'merge-completed', 'deployment-completed', 'smoke-tests-passed',
            'wiki-updated', 'github-project-updated'
        )
        $storedIdsText = $storedStepIds -join ','
        $legacyV1Text = $legacyV1 -join ','
        $legacyV1WithWikiText = $legacyV1WithWiki -join ','
        if ($storedIdsText -cne $legacyV1Text -and $storedIdsText -cne $legacyV1WithWikiText) {
            throw "Файл стану '$statePath' має неочікувану схему v1; попередні дані не змінено."
        }
        $legacySteps = @($state.steps)
        $legacyById = @{}
        foreach ($item in $legacySteps) { $legacyById[$item.id] = $item }
        $newSteps = @($stepDefinitions | ForEach-Object { New-WorkflowStepState $_ })
        $preservedIds = @(
            'issue-created', 'issue-added-to-project', 'implementation-completed',
            'unit-tests-written', 'integration-tests-written'
        )
        foreach ($item in $newSteps) {
            if ($item.id -in $preservedIds -and $legacyById.ContainsKey($item.id)) {
                $old = $legacyById[$item.id]
                $item.status = $old.status
                $item.evidence = $old.evidence
                $item.revision = $old.revision
                $item.updatedAt = $old.updatedAt
            }
        }
        $state.schemaVersion = 2
        $state.issueNumber = $null
        $state.branchName = $null
        $state.commitSha = $null
        $state.steps = $newSteps
        $state.legacyPullRequest = [ordered]@{
            headSha = $state.headSha
            baseSha = $state.baseSha
            steps = @($legacySteps | Where-Object { $_.id -in @(
                'branch-created', 'pull-request-created', 'issue-linked-to-pr', 'ci-passed',
                'independent-review-completed', 'github-approvals-received', 'merge-completed'
            ) })
        }
        $state.Remove('headSha')
        $state.Remove('baseSha')
        $migrated = $true
    }
    else {
        throw "Файл стану '$statePath' має непідтримувану версію; попередні дані не змінено."
    }
}
else {
    $state = [ordered]@{
        schemaVersion = 2
        key = $Key
        createdAt = $now
        updatedAt = $now
        issueNumber = $null
        branchName = $null
        revision = $null
        commitSha = $null
        steps = @($stepDefinitions | ForEach-Object { New-WorkflowStepState $_ })
        blockers = @()
    }
}

if ($PSBoundParameters.ContainsKey('IssueNumber') -and $state.issueNumber -and
    [int]$state.issueNumber -ne $IssueNumber) {
    throw "Issue #$IssueNumber не збігається із записаним Issue #$($state.issueNumber). Використай окремий key для іншої задачі."
}
if ($PSBoundParameters.ContainsKey('Branch') -and $state.branchName -and $state.branchName -cne $Branch) {
    throw "Гілка '$Branch' не збігається із зафіксованою '$($state.branchName)'. Продовжуй задачу в її початковій гілці."
}
if ($state.branchName -and $state.branchName -cne $currentBranch) {
    throw "Активна гілка '$currentBranch' не збігається із зафіксованою '$($state.branchName)'. Продовжуй задачу в її початковій гілці."
}

if ($Gate) {
    if ($Step -or $Blocker) {
        throw 'Перевірка передумов не змінює журнал.'
    }
    if (-not $Branch -or $state.branchName -cne $Branch) {
        throw 'Передай -Branch, який збігається з перевіреною поточною гілкою.'
    }
    if (-not $IssueNumber -or [int]$state.issueNumber -ne $IssueNumber) {
        throw 'Передай -IssueNumber, який збігається з підтвердженим GitHub Issue.'
    }
    if ($Gate -ne 'develop' -and (-not $Revision -or $state.revision -ine $Revision)) {
        throw 'Передай -Revision з поточним SHA дерева, що збігається із журналом.'
    }
    if ($Gate -in @('push', 'deploy', 'wiki', 'done') -and
        (-not $CommitSha -or $state.commitSha -ine $CommitSha)) {
        throw 'Для цього переходу потрібен -CommitSha, що збігається з перевіреним комітом.'
    }

    $required = @('issue-created', 'current-branch-verified')
    $optional = @('issue-added-to-project', 'unit-tests-written', 'integration-tests-written',
        'wiki-updated', 'github-project-updated')
    if ($Gate -ne 'develop') {
        $required += @('implementation-completed', 'code-review-passed', 'unit-tests-written',
            'integration-tests-written', 'tests-executed')
    }
    if ($Gate -in @('push', 'deploy', 'wiki', 'done')) {
        $required += @('commit-created', 'issue-linked-to-commit', 'independent-review-completed')
    }
    if ($Gate -in @('deploy', 'wiki', 'done')) { $required += @('push-completed', 'ci-passed') }
    if ($Gate -in @('wiki', 'done')) { $required += @('deployment-completed', 'smoke-tests-passed') }
    if ($Gate -eq 'done') {
        $required = $knownSteps
        $required = @($required | Where-Object { $_ -notin $optional }) + @(
            'issue-added-to-project', 'unit-tests-written', 'integration-tests-written',
            'wiki-updated', 'github-project-updated'
        )
    }
    if ($Gate -in @('wiki', 'done')) {
        $releasePairError = Get-ReleasePairError
        if ($releasePairError) { throw "Етап $Gate заблоковано. $releasePairError" }
        $optional += @('deployment-completed', 'smoke-tests-passed')
    }
    if ($Gate -eq 'done') {
        foreach ($projectStepId in @('issue-added-to-project', 'github-project-updated')) {
            $projectStep = $state.steps | Where-Object id -eq $projectStepId | Select-Object -First 1
            if ($projectStep.status -ceq 'Not Applicable' -and
                $projectStep.evidence -notmatch '(?is)^\s*Project unavailable \(not permission\):\s*\S') {
                throw "Етап done заблоковано: $projectStepId має Project Not Applicable без доказу фактичної недоступності з префіксом 'Project unavailable (not permission):'. Відсутність прав або scope має статус Blocked."
            }
        }
    }
    $missing = foreach ($item in $state.steps) {
        if ($item.id -notin $required) { continue }
        $exempt = $item.id -in $optional -and $item.status -ceq 'Not Applicable'
        if (($item.status -cne 'Completed' -and -not $exempt) -or
            [string]::IsNullOrWhiteSpace($item.evidence)) { $item.id }
    }
    if ($missing) { throw "Етап $Gate заблоковано. Бракує підтвердження для $($missing -join ', ')." }
    [ordered]@{
        key = $Key
        gate = $Gate
        issueNumber = $state.issueNumber
        branchName = $state.branchName
        revision = $state.revision
        commitSha = $state.commitSha
        ready = $true
    } | ConvertTo-Json
    return
}

if ($PSBoundParameters.ContainsKey('Blocker')) {
    $blockerEntry = @($state.blockers | Where-Object { $_.slug -ceq $Blocker } | Select-Object -First 1)
    if ($blockerEntry.Count -eq 0) {
        $state.blockers = @($state.blockers) + @([ordered]@{ slug = $Blocker; attempts = 0; updatedAt = $null })
        $blockerEntry = @($state.blockers | Where-Object { $_.slug -ceq $Blocker } | Select-Object -First 1)
    }
    if ([int]$blockerEntry[0].attempts -ge 3) {
        throw "Для блокера '$Blocker' уже використано три цикли виправлення; стан не змінено."
    }
    $blockerEntry[0].attempts = [int]$blockerEntry[0].attempts + 1
    $blockerEntry[0].updatedAt = $now
}

$revisionChanged = $PSBoundParameters.ContainsKey('Revision') -and $state.revision -ine $Revision
if ($revisionChanged) {
    Reset-WorkflowSteps @(
        'code-review-passed', 'unit-tests-written', 'integration-tests-written', 'tests-executed',
        'commit-created', 'issue-linked-to-commit', 'independent-review-completed', 'push-completed',
        'ci-passed', 'deployment-completed', 'smoke-tests-passed', 'wiki-updated', 'issue-closed',
        'github-project-updated'
    )
    $state.revision = $Revision.ToLowerInvariant()
    $state.commitSha = $null
}

$commitChanged = $false
if ($PSBoundParameters.ContainsKey('CommitSha')) {
    $normalizedCommitSha = $CommitSha.ToLowerInvariant()
    if (-not $state.commitSha -and ($Step -cne 'commit-created' -or $Status -cne 'Completed')) {
        throw 'Перший commitSha можна зафіксувати лише під час завершення кроку commit-created.'
    }
    if ($state.commitSha -and $state.commitSha -ine $normalizedCommitSha) {
        if ($Step -cne 'commit-created' -or $Status -cne 'Completed') {
            throw 'Новий commitSha можна зафіксувати лише під час завершення кроку commit-created.'
        }
        Reset-WorkflowSteps @(
            'issue-linked-to-commit', 'independent-review-completed', 'push-completed', 'ci-passed',
            'deployment-completed', 'smoke-tests-passed', 'wiki-updated', 'issue-closed', 'github-project-updated'
        )
        $commitChanged = $true
    }
    if (-not $state.commitSha -or $commitChanged) { $state.commitSha = $normalizedCommitSha }
    elseif ($state.commitSha -ine $normalizedCommitSha) { throw 'CommitSha не збігається зі станом.' }
}

if ($PSBoundParameters.ContainsKey('Step')) {
    if ($Step -eq 'issue-created' -and $Status -eq 'Completed') {
        if (-not $PSBoundParameters.ContainsKey('IssueNumber')) {
            throw 'Для підтвердження issue-created передай -IssueNumber.'
        }
        if (-not $state.issueNumber) { $state.issueNumber = $IssueNumber }
    }
    elseif ($PSBoundParameters.ContainsKey('IssueNumber') -and -not $state.issueNumber) {
        throw 'Спершу підтверди Issue кроком issue-created.'
    }
    if ($PSBoundParameters.ContainsKey('IssueNumber') -and $state.issueNumber -and
        [int]$state.issueNumber -ne $IssueNumber) {
        throw 'IssueNumber не збігається із зафіксованим Issue.'
    }
    if ($Step -eq 'current-branch-verified' -and $Status -eq 'Completed') {
        if (-not $Branch) { throw 'Для підтвердження current-branch-verified передай -Branch.' }
        if (-not $state.branchName) { $state.branchName = $Branch }
    }
    if ($Step -in @('code-review-passed', 'unit-tests-written', 'integration-tests-written', 'tests-executed', 'commit-created') -and
        $Status -eq 'Completed' -and -not $state.revision) {
        throw "Для завершення $Step передай -Revision поточного дерева."
    }
    if ($Step -eq 'commit-created' -and $Status -eq 'Completed' -and -not $CommitSha) {
        throw 'Для завершення commit-created передай -CommitSha.'
    }
    $postCommitSteps = @(
        'issue-linked-to-commit', 'independent-review-completed', 'push-completed', 'ci-passed',
        'deployment-completed', 'smoke-tests-passed', 'wiki-updated', 'issue-closed', 'github-project-updated'
    )
    if (($Step -eq 'commit-created' -or $Step -in $postCommitSteps) -and
        $Status -in @('Completed', 'Not Applicable') -and -not $state.commitSha) {
        throw "Щоб позначити $Step як $Status, спершу зафіксуй перевірений commitSha кроком commit-created і передай актуальний -CommitSha."
    }
    if ($Step -in $postCommitSteps -and $Status -in @('Completed', 'Not Applicable') -and
        (-not $CommitSha -or $state.commitSha -ine $CommitSha)) {
        throw "Щоб позначити $Step як $Status, передай актуальний -CommitSha, що збігається з commitSha у журналі."
    }
    if ($Step -eq 'issue-linked-to-commit' -and $Status -eq 'Completed') {
        if (-not $state.issueNumber -or $Evidence -notmatch ("(?i)\bRefs\s+#" + [int]$state.issueNumber + '\b')) {
            throw "Evidence для issue-linked-to-commit має підтвердити Refs #$($state.issueNumber) у повідомленні коміту."
        }
    }
    if ($Step -eq 'wiki-updated' -and $Status -in @('Completed', 'Not Applicable')) {
        $releasePairError = Get-ReleasePairError
        if ($releasePairError) { throw "Рішення щодо Wiki неможливе. $releasePairError" }
    }
    if ($Step -eq 'issue-closed' -and $Status -in @('Completed', 'Not Applicable')) {
        $implementation = $state.steps | Where-Object id -eq 'implementation-completed'
        if ($implementation.status -cne 'Completed' -or [string]::IsNullOrWhiteSpace($implementation.evidence)) {
            throw 'Issue можна закрити лише після підтвердженого виконання критеріїв приймання кроком implementation-completed.'
        }
        $ci = $state.steps | Where-Object id -eq 'ci-passed'
        if ($ci.status -cne 'Completed' -or [string]::IsNullOrWhiteSpace($ci.evidence)) {
            throw 'Issue можна закрити лише після підтвердження зеленого CI для commitSha.'
        }
        $releasePairError = Get-ReleasePairError
        if ($releasePairError) { throw "Issue можна закрити лише після перевірки сайту. $releasePairError" }
        $wiki = $state.steps | Where-Object id -eq 'wiki-updated'
        if ($wiki.status -cnotin @('Completed', 'Not Applicable') -or [string]::IsNullOrWhiteSpace($wiki.evidence)) {
            throw 'Issue можна закрити лише після рішення щодо Wiki.'
        }
    }
    if ($Step -in @('issue-added-to-project', 'github-project-updated') -and $Status -eq 'Not Applicable' -and
        $Evidence -notmatch '(?is)^\s*Project unavailable \(not permission\):\s*\S') {
        throw "Project можна позначити Not Applicable лише з evidence 'Project unavailable (not permission):' та фактичною причиною. Брак прав або scope — Blocked."
    }
    if ($Step -eq 'github-project-updated' -and $Status -in @('Completed', 'Not Applicable')) {
        $closed = $state.steps | Where-Object id -eq 'issue-closed'
        if ($closed.status -cne 'Completed' -or [string]::IsNullOrWhiteSpace($closed.evidence)) {
            throw 'Перед синхронізацією Project потрібно підтвердити закриття Issue.'
        }
    }

    $stepState = @($state.steps | Where-Object { $_.id -ceq $Step } | Select-Object -First 1)[0]
    if ($Step -eq 'wiki-updated' -and ($stepState.status -cne $Status -or $stepState.evidence -cne $Evidence)) {
        Reset-WorkflowSteps @('issue-closed', 'github-project-updated')
    }
    if ($Step -eq 'issue-closed' -and $stepState.status -cne $Status) {
        Reset-WorkflowSteps @('github-project-updated')
    }
    $stepState.status = $Status
    $stepState.evidence = if ($PSBoundParameters.ContainsKey('Evidence')) { $Evidence } else { $null }
    $stepState.revision = $state.revision
    $stepState.updatedAt = $now

    if ($Status -cne 'Completed') {
        switch ($Step) {
            'push-completed' { Reset-WorkflowSteps @('ci-passed', 'deployment-completed', 'smoke-tests-passed', 'wiki-updated', 'issue-closed', 'github-project-updated') }
            'ci-passed' { Reset-WorkflowSteps @('deployment-completed', 'smoke-tests-passed', 'wiki-updated', 'issue-closed', 'github-project-updated') }
            'deployment-completed' { Reset-WorkflowSteps @('smoke-tests-passed', 'wiki-updated', 'issue-closed', 'github-project-updated') }
            'smoke-tests-passed' { Reset-WorkflowSteps @('wiki-updated', 'issue-closed', 'github-project-updated') }
        }
    }
    elseif ($Step -eq 'deployment-completed') {
        Reset-WorkflowSteps @('smoke-tests-passed', 'wiki-updated', 'issue-closed', 'github-project-updated')
    }
    elseif ($Step -eq 'smoke-tests-passed') {
        Reset-WorkflowSteps @('wiki-updated', 'issue-closed', 'github-project-updated')
    }
}

$shouldWrite = -not $DryRun -and (
    $PSBoundParameters.ContainsKey('Step') -or
    $PSBoundParameters.ContainsKey('Blocker') -or
    $PSBoundParameters.ContainsKey('Revision') -or
    $commitChanged -or
    $migrated -or
    -not (Test-Path -LiteralPath $statePath -PathType Leaf)
)
if ($shouldWrite) {
    $state.updatedAt = $now
    [void](New-Item -ItemType Directory -Path $stateDirectory -Force)
    $tempPath = Join-Path $stateDirectory (".$Key.$([guid]::NewGuid().ToString('N')).tmp")
    try {
        $json = ConvertTo-Json -InputObject $state -Depth 12
        [IO.File]::WriteAllText($tempPath, $json + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
        [IO.File]::Move($tempPath, $statePath, $true)
    }
    finally {
        if (Test-Path -LiteralPath $tempPath) {
            Remove-Item -LiteralPath $tempPath -Force
        }
    }
}

ConvertTo-Json -InputObject $state -Depth 12
