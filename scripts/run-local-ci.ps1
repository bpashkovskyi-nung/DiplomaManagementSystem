[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($PSVersionTable.PSVersion.Major -lt 7) {
    throw 'Потрібен PowerShell 7 або новіший.'
}
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'Не знайдено .NET SDK команду dotnet.'
}
if (-not [string]::IsNullOrWhiteSpace($env:DIPLOMA_INTEGRATION_PG)) {
    throw 'DIPLOMA_INTEGRATION_PG задано. Щоб не торкнутися невідомої бази, прибери змінну або запусти gate в чистому shell.'
}

$repoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$runId = [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ') + '-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
$resultsRoot = Join-Path $repoRoot (Join-Path 'artifacts/coverage/local' $runId)
$unitResults = Join-Path $resultsRoot 'unit'
$integrationResults = Join-Path $resultsRoot 'integration'
$toolPath = Join-Path $resultsRoot 'tools'
$mergedCoverage = Join-Path $resultsRoot 'merged'

function Invoke-DotNetStep([string] $Name, [string[]] $Arguments) {
    Write-Host "=== $Name ==="
    & dotnet @Arguments
    $exitCode = $LASTEXITCODE
    if ($exitCode -ne 0) {
        throw "Крок '$Name' завершився з кодом $exitCode. Коміт заборонено; виправ помилку й запусти gate повністю ще раз."
    }
    Write-Host "=== ${Name}: успішно ==="
}

Push-Location $repoRoot
$priorTelemetryOptOut = $env:DOTNET_CLI_TELEMETRY_OPTOUT
$priorSkipFirstTimeExperience = $env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
try {
    [void](New-Item -ItemType Directory -Path $unitResults -Force)
    [void](New-Item -ItemType Directory -Path $integrationResults -Force)
    [void](New-Item -ItemType Directory -Path $toolPath -Force)

    Invoke-DotNetStep 'Restore' @('restore', '--disable-build-servers')
    Invoke-DotNetStep 'Build' @('build', '--no-restore', '-c', 'Release', '--disable-build-servers')
    Invoke-DotNetStep 'Format' @('format', '--verify-no-changes', '--severity', 'error', '--verbosity', 'quiet')
    Invoke-DotNetStep 'Unit Tests' @(
        'test', '--no-build', '-c', 'Release', '--disable-build-servers', '--filter', 'FullyQualifiedName!~Integration',
        '--settings', 'coverlet.runsettings', '--collect', 'XPlat Code Coverage',
        '--results-directory', $unitResults
    )

    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
        throw 'Для Integration Tests потрібен Docker CLI та доступний Docker daemon. Встанови й запусти Docker вручну, потім повтори gate.'
    }

    Write-Host '=== Docker availability ==='
    & docker info *> $null
    $dockerInfoExitCode = $LASTEXITCODE
    if ($dockerInfoExitCode -ne 0) {
        throw "Docker daemon недоступний (docker info завершився з кодом $dockerInfoExitCode). Запусти Docker вручну й повтори gate; інтеграційні тести пропускати не можна."
    }
    Write-Host '=== Docker availability: доступний ==='

    Invoke-DotNetStep 'Integration Tests' @(
        'test', 'tests/DiplomaManagementSystem.Integration.Tests', '--no-build', '-c', 'Release', '--disable-build-servers',
        '--settings', 'coverlet.runsettings', '--collect', 'XPlat Code Coverage',
        '--results-directory', $integrationResults
    )

    Invoke-DotNetStep 'Install Coverage Tool' @(
        'tool', 'install', '--tool-path', $toolPath, 'dotnet-reportgenerator-globaltool', '--version', '5.5.10'
    )
    [void](New-Item -ItemType Directory -Path $mergedCoverage -Force)
    $reportGenerator = Join-Path $toolPath 'reportgenerator.exe'
    if (-not (Test-Path -LiteralPath $reportGenerator -PathType Leaf)) {
        throw 'Не знайдено ReportGenerator після успішного встановлення інструмента.'
    }
    Write-Host '=== Merged Coverage Gate ==='
    & $reportGenerator `
        "-reports:$resultsRoot/**/coverage.cobertura.xml" `
        "-targetdir:$mergedCoverage" `
        '-reporttypes:Cobertura;TextSummary' `
        '-assemblyfilters:+DiplomaManagementSystem.Domain;+DiplomaManagementSystem.Application;+DiplomaManagementSystem.Infrastructure;+DiplomaManagementSystem.Web' `
        '-filefilters:-**/Migrations/**' `
        'minimumCoverageThresholds:lineCoverage=90'
    $coverageExitCode = $LASTEXITCODE
    if ($coverageExitCode -ne 0) {
        throw "Крок 'Merged Coverage Gate' завершився з кодом $coverageExitCode. Коміт заборонено."
    }

    [pscustomobject]@{
        result = 'passed'
        branch = (& git branch --show-current | Select-Object -Last 1).Trim()
        results = $resultsRoot
        steps = @('Restore', 'Build', 'Format', 'Unit Tests', 'Integration Tests', 'Merged Coverage Gate')
    } | ConvertTo-Json -Compress
}
finally {
    if ($null -eq $priorTelemetryOptOut) {
        Remove-Item Env:DOTNET_CLI_TELEMETRY_OPTOUT -ErrorAction SilentlyContinue
    }
    else {
        $env:DOTNET_CLI_TELEMETRY_OPTOUT = $priorTelemetryOptOut
    }
    if ($null -eq $priorSkipFirstTimeExperience) {
        Remove-Item Env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE -ErrorAction SilentlyContinue
    }
    else {
        $env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = $priorSkipFirstTimeExperience
    }
    Pop-Location
}
