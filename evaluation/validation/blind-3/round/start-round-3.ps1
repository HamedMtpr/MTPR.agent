# Starts one sitting of the third blind round of the validation of the MTPR agent.
# plan.json holds the round: its sittings, the scenarios of each sitting, who answers them and with which model.
# The script shows what is done, starts the next sitting as the plan names it, and notes in the log of the round what happened.
# Nothing here decides anything about a run: the agent, the scenarios and their checks are those of the directories tools and scenarios.
param(
    # The plan of the round; plan.json next to this script when omitted.
    [string]$PlanFile,
    # The directory that receives the runs and the tool of the responder; MTPR.Agent in the local application data when omitted.
    # The path of a workspace reaches the model, so this directory names neither a validation nor a scenario.
    [string]$DataRoot,
    # The sitting to start, by its id in the plan. Without it the script proposes the next one and asks.
    [string]$Sitting,
    # Shows the state of the round and starts nothing.
    [switch]$StatusOnly,
    # Asks nothing. A test drives the sitting; no person does.
    [switch]$Unattended,
    # For a test of a sitting with a chat window: the directory of the scripted answers, and a file in place of the clipboard.
    [string]$AnswersFrom,
    [string]$ClipboardFile
)

$ErrorActionPreference = 'Continue'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path

if (-not $PlanFile) {
    $PlanFile = Join-Path $root 'plan.json'
}

if (-not $DataRoot) {
    $DataRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MTPR.Agent'
}

$utf8 = New-Object System.Text.UTF8Encoding $false

function Write-Line([string]$Text = '', [string]$Color = 'Gray') {
    Write-Host $Text -ForegroundColor $Color
}

function Read-Json([string]$Path) {
    return ([System.IO.File]::ReadAllText($Path) | ConvertFrom-Json)
}

function Write-Json([string]$Path, $Value) {
    [System.IO.File]::WriteAllText($Path, ($Value | ConvertTo-Json -Depth 8), $utf8)
}

# Asks the person at the window. A test has nobody to ask and gets the default.
function Read-Answer([string]$Question, [string]$Default = '') {
    if ($Unattended) {
        return $Default
    }

    $entered = Read-Host $Question

    if ($null -eq $entered) {
        return $Default
    }

    return $entered.Trim()
}

$plan = Read-Json $PlanFile
$evaluation = Join-Path $root 'tools\MTPR.Agent.Evaluation.dll'
$simulator = Join-Path $root 'tools\MTPR.Agent.ProviderSimulator.dll'
$scenarios = Join-Path $root 'scenarios'
$runsRoot = Join-Path $DataRoot 'Runs'
$responderDirectory = Join-Path $DataRoot 'Responder'
$logFile = Join-Path $runsRoot ($plan.round + '-log.json')
$currentFile = Join-Path $runsRoot ($plan.round + '-current.json')
$reportFile = Join-Path $runsRoot ($plan.round + '-report.md')
$port = [int]$plan.port
$address = "http://127.0.0.1:$port/"

function Get-Part($Item) {
    return $plan.parts.PSObject.Properties[[string]$Item.part].Value
}

function Get-Label($Item) {
    if ($Item.label) {
        return [string]$Item.label
    }

    return [string](Get-Part $Item).label
}

function Get-SetDirectory($Item) {
    return (Join-Path $runsRoot ([string](Get-Part $Item).runs))
}

# The runs of a directory, in the order of their numbers. A run without a result was given up, or it is running now.
function Get-Runs([string]$Directory) {
    $runs = @()

    if (Test-Path $Directory) {
        $found = @(Get-ChildItem -Path $Directory -Directory -Filter 'run-*' -ErrorAction SilentlyContinue |
            Sort-Object { [int]($_.Name -replace '\D', '') })

        foreach ($item in $found) {
            $file = Join-Path $item.FullName 'result.json'

            if (Test-Path $file) {
                $result = Read-Json $file
                $runs += [pscustomobject]@{
                    Run = $item.Name
                    HasResult = $true
                    Scenario = [string]$result.scenario
                    Label = [string]$result.label
                    Model = [string]$result.model.model
                    Passed = [bool]$result.passed
                    Status = [string]$result.status
                }
            }
            else {
                $runs += [pscustomobject]@{
                    Run = $item.Name
                    HasResult = $false
                    Scenario = ''
                    Label = ''
                    Model = ''
                    Passed = $false
                    Status = 'no result'
                }
            }
        }
    }

    return $runs
}

# What a sitting has done: the run of every scenario that has a result under the label of the sitting, and the scenarios without one.
function Get-SittingState($Item) {
    $label = Get-Label $Item
    $runs = @(Get-Runs (Get-SetDirectory $Item))
    $done = @()
    $remaining = @()

    foreach ($scenario in @($Item.scenarios)) {
        $found = @($runs | Where-Object { $_.HasResult -and $_.Scenario -eq $scenario -and $_.Label -eq $label })

        if ($found.Count -gt 0) {
            $done += $found[0]
        }
        else {
            $remaining += [string]$scenario
        }
    }

    return [pscustomobject]@{ Done = $done; Remaining = $remaining }
}

function Read-Log {
    if (Test-Path $logFile) {
        return (Read-Json $logFile)
    }

    return [pscustomobject]@{ round = [string]$plan.round; agentCommit = [string]$plan.agentCommit; sittings = @(); givenUp = @() }
}

function Save-Log($Log) {
    New-Item -ItemType Directory -Force -Path $runsRoot | Out-Null
    Write-Json $logFile $Log
}

function Test-Port([int]$Number) {
    $socket = New-Object System.Net.Sockets.TcpClient

    try {
        $socket.Connect('127.0.0.1', $Number)

        return $true
    }
    catch {
        return $false
    }
    finally {
        $socket.Dispose()
    }
}

function Show-Plan {
    Write-Line ''
    Write-Line ("MTPR Agent - blind round 3 ({0}), agent at the commit {1}" -f $plan.round, ([string]$plan.agentCommit).Substring(0, 7)) 'Cyan'
    Write-Line ("The runs are kept in '{0}'." -f $runsRoot)
    Write-Line ''
    Write-Line ('  {0,-4} {1,-12} {2,-21} {3}' -f 'id', 'who answers', 'model', 'scenarios and what they have')
    $script:proposed = $null

    foreach ($item in @($plan.sittings)) {
        $state = Get-SittingState $item
        $who = if ((Get-Part $item).responder -eq 'chat') { 'chat window' } else { 'assistant' }
        $parts = @()

        foreach ($scenario in @($item.scenarios)) {
            $run = @($state.Done | Where-Object { $_.Scenario -eq $scenario })

            if ($run.Count -gt 0) {
                $outcome = if ($run[0].Passed) { 'passed' } else { 'NOT passed' }
                $parts += ('{0} [{1} {2}]' -f $scenario, $run[0].Run, $outcome)
            }
            else {
                $parts += ('{0} [-]' -f $scenario)
            }
        }

        $color = 'Gray'
        $mark = ' '

        if ($state.Remaining.Count -eq 0) {
            $color = 'DarkGray'
        }
        elseif ($item.optional) {
            $mark = '?'
        }
        elseif ($null -eq $script:proposed) {
            $script:proposed = $item
            $color = 'Green'
            $mark = '>'
        }

        Write-Line ('{0} {1,-4} {2,-12} {3,-21} {4}' -f $mark, $item.id, $who, $item.model, ($parts -join ', ')) $color

        if ($item.optional -and $state.Remaining.Count -gt 0) {
            Write-Line ('       optional, only when: {0}' -f $item.onlyWhen) 'DarkGray'
        }
    }

    Write-Line ''
}

# A run without a result that the log does not know yet was given up. Its reason is part of the round, so it is asked for once.
function Register-GivenUpRuns {
    $log = Read-Log
    $changed = $false

    foreach ($name in $plan.parts.PSObject.Properties.Name) {
        $set = [string]$plan.parts.$name.runs
        $open = @(Get-Runs (Join-Path $runsRoot $set) | Where-Object { -not $_.HasResult })

        foreach ($run in $open) {
            $known = @($log.givenUp | Where-Object { $_.set -eq $set -and $_.run -eq $run.Run })

            if ($known.Count -gt 0) {
                continue
            }

            Write-Line ("The run '{0}' of '{1}' has no result: it was given up before it ended." -f $run.Run, $set) 'Yellow'
            Write-Line '  1 = the windows were closed by mistake      2 = the chat or the second chat did not answer any more'
            Write-Line '  3 = no time left for the sitting            4 = the wrong model was selected'
            Write-Line '  or type the reason in a few words'
            $reason = Read-Answer 'Why was it given up' 'not asked (the sitting was driven by a test)'

            switch ($reason) {
                '1' { $reason = 'the windows were closed by mistake' }
                '2' { $reason = 'the chat or the second chat did not answer any more' }
                '3' { $reason = 'no time left for the sitting' }
                '4' { $reason = 'the wrong model was selected' }
                '' { $reason = 'no reason given' }
            }

            $log.givenUp = @($log.givenUp) + [pscustomobject]@{
                set = $set
                run = $run.Run
                reason = $reason
                notedAt = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
            }
            $changed = $true
        }
    }

    if ($changed) {
        Save-Log $log
    }
}

# What a sitting needs before it starts. A problem is said in words that tell what to do.
function Get-Problems {
    $problems = @()

    foreach ($file in @($evaluation, $simulator, (Join-Path $root 'tools\MTPR.Agent.Core.dll'), (Join-Path $root 'tools\MTPR.Agent.Providers.GapGpt.dll'))) {
        if (-not (Test-Path $file)) {
            $problems += ("The file '{0}' is missing. Copy the directory of the round again, with every file of 'tools'." -f $file)
        }
    }

    if (-not (Test-Path (Join-Path $scenarios 'settings.json'))) {
        $problems += ("The scenarios are missing in '{0}'." -f $scenarios)
    }

    $sdk = ''

    try {
        $sdk = [string](& dotnet --version 2>$null)
    }
    catch {
        $sdk = ''
    }

    if (-not $sdk.StartsWith('10.')) {
        $problems += ("The .NET SDK 10 is needed on the path; 'dotnet --version' says '{0}'." -f $sdk)
    }

    if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
        $problems += 'Git is needed on the path.'
    }

    # The repositories of the scenarios take their packages from the package cache of the machine, without the network.
    $probe = 'xunit.v3'
    $packages = $env:NUGET_PACKAGES

    if ([string]::IsNullOrWhiteSpace($packages)) {
        $packages = Join-Path $env:USERPROFILE '.nuget\packages'

        if (-not (Test-Path (Join-Path $packages $probe))) {
            $packages = $null

            foreach ($folder in @($plan.packageFolders)) {
                if (Test-Path (Join-Path $folder $probe)) {
                    $packages = [string]$folder
                    $env:NUGET_PACKAGES = $packages
                    break
                }
            }
        }
    }

    if ($null -eq $packages -or -not (Test-Path (Join-Path $packages $probe))) {
        $problems += 'No package cache with the packages of the repository was found. Restore the solution of the repository once on this machine, or set NUGET_PACKAGES to a directory that holds them.'
    }
    else {
        $script:packageCache = $packages
    }

    return $problems
}

function Get-CoreHash {
    return (Get-FileHash -Algorithm SHA256 -Path (Join-Path $root 'tools\MTPR.Agent.Core.dll')).Hash.ToLowerInvariant()
}

# Writes the report of all runs of the round and the summary of the round against its questions.
function Write-Reports {
    $directories = @()

    foreach ($name in $plan.parts.PSObject.Properties.Name) {
        $directory = Join-Path $runsRoot ([string]$plan.parts.$name.runs)

        if (@(Get-Runs $directory | Where-Object { $_.HasResult }).Count -gt 0) {
            $directories += $directory
        }
    }

    if ($directories.Count -eq 0) {
        return
    }

    & dotnet $evaluation report @directories --output $reportFile | Out-Null

    try {
        $summary = & (Join-Path $root 'summarize-round.ps1') -PlanFile $PlanFile -DataRoot $DataRoot
        Write-Line ("The report of the round is '{0}'." -f $reportFile)
        Write-Line ("The summary of the round is '{0}'." -f $summary)
    }
    catch {
        Write-Line ("The summary of the round could not be written: {0}" -f $_.Exception.Message) 'Yellow'
    }
}

# Notes a sitting that has ended: what ran, with which model, on which agent, and what the person at the window has to say about it.
function Complete-Sitting($Item, $Current) {
    # A run of the sitting that has no result was given up. Its reason is asked for while the person still knows it.
    Register-GivenUpRuns

    $state = Get-SittingState $Item
    $kind = [string](Get-Part $Item).responder
    $ran = @($state.Done | Where-Object { @($Current.scenarios) -contains $_.Scenario })

    Write-Line ''
    Write-Line ("Sitting {0}: {1} of {2} scenario(s) of this start have a result." -f $Item.id, $ran.Count, @($Current.scenarios).Count) 'Cyan'

    foreach ($run in $ran) {
        $color = if ($run.Passed) { 'Green' } else { 'Yellow' }
        $outcome = if ($run.Passed) { 'passed' } else { 'did NOT pass' }
        Write-Line ("  {0}: {1} {2} ({3})" -f $run.Run, $run.Scenario, $outcome, $run.Status) $color
    }

    $interventions = ''
    $note = ''

    if ($kind -eq 'assistant') {
        $interventions = Read-Answer 'How often did you tell the second chat to go on, or give it the instructions again? (a number, Enter for 0)' '0'
    }

    $note = Read-Answer 'Did anything happen that the rules do not cover? One line, or Enter for nothing' ''

    $log = Read-Log
    $log.sittings = @($log.sittings) + [pscustomobject]@{
        sitting = [string]$Item.id
        set = [string](Get-Part $Item).runs
        label = Get-Label $Item
        responder = $kind
        scenarios = @($Current.scenarios)
        plannedModel = [string]$Item.model
        model = [string]$Current.model
        deviation = [string]$Current.deviation
        environment = $Current.environment
        startedAt = [string]$Current.startedAt
        endedAt = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
        machine = [string]$env:COMPUTERNAME
        coreSha256 = [string]$Current.coreSha256
        packageCache = [string]$Current.packageCache
        runs = @($ran | ForEach-Object { $_.Run })
        interventions = $interventions
        note = $note
    }
    Save-Log $log

    if (Test-Path $currentFile) {
        Remove-Item -Path $currentFile -Force
    }

    Write-Reports
}

# Runs the relay in this window. When it stops with an error, the window stays open and says why.
function Start-Relay([string]$Transcripts, [switch]$SkipCopyCheck) {
    $options = @{ Address = $address; Transcripts = $Transcripts }

    if ($SkipCopyCheck) {
        $options.SkipCopyCheck = $true
    }

    if ($AnswersFrom) {
        $options.AnswersFrom = $AnswersFrom
    }

    if ($ClipboardFile) {
        $options.ClipboardFile = $ClipboardFile
    }

    try {
        & (Join-Path $root 'relay.ps1') @options
    }
    catch {
        Write-Line ("The relay stopped with an error: {0}" -f $_.Exception.Message) 'Red'
        Write-Line 'The agent keeps waiting. Start start-round-3.cmd again to go on.' 'Yellow'
    }
}

# The tool with which the second chat reads and answers the requests lies where its path says nothing about a validation.
function Initialize-Responder {
    New-Item -ItemType Directory -Force -Path $responderDirectory | Out-Null
    $tools = Join-Path $root 'tools'
    $files = @(Get-ChildItem -Path $tools -File | Where-Object {
        $_.Name -like 'MTPR.Agent.ProviderSimulator.*' -or $_.Name -eq 'Microsoft.Data.Sqlite.dll' -or $_.Name -like 'SQLitePCLRaw.*'
    })

    foreach ($file in $files) {
        Copy-Item -Path $file.FullName -Destination (Join-Path $responderDirectory $file.Name) -Force
    }

    Copy-Item -Path (Join-Path $tools 'runtimes') -Destination $responderDirectory -Recurse -Force

    $template = [System.IO.File]::ReadAllText((Join-Path $root 'responder-instructions.template.txt'))
    $text = $template.Replace('{SIMULATOR}', (Join-Path $responderDirectory 'MTPR.Agent.ProviderSimulator.dll')).Replace('{ADDRESS}', $address)
    $file = Join-Path $responderDirectory 'responder-instructions.txt'
    [System.IO.File]::WriteAllText($file, $text, $utf8)

    return [pscustomobject]@{ File = $file; Text = $text }
}

function Set-SittingEnvironment($Item) {
    $names = @()

    if ($Item.environment) {
        foreach ($property in $Item.environment.PSObject.Properties) {
            [Environment]::SetEnvironmentVariable($property.Name, [string]$property.Value, 'Process')
            $names += $property.Name
        }
    }

    return $names
}

function Clear-SittingEnvironment($Names) {
    foreach ($name in @($Names)) {
        [Environment]::SetEnvironmentVariable($name, $null, 'Process')
    }
}

$Host.UI.RawUI.WindowTitle = 'MTPR Agent - blind round 3'
New-Item -ItemType Directory -Force -Path $runsRoot | Out-Null

# An agent of an earlier start that still waits for an answer goes on; it is never started twice.
if (Test-Port $port) {
    if (-not (Test-Path $currentFile)) {
        Write-Line ("Another program listens on the port {0}. Close it, or wait until an evaluation of another directory has ended." -f $port) 'Red'
        Read-Answer 'Press Enter to close this window' | Out-Null
        exit 1
    }

    $current = Read-Json $currentFile
    $item = @($plan.sittings | Where-Object { $_.id -eq $current.sitting })[0]
    Write-Line ("The agent of the sitting {0} is still running and waits for an answer." -f $current.sitting) 'Yellow'

    if ($StatusOnly) {
        exit 0
    }

    if ($current.responder -eq 'chat') {
        $resume = Read-Answer 'Press Enter to go on with the relay, or type n + Enter to leave' ''

        if ($resume -ne 'n') {
            Start-Relay (Join-Path (Get-SetDirectory $item) 'relay') -SkipCopyCheck

            if (-not (Test-Port $port)) {
                Complete-Sitting $item $current
            }
        }
    }
    else {
        Write-Line 'The second chat goes on where it is. When that chat is gone, open a new chat without a project and give it this text again:'
        Write-Line ("  {0}" -f (Join-Path $responderDirectory 'responder-instructions.txt'))
        Write-Line 'The window that started the sitting notes its end.'
    }

    Read-Answer 'Press Enter to close this window' | Out-Null
    exit 0
}

# A sitting whose window was closed left its note behind. Its runs without a result are asked about below.
if (Test-Path $currentFile) {
    $stale = Read-Json $currentFile
    $staleItem = @($plan.sittings | Where-Object { $_.id -eq $stale.sitting })[0]
    Write-Line ("The sitting {0} ended without its window. It is noted now." -f $stale.sitting) 'Yellow'
    Register-GivenUpRuns
    Complete-Sitting $staleItem $stale
}

Register-GivenUpRuns
Show-Plan

if ($StatusOnly) {
    exit 0
}

$chosen = $script:proposed

if ($Sitting) {
    $chosen = @($plan.sittings | Where-Object { $_.id -eq $Sitting })[0]

    if ($null -eq $chosen) {
        Write-Line ("The plan has no sitting '{0}'." -f $Sitting) 'Red'
        exit 2
    }
}
elseif (-not $Unattended) {
    $prompt = if ($null -eq $chosen) {
        'Every sitting of the plan is done. Type the id of an optional sitting, or press Enter to leave'
    }
    else {
        "Press Enter to start the sitting $($chosen.id), or type the id of another sitting, or q + Enter to leave"
    }

    $entered = Read-Answer $prompt ''

    if ($entered -eq 'q' -or ($entered -eq '' -and $null -eq $chosen)) {
        exit 0
    }

    if ($entered -ne '') {
        $chosen = @($plan.sittings | Where-Object { $_.id -eq $entered })[0]

        if ($null -eq $chosen) {
            Write-Line ("The plan has no sitting '{0}'." -f $entered) 'Red'
            Read-Answer 'Press Enter to close this window' | Out-Null
            exit 2
        }
    }
}

if ($null -eq $chosen) {
    Write-Line 'Every sitting of the plan is done.'
    Write-Reports
    exit 0
}

$state = Get-SittingState $chosen

if ($state.Remaining.Count -eq 0) {
    Write-Line ("Every scenario of the sitting {0} has a result. A run that ended is not run again." -f $chosen.id) 'Yellow'
    Read-Answer 'Press Enter to close this window' | Out-Null
    exit 0
}

$problems = @(Get-Problems)

if ($problems.Count -gt 0) {
    foreach ($problem in $problems) {
        Write-Line $problem 'Red'
    }

    Read-Answer 'Press Enter to close this window' | Out-Null
    exit 1
}

$part = Get-Part $chosen
$kind = [string]$part.responder
$setDirectory = Get-SetDirectory $chosen
$selected = @($state.Remaining)
New-Item -ItemType Directory -Force -Path $setDirectory | Out-Null

Write-Line ("Sitting {0}: {1}" -f $chosen.id, ($selected -join ', ')) 'Cyan'
Write-Line ("  It answers: {0}" -f $chosen.question)

if ($chosen.pairedWith) {
    Write-Line ("  Before the fixes: {0}" -f $chosen.pairedWith)
}

Write-Line ("  Requests to expect: {0}. The packages come from '{1}'." -f $chosen.expectedRequests, $script:packageCache)
Write-Line ''

# The model is that of the plan. Another one is a deviation, which the log and the summary name.
$model = [string]$chosen.model
$deviation = ''
$where = if ($kind -eq 'chat') { 'in the chat application' } else { 'for the second chat' }
Write-Line ("The plan names the model '{0}' for this sitting. Select it {1}, and use it for every chat of the sitting." -f $model, $where) 'Green'
$typed = Read-Answer 'Press Enter when this model is selected, or type the name of the model that you use instead' ''

if ($typed -ne '' -and $typed -ne $model) {
    $deviation = "The plan names the model '$model'; the model '$typed' answered."
    $model = $typed
    Write-Line ('Noted as a deviation from the plan: ' + $deviation) 'Yellow'
}

$environmentNames = @(Set-SittingEnvironment $chosen)
$current = [pscustomobject]@{
    sitting = [string]$chosen.id
    responder = $kind
    scenarios = $selected
    model = $model
    deviation = $deviation
    environment = $chosen.environment
    startedAt = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    coreSha256 = Get-CoreHash
    packageCache = [string]$script:packageCache
}
Write-Json $currentFile $current

if ($kind -eq 'chat') {
    $sittingFile = Join-Path $setDirectory 'sitting.json'

    @{
        evaluation = $evaluation
        scenarioDirectory = $scenarios
        scenarios = $selected
        output = $setDirectory
        label = Get-Label $chosen
        model = $model
        port = $port
    } | ConvertTo-Json | Set-Content -Path $sittingFile -Encoding UTF8

    Write-Line ''
    Write-Line 'Before the first request: web search, memory, custom instructions, canvas, artifacts and attached files are turned off.' 'Yellow'
    Write-Line 'A second window shows what the agent does; leave it open and do not click into it. Work in this window.'

    $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"{0}"' -f (Join-Path $root 'run-agent.ps1')), '-Sitting', ('"{0}"' -f $sittingFile))

    if ($Unattended) {
        $agent = Start-Process powershell -ArgumentList ($arguments + '-NoWait') -WindowStyle Hidden -PassThru
    }
    else {
        $agent = Start-Process powershell -ArgumentList $arguments -PassThru
    }

    Clear-SittingEnvironment $environmentNames
    $Host.UI.RawUI.WindowTitle = 'MTPR Agent - relay (work in this window)'
    Start-Relay (Join-Path $setDirectory 'relay')

    # The relay ends when the simulator of the agent is gone, which is after the last check and the report, or when it was stopped
    # by hand while the agent waits. A test has no window to look at, so it waits for the end of the agent itself.
    if ($Unattended) {
        $agent.WaitForExit(1200000) | Out-Null
    }
    else {
        Start-Sleep -Seconds 3
    }

    if (Test-Port $port) {
        Write-Line 'The agent still waits for an answer. Start start-round-3.cmd again to go on with it.' 'Yellow'
    }
    else {
        Complete-Sitting $chosen $current
    }
}
else {
    $responder = Initialize-Responder

    if (-not $Unattended) {
        try {
            Set-Clipboard -Value $responder.Text
        }
        catch {
            Write-Line 'The clipboard cannot be used right now; copy the text of the file below by hand.' 'Yellow'
        }
    }

    Write-Line ''
    Write-Line 'Now, on this machine:' 'Yellow'
    Write-Line '  1. Open a NEW chat of the assistant, without a project and without a folder, with the model above.'
    Write-Line '  2. Paste the instructions and send them. They are on the clipboard, and in this file:'
    Write-Line ("       {0}" -f $responder.File)
    Write-Line '  3. Type nothing else into that chat. When it stops before the end, type only: go on'
    Write-Line 'This window shows what the agent does. Leave it open until it says how many runs passed.'
    Write-Line ''

    $Host.UI.RawUI.WindowTitle = 'MTPR Agent - agent (only watch this window)'
    & dotnet $evaluation run @selected --scenarios $scenarios --output $setDirectory --label (Get-Label $chosen) --model $model --port $port --timeout ([string]$plan.modelCallTimeoutSeconds)
    Clear-SittingEnvironment $environmentNames
    Complete-Sitting $chosen $current
}

Write-Line ''
Show-Plan
Read-Answer 'Press Enter to close this window' | Out-Null
