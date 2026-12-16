param(
    [AllowEmptyString()]
    [string] $TestExitCode,
    [string] $CoverageReport,
    # Names the coverage in the notice that GitHub Actions shows, such as the operating system of the job.
    [string] $Label = ''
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

    $measured = @()
    $incomplete = @()
    foreach ($metric in @('lines', 'branches')) {
        [long] $covered = 0
        [long] $valid = 0
        $coveredValue = $report.DocumentElement.GetAttribute("$metric-covered")
        $validValue = $report.DocumentElement.GetAttribute("$metric-valid")
        if (-not [long]::TryParse($coveredValue, [ref] $covered) -or
            -not [long]::TryParse($validValue, [ref] $valid) -or
            $valid -le 0 -or $covered -gt $valid) {
            throw "Expected $metric coverage with a nonzero total; got $coveredValue/$validValue."
        }
        if ($covered -ne $valid) {
            $incomplete += "$metric $covered/$valid"
        }
        $measured += ('{0} {1}/{2} ({3:0.##}%)' -f $metric, $covered, $valid, (100.0 * $covered / $valid))
        Write-Output "$metric coverage: $covered/$valid"
    }

    if ($env:GITHUB_ACTIONS -eq 'true') {
        $title = if ($Label) { "Coverage ($Label)" } else { 'Coverage' }
        Write-Output ("::notice title={0}::{1}" -f $title, ($measured -join ', '))
    }

    if ($incomplete.Count -gt 0) {
        throw ("Expected 100% coverage; got {0}." -f ($incomplete -join ', '))
    }
}
catch {
    Write-Error "Coverage validation failed: $_"
    exit 1
}
