# Architecture Decision Records

Setiap keputusan arsitektur dicatat sebagai satu berkas `NNN-judul-singkat.md` memakai [TEMPLATE.md](TEMPLATE.md). Hanya pemilik yang mengubah status menjadi Diterima, Ditolak, atau Ditunda.

| ADR | Topik | Status |
|---|---|---|
| [000](000-strategi-tool-calling.md) | Strategi: tool internal dengan function calling (jalur A), MCP opsional (jalur B) | Diusulkan |
| [001](001-bahasa-dan-framework.md) | Bahasa dan framework: C#, .NET 8 | Diusulkan |
| [002](002-ui-paletteset-wpf.md) | UI: WPF di dalam `PaletteSet`, dan aturan thread | Diusulkan |
| [003](003-abstraksi-provider-llm.md) | Abstraksi provider LLM (Ollama) | Diusulkan |
| [004](004-tool-calling-bukan-eksekusi-kode.md) | Tool calling, bukan eksekusi kode dari LLM | Diusulkan |
| [005](005-lisensi.md) | Lisensi AGPL-3.0, API Autodesk, dan nama proyek | Diusulkan |
| [006](006-distribusi-bundle.md) | Distribusi sebagai `.bundle` | Diusulkan |
| [007](007-mcp-opsional.md) | MCP sebagai langkah opsional setelah MVP | Diusulkan |
| [008](008-dialog-klarifikasi-ask-user.md) | Dialog klarifikasi `ask_user` | Diusulkan |
| [009](009-referensi-assembly-autodesk.md) | Referensi assembly Autodesk di build dan CI | Diusulkan |
| [010](010-bahasa-ui.md) | Bahasa UI: id dan en | Diusulkan |
