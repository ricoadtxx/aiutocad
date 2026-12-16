# Kebutuhan hardware AIUTOCAD

## Tujuan

Dokumen ini mencatat hardware yang dibutuhkan untuk menjalankan model lokal (Ollama) bersama plugin. Isinya hanya data hasil ukur, bukan perkiraan.

**Kebutuhan minimum belum ditentukan.** Angka minimum RAM, VRAM, dan GPU akan ditulis di sini setelah ada data dari uji beta di beberapa mesin. Sampai saat itu, jangan menganggap ada angka resmi.

## Data terukur saat ini

Satu-satunya mesin yang sudah diukur (dari `docs/bench/README.md`, baseline suite v01, 2026-12-16): Windows 10, GPU NVIDIA RTX 4090, RAM 256 GB. Kedua model dimuat penuh di GPU.

| Model | Ukuran file model | Memori terpakai saat jalan (`ollama ps`, num_ctx 8192) | Kecepatan keluaran | Waktu muat dingin | Latensi p50 | Latensi p90 |
|---|---|---|---|---|---|---|
| qwen3:30b | sekitar 18 GB | 19 GB, 100% GPU | 212 token/dtk | 10,9 dtk | 1,5 dtk | 3,4 dtk |
| qwen3:14b | sekitar 9,3 GB | 10 GB, 100% GPU | 77 token/dtk | 8,1 dtk | 2,4 dtk | 4,3 dtk |

Catatan:
- Latensi p50/p90 berasal dari benchmark (setelah pemanasan, jawaban pertama yang berisi pemilihan tool). Memori, kecepatan keluaran, dan waktu muat berasal dari `hw-report.ps1` (2026-12-16, CPU AMD Threadripper PRO 5995WX).
- Memori terpakai lebih besar daripada ukuran file karena context (`num_ctx` 8192, sama dengan plugin) ikut disimpan di memori. Dengan context bawaan model (32768, dipakai `ollama run`), qwen3:14b terukur 14 GB.
- Angka ini dari mesin kelas atas dan tidak boleh dipakai sebagai gambaran mesin biasa. Bila VRAM lebih kecil daripada memori terpakai, Ollama membagi model ke CPU dan kecepatan turun; seberapa banyak belum diukur.
- qwen3:30b menghasilkan token hampir tiga kali lebih cepat daripada qwen3:14b di mesin ini. Ini konsisten dengan dugaan bahwa qwen3:30b adalah model mixture-of-experts dengan parameter aktif per token lebih sedikit, tetapi penyebabnya tetap asumsi.

## Hasil ukur penguji beta

Tabel ini sengaja kosong dan diisi dari berkas `hw-report.ps1` para penguji.

| Mesin | CPU | RAM | GPU / VRAM | Model | PROCESSOR (`ollama ps`) | Eval rate (token/dtk) | Load duration | Terasa nyaman dipakai (ya/tidak) |
|---|---|---|---|---|---|---|---|---|
| | | | | | | | | |

## Cara mengukur

1. Pastikan Ollama berjalan dan model yang ingin diukur sudah terunduh.
2. Jalankan di PowerShell biasa (tanpa Administrator):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\hw-report.ps1
```

3. Skrip menulis berkas `aiutocad-hw-report-<tanggal-jam>.txt` berisi spesifikasi komputer, serta untuk tiap model: load duration, prompt eval rate, eval rate (token per detik), dan kolom PROCESSOR dari `ollama ps` (misalnya `100% GPU`, atau pembagian CPU/GPU bila VRAM tidak cukup).
4. Kirim berkas itu ke pemilik proyek. Berkas tidak berisi data drawing, nama pengguna, atau nama komputer.

Cara membaca: PROCESSOR `100% GPU` berarti model muat penuh di VRAM. Bila sebagian berjalan di CPU, jawaban biasanya jauh lebih lambat. Menilai "terasa nyaman" tetap bergantung penguji, jadi catat juga kesan Anda di umpan balik beta.
