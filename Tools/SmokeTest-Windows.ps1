param([int]$ExistingProcessId = 0)
$ErrorActionPreference = 'Stop'
$projectPath = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$executable = Join-Path $projectPath 'Builds\Windows\DugoutHeroes.exe'
$logPath = Join-Path $projectPath 'Logs\standalone-smoke.log'
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) { throw "Build was not found: $executable" }

# Start only our game; never close or alter an existing Unity/editor process.
if ($ExistingProcessId -gt 0) {
    $player = Get-Process -Id $ExistingProcessId
    if ($player.Path -ne $executable) { throw 'The specified process is not this project build.' }
} else {
    $player = Start-Process -FilePath $executable -WorkingDirectory (Split-Path -Parent $executable) -ArgumentList @('-screen-fullscreen', '0', '-screen-width', '1600', '-screen-height', '1000', '-logFile', $logPath) -WindowStyle Hidden -PassThru
    Start-Sleep -Seconds 12
}
$player.Refresh()
$exitedEarly = $player.HasExited
$responding = -not $exitedEarly -and $player.Responding
$windowTitle = if ($exitedEarly) { '' } else { $player.MainWindowTitle }
$closedGracefully = $false
if (-not $exitedEarly) {
    $null = $player.CloseMainWindow()
    $closedGracefully = $player.WaitForExit(5000)
    if (-not $closedGracefully) {
        # Process.MainWindowHandle excludes hidden windows. WM_CLOSE still shuts Unity down normally.
        Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class DugoutSmokeWindow {
    private delegate bool WindowCallback(IntPtr window, IntPtr state);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr state);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    public static void Close(uint processId) {
        EnumWindows(delegate(IntPtr window, IntPtr state) {
            uint owner;
            GetWindowThreadProcessId(window, out owner);
            if (owner == processId) PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero);
            return true;
        }, IntPtr.Zero);
    }
}
'@
        [DugoutSmokeWindow]::Close([uint32]$player.Id)
        $closedGracefully = $player.WaitForExit(5000)
    }
}
$errors = @()
if (Test-Path -LiteralPath $logPath) {
    $errors = @(Select-String -LiteralPath $logPath -Pattern 'Exception|Error:|Error while|Failed to load|Could not load|Shader error' | ForEach-Object { $_.Line })
}
[pscustomobject]@{
    Executable = $executable
    ProcessId = $player.Id
    ExitedEarly = $exitedEarly
    Responding = $responding
    WindowTitle = $windowTitle
    ClosedGracefully = $closedGracefully
    LogPath = $logPath
    RuntimeErrors = $errors
} | ConvertTo-Json -Depth 5
if ($exitedEarly -or -not $responding -or -not $closedGracefully -or $errors.Count -gt 0) { throw 'Standalone smoke test failed or cleanup is required; inspect the player log and process ID.' }
