<#
.SYNOPSIS
Opens one gallery page, records its client area with ffmpeg's Desktop Duplication grabber and closes it.
.DESCRIPTION
The window is pinned topmost at 40,40 on the primary monitor. -Action runs once recording starts and can call
MoveTo, Click and Glide with client coordinates.
.EXAMPLE
samples/PrestoGallery/reel/capture.ps1 -Page chart-morph -Out artifacts/reel/clips/chart.mp4 -DrawMouse -Action 'Click 363 176'
#>
param(
    [Parameter(Mandatory)][string]$Page,
    [Parameter(Mandatory)][string]$Out,
    [double]$Seconds = 6,
    [double]$Warmup = 2.5,
    [string]$Size = '1280x800',
    [int]$Fps = 60,
    [string]$Exe = (Join-Path $PSScriptRoot '../PrestoGallery.Desktop/bin/Release/net11.0/PrestoGallery.Desktop.exe'),
    [string]$Action = '',
    [switch]$DrawMouse
)

$ErrorActionPreference = 'Stop'
$Exe = (Resolve-Path $Exe).Path
$Out = [IO.Path]::GetFullPath($Out)

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class ReelWin32 {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, IntPtr e);
}
'@
[ReelWin32]::SetProcessDPIAware() | Out-Null

$proc = Start-Process $Exe -ArgumentList '--page', $Page, '--size', $Size -PassThru
try {
    $deadline = (Get-Date).AddSeconds(20)
    while ($proc.MainWindowHandle -eq 0 -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 100; $proc.Refresh() }
    $h = $proc.MainWindowHandle
    if ($h -eq 0) { throw "The gallery window for '$Page' did not appear." }
    # HWND_TOPMOST, SWP_NOSIZE
    [ReelWin32]::SetWindowPos($h, [IntPtr](-1), 40, 40, 0, 0, 0x0001) | Out-Null
    [ReelWin32]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Milliseconds 300
    $r = New-Object ReelWin32+RECT; [ReelWin32]::GetClientRect($h, [ref]$r) | Out-Null
    $p = New-Object ReelWin32+POINT; [ReelWin32]::ClientToScreen($h, [ref]$p) | Out-Null
    $w = ($r.R - $r.L) -band -2; $hh = ($r.B - $r.T) -band -2

    $global:ReelX = $p.X; $global:ReelY = $p.Y
    function global:MoveTo([int]$x, [int]$y) { [ReelWin32]::SetCursorPos($global:ReelX + $x, $global:ReelY + $y) | Out-Null }
    function global:Click([int]$x, [int]$y) {
        MoveTo $x $y; Start-Sleep -Milliseconds 40
        [ReelWin32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 60
        [ReelWin32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    }
    function global:Glide([int]$x0, [int]$y0, [int]$x1, [int]$y1, [int]$ms) {
        $n = [math]::Max(1, [int]($ms / 8))
        for ($i = 0; $i -le $n; $i++) {
            $e = 0.5 - [math]::Cos($i / $n * [math]::PI) / 2
            MoveTo ($x0 + ($x1 - $x0) * $e) ($y0 + ($y1 - $y0) * $e); Start-Sleep -Milliseconds 8
        }
    }

    MoveTo ($w - 2) ($hh - 2)
    Start-Sleep -Milliseconds ([int]($Warmup * 1000))
    $grab = "ddagrab=output_idx=0:framerate=${Fps}:draw_mouse=$([int]$DrawMouse.IsPresent):offset_x=$($p.X):offset_y=$($p.Y):video_size=${w}x$hh"
    $ff = Start-Process ffmpeg -NoNewWindow -PassThru -ArgumentList @('-hide_banner', '-loglevel', 'error', '-y',
        '-f', 'lavfi', '-i', $grab, '-t', "$Seconds", '-vf', 'hwdownload,format=bgra,format=yuv444p',
        '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '12', "`"$Out`"")
    if ($Action) { & ([scriptblock]::Create($Action)) }
    $ff.WaitForExit()
}
finally {
    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
}
