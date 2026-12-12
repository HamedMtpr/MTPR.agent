# Starts a sitting of the validation of the MTPR agent with a chat window as the responder.
# A second window runs the agent. This window is the relay: it hands every request of the agent to you for the chat,
# and takes the answer of the chat back to the agent.
$ErrorActionPreference = 'Continue'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$evaluation = Join-Path $root 'tools\MTPR.Agent.Evaluation.dll'
$scenarios = Join-Path $root 'scenarios'

# The model reads the path of its workspace, so the directory of the runs says nothing about a validation or a scenario.
$runs = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'MTPR.Agent\Runs\set-2'
$label = 'blind-2'
$port = 8113
$order = @(
    'answer-question',
    'add-feature',
    'fix-bug',
    'refactor',
    'generate-tests',
    'change-several-files',
    'use-knowledge',
    'denied-call',
    'continued-task')

$Host.UI.RawUI.WindowTitle = 'MTPR Agent - relay (work in this window)'
New-Item -ItemType Directory -Force -Path $runs | Out-Null

# Runs the relay in this window. When it stops with an error, the window stays open and says why.
function Start-Relay([switch]$SkipCopyCheck) {
    try {
        & (Join-Path $root 'relay.ps1') -Address "http://127.0.0.1:$port/" -Transcripts (Join-Path $runs 'relay') -SkipCopyCheck:$SkipCopyCheck
    }
    catch {
        Write-Host ("The relay stopped with an error: {0}" -f $_.Exception.Message) -ForegroundColor Red
        Write-Host 'The agent keeps waiting. Start start-chat-validation.cmd again to go on.' -ForegroundColor Yellow
    }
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

# A run is numbered, and its result names its scenario. A scenario with a result is not run again; a run that was interrupted left none.
$done = @(Get-ChildItem -Path $runs -Filter 'result.json' -Recurse -Depth 1 -ErrorAction SilentlyContinue |
    ForEach-Object { (Get-Content -Raw -Path $_.FullName | ConvertFrom-Json).scenario })
$remaining = @($order | Where-Object { $done -notcontains $_ })

Write-Host ''
Write-Host "MTPR Agent - validation with a chat window as the responder ($label)" -ForegroundColor Cyan
Write-Host ("Scenarios with a result: {0} of {1}" -f ($order.Count - $remaining.Count), $order.Count)

if ($remaining.Count -eq 0) {
    Write-Host ("Every scenario has a result. The report is '{0}'." -f (Join-Path $runs 'report.md'))
    Read-Host 'Press Enter to close this window' | Out-Null
    exit 0
}

if (Test-Port $port) {
    # The window of the relay was closed while the agent waits for an answer. The relay goes on where it stopped.
    Write-Host ("An agent of an earlier start is still running on the port {0}." -f $port) -ForegroundColor Yellow
    $resume = Read-Host 'Press Enter to go on with it, or type n + Enter to leave'

    if ($resume -ne 'n') {
        Start-Relay -SkipCopyCheck
        Write-Host ''
        Write-Host ("The runs and the report are in '{0}'." -f $runs)
        Read-Host 'Press Enter to close this window' | Out-Null
    }

    exit 0
}

$model = Read-Host 'Name of the model that you selected in the chat application (it is shown in the report)'

if ([string]::IsNullOrWhiteSpace($model)) {
    $model = 'chat-responder'
}

$answer = Read-Host ("How many scenarios in this sitting? Press Enter for all {0}" -f $remaining.Count)
$count = $remaining.Count

if ($answer -match '^\d+$' -and [int]$answer -ge 1 -and [int]$answer -lt $remaining.Count) {
    $count = [int]$answer
}

$selected = @($remaining | Select-Object -First $count)
$sitting = Join-Path $runs 'sitting.json'

@{
    evaluation = $evaluation
    scenarioDirectory = $scenarios
    scenarios = $selected
    output = $runs
    label = $label
    model = $model.Trim()
    port = $port
} | ConvertTo-Json | Set-Content -Path $sitting -Encoding UTF8

Write-Host ''
Write-Host ("This sitting runs {0} scenario(s). A second window shows what the agent does; leave it open and do not click into it." -f $selected.Count)

Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"{0}"' -f (Join-Path $root 'run-agent.ps1')), '-Sitting', ('"{0}"' -f $sitting))

Start-Relay

Write-Host ''
Write-Host ("The runs and the report are in '{0}'." -f $runs)
Read-Host 'Press Enter to close this window' | Out-Null
