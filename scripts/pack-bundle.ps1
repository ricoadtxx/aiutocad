# Bangun dan kemas aiutocad.bundle + zip + sha256 ke dist/. Jalankan:
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/pack-bundle.ps1
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0
$root = Split-Path -Parent $PSScriptRoot
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Fail($msg) { Write-Error $msg; exit 1 }

try {
  $props = [IO.File]::ReadAllText((Join-Path $root 'Directory.Build.props'))
  $m = [regex]::Match($props, '<Version>(\d+\.\d+\.\d+)</Version>')
  if (-not $m.Success) { Fail 'Version X.Y.Z tidak ditemukan di Directory.Build.props.' }
  $version = $m.Groups[1].Value

  $dist = Join-Path $root 'dist'
  if (Test-Path $dist) { Remove-Item -Recurse -Force $dist }
  New-Item -ItemType Directory -Path $dist | Out-Null
  $stage = Join-Path $dist 'stage'

  & dotnet build (Join-Path $root 'Host/Host.csproj') -c Release -o $stage
  if ($LASTEXITCODE -ne 0) { Fail 'dotnet build gagal.' }

  $bundle = Join-Path $dist 'aiutocad.bundle'
  $dest = Join-Path $bundle 'Contents/Windows'
  New-Item -ItemType Directory -Path $dest -Force | Out-Null

  # Hanya berkas kita. Semua DLL lain (terutama Autodesk) menggagalkan paket.
  $stageFull = (Resolve-Path $stage).Path.TrimEnd('\') + '\'
  $dlls = Get-ChildItem -Path $stage -Recurse -File -Filter '*.dll'
  $bad = @($dlls | Where-Object { $_.Name -notlike 'Aiutocad.*' -or $_.Name -match '^(Ac|Aec|Adsk|Autodesk)' })
  if ($bad.Count -gt 0) {
    Fail ('DLL non-Aiutocad ditemukan (dilarang, AGENTS 15): ' + (($bad | ForEach-Object { $_.Name }) -join ', '))
  }
  foreach ($f in $dlls) {
    $rel = $f.FullName.Substring($stageFull.Length)
    $target = Join-Path $dest $rel
    New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
    Copy-Item $f.FullName $target
  }
  if (-not (Test-Path (Join-Path $dest 'Aiutocad.Host.dll'))) { Fail 'Aiutocad.Host.dll tidak ada di hasil build.' }
  if (-not (Test-Path (Join-Path $dest 'en/Aiutocad.Ui.resources.dll'))) { Fail 'en/Aiutocad.Ui.resources.dll tidak ada di hasil build.' }

  $xml = [IO.File]::ReadAllText((Join-Path $root 'bundle/PackageContents.xml')).Replace('{{VERSION}}', $version)
  if ($xml.Contains('{{')) { Fail 'Placeholder belum terganti di PackageContents.xml.' }
  [IO.File]::WriteAllText((Join-Path $bundle 'PackageContents.xml'), $xml, $utf8)
  Copy-Item (Join-Path $root 'LICENSE') $bundle

  # Zip: folder bundle + skrip instal + hw-report.ps1 + INSTALL.md + BETA-TEST.md
  $zipStage = Join-Path $dist 'zipstage'
  New-Item -ItemType Directory -Path $zipStage | Out-Null
  Copy-Item $bundle $zipStage -Recurse
  Copy-Item (Join-Path $root 'bundle/install.ps1') $zipStage
  Copy-Item (Join-Path $root 'bundle/uninstall.ps1') $zipStage
  Copy-Item (Join-Path $root 'bundle/hw-report.ps1') $zipStage
  Copy-Item (Join-Path $root 'docs/user/INSTALL.md') $zipStage
  Copy-Item (Join-Path $root 'docs/user/BETA-TEST.md') $zipStage

  $zipName = "aiutocad-$version.zip"
  $zip = Join-Path $dist $zipName
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  [IO.Compression.ZipFile]::CreateFromDirectory($zipStage, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)

  # Layout check: AutoCAD only loads the bundle when PackageContents.xml sits at the aiutocad.bundle root.
  $zipRead = [IO.Compression.ZipFile]::OpenRead($zip)
  try {
    $names = @($zipRead.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
  } finally {
    $zipRead.Dispose()
  }
  foreach ($need in @('aiutocad.bundle/PackageContents.xml', 'aiutocad.bundle/Contents/Windows/Aiutocad.Host.dll', 'install.ps1', 'uninstall.ps1', 'hw-report.ps1')) {
    if ($names -notcontains $need) { Fail "Isi zip tidak lengkap: $need tidak ada." }
  }

  $hash = (Get-FileHash -Algorithm SHA256 $zip).Hash.ToLowerInvariant()
  [IO.File]::WriteAllText("$zip.sha256", "$hash  $zipName`n", $utf8)

  Remove-Item -Recurse -Force $zipStage
  Write-Host "OK: $zip"
  Write-Host "SHA256: $hash"
} catch {
  Write-Error $_
  exit 1
}
