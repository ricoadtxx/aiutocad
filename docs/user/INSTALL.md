# Memasang AIUTOCAD (v0.2)

AIUTOCAD adalah panel obrolan AI di Civil 3D. Model bahasa berjalan lokal lewat Ollama di komputer Anda.

## Syarat
- Windows 64-bit.
- Civil 3D 2025 atau 2026, dengan update .NET 10 dari Autodesk. Versi 2024 ke bawah dan 2027 ke atas tidak didukung. Paket tidak bisa memeriksa update .NET 10, jadi pastikan sendiri sudah terpasang.
- Ollama terpasang dan berjalan (alamat `localhost:11434`).
- Model yang mendukung tool calling, misalnya `qwen3:14b` atau yang lebih besar. Hasil uji model ada di `docs/bench/README.md`. Kebutuhan RAM/VRAM belum dipastikan.

## Unduh dan verifikasi
1. Unduh `aiutocad-<versi>.zip` dan `aiutocad-<versi>.zip.sha256` dari halaman Releases proyek.
2. Hitung hash zip di PowerShell, lalu cocokkan dengan isi berkas `.sha256`:

```powershell
(Get-FileHash -Algorithm SHA256 .\aiutocad-0.2.0.zip).Hash.ToLower()
Get-Content .\aiutocad-0.2.0.zip.sha256
```

Jika Windows menandai zip sebagai hasil unduhan dan skrip diblokir, jalankan `Unblock-File .\aiutocad-0.2.0.zip` sebelum mengekstrak.

## Pasang
1. Ekstrak zip ke folder biasa (misalnya di Downloads).
2. Tutup Civil 3D sepenuhnya. Skrip berhenti bila `acad.exe` masih berjalan.
3. Buka PowerShell dengan "Run as administrator", masuk ke folder hasil ekstrak, lalu jalankan:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
```

Skrip menyalin folder `aiutocad.bundle` ke `C:\Program Files\Autodesk\ApplicationPlugins\aiutocad.bundle`. Lokasi ini dipercaya Autodesk tanpa pemeriksaan tanda tangan. Paket ini belum ditandatangani digital.

Penguji beta: lanjutkan ke `BETA-TEST.md` setelah memasang.

## Mulai pakai
1. Pastikan Ollama berjalan.
2. Jalankan Civil 3D 2025/2026. Plugin dimuat otomatis saat startup (belum diuji di Civil 3D asli; lihat uji beta).
3. Ketik perintah `AIUTOCAD` untuk membuka panel obrolan.

## Batasan v0.2
- Tool yang mengubah drawing hanya membuat TIN surface dan mengatur interval kontur (lewat gaya surface baru). Setiap perubahan didahului kartu konfirmasi dan bisa dibatalkan dengan satu `U`.
- Ekspor titik menulis berkas di luar drawing; berkas yang sudah ada hanya ditimpa setelah Anda setuju.
- Belum ada tool menggambar, menghapus, menghitung luas atau volume, dan tidak ada impor data.

## Privasi
Semua inferensi berjalan lokal. Tidak ada data drawing atau percakapan yang dikirim keluar dari komputer Anda.

## Hapus
Tutup Civil 3D, buka PowerShell sebagai Administrator, lalu jalankan:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1
```

Skrip hanya menghapus `C:\Program Files\Autodesk\ApplicationPlugins\aiutocad.bundle`.

## Belum diuji
- Pemuatan otomatis di Civil 3D 2025 dan 2026 pada setelan `SECURELOAD` 1 dan 2.
- Pemasangan di lokasi selain Program Files (misalnya `%APPDATA%`).
