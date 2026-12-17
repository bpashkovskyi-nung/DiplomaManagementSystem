[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $ResultsPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $ResultsPath).Path
$generator = Join-Path $root 'tools/reportgenerator.exe'
if (-not (Test-Path -LiteralPath $generator -PathType Leaf)) {
    throw 'ReportGenerator не знайдено в каталозі results/tools.'
}

$summaries = foreach ($kind in @('unit', 'integration')) {
    $reports = @(Get-ChildItem -LiteralPath (Join-Path $root $kind) -Recurse -Filter 'coverage.cobertura.xml' -File)
    if ($reports.Count -eq 0) { throw "Немає звітів покриття для $kind." }
    $target = Join-Path $root "separate/$kind"
    $inputs = ($reports.FullName -join ';')
    & $generator "-reports:$inputs" "-targetdir:$target" `
        '-reporttypes:Cobertura;TextSummary' `
        '-assemblyfilters:+DiplomaManagementSystem.Domain;+DiplomaManagementSystem.Application;+DiplomaManagementSystem.Infrastructure;+DiplomaManagementSystem.Web' `
        '-filefilters:-**/Migrations/**' | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "ReportGenerator для $kind завершився з кодом $LASTEXITCODE." }
    [xml] $xml = Get-Content -Raw -LiteralPath (Join-Path $target 'Cobertura.xml')
    $coverage = $xml.DocumentElement
    if ([int]$coverage.GetAttribute('lines-valid') -le 0 -or [int]$coverage.GetAttribute('branches-valid') -le 0) {
        throw "Порожній звіт покриття для $kind."
    }
    [pscustomobject]@{
        suite = $kind
        linesCovered = [int]$coverage.GetAttribute('lines-covered')
        linesValid = [int]$coverage.GetAttribute('lines-valid')
        lineRate = [double]$coverage.GetAttribute('line-rate')
        branchesCovered = [int]$coverage.GetAttribute('branches-covered')
        branchesValid = [int]$coverage.GetAttribute('branches-valid')
        branchRate = [double]$coverage.GetAttribute('branch-rate')
    }
}
if ($summaries[0].linesValid -ne $summaries[1].linesValid -or
    $summaries[0].branchesValid -ne $summaries[1].branchesValid) {
    throw 'Знаменники unit та integration відрізняються. Перевір збірки та фільтри.'
}
$summaries | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $root 'separate/summary.json') -Encoding utf8
$summaries | Format-Table -AutoSize
