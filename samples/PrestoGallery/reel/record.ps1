<#
.SYNOPSIS
Records the raw clips for the README's gallery reel; compose.ps1 then cuts them together.
.DESCRIPTION
Click and crop coordinates assume a 1280x800 window at 100% display scaling and the page layouts as of 0.3.0-preview.1;
recheck them against a frame of each clip after a page's layout changes. Gallery windows take over the screen while it runs.
.EXAMPLE
dotnet build samples/PrestoGallery/PrestoGallery.Desktop -c Release
samples/PrestoGallery/reel/record.ps1
samples/PrestoGallery/reel/compose.ps1
#>
param([string]$Clips = (Join-Path $PSScriptRoot '../../../artifacts/reel/clips'))

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Clips | Out-Null
$capture = Join-Path $PSScriptRoot 'capture.ps1'

& $capture -Page title-sequence -Out "$Clips/title.mp4" -Seconds 10 -Warmup 1.5 -Action 'Start-Sleep -Milliseconds 600; Click 426 686; MoveTo 1278 798'
& $capture -Page kinetic-poem -Out "$Clips/poem.mp4" -Seconds 10 -Warmup 0.3
& $capture -Page chart-morph -Out "$Clips/chart.mp4" -Seconds 8 -Warmup 1.5 -DrawMouse -Action @'
Start-Sleep -Milliseconds 500
Glide 700 450 363 176 450; Click 363 176; Start-Sleep -Milliseconds 1400
Glide 363 176 430 176 250; Click 430 176; Start-Sleep -Milliseconds 1400
Glide 430 176 491 176 250; Click 491 176; Start-Sleep -Milliseconds 1400
Glide 491 176 302 176 300; Click 302 176
'@
& $capture -Page morph-lab -Out "$Clips/morph.mp4" -Seconds 6 -Warmup 1
& $capture -Page glyph-lab -Out "$Clips/glyph.mp4" -Seconds 6 -Warmup 1.5 -Action 'Start-Sleep -Milliseconds 500; Click 840 227; MoveTo 1278 798'
& $capture -Page particle-type -Out "$Clips/particles.mp4" -Seconds 10 -Warmup 2 -DrawMouse -Action @'
Start-Sleep -Milliseconds 400
MoveTo 290 370; Glide 290 370 1230 360 1500; Glide 1230 360 760 330 700
Start-Sleep -Milliseconds 200; Click 760 330; Start-Sleep -Milliseconds 2000
Glide 760 330 618 680 500; Click 618 680; Start-Sleep -Milliseconds 1700
Glide 618 680 720 680 300; Click 720 680
'@
& $capture -Page liquid-type -Out "$Clips/liquid.mp4" -Seconds 6 -Warmup 1
& $capture -Page loaders -Out "$Clips/loaders.mp4" -Seconds 5 -Warmup 1
