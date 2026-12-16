# Changelog

Perubahan yang terlihat pengguna dicatat di sini.

## [Unreleased]
- Panel obrolan kini mengikuti tema warna AutoCAD (gelap/terang) dan berganti otomatis saat tema AutoCAD diubah; mode kontras tinggi Windows memakai warna sistem.
- Ditambahkan kerangka solution (Core, Llm, Tools, Host, dan test) tanpa fitur.
- Ditambahkan perintah `AIUTOCAD` yang membuka panel obrolan AI (dockable) di AutoCAD/Civil 3D. Belum ada tool menggambar.
- Asisten kini bisa membaca info drawing (satuan, extents, jumlah objek, kode CRS), daftar layer, jumlah objek per tipe/layer, dan objek Civil 3D (surface, alignment, point group). Semua hanya baca, tidak mengubah drawing.
- Plugin kini bisa dipasang lewat paket `.bundle` (zip dengan `install.ps1`/`uninstall.ps1`) untuk Civil 3D 2025/2026 dan dimuat otomatis saat startup. Panduan di `docs/user/INSTALL.md`.
- Ditambahkan skrip `hw-report.ps1` (mengukur hardware dan kecepatan model, tanpa data drawing), panduan uji beta `docs/user/BETA-TEST.md`, dan `docs/user/HARDWARE.md` (data hardware, belum ada angka minimum).
