# Relays the model calls of the agent between the provider simulator and a chat window.
# Every request of the agent is put on the clipboard for the chat. The answer of the chat is read from the clipboard and sent to the agent.
# The relay changes nothing: the chat gets the text of the request, and the agent gets the text of the answer.
param(
    [string]$Address = 'http://127.0.0.1:8113/',
    [Parameter(Mandatory = $true)][string]$Transcripts,
    [switch]$Stateless,
    [switch]$SkipCopyCheck,
    [string]$AnswersFrom,
    [string]$ClipboardFile
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http

$preface = @'
You are standing in for a language model behind an API. Below is one request to that model: the messages of a conversation, each under its role in square brackets. Reply with exactly the text that the model returns as its next message, and with nothing else: your whole reply is handed to the calling program as it is. Use nothing but this conversation: no web search, no memory of other chats, no files. Each of my later messages in this chat is the next user message of the same conversation.
'@

$copyCheck = @'
Reply with exactly the three lines below and with nothing else.

```tool_call
{"name":"read_file","arguments":{"path":"README.md"}}
```
'@

$client = New-Object System.Net.Http.HttpClient
$client.Timeout = [TimeSpan]::FromSeconds(120)
$base = $Address.TrimEnd('/') + '/simulator/'
$stateFile = Join-Path $Transcripts 'relay-state.json'
$scripted = -not [string]::IsNullOrEmpty($AnswersFrom)
$scriptedNumber = 0

New-Item -ItemType Directory -Force -Path $Transcripts | Out-Null

function Write-Line([string]$Text = '', [string]$Color = 'Gray') {
    Write-Host $Text -ForegroundColor $Color
}

# A click into a console window starts a selection, which pauses the program, and Enter then copies the selection to the clipboard.
# Both would break a sitting, so the window takes no selection by the mouse.
function Disable-QuickEdit {
    try {
        $signature = @'
[DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr GetStdHandle(int handle);
[DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetConsoleMode(IntPtr handle, out uint mode);
[DllImport("kernel32.dll", SetLastError = true)] public static extern bool SetConsoleMode(IntPtr handle, uint mode);
'@
        $console = Add-Type -MemberDefinition $signature -Name 'ConsoleMode' -Namespace 'MtprValidation' -PassThru
        $handle = $console::GetStdHandle(-10)
        $mode = [uint32]0

        if ($console::GetConsoleMode($handle, [ref]$mode)) {
            # Without the quick edit mode (0x40), and with the extended flags (0x80) that make the change count.
            $changed = [uint32](($mode -band [uint32]4294967231) -bor [uint32]128)
            $console::SetConsoleMode($handle, $changed) | Out-Null
        }
    }
    catch {
        # A window that cannot be changed still works; the instructions say not to click into it.
    }
}

# Another program can hold the clipboard for a moment, so an access is tried several times.
function Invoke-Clipboard([scriptblock]$Access) {
    for ($attempt = 1; $attempt -le 10; $attempt++) {
        try {
            return (& $Access)
        }
        catch {
            Start-Sleep -Milliseconds 200
        }
    }

    Write-Line 'The clipboard cannot be used right now. Close a program that watches the clipboard, and try again.' 'Yellow'

    return $null
}

# Sends one call to the control interface of the simulator. The status 0 says that no simulator answers.
function Invoke-Simulator([string]$Method, [string]$Path, [string]$Body) {
    $request = New-Object System.Net.Http.HttpRequestMessage (New-Object System.Net.Http.HttpMethod $Method), ($base + $Path)

    if ($Body) {
        $request.Content = New-Object System.Net.Http.StringContent $Body, ([System.Text.Encoding]::UTF8), 'application/json'
    }

    try {
        $response = $client.SendAsync($request).GetAwaiter().GetResult()
        $bytes = $response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()

        return @{ Status = [int]$response.StatusCode; Text = [System.Text.Encoding]::UTF8.GetString($bytes) }
    }
    catch {
        return @{ Status = 0; Text = $_.Exception.Message }
    }
}

function Get-MessageText($Message) {
    return (@($Message.text) -join "`n")
}

function Format-Messages($Messages) {
    $parts = foreach ($message in @($Messages)) {
        "[{0}]`n{1}" -f $message.role, (Get-MessageText $message)
    }

    return ($parts -join "`n`n")
}

function Read-State {
    if (Test-Path $stateFile) {
        $saved = Get-Content -Raw -Path $stateFile | ConvertFrom-Json
        $chats = @{}

        foreach ($property in $saved.chats.PSObject.Properties) {
            $chats[$property.Name] = [int]$property.Value
        }

        return @{ Chats = $chats; Count = [int]$saved.count; Answered = [int]$saved.answered }
    }

    return @{ Chats = @{}; Count = 0; Answered = 0 }
}

function Save-State($State) {
    @{ chats = $State.Chats; count = $State.Count; answered = $State.Answered } | ConvertTo-Json | Set-Content -Path $stateFile -Encoding UTF8
}

function Save-Text([string]$Name, [string]$Text) {
    $path = Join-Path $Transcripts $Name
    [System.IO.File]::WriteAllText($path, $Text, (New-Object System.Text.UTF8Encoding $false))

    return $path
}

# The clipboard of the system, or a file in its place when a test drives the relay.
function Set-ClipboardText([string]$Text) {
    if ($ClipboardFile) {
        [System.IO.File]::WriteAllText($ClipboardFile, $Text, (New-Object System.Text.UTF8Encoding $false))
    }
    else {
        Invoke-Clipboard { Set-Clipboard -Value $Text; $true } | Out-Null
    }
}

function Get-ClipboardText {
    if ($ClipboardFile) {
        return [System.IO.File]::ReadAllText($ClipboardFile)
    }

    return [string](Invoke-Clipboard { Get-Clipboard -Raw })
}

function Set-RequestOnClipboard([string]$Text) {
    if (-not $scripted) {
        Set-ClipboardText $Text
    }
}

# Reads the answer of the chat: from the clipboard, or from the next file of a directory when the answers are scripted.
function Read-Answer([string]$Pasted, [string]$Previous) {
    $ask = $true

    while ($true) {
        if ($scripted) {
            $script:scriptedNumber++
            $file = Join-Path $AnswersFrom ("answer-{0}.txt" -f $script:scriptedNumber)

            if (-not (Test-Path $file)) {
                throw "The scripted answer '$file' does not exist."
            }

            return ([System.IO.File]::ReadAllText($file)).Replace("`r`n", "`n").TrimEnd()
        }

        if ($ask) {
            $entered = Read-Host 'When the answer is on the clipboard, press Enter (q + Enter stops the relay)'

            # Without a console there is nobody to ask, and the relay stops instead of asking for ever.
            if ($null -eq $entered -or $entered -eq 'q') {
                return $null
            }
        }

        $ask = $true
        $answer = Get-ClipboardText

        if ([string]::IsNullOrWhiteSpace($answer)) {
            Write-Line 'The clipboard holds no text. Copy the answer of the chat first.' 'Yellow'
            continue
        }

        $answer = $answer.Replace("`r`n", "`n").TrimEnd()

        if ($answer -eq $Pasted.Replace("`r`n", "`n").TrimEnd()) {
            Write-Line 'The clipboard still holds the request. Copy the ANSWER of the chat first.' 'Yellow'
            continue
        }

        $blocks = ([regex]::Matches($answer, '(?m)^```tool_call\s*$')).Count
        $lines = $answer.Split("`n")
        Write-Line ("The answer has {0} character(s), {1} line(s) and {2} tool_call block(s). It starts with:" -f $answer.Length, $lines.Count, $blocks)
        Write-Line ('  | ' + (($lines | Select-Object -First 3) -join "`n  | ")) 'DarkGray'

        $doubts = @()

        if ($answer -eq $Previous) {
            $doubts += 'It is the same text as the answer before it.'
        }

        if ($answer.Length -lt 20) {
            $doubts += 'It is very short for an answer. Did the copy button copy the whole answer?'
        }

        if ($answer.Contains('You are standing in for a language model behind an API')) {
            $doubts += 'It holds the text of a request.'
        }

        if ($blocks -eq 0 -and $answer -match '"name"\s*:' -and $answer -match '"arguments"\s*:') {
            $doubts += 'It looks like a tool call, but no line is the fence ```tool_call. Copy with the copy button of the answer, not with the mouse.'
        }

        if ($doubts.Count -eq 0) {
            return $answer
        }

        foreach ($doubt in $doubts) {
            Write-Line ('Check: ' + $doubt) 'Yellow'
        }

        $decision = Read-Host 'Copy the answer again and press Enter, or type s + Enter to send this text as it is (q + Enter stops)'

        if ($decision -eq 's') {
            return $answer
        }

        if ($null -eq $decision -or $decision -eq 'q') {
            return $null
        }

        # The clipboard is read again at once.
        $ask = $false
    }
}

function Wait-ForSimulator {
    Write-Line 'Waiting for the agent to start ...'

    for ($attempt = 0; $attempt -lt 600; $attempt++) {
        if ((Invoke-Simulator 'GET' 'status' $null).Status -eq 200) {
            return $true
        }

        Start-Sleep -Seconds 1
    }

    return $false
}

# Makes sure that copying an answer keeps the fences of a code block, which is how the agent reads a tool call.
function Test-Copy {
    Write-Line ''
    Write-Line '--- Copy check (once) ---------------------------------------------' 'Cyan'
    Write-Line 'A short test message is on the clipboard.'
    Write-Line '  1. Paste it into any chat of the model and send it.'
    Write-Line '  2. Copy the answer with the COPY BUTTON of the answer (not with the mouse).'
    Write-Line '  3. Come back and press Enter. Type k + Enter to skip the check.'
    Set-ClipboardText $copyCheck

    while ($true) {
        $entered = Read-Host 'Enter = check the clipboard, k = skip'

        if ($null -eq $entered -or $entered -eq 'k') {
            return
        }

        $answer = Get-ClipboardText
        $normal = $answer.Replace("`r`n", "`n").Trim()

        if ($normal -match '(?m)^```tool_call\s*$' -and $normal.Contains('"read_file"') -and -not $normal.Contains('Reply with exactly')) {
            Write-Line 'Good: the copied answer keeps the fence ```tool_call.' 'Green'

            return
        }

        Write-Line 'The copied text has no line ```tool_call, or it is still the test message. This is what the clipboard holds:' 'Yellow'
        Write-Line ('  | ' + (($normal.Split("`n") | Select-Object -First 6) -join "`n  | ")) 'DarkGray'
        Write-Line 'Use the copy button below the answer. If the fence is still missing, stop here and report it.' 'Yellow'
    }
}

Disable-QuickEdit

if (-not (Wait-ForSimulator)) {
    Write-Line 'No agent started. Close this window and start again.' 'Red'
    exit 1
}

if (-not $scripted -and -not $SkipCopyCheck) {
    Test-Copy
}

$state = Read-State
$previousAnswer = ''
$lastAnswers = @{}
$waitingShown = $false
$lastChat = 0
$failures = 0
$refused = 0

Write-Line ''
Write-Line 'The relay is running. For every request it tells you which chat to use.' 'Cyan'

while ($true) {
    $next = Invoke-Simulator 'GET' 'next?wait=20' $null

    if ($next.Status -eq 204) {
        $failures = 0

        if (-not $waitingShown) {
            Write-Line 'The agent is working (a build or a test run takes a while) ...' 'DarkGray'
            $waitingShown = $true
        }

        continue
    }

    if ($next.Status -ne 200) {
        # The simulator stops when the agent has run its scenarios. One call that fails is tried again before the relay believes it.
        $failures++

        if ($failures -lt 3) {
            Start-Sleep -Seconds 2
            continue
        }

        Write-Line ''
        Write-Line 'The agent has ended this sitting. Look at its window for the results.' 'Cyan'
        break
    }

    $failures = 0
    $waitingShown = $false
    $exchange = $next.Text | ConvertFrom-Json

    if ($exchange.id -eq $refused) {
        Write-Line ("The agent still waits for request {0} and did not take its answer. Stop here and report it." -f $exchange.id) 'Red'
        break
    }

    $key = '{0}/{1}' -f $exchange.run, $exchange.sequence
    $extended = '{0}/{1}' -f $exchange.run, $exchange.extends
    $added = @($exchange.added)
    $continues = ($null -ne $exchange.extends) -and $state.Chats.ContainsKey($extended)

    if ($added.Count -eq 0 -and $continues -and $lastAnswers.ContainsKey($state.Chats[$extended])) {
        # The agent sent the same request again, because its call failed. It gets the answer that the chat gave to that request.
        $chat = $state.Chats[$extended]
        $answer = $lastAnswers[$chat]
        Write-Line ("Request {0}: the agent asks the same again. It gets the answer of chat {1} once more." -f $exchange.id, $chat) 'Yellow'
    }
    else {
        $plain = $continues -and -not $Stateless -and $added.Count -ge 2 -and $added[0].role -eq 'assistant' -and
            @($added | Select-Object -Skip 1 | Where-Object { $_.role -ne 'user' }).Count -eq 0

        if ($plain) {
            # The chat holds the conversation, with its own answer as the last message. It gets what the agent adds.
            $chat = $state.Chats[$extended]
            $text = (@($added | Select-Object -Skip 1 | ForEach-Object { Get-MessageText $_ }) -join "`n`n")

            if ($chat -eq $lastChat -or $lastChat -eq 0) {
                $where = "the SAME chat as the last request (chat $chat)"
                $color = 'Green'
            }
            else {
                $where = "GO BACK to chat ${chat}: the chat BEFORE the one of the last request"
                $color = 'Yellow'
            }
        }
        else {
            # A new conversation, or one that the chat cannot continue as it is: a new chat gets all of its messages.
            $state.Count++
            $chat = $state.Count
            $all = if ($exchange.messages) { $exchange.messages } else { $added }
            $text = $preface.Trim() + "`n`n" + (Format-Messages $all)
            $where = "open a NEW chat (it is chat $chat), with the same model"
            $color = 'Magenta'
        }

        $file = Save-Text ("request-{0}.txt" -f $exchange.id) $text
        Set-RequestOnClipboard $text

        Write-Line ''
        Write-Line ('=' * 70) $color
        Write-Line ("Request {0}  ->  {1}" -f $exchange.id, $where) $color
        Write-Line ('=' * 70) $color
        Write-Line ("The request is on the clipboard ({0} characters; also in '{1}')." -f $text.Length, $file)
        Write-Line '  1. Paste it into that chat (Ctrl+V) and send it.'
        Write-Line '  2. Wait for the whole answer, then press the COPY BUTTON of the answer.'

        $answer = Read-Answer $text $previousAnswer

        if ($null -eq $answer) {
            Write-Line 'The relay stops. The agent keeps waiting; start start-chat-validation.cmd again to go on.' 'Yellow'
            break
        }
    }

    # The chat has the request and gave this answer, whether or not the agent takes it now: a request that is sent again gets it.
    $state.Chats[$key] = $chat
    $lastAnswers[$chat] = $answer
    $lastChat = $chat
    $previousAnswer = $answer
    Save-Text ("answer-{0}.txt" -f $exchange.id) $answer | Out-Null
    $sent = Invoke-Simulator 'POST' ("exchanges/{0}/answer" -f $exchange.id) (@{ text = $answer } | ConvertTo-Json -Compress)

    if ($sent.Status -eq 200) {
        $refused = 0
        $state.Answered++
        Write-Line ("Sent. {0} answer(s) so far." -f $state.Answered) 'DarkGray'
    }
    else {
        $refused = $exchange.id
        Write-Line ("The agent did not take the answer (status {0}): {1}" -f $sent.Status, $sent.Text) 'Red'
    }

    Save-State $state
}

$client.Dispose()
