param([int]$EditorProcessId)
$ErrorActionPreference = 'Stop'
$unity = Get-Process -Id $EditorProcessId
if ($unity.ProcessName -ne 'Unity' -or $unity.MainWindowTitle -notlike '*BaseBallTactics*') { throw 'Expected the BaseBallTactics Unity Editor window.' }
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class DugoutWindowCapture {
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out Rect rect);
}
'@
$windowShell = New-Object -ComObject WScript.Shell
if (-not $windowShell.AppActivate($EditorProcessId)) { throw 'Could not focus Unity.' }
Start-Sleep -Milliseconds 500
$previousDpiContext = [DugoutWindowCapture]::SetThreadDpiAwarenessContext([IntPtr](-4))
$bounds = New-Object DugoutWindowCapture+Rect
if (-not [DugoutWindowCapture]::GetWindowRect($unity.MainWindowHandle, [ref]$bounds)) { throw 'Could not read Unity window bounds.' }
$width = $bounds.Right - $bounds.Left
$height = $bounds.Bottom - $bounds.Top
$bitmap = New-Object Drawing.Bitmap($width, $height)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
try {
    $graphics.CopyFromScreen($bounds.Left, $bounds.Top, 0, 0, $bitmap.Size)
    $path = Join-Path $PSScriptRoot '../Captures/unity-editor-canvas.png'
    $bitmap.Save($path, [Drawing.Imaging.ImageFormat]::Png)
    [IO.Path]::GetFullPath($path)
} finally { $graphics.Dispose(); $bitmap.Dispose(); $null = [DugoutWindowCapture]::SetThreadDpiAwarenessContext($previousDpiContext) }
