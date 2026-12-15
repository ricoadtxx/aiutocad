# ADR-007: MCP sebagai langkah opsional setelah MVP

- Status: Diterima (pemilik, 2026-12-15)
- Tanggal: 2026-12-15
- Pemutus: pemilik proyek
- Riset terkait: belum ada (riset MCP dilakukan saat ADR ini dibuka ulang)

## Konteks
Model Context Protocol (MCP) memungkinkan klien LLM lain memanggil tool kita. ADR-000 memilih tool internal untuk MVP dan menjaga antarmuka tool tetap netral agar bisa diekspos sebagai MCP kemudian. AGENTS.md §3 menyebut paket `ModelContextProtocol` hanya boleh dipakai lewat ADR.

## Pilihan
1. **Tunda MCP sampai setelah MVP (v0.5+).** Fokus pada alur chat di dalam AutoCAD.
2. **Bangun adaptor MCP sekarang.** Menambah dependensi, permukaan serangan (server lokal), dan pekerjaan sebelum nilai inti terbukti.

## Keputusan
Diterima pemilik 2026-12-15: usulan di bawah menjadi keputusan.

**Pilihan 1**. Yang dilakukan sekarang hanya batasan desain:
- Definisi tool (nama, deskripsi, JSON schema, hasil terstruktur) tidak bergantung pada tipe Ollama.
- Validasi, preview, konfirmasi, dan transaksi ada di kode tool dan `Host`, bukan di loop agen. Dengan begitu klien MCP pun tidak bisa melewatinya.

Saat ADR ini dibuka ulang, yang perlu diputuskan: SDK C# resmi MCP dan lisensinya, transport (stdio atau HTTP lokal), cara menjaga konfirmasi pengguna untuk tool penulis yang dipanggil klien eksternal, dan kebijakan privasi (data drawing tidak boleh keluar dari komputer).

Pertanyaan terbuka: tidak ada untuk saat ini.

## Konsekuensi
- Tidak ada dependensi MCP di MVP.
- Bila batasan desain di atas dilanggar, adaptor MCP nanti butuh refactor. Review PR memeriksanya.
