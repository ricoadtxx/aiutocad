# ADR-001: Bahasa dan framework — C# dan .NET 8

- Status: Diterima (pemilik, 2026-12-15)
- Tanggal: 2026-12-15
- Pemutus: pemilik proyek
- Riset terkait: `docs/research/bundle-packagecontents.md` (tabel rilis dan .NET), `docs/research/autodesk-assemblies-dan-lisensi-sdk.md`

## Konteks
Plugin berjalan di dalam proses AutoCAD / Civil 3D. Menurut tabel kompatibilitas resmi Autodesk, AutoCAD 2025 (R25.0) dan 2026 (R25.1) memakai .NET 8, sedangkan AutoCAD 2027 (R26.0) memakai .NET 10 dan tidak kompatibel biner dengan 2025/2026 (sumber di riset bundle). Pemilik memutuskan target AutoCAD / Civil 3D 2025 dan 2026 (2026-12-15).

Mesin pemilik saat ini hanya punya .NET SDK 11.0.100, tetapi runtime .NET 8 (8.0.21, 8.0.26) dan Windows Desktop 8 terpasang, jadi proyek `net8.0` bisa dibangun dan diuji (diamati lokal).

## Pilihan
1. **C# + .NET 8.** Bahasa utama API .NET Autodesk; WPF tersedia; tooling dan test (xUnit, FsCheck) matang.
2. **VB.NET + .NET 8.** Didukung API, tetapi komunitas dan contoh lebih sedikit; tidak ada keuntungan bagi proyek ini.
3. **C++ ObjectARX.** Akses penuh, tetapi jauh lebih rumit, rawan crash, dan tidak cocok untuk klien HTTP dan UI chat.

Sub-pilihan target framework per proyek:
- a. Semua proyek `net8.0-windows` (aturan saat ini, AGENTS.md §3).
- b. `Core` dan `Llm` memakai `net8.0` biasa, hanya `Tools` dan `Host` memakai `net8.0-windows`. Ini menegaskan bahwa `Core`/`Llm` tidak menyentuh API Windows maupun Autodesk.

## Keputusan
Diterima pemilik 2026-12-15: usulan di bawah menjadi keputusan.

**C# dengan .NET 8**, satu target framework per proyek, tanpa multi-target ke .NET Framework 4.8 (keputusan pemilik di AGENTS.md §3).

Tambahan:
- Kunci versi bahasa C# ke 12 (bawaan .NET 8) di `Directory.Build.props`, supaya SDK yang lebih baru (11 di mesin pemilik) tidak memakai fitur bahasa yang tidak sesuai dengan runtime .NET 8.
- Tambahkan `global.json` yang mengizinkan SDK 8 ke atas (`rollForward: latestMajor`), sehingga mesin pemilik dan runner CI sama-sama bisa membangun.

Target framework: **sub-pilihan b** (disetujui pemilik, 2026-12-15). `Core` dan `Llm` memakai `net8.0`, `Tools` dan `Host` memakai `net8.0-windows`. `Core` dan `Llm` jadi bisa diuji di runner mana pun, dan pemisahan dari Windows terlihat jelas.

## Konsekuensi
- Build `net10.0-windows` untuk 2027 adalah pekerjaan terpisah lewat ADR baru (ROADMAP v0.5+).
- Pengujian `Tools`/`Host` di dalam AutoCAD tetap lokal (`Category=RequiresAutoCAD`).
