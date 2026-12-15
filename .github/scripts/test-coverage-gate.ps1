$ErrorActionPreference = 'Continue'
$validator = Join-Path $PSScriptRoot 'check-coverage-gate.ps1'
$shell = (Get-Process -Id $PID).Path
$resultsDirectory = Join-Path (Get-Location) 'TestResults'
New-Item -ItemType Directory -Path $resultsDirectory -Force | Out-Null
$report = Join-Path $resultsDirectory ("coverage-gate-$([guid]::NewGuid()).xml")

try {
    $cases = @(
        @{ Name = 'complete'; TestExitCode = '0'; Xml = '<coverage lines-covered="10" lines-valid="10" branches-covered="4" branches-valid="4" />'; Expected = 0 },
        @{ Name = 'test failure'; TestExitCode = '1'; Xml = '<coverage lines-covered="10" lines-valid="10" branches-covered="4" branches-valid="4" />'; Expected = 1 },
        @{ Name = 'missing test status'; TestExitCode = ''; Xml = '<coverage lines-covered="10" lines-valid="10" branches-covered="4" branches-valid="4" />'; Expected = 1 },
        @{ Name = 'uncovered line'; TestExitCode = '0'; Xml = '<coverage lines-covered="9" lines-valid="10" branches-covered="4" branches-valid="4" />'; Expected = 1 },
        @{ Name = 'uncovered branch'; TestExitCode = '0'; Xml = '<coverage lines-covered="10" lines-valid="10" branches-covered="3" branches-valid="4" />'; Expected = 1 },
        @{ Name = 'more covered than valid'; TestExitCode = '0'; Xml = '<coverage lines-covered="11" lines-valid="10" branches-covered="4" branches-valid="4" />'; Expected = 1 },
        @{ Name = 'empty coverage'; TestExitCode = '0'; Xml = '<coverage lines-covered="0" lines-valid="0" branches-covered="0" branches-valid="0" />'; Expected = 1 },
        @{ Name = 'malformed report'; TestExitCode = '0'; Xml = '<coverage'; Expected = 1 },
        @{ Name = 'report only, complete'; TestExitCode = '0'; Xml = '<coverage lines-covered="10" lines-valid="10" branches-covered="4" branches-valid="4" />'; Expected = 0; ReportOnly = $true },
        @{ Name = 'report only, uncovered line and branch'; TestExitCode = '0'; Xml = '<coverage lines-covered="9" lines-valid="10" branches-covered="3" branches-valid="4" />'; Expected = 0; ReportOnly = $true },
        @{ Name = 'report only, test failure'; TestExitCode = '1'; Xml = '<coverage lines-covered="10" lines-valid="10" branches-covered="4" branches-valid="4" />'; Expected = 1; ReportOnly = $true },
        @{ Name = 'report only, empty coverage'; TestExitCode = '0'; Xml = '<coverage lines-covered="0" lines-valid="0" branches-covered="0" branches-valid="0" />'; Expected = 1; ReportOnly = $true },
        @{ Name = 'report only, malformed report'; TestExitCode = '0'; Xml = '<coverage'; Expected = 1; ReportOnly = $true }
    )

    foreach ($case in $cases) {
        [System.IO.File]::WriteAllText($report, $case.Xml)
        if ($case.ReportOnly) {
            & $shell -NoProfile -File $validator -TestExitCode $case.TestExitCode -CoverageReport $report -ReportOnly *> $null
        }
        else {
            & $shell -NoProfile -File $validator -TestExitCode $case.TestExitCode -CoverageReport $report *> $null
        }
        if ($LASTEXITCODE -ne $case.Expected) {
            throw "Coverage gate case '$($case.Name)' returned $LASTEXITCODE; expected $($case.Expected)."
        }
    }

    Remove-Item -LiteralPath $report
    foreach ($reportOnly in @($false, $true)) {
        if ($reportOnly) {
            & $shell -NoProfile -File $validator -TestExitCode '0' -CoverageReport $report -ReportOnly *> $null
        }
        else {
            & $shell -NoProfile -File $validator -TestExitCode '0' -CoverageReport $report *> $null
        }
        if ($LASTEXITCODE -ne 1) {
            throw "Coverage gate accepted a missing report (report only: $reportOnly)."
        }
    }
    Write-Output 'Coverage gate checks passed.'
    $global:LASTEXITCODE = 0
}
finally {
    if (Test-Path -LiteralPath $report) {
        Remove-Item -LiteralPath $report
    }
}
