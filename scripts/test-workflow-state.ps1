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
        throw "workflow-state.ps1 завершився з кодом $exitCode`n$text`n$stderr"
    }
    [pscustomobject]@{ ExitCode = $exitCode; Text = $text }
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

try {
    [void](New-Item -ItemType Directory -Path $scriptsDirectory -Force)
    $script:copiedScript = Join-Path $scriptsDirectory 'workflow-state.ps1'
    Copy-Item -LiteralPath $sourceScript -Destination $script:copiedScript
    & git -C $repoRoot init --quiet
    if ($LASTEXITCODE -ne 0) { throw 'Не вдалося виконати git init у тимчасовому репозиторії.' }
    $gitDir = (& git -C $repoRoot rev-parse --git-common-dir | Select-Object -Last 1).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Не вдалося визначити git-common-dir у тимчасовому репозиторії.' }
    if (-not [IO.Path]::IsPathRooted($gitDir)) { $gitDir = Join-Path $repoRoot $gitDir }
    $script:stateDirectory = Join-Path $gitDir 'codex-sdlc'

    $key = 'self-check'
    $dry = Invoke-Workflow @('-Key', $key, '-Step', 'tests-executed', '-Status', 'Completed', '-Evidence', 'dry-run-check', '-DryRun')
    $dryState = Read-JsonOutput $dry.Text
    Assert (@($dryState.steps).Count -eq 17) 'має бути визначено рівно 17 кроків'
    Assert (-not (Test-Path -LiteralPath (Join-Path $script:stateDirectory "$key.json"))) 'dry-run не має створювати файл'
    Assert (-not (Test-Path -LiteralPath $script:stateDirectory)) 'dry-run не має створювати директорію стану'
    $blocked = Invoke-Workflow @('-Key', $key, '-Gate', 'develop') -AllowFailure
    Assert ($blocked.ExitCode -ne 0) 'не можна починати розробку без Issue та гілки'
    Assert (-not (Test-Path -LiteralPath $script:stateDirectory)) 'перевірка передумов не створює журнал'

    $initial = Invoke-Workflow @('-Key', $key)
    $initialState = Read-JsonOutput $initial.Text
    Assert ((Read-State $key).steps.Count -eq 17) 'первинний стан має зберегти 17 кроків'
    Assert ($initialState.steps[0].status -eq 'Pending') 'новий стан має починатися з Pending'

    $beforeDryRun = [IO.File]::ReadAllBytes((Join-Path $script:stateDirectory "$key.json"))
    $dryAgain = Invoke-Workflow @('-Key', $key, '-Step', 'tests-executed', '-Status', 'Completed', '-Evidence', 'dry-run-check', '-DryRun')
    [void](Read-JsonOutput $dryAgain.Text)
    $afterDryRun = [IO.File]::ReadAllBytes((Join-Path $script:stateDirectory "$key.json"))
    Assert ([Linq.Enumerable]::SequenceEqual[byte]($beforeDryRun, $afterDryRun)) 'dry-run не має змінювати наявний файл'

    $missingEvidence = Invoke-Workflow @('-Key', $key, '-Step', 'implementation-completed', '-Status', 'Completed') -AllowFailure
    Assert ($missingEvidence.ExitCode -ne 0) 'завершення кроку без -Evidence має відхилятися'
    $complete = Invoke-Workflow @('-Key', $key, '-Step', 'implementation-completed', '-Status', 'Completed', '-Evidence', 'reviewed change')
    [void](Read-JsonOutput $complete.Text)
    $second = Invoke-Workflow @('-Key', $key, '-Step', 'issue-created', '-Status', 'Completed', '-Evidence', 'issue #1')
    [void](Read-JsonOutput $second.Text)
    $saved = Read-State $key
    Assert (($saved.steps | Where-Object id -eq 'implementation-completed').evidence -eq 'reviewed change') 'повторний запуск має зберігати попереднє evidence'
    Assert (($saved.steps | Where-Object id -eq 'issue-created').status -eq 'Completed') 'повторний запуск має зберігати нове оновлення'

    foreach ($attempt in 1..3) {
        $result = Invoke-Workflow @('-Key', $key, '-Blocker', 'fix-needed')
        [void](Read-JsonOutput $result.Text)
    }
    $beforeFourth = [IO.File]::ReadAllBytes((Join-Path $script:stateDirectory "$key.json"))
    $fourth = Invoke-Workflow @('-Key', $key, '-Blocker', 'fix-needed') -AllowFailure
    Assert ($fourth.ExitCode -ne 0) 'четверта спроба для блокера має відхилятися'
    $afterFourth = [IO.File]::ReadAllBytes((Join-Path $script:stateDirectory "$key.json"))
    Assert ([Linq.Enumerable]::SequenceEqual[byte]($beforeFourth, $afterFourth)) 'відхилена четверта спроба не має змінювати стан'
    Assert ((Read-State $key).blockers[0].attempts -eq 3) 'мають зберегтися рівно три спроби'

    $outsideKey = '../escape'
    $outsidePath = Join-Path $script:stateDirectory "$outsideKey.json"
    $traversal = Invoke-Workflow @('-Key', $outsideKey) -AllowFailure
    Assert ($traversal.ExitCode -ne 0) 'небезпечний ключ шляху має відхилятися'
    Assert (-not (Test-Path -LiteralPath $outsidePath)) 'спроба обходу шляху не має створювати файл'

    $revisionA = 'abcdef0123456789'
    foreach ($step in @('code-review-passed', 'tests-executed', 'ci-passed', 'independent-review-completed', 'implementation-completed')) {
        $result = Invoke-Workflow @('-Key', $key, '-Step', $step, '-Status', 'Completed', '-Evidence', 'verified', '-Revision', $revisionA)
        [void](Read-JsonOutput $result.Text)
    }
    $revisionB = '1234567890abcdef'
    $revisionResult = Invoke-Workflow @('-Key', $key, '-Revision', $revisionB)
    $revisionState = Read-JsonOutput $revisionResult.Text
    foreach ($stale in @('code-review-passed', 'tests-executed', 'ci-passed', 'independent-review-completed')) {
        $stepState = $revisionState.steps | Where-Object id -eq $stale
        Assert ($stepState.status -eq 'Pending' -and $null -eq $stepState.evidence -and $null -eq $stepState.revision) "зміна ревізії має скинути $stale"
    }
    $unchanged = $revisionState.steps | Where-Object id -eq 'implementation-completed'
    Assert ($unchanged.status -eq 'Completed' -and $unchanged.evidence -eq 'verified') 'зміна ревізії не має скидати інші кроки'

    $staleGate = Invoke-Workflow @('-Key', $key, '-Gate', 'merge', '-Revision', $revisionA) -AllowFailure
    Assert ($staleGate.ExitCode -ne 0) 'стара ревізія не допускається'
    foreach ($gate in @('prepare','merge','deploy','done')) {
        $incomplete = Invoke-Workflow @('-Key', $key, '-Gate', $gate, '-Revision', $revisionB) -AllowFailure
        Assert ($incomplete.ExitCode -ne 0) "неповний журнал не допускає $gate"
    }
    $headSha = 'a' * 40
    $baseSha = 'b' * 40
    $otherSha = 'c' * 40
    $null = & $script:copiedScript -Key $key -HeadSha $headSha -BaseSha $baseSha
    foreach ($item in $revisionState.steps) {
        $status = if ($item.id -eq 'github-approvals-received') { 'Not Applicable' } else { 'Completed' }
        $null = & $script:copiedScript -Key $key -Step $item.id -Status $status -Evidence 'fixture'
    }
    foreach ($gate in @('develop','prepare','merge','deploy','done')) {
        $ready = & $script:copiedScript -Key $key -Gate $gate -Revision $revisionB -HeadSha $headSha -BaseSha $baseSha | ConvertFrom-Json
        Assert ($ready.ready -eq $true) "повний журнал допускає $gate"
    }
    $mergeArgs = @('-Key', $key, '-Gate', 'merge', '-Revision', $revisionB)
    $missingRefs = Invoke-Workflow $mergeArgs -AllowFailure
    Assert ($missingRefs.ExitCode -ne 0) 'merge потребує обох SHA'
    $newHead = Invoke-Workflow ($mergeArgs + @('-HeadSha', $otherSha, '-BaseSha', $baseSha)) -AllowFailure
    Assert ($newHead.ExitCode -ne 0) 'новий head блокує merge'
    $newBase = Invoke-Workflow ($mergeArgs + @('-HeadSha', $headSha, '-BaseSha', $otherSha)) -AllowFailure
    Assert ($newBase.ExitCode -ne 0) 'нова база блокує merge'
    $null = & $script:copiedScript -Key $key -Step ci-passed -Status Failed -Evidence 'fixture'
    $failedCi = Invoke-Workflow ($mergeArgs + @('-HeadSha', $headSha, '-BaseSha', $baseSha)) -AllowFailure
    Assert ($failedCi.ExitCode -ne 0) 'невдалий CI блокує злиття'
    $null = & $script:copiedScript -Key $key -Step ci-passed -Status Completed -Evidence 'fixture'
    foreach ($pair in @(@($otherSha, $baseSha), @($headSha, $otherSha))) {
        $changed = & $script:copiedScript -Key $key -HeadSha $pair[0] -BaseSha $pair[1] -DryRun | ConvertFrom-Json
        foreach ($id in @('ci-passed', 'independent-review-completed', 'github-approvals-received')) {
            Assert (($changed.steps | Where-Object id -eq $id).status -eq 'Pending') "зміна SHA скидає $id"
        }
    }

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
