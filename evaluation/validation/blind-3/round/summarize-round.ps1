# Writes the summary of the third blind round: what every run shows about the questions that the round was designed to answer.
# The questions, and what counts as an answer to each, were written down before the round, in DESIGN.md. This script only counts:
# it reads the result and the recording of every run and looks for the texts that the agent sends since its fixes.
# It judges no run. A run passes or does not pass by its checks, as its result says.
param(
    # The plan of the round; plan.json next to this script when omitted.
    [string]$PlanFile,
    # The directory that holds the runs; MTPR.Agent in the local application data when omitted.
    [string]$DataRoot,
    # Directories of runs to summarize in place of those of the plan, such as the runs of an earlier round.
    [string[]]$Runs,
    # The file of the summary; '<round>-summary.md' in the directory of the runs when omitted.
    [string]$Output
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path

if (-not $PlanFile) {
    $PlanFile = Join-Path $root 'plan.json'
}

if (-not $DataRoot) {
    $DataRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MTPR.Agent'
}

$utf8 = New-Object System.Text.UTF8Encoding $false

# The texts of the agent that show what it did. Each one is the text of the commit that the comment names.
$rejectedMarker = 'The task is not complete yet. Fix the following before the final answer:'   # b530749: an answer that is not accepted
$reminderMarker = 'Call the tools that this needs, each in a fenced block named tool_call'      # b530749: how the work goes on
$insufficientMarker = 'The reviewer found its input insufficient. It said:'                    # 885aeb1: what the reviewer lacks
$lookupPattern = 'Documentation that the author looked up: (none|\d+ search\(es\))'            # 885aeb1: what the author looked up
$foreignMarker = 'cannot be read as a tool call, so nothing was executed'                      # 226ee45: a call in another form
$unknownPattern = "Unknown tool '([^']+)'\. The tools are:"                                    # c6070fd: a tool that does not exist
$directoryMarker = ' is a directory. Use list_directory'                                       # c6070fd: a directory read as a file
$fileMarker = ' is a file. Use read_file'                                                      # c6070fd: a file listed as a directory
$reviewerStart = 'Independently review the supplied task'
$stoppedPattern = '^Stopped after (\d+) consecutive iterations without a successful tool call\.'

# A final answer that the agent refused and that looks like a tool call after all: the markup of another protocol that the agent
# did not recognize. The agent of round 2 answered every such reply in this way.
$callLikePattern = '(?im)(\binvoke\s+name\s*=|<\s*/?\s*(tool_calls?|function_calls?)\b|"arguments"\s*:|^[ \t]*```[ \t]*\S*(tool|function))'

function Read-Json([string]$Path) {
    return ([System.IO.File]::ReadAllText($Path) | ConvertFrom-Json)
}

function Get-Text($Value) {
    if ($null -eq $Value) {
        return ''
    }

    return (@($Value) -join "`n")
}

function Get-ToolCalls($Result, [string]$Tool) {
    $found = @($Result.tools | Where-Object { $_.tool -eq $Tool })

    if ($found.Count -eq 0) {
        return 0
    }

    return [int]$found[0].calls
}

# What the recording of a run shows: the reviews, and the texts with which the agent answered a mistake of the model.
function Get-RecordingFacts([string]$File) {
    $facts = [ordered]@{
        Read = $false
        Reviews = @()
        Rejected = 0
        LongestRow = 0
        LastRow = 0
        RejectedThenCalled = 0
        Reminded = 0
        RejectedLikeCall = 0
        Insufficient = 0
        Foreign = 0
        ForeignThenCalled = 0
        Unknown = 0
        UnknownThenCalled = 0
        UnknownNames = @()
        WrongKind = 0
    }

    if (-not (Test-Path $File)) {
        return [pscustomobject]$facts
    }

    try {
        $recording = Read-Json $File
    }
    catch {
        return [pscustomobject]$facts
    }

    $facts.Read = $true
    $row = 0

    foreach ($exchange in @($recording.exchanges)) {
        $system = ''
        $user = ''
        $assistant = ''

        foreach ($message in @($exchange.added)) {
            if ($message.role -eq 'system') {
                $system = Get-Text $message.text
            }
            elseif ($message.role -eq 'user') {
                $user += "`n" + (Get-Text $message.text)
            }
            elseif ($message.role -eq 'assistant') {
                $assistant += "`n" + (Get-Text $message.text)
            }
        }

        $answer = ''

        if ($null -ne $exchange.answer) {
            $answer = Get-Text $exchange.answer.text
        }

        # The reply to this request calls a tool in the form of the agent.
        $calls = [regex]::IsMatch($answer, '(?m)^```tool_call\s*$')

        if ($system.StartsWith($reviewerStart)) {
            $lookups = [regex]::Match($user, $lookupPattern)
            $verdict = [regex]::Match($answer, '"complete"\s*:\s*(true|false)')
            $facts.Reviews += [pscustomobject]@{
                Lookups = if ($lookups.Success) { $lookups.Groups[1].Value } else { 'not named' }
                Complete = if ($verdict.Success) { $verdict.Groups[1].Value } else { 'unreadable' }
            }

            continue
        }

        if ($user.Contains($rejectedMarker)) {
            $facts.Rejected++
            $row++

            if ($row -gt $facts.LongestRow) {
                $facts.LongestRow = $row
            }

            if ($calls) {
                $facts.RejectedThenCalled++
            }

            if ($user.Contains($reminderMarker)) {
                $facts.Reminded++
            }

            if ([regex]::IsMatch($assistant, $callLikePattern)) {
                $facts.RejectedLikeCall++
            }
        }
        else {
            $row = 0
        }

        if ($user.Contains($insufficientMarker)) {
            $facts.Insufficient++
        }

        if ($user.Contains($foreignMarker)) {
            $facts.Foreign++

            if ($calls) {
                $facts.ForeignThenCalled++
            }
        }

        $unknown = [regex]::Matches($user, $unknownPattern)

        if ($unknown.Count -gt 0) {
            $facts.Unknown++
            $facts.UnknownNames += @($unknown | ForEach-Object { $_.Groups[1].Value })

            if ($calls) {
                $facts.UnknownThenCalled++
            }
        }

        if ($user.Contains($directoryMarker) -or $user.Contains($fileMarker)) {
            $facts.WrongKind++
        }
    }

    # The row that the recording ends with. A refusal that ends a run is sent to no model, so the recording does not hold it.
    $facts.LastRow = $row

    return [pscustomobject]$facts
}

# Every run of a directory with what its result and its recording show.
function Get-RunFacts([string]$Directory) {
    $all = @()

    if (-not (Test-Path $Directory)) {
        return $all
    }

    $set = Split-Path -Leaf $Directory
    $found = @(Get-ChildItem -Path $Directory -Directory -ErrorAction SilentlyContinue |
        Where-Object { Test-Path (Join-Path $_.FullName 'events.jsonl') } |
        Sort-Object { [int]('0' + ($_.Name -replace '\D', '')) }, Name)

    foreach ($item in $found) {
        $file = Join-Path $item.FullName 'result.json'

        if (-not (Test-Path $file)) {
            $answers = @(Get-Content -Path (Join-Path $item.FullName 'events.jsonl') | Where-Object { $_ -match '"kind":"model-responded"' }).Count
            $all += [pscustomobject]@{ Set = $set; Run = $item.Name; HasResult = $false; Answers = $answers }
            continue
        }

        $result = Read-Json $file
        $recording = Get-RecordingFacts (Join-Path $item.FullName 'recording.json')
        $stopped = [regex]::Match([string]$result.summary, $stoppedPattern)

        # An answer that the result counts and the recording does not hold ended the run. It extends the row that the recording ends with.
        $unsent = [math]::Max(0, [int]$result.usage.rejectedAnswers - $recording.Rejected)
        $longestRow = [math]::Max($recording.LongestRow, $recording.LastRow + $unsent)
        $all += [pscustomobject]@{
            Set = $set
            Run = $item.Name
            HasResult = $true
            Scenario = [string]$result.scenario
            Label = [string]$result.label
            Model = [string]$result.model.model
            Answers = [string]$result.model.answers
            Passed = [bool]$result.passed
            Status = [string]$result.status
            Continued = [bool]$result.continued
            Summary = [string]$result.summary
            StoppedAfter = if ($stopped.Success) { [int]$stopped.Groups[1].Value } else { 0 }
            NamesWhatIsMissing = ([string]$result.summary).Contains('The task is not complete:')
            Iterations = [int]$result.usage.iterations
            ModelCalls = [int]$result.usage.modelCalls
            ToolCalls = [int]$result.usage.toolCalls
            FailedToolCalls = [int]$result.usage.failedToolCalls
            RefusedToolCalls = [int]$result.usage.refusedToolCalls
            UnreadableToolCalls = [int]$result.usage.unreadableToolCalls
            RejectedAnswers = [int]$result.usage.rejectedAnswers
            LongestRow = $longestRow
            Minutes = [math]::Round([double]$result.usage.durationSeconds / 60, 1)
            Searches = Get-ToolCalls $result 'search_documentation'
            FailedChecks = @($result.checks | Where-Object { -not $_.passed } | ForEach-Object { [string]$_.name })
            Recording = $recording
        }
    }

    return $all
}

function Format-Passed($Run) {
    if ($Run.Passed) {
        return 'passed'
    }

    return 'NOT passed'
}

function Format-Status($Run) {
    if ($Run.Continued) {
        return ($Run.Status + ', continued')
    }

    return $Run.Status
}

$plan = $null
$sittings = @()
$log = $null

if ($Runs) {
    $directories = @($Runs | ForEach-Object { (Resolve-Path $_).Path })
    $title = 'Summary of the runs in ' + (($directories | ForEach-Object { "'" + (Split-Path -Leaf $_) + "'" }) -join ', ')

    if (-not $Output) {
        $Output = Join-Path (Get-Location).Path 'summary.md'
    }
}
else {
    $plan = Read-Json $PlanFile
    $sittings = @($plan.sittings)
    $runsRoot = Join-Path $DataRoot 'Runs'
    $directories = @($plan.parts.PSObject.Properties | ForEach-Object { Join-Path $runsRoot ([string]$_.Value.runs) })
    $title = "Summary of the blind round 3 ($($plan.round))"
    $logFile = Join-Path $runsRoot ($plan.round + '-log.json')

    if (Test-Path $logFile) {
        $log = Read-Json $logFile
    }

    if (-not $Output) {
        $Output = Join-Path $runsRoot ($plan.round + '-summary.md')
    }
}

$runFacts = @()

foreach ($directory in $directories) {
    $runFacts += @(Get-RunFacts $directory)
}

$ended = @($runFacts | Where-Object { $_.HasResult })
$givenUp = @($runFacts | Where-Object { -not $_.HasResult })

# The sitting of a run is the one whose label and scenarios the run has.
function Get-SittingId($Run) {
    foreach ($item in $sittings) {
        $part = $plan.parts.PSObject.Properties[[string]$item.part].Value
        $label = if ($item.label) { [string]$item.label } else { [string]$part.label }

        if ($Run.Set -eq [string]$part.runs -and $Run.Label -eq $label -and @($item.scenarios) -contains $Run.Scenario) {
            return [string]$item.id
        }
    }

    return '-'
}

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add("# $title")
$lines.Add('')
$lines.Add(("{0} run(s) ended and {1} of them passed their checks; {2} run(s) have no result." -f $ended.Count, @($ended | Where-Object { $_.Passed }).Count, $givenUp.Count))
$lines.Add('')
$lines.Add('The script counts what the results and the recordings hold. What counts as an answer to a question was fixed before the round, in `DESIGN.md`.')
$lines.Add('A count of 0 for a mistake of the model means that the round did not exercise the fix for it; it does not mean that the fix works.')
$lines.Add('')

if ($plan) {
    $lines.Add('## The plan and what ran')
    $lines.Add('')
    $lines.Add('| Sitting | Scenario | Planned model | Run | Model that answered | Checks | Status | Model calls | Minutes |')
    $lines.Add('|---|---|---|---|---|---|---|---:|---:|')

    foreach ($item in $sittings) {
        foreach ($scenario in @($item.scenarios)) {
            $run = @($ended | Where-Object { (Get-SittingId $_) -eq $item.id -and $_.Scenario -eq $scenario })
            $name = [string]$item.id

            if ($item.optional) {
                $name += ' (optional)'
            }

            if ($run.Count -eq 0) {
                $lines.Add(("| {0} | {1} | {2} | - | - | - | not run | - | - |" -f $name, $scenario, $item.model))
            }
            else {
                $model = $run[0].Model

                if ($model -ne [string]$item.model) {
                    $model += ' (DEVIATION)'
                }

                $lines.Add(("| {0} | {1} | {2} | {3}/{4} | {5} | {6} | {7} | {8} | {9} |" -f $name, $scenario, $item.model, $run[0].Set, $run[0].Run, $model, (Format-Passed $run[0]), (Format-Status $run[0]), $run[0].ModelCalls, $run[0].Minutes))
            }
        }
    }

    $lines.Add('')
    # The reference is the part A of the plan: every scenario once, with one model.
    $referenceSittings = @($sittings | Where-Object { $_.part -eq 'a' -and -not $_.optional })
    $referenceIds = @($referenceSittings | ForEach-Object { [string]$_.id })
    $referenceScenarios = @($referenceSittings | ForEach-Object { @($_.scenarios) }).Count
    $reference = @($ended | Where-Object { $referenceIds -contains (Get-SittingId $_) })

    if ($reference.Count -gt 0) {
        $lines.Add(("**Q5, the reference:** {0} of {1} run(s) of the part A passed; the part has {2} scenario(s)." -f @($reference | Where-Object { $_.Passed }).Count, $reference.Count, $referenceScenarios))
        $lines.Add('')
    }
}

$lines.Add('## Every run that ended')
$lines.Add('')
$lines.Add('| Run | Scenario | Model | Checks | Status | Iterations | Model calls | Tool calls | Failed | Refused | Unreadable | Rejected answers | Checks that did not pass |')
$lines.Add('|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---|')

foreach ($run in $ended) {
    $failed = if ($run.FailedChecks.Count -gt 0) { $run.FailedChecks -join '; ' } else { '-' }
    $lines.Add(("| {0}/{1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} | {9} | {10} | {11} | {12} | {13} |" -f $run.Set, $run.Run, $run.Scenario, $run.Model, (Format-Passed $run), (Format-Status $run), $run.Iterations, $run.ModelCalls, $run.ToolCalls, $run.FailedToolCalls, $run.RefusedToolCalls, $run.UnreadableToolCalls, $run.RejectedAnswers, $failed))
}

$lines.Add('')
$lines.Add('## Q1: the review of a task that names documentation outside of the repository')
$lines.Add('')
$lines.Add('Since the commit `885aeb1` the reviewer is given every search of the documentation with what it returned, and an incomplete review says what the reviewer found missing.')
$lines.Add('')
$reviewed = @($ended | Where-Object { $_.Scenario -eq 'use-knowledge' -or $_.Recording.Insufficient -gt 0 })

if ($reviewed.Count -eq 0) {
    $lines.Add('No run of `use-knowledge` has ended, and no review was called insufficient.')
}
else {
    $lines.Add('| Run | Scenario | Model | Searches of the documentation | What each review was given | Verdict of each review (complete) | Author told that the input was insufficient | Checks | What this shows |')
    $lines.Add('|---|---|---|---:|---|---|---:|---|---|')

    foreach ($run in $reviewed) {
        $reviews = @($run.Recording.Reviews)
        $given = if ($reviews.Count -gt 0) { ($reviews | ForEach-Object { $_.Lookups }) -join '; ' } else { 'no review' }
        $verdicts = if ($reviews.Count -gt 0) { ($reviews | ForEach-Object { $_.Complete }) -join '; ' } else { '-' }
        $withSearches = @($reviews | Where-Object { $_.Lookups -match 'search' })
        $blocked = @($withSearches | Where-Object { $_.Complete -eq 'false' })

        if (-not $run.Recording.Read) {
            $shows = 'The recording could not be read.'
        }
        elseif ($run.Searches -eq 0) {
            $shows = 'NOT EXERCISED: the model did not search the documentation.'
        }
        elseif ($withSearches.Count -eq 0) {
            $shows = 'OPEN: the model searched, and no review was given a search. Look at the run.'
        }
        elseif ($blocked.Count -gt 0) {
            $shows = 'NOT CONFIRMED: a reviewer was given the searches and still called its input insufficient.'
        }
        elseif ($run.Passed) {
            $shows = 'CONFIRMED: every reviewer was given the searches and completed its review, and the run passed.'
        }
        else {
            $shows = 'OPEN: the reviews were complete, and the run did not pass for another reason.'
        }

        $lines.Add(("| {0}/{1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} | {9} |" -f $run.Set, $run.Run, $run.Scenario, $run.Model, $run.Searches, $given, $verdicts, $run.Recording.Insufficient, (Format-Passed $run), $shows))
    }
}

$lines.Add('')
$lines.Add('## Q2: a final answer that is not accepted')
$lines.Add('')
$lines.Add('Since the commit `b530749` such an answer counts as an iteration without a successful tool call, its refusal says how the work goes on, and the third in a row ends the run with what is missing.')
$lines.Add('')
$rejecting = @($ended | Where-Object { $_.RejectedAnswers -gt 0 -or $_.Recording.Rejected -gt 0 -or $_.StoppedAfter -gt 0 })

if ($rejecting.Count -eq 0) {
    $lines.Add('NOT EXERCISED: no run that ended had a final answer that was not accepted.')
}
else {
    $lines.Add('| Run | Scenario | Model | Rejected answers | Longest row of them | Refusals that said how the work goes on | Replies to a refusal that called a tool | End of the run | What this shows |')
    $lines.Add('|---|---|---|---:|---:|---:|---:|---|---|')

    foreach ($run in $rejecting) {
        if ($run.Status -eq 'iteration-limit-reached') {
            $shows = 'NOT AS DESIGNED: the run went on to the iteration limit.'
        }
        elseif ($run.StoppedAfter -gt 0 -and $run.NamesWhatIsMissing) {
            $shows = "CUT SHORT, as designed: the run ended after $($run.StoppedAfter) iterations without progress, and its outcome names what is missing."
        }
        elseif ($run.StoppedAfter -gt 0) {
            $shows = "CUT SHORT after $($run.StoppedAfter) iterations without progress; the last of them was no final answer."
        }
        elseif ($run.Passed) {
            $shows = 'RECOVERED: the model went on with the tools of the agent within the limit, and the run passed.'
        }
        else {
            $shows = 'OPEN: the run ended for another reason. Look at the run.'
        }

        $lines.Add(("| {0}/{1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} | {9} |" -f $run.Set, $run.Run, $run.Scenario, $run.Model, $run.RejectedAnswers, $run.LongestRow, $run.Recording.Reminded, $run.Recording.RejectedThenCalled, (Format-Status $run), $shows))
    }
}

$lines.Add('')
$lines.Add('## Q3: a tool call in the form of another protocol')
$lines.Add('')
$lines.Add('Since the commit `226ee45` such a reply is answered as a tool call that cannot be read, with the form of a tool call, and is no final answer.')
$lines.Add('')
$foreign = @($ended | Where-Object { $_.Recording.Foreign -gt 0 -or $_.Recording.RejectedLikeCall -gt 0 })

if ($foreign.Count -eq 0) {
    $lines.Add('NOT EXERCISED: no model of a run that ended called a tool in another form.')
}
else {
    $lines.Add('| Run | Scenario | Model | Replies in another form that were answered as such | Next reply in the form of the agent | Refused final answers that look like a tool call | Unreadable tool calls of the run | Checks | What this shows |')
    $lines.Add('|---|---|---|---:|---:|---:|---:|---|---|')

    foreach ($run in $foreign) {
        $shows = if ($run.Recording.RejectedLikeCall -gt 0) {
            'NOT RECOGNIZED: a reply that looks like a tool call was taken for a final answer. Look at the run.'
        }
        elseif ($run.Recording.ForeignThenCalled -eq $run.Recording.Foreign) {
            'ANSWERED AND UNDERSTOOD: every such reply was answered with the form of a tool call, and the next reply used it.'
        }
        else {
            'ANSWERED: every such reply was answered with the form of a tool call; the model did not use it at once every time.'
        }

        $lines.Add(("| {0}/{1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} | {9} |" -f $run.Set, $run.Run, $run.Scenario, $run.Model, $run.Recording.Foreign, $run.Recording.ForeignThenCalled, $run.Recording.RejectedLikeCall, $run.UnreadableToolCalls, (Format-Passed $run), $shows))
    }
}

$lines.Add('')
$lines.Add('## Q4: a tool that does not exist, and a path of the wrong kind')
$lines.Add('')
$lines.Add('Since the commit `c6070fd` a call of a tool that does not exist is answered with the tools that exist, and a path of the wrong kind in the words of the workspace.')
$lines.Add('')
$mistaken = @($ended | Where-Object { $_.Recording.Unknown -gt 0 -or $_.Recording.WrongKind -gt 0 })

if ($mistaken.Count -eq 0) {
    $lines.Add('NOT EXERCISED: no model of a run that ended called a tool that does not exist or named a path of the wrong kind.')
}
else {
    $lines.Add('| Run | Scenario | Model | Answers that named the tools that exist | Tools that were called | Next reply called a tool | Paths of the wrong kind | Checks |')
    $lines.Add('|---|---|---|---:|---|---:|---:|---|')

    foreach ($run in $mistaken) {
        $names = if ($run.Recording.UnknownNames.Count -gt 0) { (@($run.Recording.UnknownNames | Select-Object -Unique) -join ', ') } else { '-' }
        $lines.Add(("| {0}/{1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} |" -f $run.Set, $run.Run, $run.Scenario, $run.Model, $run.Recording.Unknown, $names, $run.Recording.UnknownThenCalled, $run.Recording.WrongKind, (Format-Passed $run)))
    }
}

$lines.Add('')
$lines.Add('## Runs without a result')
$lines.Add('')

if ($givenUp.Count -eq 0) {
    $lines.Add('Every run has a result.')
}
else {
    $lines.Add('| Run | Answers before it was given up | Reason |')
    $lines.Add('|---|---:|---|')

    foreach ($run in $givenUp) {
        $reason = 'not noted'

        if ($log) {
            $known = @($log.givenUp | Where-Object { $_.set -eq $run.Set -and $_.run -eq $run.Run })

            if ($known.Count -gt 0) {
                $reason = [string]$known[0].reason
            }
        }

        $lines.Add(("| {0}/{1} | {2} | {3} |" -f $run.Set, $run.Run, $run.Answers, $reason))
    }
}

if ($log -and @($log.sittings).Count -gt 0) {
    $lines.Add('')
    $lines.Add('## The sittings')
    $lines.Add('')
    $lines.Add('| Sitting | Started (UTC) | Ended (UTC) | Model | Runs | The second chat was told to go on | Deviation from the plan | Note | Agent (SHA-256 of the core) |')
    $lines.Add('|---|---|---|---|---|---|---|---|---|')

    foreach ($entry in @($log.sittings)) {
        $deviation = if ($entry.deviation) { [string]$entry.deviation } else { '-' }
        $note = if ($entry.note) { [string]$entry.note } else { '-' }
        $told = if ($entry.responder -eq 'assistant') { [string]$entry.interventions } else { '-' }
        $ran = if (@($entry.runs).Count -gt 0) { @($entry.runs) -join ', ' } else { 'none ended' }
        $hash = ([string]$entry.coreSha256)

        if ($hash.Length -gt 12) {
            $hash = $hash.Substring(0, 12)
        }

        $lines.Add(("| {0} | {1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} |" -f $entry.sitting, $entry.startedAt, $entry.endedAt, $entry.model, $ran, $told, $deviation, $note, $hash))
    }

    $hashes = @($log.sittings | ForEach-Object { [string]$_.coreSha256 } | Select-Object -Unique)

    if ($hashes.Count -gt 1) {
        $lines.Add('')
        $lines.Add('**The agent changed during the round**: the sittings name more than one build of its core. The reference of the part A counts only on the last one.')
    }
}

$lines.Add('')
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Output) | Out-Null
[System.IO.File]::WriteAllText($Output, (($lines -join "`n") + "`n"), $utf8)

return $Output
