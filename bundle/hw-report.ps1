# Ukur hardware dan kecepatan model Ollama. Tanpa hak Administrator, tanpa data drawing.
#   powershell -NoProfile -ExecutionPolicy Bypass -File hw-report.ps1
#   powershell -NoProfile -ExecutionPolicy Bypass -File hw-report.ps1 -Models qwen3:14b,qwen3:30b
param(
  [string[]]$Models,
  [int]$TimeoutSec = 600
)
$ErrorActionPreference = 'Continue'

$lines = New-Object System.Collections.Generic.List[string]
function Add-Line([string]$s) { $lines.Add($s) | Out-Null }
function Add-Section([string]$title) { Add-Line ''; Add-Line "== $title ==" }

# Jalankan program dengan batas waktu. Mengembalikan Out, Err, ExitCode, TimedOut.
function Invoke-Native([string]$File, [string]$Arguments, [int]$Timeout) {
  $r = @{ Out = ''; Err = ''; ExitCode = -1; TimedOut = $false; Error = '' }
  $p = $null
  try {
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $File
    $psi.Arguments = $Arguments
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.RedirectStandardInput = $true
    $psi.CreateNoWindow = $true
    $p = [System.Diagnostics.Process]::Start($psi)
    $p.StandardInput.Close()
    $outTask = $p.StandardOutput.ReadToEndAsync()
    $errTask = $p.StandardError.ReadToEndAsync()
    if (-not $p.WaitForExit($Timeout * 1000)) {
      $r.TimedOut = $true
      try { $p.Kill() } catch { }
      $p.WaitForExit(5000) | Out-Null
    }
    if (-not $r.TimedOut) {
      $r.ExitCode = $p.ExitCode
      $r.Out = $outTask.Result
      $r.Err = $errTask.Result
    }
  } catch {
    $r.Error = $_.Exception.Message
  } finally {
    if ($p) { $p.Dispose() }
  }
  return $r
}

function Get-NativeText([string]$File, [string]$Arguments, [int]$Timeout = 60) {
  $r = Invoke-Native $File $Arguments $Timeout
  if ($r.Error) { return "error: $($r.Error)" }
  if ($r.TimedOut) { return 'timeout' }
  $esc = [string][char]27
  return (([regex]::Replace(($r.Out + $r.Err), ($esc + '\[[0-9;?]*[A-Za-z]'), '')).Trim())
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmm'
$outDir = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($outDir)) { $outDir = (Get-Location).Path }

Add-Line 'AIUTOCAD hardware report'
Add-Section 'Date'
Add-Line (Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')

Add-Section 'Windows'
try {
  $os = Get-WmiObject Win32_OperatingSystem
  Add-Line "$($os.Caption) (build $($os.BuildNumber))"
} catch { Add-Line "error: $($_.Exception.Message)" }

Add-Section 'CPU'
try {
  foreach ($c in @(Get-WmiObject Win32_Processor)) {
    Add-Line "$($c.Name.Trim()) | cores: $($c.NumberOfCores) | logical processors: $($c.NumberOfLogicalProcessors)"
  }
} catch { Add-Line "error: $($_.Exception.Message)" }

Add-Section 'RAM'
try {
  $cs = Get-WmiObject Win32_ComputerSystem
  Add-Line ("Total: {0:N1} GB" -f ($cs.TotalPhysicalMemory / 1GB))
} catch { Add-Line "error: $($_.Exception.Message)" }

Add-Section 'GPU'
$gpuDone = $false
$smi = Get-Command nvidia-smi -ErrorAction SilentlyContinue
if ($smi) {
  $t = Get-NativeText $smi.Source '--query-gpu=name,memory.total,driver_version --format=csv,noheader' 30
  if ($t -and $t -notlike 'error:*' -and $t -ne 'timeout') {
    Add-Line 'nvidia-smi (name, memory.total, driver_version):'
    foreach ($l in ($t -split "`r?`n")) { Add-Line $l }
    $gpuDone = $true
  } else {
    Add-Line "nvidia-smi gagal: $t"
  }
}
if (-not $gpuDone) {
  try {
    foreach ($g in @(Get-WmiObject Win32_VideoController)) { Add-Line "Name: $($g.Name)" }
  } catch { Add-Line "error: $($_.Exception.Message)" }
  try {
    $key = 'HKLM:\SYSTEM\ControlSet001\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\0*'
    $vramFound = $false
    foreach ($k in @(Get-ItemProperty -Path $key -ErrorAction SilentlyContinue)) {
      $mem = $k.'HardwareInformation.qwMemorySize'
      # Some drivers store the value as REG_BINARY (byte[]).
      if ($mem -is [byte[]] -and $mem.Length -ge 8) { $mem = [BitConverter]::ToUInt64($mem, 0) }
      if ($mem) {
        Add-Line ("VRAM (registry) {0}: {1:N1} GB" -f $k.DriverDesc, ([double]$mem / 1GB))
        $vramFound = $true
      }
    }
    if (-not $vramFound) { Add-Line 'VRAM tidak terbaca. Tulis ukuran VRAM secara manual di umpan balik.' }
  } catch { Add-Line "VRAM registry error: $($_.Exception.Message)" }
}

Add-Section 'Ollama'
$ollama = Get-Command ollama -ErrorAction SilentlyContinue
$modelList = @()
if (-not $ollama) {
  Add-Line 'ollama tidak ditemukan di PATH.'
} else {
  Add-Line ("Version: " + (Get-NativeText $ollama.Source '--version' 30))
  $list = Get-NativeText $ollama.Source 'list' 30
  foreach ($l in @(($list -split "`r?`n") | Select-Object -Skip 1)) {
    $n = ($l.Trim() -split '\s+')[0]
    if ($n) { $modelList += $n }
  }
  # Only qwen3 models are listed: names of the tester's other models could identify them.
  Add-Line ("Model terpasang: " + $modelList.Count + " (qwen3 saja yang dicantumkan di bawah)")
  foreach ($l in @(($list -split "`r?`n") | Select-Object -Skip 1)) {
    if ($l.Trim() -like 'qwen3*') { Add-Line $l }
  }
}

if (-not $Models -or $Models.Count -eq 0) {
  # Chat models only: embedding or vision variants cannot answer /api/generate in the same way.
  $Models = @($modelList | Where-Object { $_ -like 'qwen3*' -and $_ -notmatch 'embed|vl|rerank' })
}

$prompt = 'Jelaskan dalam 3 kalimat apa itu garis kontur pada peta topografi.'
Add-Section 'Model benchmark'
Add-Line "Prompt: $prompt"
Add-Line "Timeout per model: $TimeoutSec s"
if (-not $ollama) {
  Add-Line 'Dilewati: ollama tidak ada.'
} elseif ($Models.Count -eq 0) {
  Add-Line 'Tidak ada model qwen3 di ollama list dan -Models tidak diberikan. Tidak ada yang diukur.'
} else {
  foreach ($m in $Models) {
    Add-Line ''
    Add-Line "--- Model: $m ---"
    try {
      # Local API with the plugin's num_ctx (8192): `ollama run` would use the model default context and
      # report a larger memory size than the plugin needs.
      $body = @{ model = $m; prompt = $prompt; stream = $false; options = @{ num_ctx = 8192 } } | ConvertTo-Json -Compress
      try {
        $res = Invoke-RestMethod -Uri 'http://localhost:11434/api/generate' -Method Post -ContentType 'application/json' -Body $body -TimeoutSec $TimeoutSec
        $sec = { param($ns) [math]::Round([double]$ns / 1e9, 2) }
        $rate = { param($n, $ns) if ([double]$ns -gt 0) { [math]::Round([double]$n / ([double]$ns / 1e9), 1) } else { 'n/a' } }
        Add-Line 'Statistik (num_ctx 8192, sama dengan plugin):'
        Add-Line ("  total duration: " + (& $sec $res.total_duration) + ' s')
        Add-Line ("  load duration: " + (& $sec $res.load_duration) + ' s')
        Add-Line ("  prompt eval: " + $res.prompt_eval_count + ' token, ' + (& $rate $res.prompt_eval_count $res.prompt_eval_duration) + ' token/s')
        Add-Line ("  eval: " + $res.eval_count + ' token, ' + (& $rate $res.eval_count $res.eval_duration) + ' token/s')
      } catch [System.Net.WebException] {
        if ($_.Exception.Status -eq [System.Net.WebExceptionStatus]::Timeout) {
          Add-Line "timeout (lebih dari $TimeoutSec s)"
        } else {
          Add-Line "error: $($_.Exception.Message)"
        }
      }
      $ps = Get-NativeText $ollama.Source 'ps' 30
      Add-Line 'ollama ps (PROCESSOR dan SIZE ada di kolomnya):'
      foreach ($l in ($ps -split "`r?`n")) { Add-Line ('  ' + $l) }
    } catch {
      Add-Line "error: $($_.Exception.Message)"
    }
    try {
      Add-Line ("ollama stop: " + (Get-NativeText $ollama.Source "stop $m" 60))
    } catch {
      Add-Line "stop error: $($_.Exception.Message)"
    }
  }
}

Add-Line ''
Add-Line 'Catatan: berkas ini hanya berisi data hardware dan kecepatan model. Tidak ada data drawing, nama pengguna, atau nama komputer. Boleh dikirim ke pemilik proyek.'

$text = $lines -join "`r`n"
$written = $false
foreach ($dir in @($outDir, (Get-Location).Path)) {
  try {
    $f = Join-Path $dir "aiutocad-hw-report-$stamp.txt"
    [IO.File]::WriteAllText($f, $text, (New-Object System.Text.UTF8Encoding($false)))
    Write-Host "Laporan: $f"
    $written = $true
    break
  } catch { }
}
if (-not $written) { Write-Host $text }
