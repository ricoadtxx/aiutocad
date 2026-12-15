# 2026-12-15 — Tahap 0: kerangka dokumen + riset awal

- Tujuan: rapikan .md, init repo, kerangka `docs/`, riset 4 topik untuk ADR.
- Skill: caveman + ponytail TIDAK terpasang di sesi Claude Code ini (tak ada di daftar skill, tak ada /ponytail-*, /caveman-*). Prinsip diterapkan manual.
- Selesai: perbaikan .md (sisa proyek lain di CLAUDE/GEMINI, tautan ROADMAP, LICENSE, ejaan); git init, push ke `ricoadtxx/aiutocad` (privat); `docs/adr/` (TEMPLATE + indeks); 4 laporan di `docs/research/`.
- Gagal: branch protection `main` ditolak GitHub (repo privat, paket gratis). Pemilik atur sendiri.
- Mesin: Civil 3D 2025 terpasang (`AutoCAD 2025\C3D\`), `AecBaseMgd` di `ACA\` + Object Enabler. .NET SDK 11 saja. Ollama 0.40.21 + qwen3:30b. Tak ada tokei, pwsh, ObjectARX SDK.
- Temuan kunci: AutoCAD 2027 = R26.0, .NET 10, tidak kompatibel biner dgn 2025/2026. SeriesMax kosong (keputusan pemilik tadi) -> 2027 coba muat DLL net8 -> kemungkinan gagal. Perlu keputusan ulang.
- Temuan kunci: Autodesk terbitkan NuGet resmi `AutoCAD.NET` (lisensi ObjectARX, bukan OSS). Civil 3D tidak ada paket resmi.
- Temuan kunci: qwen3:30b tool call streaming valid lokal (1 chunk utuh, 1,6 s hangat; muat dingin 227 s).
- Risiko: nama `AIUTOCAD` mungkin langgar pedoman merek Autodesk (sumber 403, asumsi). Lisensi SDK tak sebut OSS/CI.
- Keputusan pemilik: SeriesMax terbuka (perlu ditinjau ulang), multi_choice masuk v0.1.
- Lanjut: pemilik putuskan SeriesMax/2027, nama, NuGet resmi; lalu draf ADR-000..010; spike PaletteSet + Ollama.
