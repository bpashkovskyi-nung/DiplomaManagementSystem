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

    [ValidatePattern('^[0-9a-fA-F]{40}$')]
    [string] $HeadSha,

    [ValidatePattern('^[0-9a-fA-F]{40}$')]
    [string] $BaseSha,

    [ValidateSet('develop', 'prepare', 'merge', 'deploy', 'wiki', 'done')]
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
    throw '-Revision має містити 7–64 шістнадцяткові символи SHA.'
}
if ([bool]$HeadSha -xor [bool]$BaseSha) {
    throw 'Вкажи -HeadSha та -BaseSha разом.'
}

$stepDefinitions = @(
    @{ id = 'issue-created'; title = 'GitHub Issue створено' },
    @{ id = 'issue-added-to-project'; title = 'Issue додано до GitHub Project' },
    @{ id = 'branch-created'; title = 'Робочу гілку створено' },
    @{ id = 'implementation-completed'; title = 'Реалізацію завершено' },
    @{ id = 'code-review-passed'; title = 'Code Review пройдено' },
    @{ id = 'unit-tests-written'; title = 'Unit Tests написано' },
    @{ id = 'integration-tests-written'; title = 'Integration Tests написано' },
    @{ id = 'tests-executed'; title = 'Тести виконано' },
    @{ id = 'pull-request-created'; title = 'Pull Request створено' },
    @{ id = 'issue-linked-to-pr'; title = 'Issue та PR поєднано' },
    @{ id = 'ci-passed'; title = 'CI пройдено' },
    @{ id = 'independent-review-completed'; title = 'Незалежне рецензування завершено' },
    @{ id = 'github-approvals-received'; title = 'Необхідні GitHub Approvals отримано' },
    @{ id = 'merge-completed'; title = 'Merge виконано' },
    @{ id = 'deployment-completed'; title = 'Deployment виконано' },
    @{ id = 'smoke-tests-passed'; title = 'Smoke Tests пройдено' },
    @{ id = 'wiki-updated'; title = 'GitHub Wiki оновлено або не потребує змін' },
    @{ id = 'github-project-updated'; title = 'GitHub Project оновлено' }
)
$knownSteps = @($stepDefinitions | ForEach-Object { $_.id })
if ($PSBoundParameters.ContainsKey('Step') -and $Step -cnotin $knownSteps) {
    throw "Невідомий -Step '$Step'. Доступні ідентифікатори: $($knownSteps -join ', ')."
}

$repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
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

if (Test-Path -LiteralPath $statePath -PathType Leaf) {
    try {
        $state = Get-Content -LiteralPath $statePath -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
    }
    catch {
        throw "Не вдалося прочитати стан '$statePath': $($_.Exception.Message)"
    }
    $legacySteps = @($knownSteps | Where-Object { $_ -cne 'wiki-updated' })
    $storedStepIds = $state.steps.id -join ','
    $legacyJournal = $storedStepIds -ceq ($legacySteps -join ',')
    if ($state.schemaVersion -ne 1 -or $state.key -cne $Key -or
        ($storedStepIds -cne ($knownSteps -join ',') -and -not $legacyJournal)) {
        throw "Файл стану '$statePath' має неочікувану структуру; попередні дані не змінено."
    }
    if ($legacyJournal) {
        $wikiDefinition = $stepDefinitions | Where-Object id -eq 'wiki-updated'
        $state.steps = foreach ($item in $state.steps) {
            if ($item.id -eq 'github-project-updated') { New-WorkflowStepState $wikiDefinition }
            $item
        }
    }
}
else {
    $state = [ordered]@{
        schemaVersion = 1
        key = $Key
        createdAt = $now
        updatedAt = $now
        revision = $null
        headSha = $null
        baseSha = $null
        steps = @($stepDefinitions | ForEach-Object { New-WorkflowStepState $_ })
        blockers = @()
    }
}

if ($Gate) {
    if ($Step -or $Blocker) { throw 'Перевірка передумов не змінює журнал.' }
    if ($Gate -ne 'develop' -and (-not $Revision -or $state.revision -ine $Revision)) {
        throw 'Передай -Revision з поточним SHA дерева, що збігається із журналом.'
    }
    if ($Gate -in @('merge', 'deploy', 'wiki', 'done') -and
        (-not $HeadSha -or $state.headSha -ine $HeadSha -or $state.baseSha -ine $BaseSha)) {
        throw 'Для цього переходу потрібні підтверджені SHA версії PR та його бази.'
    }
    $required = @('issue-created', 'branch-created')
    $optional = @('unit-tests-written', 'integration-tests-written', 'github-approvals-received',
        'issue-added-to-project', 'github-project-updated', 'wiki-updated')
    if ($Gate -ne 'develop') {
        $required += @('implementation-completed', 'code-review-passed', 'unit-tests-written',
            'integration-tests-written', 'tests-executed')
    }
    if ($Gate -in @('merge', 'deploy', 'wiki', 'done')) {
        $required += @('pull-request-created', 'issue-linked-to-pr', 'ci-passed',
            'independent-review-completed', 'github-approvals-received')
    }
    if ($Gate -in @('deploy', 'wiki', 'done')) { $required += 'merge-completed' }
    if ($Gate -in @('wiki', 'done')) { $required += @('deployment-completed', 'smoke-tests-passed') }
    if ($Gate -eq 'done') { $required = $knownSteps }
    $missing = foreach ($item in $state.steps) {
        if ($item.id -notin $required) { continue }
        $exempt = $item.id -in $optional -and $item.status -ceq 'Not Applicable'
        if (($item.status -cne 'Completed' -and -not $exempt) -or
            [string]::IsNullOrWhiteSpace($item.evidence)) { $item.id }
    }
    if ($missing) { throw "Етап $Gate заблоковано. Бракує підтвердження для $($missing -join ', ')." }
    [ordered]@{ key = $Key; gate = $Gate; revision = $state.revision; ready = $true } | ConvertTo-Json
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

function Reset-WorkflowSteps([string[]] $Ids) {
    foreach ($entry in $state.steps) {
        if ($entry.id -cnotin $Ids) { continue }
        $entry.status = 'Pending'
        $entry.evidence = $null
        $entry.revision = $null
        $entry.updatedAt = $now
    }
}

$revisionChanged = $Revision -and $state.revision -ine $Revision
$prChanged = $HeadSha -and ($state.headSha -ine $HeadSha -or $state.baseSha -ine $BaseSha)
if ($revisionChanged -or $prChanged) {
    $staleStepIds = @(
        'ci-passed', 'independent-review-completed', 'github-approvals-received',
        'merge-completed', 'deployment-completed', 'smoke-tests-passed', 'wiki-updated', 'github-project-updated'
    )
    if ($revisionChanged -or ($state.baseSha -and $state.baseSha -ine $BaseSha)) {
        $staleStepIds += @('code-review-passed', 'tests-executed')
    }
    Reset-WorkflowSteps $staleStepIds
    if ($revisionChanged) { $state.revision = $Revision.ToLowerInvariant() }
    $state.headSha = if ($HeadSha) { $HeadSha.ToLowerInvariant() } else { $null }
    $state.baseSha = if ($BaseSha) { $BaseSha.ToLowerInvariant() } else { $null }
}

if ($PSBoundParameters.ContainsKey('Step')) {
    $stepState = @($state.steps | Where-Object { $_.id -ceq $Step } | Select-Object -First 1)[0]
    $resolved = $Status -in @('Completed', 'Not Applicable')
    if ($Step -eq 'wiki-updated' -and $resolved) {
        $prerequisites = @('merge-completed', 'deployment-completed', 'smoke-tests-passed')
        foreach ($entry in $state.steps) {
            if ($entry.id -in $prerequisites -and ($entry.status -cne 'Completed' -or [string]::IsNullOrWhiteSpace($entry.evidence))) {
                throw "Рішення щодо Wiki неможливе без підтвердження $($entry.id)."
            }
        }
    }
    if ($Step -eq 'github-project-updated' -and $resolved) {
        $wiki = $state.steps | Where-Object id -eq 'wiki-updated'
        if ($wiki.status -cnotin @('Completed', 'Not Applicable') -or [string]::IsNullOrWhiteSpace($wiki.evidence)) {
            throw 'Перед завершенням синхронізації Project потрібне рішення щодо Wiki.'
        }
    }
    if ($Step -eq 'wiki-updated' -and ($stepState.status -cne $Status -or $stepState.evidence -cne $Evidence)) {
        Reset-WorkflowSteps @('github-project-updated')
    }
    $stepState.status = $Status
    if ($PSBoundParameters.ContainsKey('Evidence')) {
        $stepState.evidence = $Evidence
    }
    else {
        $stepState.evidence = $null
    }
    $stepState.revision = $state.revision
    $stepState.updatedAt = $now
    if ($Status -cne 'Completed') {
        switch ($Step) {
            'merge-completed' { Reset-WorkflowSteps @('deployment-completed', 'smoke-tests-passed', 'wiki-updated', 'github-project-updated') }
            'deployment-completed' { Reset-WorkflowSteps @('smoke-tests-passed', 'wiki-updated', 'github-project-updated') }
            'smoke-tests-passed' { Reset-WorkflowSteps @('wiki-updated', 'github-project-updated') }
        }
    }
}

$shouldWrite = -not $DryRun -and (
    $PSBoundParameters.ContainsKey('Step') -or
    $PSBoundParameters.ContainsKey('Blocker') -or
    $PSBoundParameters.ContainsKey('Revision') -or
    $prChanged -or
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
