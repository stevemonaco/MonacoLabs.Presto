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

$W = 1120; $H = 630; $Band = 60; $Fade = 0.5; $Bg = '0x0b0e14'
$segments = @(
    @{ f = 'title';     ss = 1.0; d = 6.4; c = '264:156:992:436'; t = 'MonacoLabs.Presto · anime.js-style animation for .NET and Avalonia' }
    @{ f = 'poem';      ss = 4.7; d = 4.6; c = '264:176:992:560'; t = 'Kinetic type · a timeline of split-text phrases on a 120 BPM beat' }
    @{ f = 'chart';     ss = 1.2; d = 5.0; c = '264:150:992:558'; t = 'Chart morph · every point morphs its own path into the next chart' }
    @{ f = 'particles'; ss = 0.6; d = 5.4; c = '264:200:992:328'; t = 'Particle type · thousands of particles on glyph outlines, on the render thread' }
    @{ f = 'morph';     ss = 0.0; d = 3.4; c = '264:144:992:448'; t = 'Shapes · path morphing, stroke drawing and motion paths' }
    @{ f = 'glyph';     ss = 0.3; d = 3.4; c = '264:196:992:558'; t = 'Glyph lab · handwriting and letter morphs from real font outlines' }
    @{ f = 'liquid';    ss = 0.0; d = 3.2; c = '264:160:992:558'; t = 'Liquid type · turbulence and goo distortion effects' }
    @{ f = 'loaders';   ss = 0.0; d = 3.0; c = '264:232:992:558'; t = 'Loaders · each one a few lines of fluent builder code' }
    @{ f = 'title';     ss = 9.5; d = 3.2; c = '264:156:992:436'; t = 'dotnet add package MonacoLabs.Presto.Avalonia'; still = $true }
)

$inputs = @(); $graph = @(); $i = 0
foreach ($c in $segments) {
    $inputs += '-i', (Join-Path $Clips "$($c.f).mp4")
    $p = $c.c.Split(':'); $cw = [int]$p[2]; $ch = [int]$p[3]
    $scale = [math]::Min(1.0, [math]::Min(($W - 128) / $cw, ($H - $Band - 26) / $ch))
    $sw = 2 * [int]($cw * $scale / 2); $sh = 2 * [int]($ch * $scale / 2)
    [IO.File]::WriteAllText("$work/cap$i.txt", $c.t)
    $src = if ($c.still) { "trim=start=$($c.ss):duration=0.05,setpts=PTS-STARTPTS,tpad=stop_mode=clone:stop_duration=$($c.d)" }
           else { "trim=start=$($c.ss):duration=$($c.d),setpts=PTS-STARTPTS" }
    $graph += "[${i}:v]$src,fps=30,crop=x=$($p[0]):y=$($p[1]):w=${cw}:h=${ch},scale=${sw}:${sh}:flags=lanczos,format=rgb24," +
        "pad=${W}:${H}:($W-iw)/2:($($H - $Band)-ih)/2+8:color=$Bg," +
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
    ffmpeg -hide_banner -loglevel error -y @inputs -/filter_complex graph.txt -map '[out]' -c:v libx264 -preset slow -crf 18 -pix_fmt yuv420p -movflags +faststart $Out
    if ($LASTEXITCODE) { throw "ffmpeg exited with $LASTEXITCODE" }
}
finally { Pop-Location }
"$Out ($([math]::Round($total, 1)) s)"
