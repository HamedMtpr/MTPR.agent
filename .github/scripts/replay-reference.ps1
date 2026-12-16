# Replays the recordings of the validation rounds on the agent of this checkout, and compares every run with the outcome that the
# reference file expects. A run that passes or fails otherwise than the reference says, ends otherwise or is continued otherwise is
# a different outcome, and the script fails. A run with the expected outcome after another number of iterations or model calls took
# another way to it; that is reported as a warning. With -ThroughService every run works in a session of the agent service, which the
# evaluation runner starts for it and drives through the protocol; the reference is the same, because the outcome must not change.
# The solution has to be built in the configuration that the script is given. Runs on Windows PowerShell 5.1 and on PowerShell 7.
param(
    # The reference: the rounds, the directory of the recordings of each, and the outcome that every run of a round is expected to have.
    [string] $Reference = 'evaluation/validation/replay-reference.json',
    # The directory that receives one directory with the runs of every round. It must not hold a directory of a round yet.
    [string] $Output = 'replays',
    # The names of the rounds to replay, separated by spaces or commas. Every round of the reference when empty.
    [string] $Rounds = '',
    [string] $Configuration = 'Release',
    # Replays every run through the agent service.
    [switch] $ThroughService
)

$ErrorActionPreference = 'Stop'

# The path that the file system knows, also for a checkout on a network share.
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../..')).ProviderPath
$utf8 = New-Object System.Text.UTF8Encoding $false
$inActions = $env:GITHUB_ACTIONS -eq 'true'

function Write-Annotation([string] $Level, [string] $Text) {
    if ($inActions) {
        Write-Output ("::{0}::{1}" -f $Level, $Text)
    }
}

function Get-FullPath([string] $Path) {
    if ([System.IO.Path]::IsPathRooted($Path)) {
        return [System.IO.Path]::GetFullPath($Path)
    }

    return [System.IO.Path]::GetFullPath((Join-Path $repository $Path))
}

$referenceFile = Get-FullPath $Reference
$outputDirectory = Get-FullPath $Output
# Variable names do not differ by case: this one must not be the parameter $Reference, which holds a path.
$expectations = [System.IO.File]::ReadAllText($referenceFile) | ConvertFrom-Json
$known = @($expectations.rounds | ForEach-Object { [string] $_.name })
$wanted = @($Rounds -split '[\s,]+' | Where-Object { $_ })

foreach ($name in $wanted) {
    if ($known -notcontains $name) {
        throw ("The reference has no round '{0}'. Its rounds are: {1}." -f $name, ($known -join ', '))
    }
}

$selected = @($expectations.rounds | Where-Object { $wanted.Count -eq 0 -or $wanted -contains [string] $_.name })
$binaries = Join-Path $repository ("tools/MTPR.Agent.Evaluation/bin/{0}" -f $Configuration)
$evaluation = Get-ChildItem -Path $binaries -Recurse -Filter 'MTPR.Agent.Evaluation.dll' -ErrorAction SilentlyContinue | Select-Object -First 1

if ($null -eq $evaluation) {
    throw ("The evaluation runner is not built in '{0}'. Build the solution in the configuration {1} first." -f $binaries, $Configuration)
}

New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null
$rows = New-Object System.Collections.Generic.List[object]
$problems = New-Object System.Collections.Generic.List[string]

# The evaluation finds the scenarios of the repository from the current directory.
Push-Location $repository

try {
    foreach ($round in $selected) {
        $name = [string] $round.name
        $roundOutput = Join-Path $outputDirectory $name

        if (Test-Path $roundOutput) {
            throw ("The directory '{0}' exists already. Name another directory with -Output." -f $roundOutput)
        }

        $expectedRuns = @($round.runs.PSObject.Properties)
        $scenarios = @($expectedRuns | ForEach-Object { $_.Name })
        $recordings = Get-FullPath ([string] $round.recordings)
        Write-Output ''
        Write-Output ("Round {0}: {1} run(s) from '{2}'" -f $name, $scenarios.Count, $round.recordings)

        $label = if ($ThroughService) { "$name, replayed through the agent service" } else { "$name, replayed" }
        $arguments = @('run') + $scenarios + @('--replay', $recordings, '--output', $roundOutput, '--label', $label)

        if ($ThroughService) {
            $arguments += '--through-service'
        }
        & dotnet $evaluation.FullName @arguments
        $exitCode = $LASTEXITCODE

        # 0: every run passed its checks; 3: a run did not, which the reference can expect. Anything else is a failure of the command.
        if ($exitCode -ne 0 -and $exitCode -ne 3) {
            $problems.Add(("The replay of the round {0} could not be done (exit code {1})." -f $name, $exitCode))
        }

        foreach ($property in $expectedRuns) {
            $scenario = $property.Name
            $expected = $property.Value
            $resultFile = Join-Path (Join-Path $roundOutput $scenario) 'result.json'
            $row = [ordered] @{
                Round = $name
                Scenario = $scenario
                Expected = ''
                Actual = 'no result'
                Iterations = ''
                ModelCalls = ''
                Verdict = 'DIFFERENT OUTCOME'
            }
            $expectedOutcome = '{0}, {1}{2}' -f $(if ($expected.passed) { 'passed' } else { 'not passed' }), $expected.status, $(if ($expected.continued) { ', continued' } else { '' })
            $row.Expected = $expectedOutcome

            if (Test-Path $resultFile) {
                $result = [System.IO.File]::ReadAllText($resultFile) | ConvertFrom-Json
                $actualOutcome = '{0}, {1}{2}' -f $(if ($result.passed) { 'passed' } else { 'not passed' }), $result.status, $(if ($result.continued) { ', continued' } else { '' })
                $row.Actual = $actualOutcome
                $row.Iterations = '{0} (expected {1})' -f $result.usage.iterations, $expected.iterations
                $row.ModelCalls = '{0} (expected {1})' -f $result.usage.modelCalls, $expected.modelCalls

                if ($actualOutcome -ne $expectedOutcome) {
                    $row.Verdict = 'DIFFERENT OUTCOME'
                    $problems.Add(("{0}/{1}: expected '{2}', replayed '{3}'." -f $name, $scenario, $expectedOutcome, $actualOutcome))
                }
                elseif ([int] $result.usage.iterations -ne [int] $expected.iterations -or [int] $result.usage.modelCalls -ne [int] $expected.modelCalls) {
                    $row.Verdict = 'same outcome, another way'
                    Write-Annotation 'warning' ("{0}/{1} reached its expected outcome after {2} iteration(s) and {3} model call(s); the reference has {4} and {5}." -f $name, $scenario, $result.usage.iterations, $result.usage.modelCalls, $expected.iterations, $expected.modelCalls)
                }
                else {
                    $row.Verdict = 'as expected'
                }
            }
            else {
                $problems.Add(("{0}/{1}: the replay left no result." -f $name, $scenario))
            }

            $rows.Add([pscustomobject] $row)
        }
    }
}
finally {
    Pop-Location
}

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add($(if ($ThroughService) { '# Replay of the validation rounds through the agent service' } else { '# Replay of the validation rounds' }))
$lines.Add('')
$lines.Add(("{0} of {1} run(s) replayed as the reference expects. Reference: ``{2}``." -f @($rows | Where-Object { $_.Verdict -ne 'DIFFERENT OUTCOME' }).Count, $rows.Count, $Reference))
$lines.Add('')
$lines.Add('| Round | Scenario | Expected | Replayed | Iterations | Model calls | Verdict |')
$lines.Add('|---|---|---|---|---|---|---|')

foreach ($row in $rows) {
    $lines.Add(("| {0} | {1} | {2} | {3} | {4} | {5} | {6} |" -f $row.Round, $row.Scenario, $row.Expected, $row.Actual, $row.Iterations, $row.ModelCalls, $row.Verdict))
}

if ($problems.Count -gt 0) {
    $lines.Add('')
    $lines.Add('## What differs')
    $lines.Add('')

    foreach ($problem in $problems) {
        $lines.Add('- ' + $problem)
    }

    $lines.Add('')
    $lines.Add('A different outcome shows that the agent now does something else with the answers of a real model. When the change that causes it is intended, update the reference file and the replay report of the round with it.')
}

$summary = ($lines -join "`n") + "`n"
[System.IO.File]::WriteAllText((Join-Path $outputDirectory 'summary.md'), $summary, $utf8)
Write-Output ''
Write-Output $summary

if ($env:GITHUB_STEP_SUMMARY) {
    [System.IO.File]::AppendAllText($env:GITHUB_STEP_SUMMARY, $summary, $utf8)
}

foreach ($problem in $problems) {
    Write-Annotation 'error' $problem
}

if ($problems.Count -gt 0) {
    exit 1
}

exit 0
