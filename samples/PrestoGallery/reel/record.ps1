<#
.SYNOPSIS
Records the raw clips for the README's gallery reel; compose.ps1 then cuts them together.
.DESCRIPTION
Click and crop coordinates assume a window of each shot's size at 100% display scaling and the page layouts as of 0.7.0;
recheck them against a frame of each clip after a page's layout changes. Gallery windows take over the screen and the mouse
while it runs. -Only records just the named clips.
.EXAMPLE
dotnet build samples/PrestoGallery/PrestoGallery.Desktop -c Release
samples/PrestoGallery/reel/record.ps1
samples/PrestoGallery/reel/compose.ps1
.EXAMPLE
samples/PrestoGallery/reel/record.ps1 -Only arena, cube
#>
param(
    [string]$Clips = (Join-Path $PSScriptRoot '../../../artifacts/reel/clips'),
    [string[]]$Only
)

$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Clips | Out-Null
$capture = Join-Path $PSScriptRoot 'capture.ps1'

$shots = [ordered]@{
    title = @{ Page = 'title-sequence'; Seconds = 12; Warmup = 1.5; Action = 'Start-Sleep -Milliseconds 700; Click 384 814; MoveTo 1598 938' }
    morph = @{ Page = 'morph-lab'; Seconds = 6; Warmup = 1; Size = '1280x800' }
    stickers = @{ Page = 'stickers'; Seconds = 8; Warmup = 1.5; DrawMouse = $true; Action = @'
Start-Sleep -Milliseconds 300
Glide 900 600 720 291 450; Click 720 291; Start-Sleep -Milliseconds 3400
Glide 720 291 1120 491 400; Click 1120 491
'@ }
    chart = @{ Page = 'chart-morph'; Seconds = 8; Warmup = 1.5; DrawMouse = $true; Action = @'
Start-Sleep -Milliseconds 500
Glide 700 450 362 160 450; Click 362 160; Start-Sleep -Milliseconds 1400
Glide 362 160 430 160 250; Click 430 160; Start-Sleep -Milliseconds 1400
Glide 430 160 492 160 250; Click 492 160; Start-Sleep -Milliseconds 1400
Glide 492 160 302 160 300; Click 302 160
'@ }
    storefront = @{ Page = 'storefront'; Seconds = 8; Warmup = 2; DrawMouse = $true; Action = @'
Start-Sleep -Milliseconds 300
Glide 800 520 652 379 400; Click 652 379; Start-Sleep -Milliseconds 500
Glide 652 379 862 379 350; Click 862 379; Start-Sleep -Milliseconds 600
Glide 862 379 526 157 450; Click 526 157; Start-Sleep -Milliseconds 1100
Glide 526 157 602 157 250; Click 602 157; Start-Sleep -Milliseconds 1000
'@ }
    micro = @{ Page = 'micro-interactions'; Seconds = 8; Warmup = 1.5; DrawMouse = $true; Action = @'
Start-Sleep -Milliseconds 200
Glide 700 420 478 256 350; Click 478 256; Start-Sleep -Milliseconds 150
Glide 478 256 918 298 450; Click 918 298; Start-Sleep -Milliseconds 300
Glide 918 298 1352 298 450; Click 1352 298; Start-Sleep -Milliseconds 250
Glide 1352 298 757 568 500; Click 757 568; Start-Sleep -Milliseconds 350; Click 757 568; Start-Sleep -Milliseconds 300
Glide 757 568 485 576 350; Click 485 576
'@ }
    bloom = @{ Page = 'bloom-navigation'; Seconds = 7; Warmup = 1.5; DrawMouse = $true; Action = @'
Start-Sleep -Milliseconds 300
Glide 700 400 386 157 450; Click 386 157; Start-Sleep -Milliseconds 1300
Glide 386 157 462 157 250; Click 462 157; Start-Sleep -Milliseconds 1300
Glide 462 157 533 157 250; Click 533 157
'@ }
    poem = @{ Page = 'kinetic-poem'; Seconds = 14; Warmup = 0.3 }
    poster = @{ Page = 'kinetic-poster'; Seconds = 17; Warmup = 0.3; Action = 'MoveTo 920 500; WheelDown 3; Start-Sleep -Milliseconds 200; MoveTo 1598 938' }
    type = @{ Page = 'type-lab'; Seconds = 6; Warmup = 1.2; Action = 'Start-Sleep -Milliseconds 200; Click 648 171; MoveTo 1598 938' }
    foil = @{ Page = 'foil-cards'; Seconds = 7; Warmup = 1.5; DrawMouse = $true; Action = @'
Glide 340 420 520 260 700; Glide 520 260 760 430 800; Glide 760 430 900 220 700
Glide 900 220 1130 420 800; Glide 1130 420 1260 260 700; Glide 1260 260 1480 400 900
'@ }
    arena = @{ Page = 'arena'; Seconds = 9; Warmup = 1.5; DrawMouse = $true; Action = @'
Start-Sleep -Milliseconds 200
Click 496 826; Glide 496 826 760 323 400; Click 760 323; Start-Sleep -Milliseconds 150
Glide 760 323 1000 302 250; Click 1000 302; Start-Sleep -Milliseconds 150
Glide 1000 302 1179 422 250; Click 1179 422; Start-Sleep -Milliseconds 500
Glide 1179 422 363 826 450; Click 363 826; Glide 363 826 419 542 300; Click 419 542; Start-Sleep -Milliseconds 700
Glide 419 542 427 826 300; Click 427 826; Glide 427 826 1360 323 500; Click 1360 323; Start-Sleep -Milliseconds 200
Glide 1360 323 1120 802 350; Click 1120 802
'@ }
    lake = @{ Page = 'lantern-lake'; Seconds = 9; Warmup = 2; DrawMouse = $true; Action = @'
Start-Sleep -Milliseconds 300
Glide 760 640 900 520 350; Click 900 520; Start-Sleep -Milliseconds 1300
Glide 900 520 488 789 450; Click 488 789; Start-Sleep -Milliseconds 2300
Glide 488 789 920 500 450; Click 920 500
'@ }
    cube = @{ Page = 'cube'; Seconds = 9; Warmup = 1.5; DrawMouse = $true; Action = @'
Start-Sleep -Milliseconds 200; Click 779 797; MoveTo 1180 640; Start-Sleep -Milliseconds 2600
Fling 860 440 1080 400 220; Start-Sleep -Milliseconds 700
Glide 1080 400 685 797 450; Click 685 797; Start-Sleep -Milliseconds 900
Glide 685 797 854 797 250; Click 854 797
'@ }
    particles = @{ Page = 'particle-type'; Seconds = 9; Warmup = 2; DrawMouse = $true; Action = @'
Start-Sleep -Milliseconds 300
Glide 380 440 1460 400 1500; Glide 1460 400 920 420 600
Click 920 420; Start-Sleep -Milliseconds 1900
Click 920 420; Start-Sleep -Milliseconds 300; Glide 920 420 1500 640 500
'@ }
}

foreach ($name in $shots.Keys) {
    if ($Only -and $name -notin $Only) { continue }
    $shot = $shots[$name]
    if (-not $shot.Size) { $shot.Size = '1600x940' }
    & $capture @shot -Out "$Clips/$name.mp4"
}
