# Fails unless the packages pin their siblings exactly, the bridge's holds the Skia backend, and the dependencies still bring apps Avalonia.Skia and no Skia package of Presto's.
$failures = @()
$packages = @{}

foreach ($file in Get-ChildItem artifacts/packages/*.nupkg) {
  $zip = [IO.Compression.ZipFile]::OpenRead($file.FullName)
  try {
    $reader = [IO.StreamReader]::new(($zip.Entries | Where-Object FullName -like '*.nuspec').Open())
    [xml]$nuspec = $reader.ReadToEnd()
    $reader.Dispose()
    $files = $zip.Entries.FullName
  } finally { $zip.Dispose() }

  $id = $nuspec.package.metadata.id
  if ($packages.ContainsKey($id)) { throw "More than one package of $id" }
  $packages[$id] = @{ Files = $files; Dependencies = @($nuspec.SelectNodes("//*[local-name()='dependency']")) }

  # Guards PinSiblingPackages, which hooks a NuGet-internal item.
  foreach ($dependency in $packages[$id].Dependencies | Where-Object id -like 'MonacoLabs.*') {
    if ($dependency.version -notmatch '^\[[^,]+\]$') {
      $failures += "$($file.Name): $($dependency.id) is $($dependency.version), not an exact [x] range"
    }
  }
}

$bridge = $packages['MonacoLabs.Presto.Avalonia']
$lottie = $packages['MonacoLabs.Presto.Avalonia.Lottie']
if (-not $bridge -or -not $lottie) { throw "Expected the bridge's and Lottie's packages, found: $($packages.Keys)" }

foreach ($assembly in 'MonacoLabs.Presto.Avalonia', 'MonacoLabs.Presto.Avalonia.Skia') {
  if ("lib/net10.0/$assembly.dll" -notin $bridge.Files) { $failures += "The bridge's package has no lib/net10.0/$assembly.dll" }
}
$skia = $bridge.Dependencies | Where-Object id -eq 'Avalonia.Skia'
if (-not $skia) { $failures += "The bridge's package does not depend on Avalonia.Skia" }
elseif ($skia.exclude -match 'Compile|All') { $failures += "The bridge's package hides Avalonia.Skia from apps: exclude=`"$($skia.exclude)`"" }

if ($lottie.Dependencies.id -contains 'MonacoLabs.Presto.Avalonia.Skia') {
  $failures += "Lottie's package depends on MonacoLabs.Presto.Avalonia.Skia, which is not published"
}

if ($failures) { $failures | ForEach-Object { Write-Output "::error::$_" }; exit 1 }
