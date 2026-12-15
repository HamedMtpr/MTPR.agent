# Runs the agent for one sitting of the validation. The relay in the other window answers its model calls.
param([Parameter(Mandatory = $true)][string]$Sitting, [switch]$NoWait)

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

Disable-QuickEdit
$Host.UI.RawUI.WindowTitle = 'MTPR Agent - agent (only watch this window)'
$plan = Get-Content -Raw -Path $Sitting | ConvertFrom-Json
$arguments = @('run') + @($plan.scenarios) + @(
    '--scenarios', $plan.scenarioDirectory,
    '--output', $plan.output,
    '--label', $plan.label,
    '--model', $plan.model,
    '--port', [string]$plan.port,
    '--timeout', '86400')

& dotnet $plan.evaluation @arguments

Write-Host ''
Write-Host ("The report of all runs is '{0}'." -f (Join-Path $plan.output 'report.md'))
# A test that drives a sitting has nobody who presses a key.
if (-not $NoWait) {
    Read-Host 'Press Enter to close this window' | Out-Null
}
