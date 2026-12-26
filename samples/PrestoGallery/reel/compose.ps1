<#
.SYNOPSIS
Cuts the clips from record.ps1 into the README's gallery reel: each page's stage cropped onto a captioned canvas, crossfaded.
.DESCRIPTION
Each clip takes the segment ss..ss+d of its recording and the crop x:y:w:h in window pixels. The README embeds GitHub's
upload of the result, so a new cut is uploaded through github.com and its user-attachments URL replaces the README's.
#>
param(
    [string]$Clips = (Join-Path $PSScriptRoot '../../../artifacts/reel/clips'),
    [string]$Out = (Join-Path $PSScriptRoot '../../../docs/media/gallery-reel.mp4')
)

$ErrorActionPreference = 'Stop'
$Clips = (Resolve-Path $Clips).Path
$Out = [IO.Path]::GetFullPath($Out)
$work = New-Item -ItemType Directory -Force (Join-Path $Clips 'compose')
Copy-Item (Join-Path $PSScriptRoot '../PrestoGallery/Assets/Fonts/Archivo/Archivo-SemiBold.ttf') "$work/font.ttf"

$W = 1280; $H = 720; $Band = 60; $Fps = 60; $Fade = 0.5; $Bg = '0x0b0e14'
$segments = @(
    @{ f = 'title';      ss = 0.95; d = 8.2; c = '264:150:1312:584'; t = 'MonacoLabs.Presto · animation for .NET and Avalonia' }
    @{ f = 'morph';      ss = 0.0;  d = 3.4; c = '264:150:992:446';  t = 'Shapes · path morphing, stroke drawing and motion paths' }
    @{ f = 'chart';      ss = 0.6;  d = 5.0; c = '264:134:1312:640'; t = 'Chart morph · every point morphs its own path into the next chart' }
    @{ f = 'stickers';   ss = 0.4;  d = 4.0; c = '450:140:940:500';  t = 'Stickers · springs, drawn strokes, sparks and a flight path on one timeline' }
    @{ f = 'micro';      ss = 0.2;  d = 4.9; c = '264:156:1312:674'; t = 'Micro-interactions · submit, like, tabs, toasts and an accordion' }
    @{ f = 'storefront'; ss = 0.4;  d = 4.7; c = '264:134:1312:500'; t = 'Storefront · fly-to-cart and filters that reflow the grid, from XAML' }
    @{ f = 'bloom';      ss = 0.5;  d = 4.4; c = '264:134:1312:640'; t = 'Bloom navigation · each page grows from the pointer' }
    @{ f = 'poem';       ss = 0.9;  d = 3.8; c = '264:134:1312:640'; t = 'Kinetic poem · split text on a 120 BPM timeline' }
    @{ f = 'type';       ss = 0.6;  d = 3.2; c = '264:134:1312:742'; t = 'Type lab · text on a path, and staggered weight, stretch and tracking' }
    @{ f = 'poster';     ss = 3.8;  d = 6.9; c = '264:0:1312:856';   t = 'Kinetic poster · glyph morphs, warps, shatter and disintegrate' }
    @{ f = 'foil';       ss = 0.1;  d = 4.4; c = '290:140:1260:425'; t = 'Foil cards · 3D tilt with SkSL diffraction foils' }
    @{ f = 'arena';      ss = 0.4;  d = 6.0; c = '264:134:1312:720'; t = 'Arena · missiles, flames and lasers from particle emitters' }
    @{ f = 'lake';       ss = 0.3;  d = 6.0; c = '440:226:960:520';  t = 'Lantern lake · additive motion over an SkSL water shader' }
    @{ f = 'cube';       ss = 0.9;  d = 6.0; c = '420:134:1000:616'; t = 'Cube · a 3D solid drawn on the render thread, with no 3D renderer' }
    @{ f = 'particles';  ss = 0.1;  d = 5.2; c = '264:160:1312:500'; t = 'Particle type · thousands of particles on glyph outlines' }
    @{ f = 'title';      ss = 9.8;  d = 3.2; c = '264:150:1312:584'; t = 'dotnet add package MonacoLabs.Presto.Avalonia'; still = $true }
)
$inputs = @(); $graph = @(); $i = 0
foreach ($c in $segments) {
    $inputs += '-i', (Join-Path $Clips "$($c.f).mp4")
    $p = $c.c.Split(':'); $cw = [int]$p[2]; $ch = [int]$p[3]
    $scale = [math]::Min(1.0, [math]::Min(($W - 40) / $cw, ($H - $Band - 20) / $ch))
    $sw = 2 * [int]($cw * $scale / 2); $sh = 2 * [int]($ch * $scale / 2)
    [IO.File]::WriteAllText("$work/cap$i.txt", $c.t)
    $src = if ($c.still) { "trim=start=$($c.ss):duration=0.05,setpts=PTS-STARTPTS,tpad=stop_mode=clone:stop_duration=$($c.d)" }
           else { "trim=start=$($c.ss):duration=$($c.d),setpts=PTS-STARTPTS" }
    $graph += "[${i}:v]$src,fps=$Fps,crop=x=$($p[0]):y=$($p[1]):w=${cw}:h=${ch},scale=${sw}:${sh}:flags=lanczos,format=rgb24," +
        "pad=${W}:${H}:($W-iw)/2:($($H - $Band)-ih)/2+6:color=$Bg," +
        "drawtext=fontfile=font.ttf:textfile=cap${i}.txt:fontsize=22:fontcolor=0xc8d2e6:x=(w-tw)/2:y=$($H - $Band)+($Band-th)/2-4:alpha='min(1,max(0,(t-0.15)/0.35))'," +
        "trim=duration=$($c.d),format=yuv420p[v$i]"
    $i++
}

$last = 'v0'; $off = 0.0
for ($k = 1; $k -lt $segments.Count; $k++) {
    $off += $segments[$k - 1].d - $Fade
    $graph += "[$last][v$k]xfade=transition=fade:duration=${Fade}:offset=$([math]::Round($off, 3))[x$k]"
    $last = "x$k"
}
$total = $off + $segments[-1].d
$graph += "[$last]fade=t=in:st=0:d=0.4,fade=t=out:st=$([math]::Round($total - 0.6, 3)):d=0.6[out]"
[IO.File]::WriteAllText("$work/graph.txt", ($graph -join ";`n"))

# drawtext resolves font.ttf and the caption files against the working directory.
Push-Location $work
try {
    ffmpeg -hide_banner -loglevel error -y @inputs -/filter_complex graph.txt -map '[out]' -c:v libx264 -preset slow -crf 21 -pix_fmt yuv420p -movflags +faststart $Out
    if ($LASTEXITCODE) { throw "ffmpeg exited with $LASTEXITCODE" }
}
finally { Pop-Location }
"$Out ($([math]::Round($total, 1)) s)"
