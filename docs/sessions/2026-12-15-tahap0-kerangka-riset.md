# 2026-12-15 — Tahap 0: kerangka dokumen + riset awal

- Tujuan: rapikan .md, init repo, kerangka `docs/`, riset 4 topik untuk ADR.
- Skill: caveman + ponytail TIDAK terpasang di sesi Claude Code ini (tak ada di daftar skill, tak ada /ponytail-*, /caveman-*). Prinsip diterapkan manual.
- Selesai: perbaikan .md (sisa proyek lain di CLAUDE/GEMINI, tautan ROADMAP, LICENSE, ejaan); git init, push ke `ricoadtxx/aiutocad` (privat); `docs/adr/` (TEMPLATE + indeks); 4 laporan di `docs/research/`.
- Gagal: branch protection `main` ditolak GitHub (repo privat, paket gratis). Pemilik atur sendiri.
- Mesin: Civil 3D 2025 terpasang (`AutoCAD 2025\C3D\`), `AecBaseMgd` di `ACA\` + Object Enabler. .NET SDK 11 saja. Ollama 0.40.21 + qwen3:30b. Tak ada tokei, pwsh, ObjectARX SDK.
- Temuan kunci: AutoCAD 2027 = R26.0, .NET 10, tidak kompatibel biner dgn 2025/2026. SeriesMax kosong (keputusan pemilik tadi) -> 2027 coba muat DLL net8 -> kemungkinan gagal. Diputuskan ulang (lihat bawah).
- Temuan kunci: Autodesk terbitkan NuGet resmi `AutoCAD.NET` (lisensi ObjectARX, bukan OSS). Civil 3D tidak ada paket resmi.
- Temuan kunci: qwen3:30b tool call streaming valid lokal (1 chunk utuh, 1,6 s hangat; muat dingin 227 s).
- Risiko: nama `AIUTOCAD` mungkin langgar pedoman merek Autodesk (sumber 403, asumsi). Lisensi SDK tak sebut OSS/CI.
- Keputusan pemilik: multi_choice masuk v0.1. SeriesMax dikunci R25.1 (target 2025-2026; 2027 nanti lewat ADR). Nama AIUTOCAD tetap (risiko merek diterima). Referensi DLL dari folder instalasi, tanpa NuGet resmi.
- Draf ADR-000..010 selesai (status Diusulkan). Review silang agy (Gemini 4 Hydrogen High, read-only): 8 temuan, semua valid, sudah diterapkan. `agy-delegate` tak terpasang dan model `Gemini 4 Neon` di CLAUDE.md tak dikenal; pakai `agy` + stream-json stdin.
- Pemilik terima semua saran: ADR 000/001/003-010 Diterima; 002 tunggu spike. Lisensi AGPL-3.0-or-later + izin §7. Core/Llm net8.0 (lalu net10, lihat bawah). AGENTS/README/CONTRIBUTING/ROADMAP disesuaikan.
- Spike: DLL AutoCAD/Civil 3D 2025 lokal ternyata .NET 10 (update Autodesk Sep 2026, .NET 8 EOL 2026-11-10). net8 gagal build (CS1705). Pemilik pindah target ke net10.0 / net10.0-windows. Spike siap uji manual di Civil 3D.
- Spike selesai: await kembali ke main thread, lock wajib (eLockViolation), tulis lock langsung + 1 transaksi OK, AecBaseMgd dari ACA\. ADR-002 Diterima (mekanisme c). Uji Stop/drawing kedua/preview belum terbukti -> test RequiresAutoCAD.
- Lanjut: scaffold solution (Core/Llm/Tools/Host + test) sesuai ADR; sebelum rilis publik: teks izin §7 + cek EULA Civil 3D.
