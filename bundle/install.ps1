# Pasang aiutocad.bundle ke Program Files. Jalankan sebagai Administrator:
#   powershell -NoProfile -ExecutionPolicy Bypass -File install.ps1
$ErrorActionPreference = 'Stop'

$id = [Security.Principal.WindowsIdentity]::GetCurrent()
if (-not (New-Object Security.Principal.WindowsPrincipal($id)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
  Write-Error 'Skrip ini butuh hak Administrator. Buka PowerShell dengan "Run as administrator", lalu jalankan lagi.'
  exit 1
}
if (Get-Process -Name acad -ErrorAction SilentlyContinue) {
  Write-Error 'AutoCAD/Civil 3D (acad.exe) sedang berjalan. Tutup dulu, lalu jalankan lagi.'
  exit 1
}

$source = Join-Path $PSScriptRoot 'aiutocad.bundle'
if (-not (Test-Path (Join-Path $source 'PackageContents.xml'))) {
  Write-Error "Folder sumber tidak valid (tidak ada PackageContents.xml): $source"
  exit 1
}

# 64-bit Program Files even from a 32-bit PowerShell, where $env:ProgramFiles is 'Program Files (x86)'.
$programFiles = $env:ProgramW6432
if ([string]::IsNullOrWhiteSpace($programFiles)) { $programFiles = $env:ProgramFiles }
if ([string]::IsNullOrWhiteSpace($programFiles)) {
  Write-Error 'Folder Program Files tidak ditemukan.'
  exit 1
}
$target = Join-Path $programFiles 'Autodesk\ApplicationPlugins\aiutocad.bundle'
if (Test-Path $target) { Remove-Item -Recurse -Force $target }
New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
Copy-Item $source $target -Recurse
Write-Host "Terpasang di $target. Jalankan Civil 3D lalu ketik perintah AIUTOCAD."
