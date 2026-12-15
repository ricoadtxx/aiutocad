# ADR-001: Bahasa dan framework — C# dan .NET 10

- Status: Diterima (pemilik, 2026-12-15; direvisi hari yang sama dari .NET 8 ke .NET 10)
- Tanggal: 2026-12-15
- Pemutus: pemilik proyek
- Riset terkait: `docs/research/bundle-packagecontents.md` (tabel rilis), `docs/research/autodesk-assemblies-dan-lisensi-sdk.md`, `docs/research/spike-paletteset-ollama.md`

## Konteks
Plugin berjalan di dalam proses AutoCAD / Civil 3D. Target produk: AutoCAD / Civil 3D 2025 dan 2026 (keputusan pemilik, 2026-12-15).

Awalnya 2025 dan 2026 berjalan di .NET 8. Autodesk lalu memindahkan kedua lini itu ke .NET 10 lewat update, karena dukungan Microsoft untuk .NET 8 berakhir 10 November 2026. Menurut blog developer Autodesk, update lini 2025 dijadwalkan pekan kedua September 2026, dan plugin lama diharapkan tetap jalan kecuali terkena perubahan yang tidak kompatibel di .NET 10 (https://blog.autodesk.io/autodesk-desktop-products-2025-2026-net-10-updates/). AutoCAD 2027 (R26.0) juga memakai .NET 10, tetapi API-nya tidak kompatibel biner dengan 2025/2026 (riset bundle).

Diamati lokal di mesin pemilik (Civil 3D 2025, berkas bertanggal 2026-11-27): `acdbmgd.runtimeconfig.json` menunjuk `net10.0`, dan `acdbmgd`, `AeccDbMgd`, `AecBaseMgd` dibangun untuk `.NETCoreApp v10.0`. Proyek `net8.0` yang merujuk DLL ini gagal dibangun (CS1705: butuh `System.Runtime` 10.0).

## Pilihan
Bahasa: C# (dipilih), VB.NET (tanpa keuntungan), C++ ObjectARX (terlalu rumit untuk klien HTTP dan UI chat).

Framework:
1. **.NET 10 (`net10.0` / `net10.0-windows`).** Cocok dengan DLL di folder instalasi (ADR-009). Syarat: pengguna sudah memasang update .NET 10 untuk 2025/2026.
2. **.NET 8.** Berjalan di instalasi lama maupun yang sudah di-update, tetapi butuh DLL referensi .NET 8 (paket NuGet resmi atau salinan lama), bertentangan dengan ADR-009, dan .NET 8 sudah tidak didukung Microsoft.

## Keputusan
Diputuskan pemilik (2026-12-15): **C# dengan .NET 10**, pilihan 1.
- `Core` dan `Llm`: `net10.0` (tanpa API Windows maupun Autodesk, bisa diuji di runner mana pun).
- `Tools` dan `Host`: `net10.0-windows`.
- Satu target framework per proyek, tanpa multi-target.
- Versi bahasa C# mengikuti bawaan target framework; tidak dikunci terpisah.
- `global.json` mengizinkan SDK 10 ke atas (`rollForward: latestMajor`), sehingga mesin pemilik (SDK 11) dan runner CI sama-sama bisa membangun.

Pertanyaan terbuka: tidak ada.

## Konsekuensi
- Pengguna 2025/2026 yang belum memasang update .NET 10 tidak bisa memuat plugin. Panduan instal di `docs/user/` menyebut syarat ini.
- Dukungan 2027 (R26.0) tetap butuh build terpisah terhadap API 2027 lewat ADR baru (ROADMAP v0.5+).
- Pengujian `Tools`/`Host` di dalam AutoCAD tetap lokal (`Category=RequiresAutoCAD`).
