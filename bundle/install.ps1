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

$target = Join-Path $env:ProgramFiles 'Autodesk\ApplicationPlugins\aiutocad.bundle'
if (Test-Path $target) { Remove-Item -Recurse -Force $target }
New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
Copy-Item $source $target -Recurse
Write-Host "Terpasang di $target. Jalankan Civil 3D lalu ketik perintah AIUTOCAD."
