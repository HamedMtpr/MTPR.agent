param(
    [AllowEmptyString()]
    [string] $TestExitCode,
    [string] $CoverageReport
)

if ($TestExitCode -cne '0') {
    Write-Error "Test execution did not succeed (exit code: '$TestExitCode')."
    exit 1
}

try {
    [xml] $report = Get-Content -LiteralPath $CoverageReport -Raw -ErrorAction Stop
    if ($report.DocumentElement.Name -cne 'coverage') {
        throw 'The report does not contain a coverage root element.'
    }

    foreach ($metric in @('lines', 'branches')) {
        [long] $covered = 0
        [long] $valid = 0
        $coveredValue = $report.DocumentElement.GetAttribute("$metric-covered")
        $validValue = $report.DocumentElement.GetAttribute("$metric-valid")
        if (-not [long]::TryParse($coveredValue, [ref] $covered) -or
            -not [long]::TryParse($validValue, [ref] $valid) -or
            $valid -le 0 -or $covered -ne $valid) {
            throw "Expected 100% $metric coverage with a nonzero total; got $coveredValue/$validValue."
        }
        Write-Output "$metric coverage: $covered/$valid"
    }
}
catch {
    Write-Error "Coverage validation failed: $_"
    exit 1
}
