# Rilis lokal: buat tag + DRAFT GitHub Release. Jalankan dari mesin yang punya Civil 3D:
#   powershell -NoProfile -ExecutionPolicy Bypass -File scripts/release.ps1 -Tag v0.1.0-rc.1
param(
  [Parameter(Mandatory = $true)][string]$Tag,
  [switch]$AllowFinal
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2.0
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Fail($msg) { Write-Error $msg; exit 1 }
function Run($exe, [string[]]$argList) {
  & $exe @argList
  if ($LASTEXITCODE -ne 0) { Fail "Gagal: $exe $($argList -join ' ')" }
}
function Out($exe, [string[]]$argList) {
  $o = & $exe @argList
  if ($LASTEXITCODE -ne 0) { Fail "Gagal: $exe $($argList -join ' ')" }
  return ($o -join "`n").Trim()
}

try {
  $tm = [regex]::Match($Tag, '^v(\d+\.\d+\.\d+)(-rc\.\d+)?$')
  if (-not $tm.Success) { Fail "Format tag salah: '$Tag'. Pakai vX.Y.Z atau vX.Y.Z-rc.N." }
  $tagVersion = $tm.Groups[1].Value
  $isRc = $tm.Groups[2].Success
  if (-not $isRc -and -not $AllowFinal) {
    Fail 'Tag non-rc (rilis final) ditolak. Rilis PUBLIK diblokir sampai teks izin AGPL 7 ditulis dan EULA Civil 3D diperiksa (ADR-005). Pakai -rc.N, atau -AllowFinal bila ADR-005 sudah selesai.'
  }

  $pm = [regex]::Match([IO.File]::ReadAllText((Join-Path $root 'Directory.Build.props')), '<Version>(\d+\.\d+\.\d+)</Version>')
  if (-not $pm.Success) { Fail 'Version tidak ditemukan di Directory.Build.props.' }
  if ($pm.Groups[1].Value -ne $tagVersion) { Fail "Tag $tagVersion tidak sama dengan Version $($pm.Groups[1].Value) di Directory.Build.props." }

  $branch = Out 'git' @('rev-parse', '--abbrev-ref', 'HEAD')
  if ($branch -ne 'main') { Fail "Branch harus main, sekarang: $branch" }
  if (Out 'git' @('status', '--porcelain')) { Fail 'Working tree tidak bersih.' }
  Run 'git' @('fetch', 'origin', 'main', '--tags')
  if ((Out 'git' @('rev-parse', 'HEAD')) -ne (Out 'git' @('rev-parse', 'origin/main'))) { Fail 'main lokal tidak sama dengan origin/main.' }
  if (Out 'git' @('tag', '--list', $Tag)) { Fail "Tag $Tag sudah ada secara lokal." }
  if (Out 'git' @('ls-remote', '--tags', 'origin', "refs/tags/$Tag")) { Fail "Tag $Tag sudah ada di origin." }

  # Catatan rilis dari CHANGELOG
  $lines = [IO.File]::ReadAllLines((Join-Path $root 'CHANGELOG.md'))
  function Get-Section($heading) {
    $start = -1
    for ($i = 0; $i -lt $lines.Length; $i++) { if ($lines[$i].StartsWith("## [$heading]")) { $start = $i; break } }
    if ($start -lt 0) { return $null }
    $buf = @()
    # Stop at the next section or at link-reference lines such as '[0.1.0]: https://...'.
    for ($j = $start + 1; $j -lt $lines.Length -and -not $lines[$j].StartsWith('## [') -and $lines[$j] -notmatch '^\[.+\]:'; $j++) { $buf += $lines[$j] }
    return (($buf -join "`n").Trim())
  }
  $notes = Get-Section $tagVersion
  if ($null -eq $notes -and $isRc) { $notes = Get-Section 'Unreleased' }
  if ([string]::IsNullOrWhiteSpace($notes) -or $notes -notmatch '(?m)^\s*- ') { Fail "CHANGELOG.md tidak punya bagian '## [$tagVersion]' dengan minimal satu butir '- '." }

  if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { Fail 'gh (GitHub CLI) tidak terpasang.' }
  $ErrorActionPreference = 'Continue'
  & gh auth status *> $null
  $ghOk = ($LASTEXITCODE -eq 0)
  $ErrorActionPreference = 'Stop'
  if (-not $ghOk) { Fail 'gh belum login. Jalankan: gh auth login' }

  # Gerbang lokal (AGENTS 9)
  $tmpBuild = Join-Path ([IO.Path]::GetTempPath()) ("aiutocad-release-" + [guid]::NewGuid().ToString('N'))
  Run 'dotnet' @('format', 'AIUTOCAD.slnx', '--verify-no-changes')
  # Forward slashes: a trailing backslash before the closing quote breaks argument passing in PowerShell 5.1.
  Run 'dotnet' @('build', 'AIUTOCAD.slnx', '-c', 'Release', "-p:OutDir=$($tmpBuild -replace '\\', '/')/")
  Remove-Item -Recurse -Force $tmpBuild -ErrorAction SilentlyContinue
  # The repo root holds two solution files, so name the CI filter explicitly (same tests as CI, AGENTS 9).
  Run 'dotnet' @('test', 'AIUTOCAD.ci.slnf', '-c', 'Release', '-p:AutodeskRefDir=', '--filter', 'Category!=RequiresAutoCAD')

  Run 'powershell' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $PSScriptRoot 'pack-bundle.ps1'))
  $zip = Join-Path $root "dist/aiutocad-$tagVersion.zip"
  if (-not (Test-Path $zip) -or -not (Test-Path "$zip.sha256")) { Fail 'Paket dist tidak lengkap.' }

  $notesFile = Join-Path ([IO.Path]::GetTempPath()) ("aiutocad-notes-" + [guid]::NewGuid().ToString('N') + '.md')
  [IO.File]::WriteAllText($notesFile, $notes, (New-Object System.Text.UTF8Encoding($false)))

  Run 'git' @('tag', '-a', $Tag, '-m', "AIUTOCAD $Tag")
  Run 'git' @('push', 'origin', "refs/tags/$Tag")

  $ghArgs = @('release', 'create', $Tag, '--draft', '--title', $Tag, '--notes-file', $notesFile, $zip, "$zip.sha256", '--verify-tag')
  if ($isRc) { $ghArgs += '--prerelease' }
  & gh @ghArgs
  if ($LASTEXITCODE -ne 0) {
    # Deleting a pushed tag needs owner approval (AGENTS 14), so only print the cleanup commands.
    Fail "gh release create gagal, tetapi tag $Tag sudah ada di origin. Setelah pemilik setuju, hapus tag lalu ulangi: git push origin :refs/tags/$Tag ; git tag -d $Tag"
  }
  Remove-Item -Force $notesFile -ErrorAction SilentlyContinue

  Write-Host ''
  Write-Host "Release $Tag dibuat sebagai DRAFT. Pemilik harus memublikasikannya sendiri di GitHub."
  Write-Host 'Rilis PUBLIK tetap diblokir sampai teks izin AGPL 7 dan pemeriksaan EULA Civil 3D selesai (ADR-005).'
} catch {
  Write-Error $_
  exit 1
}
