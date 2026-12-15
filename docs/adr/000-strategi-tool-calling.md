# ADR-000: Strategi — tool internal dengan function calling, MCP menyusul

- Status: Diterima (pemilik, 2026-12-15)
- Tanggal: 2026-12-15
- Pemutus: pemilik proyek
- Riset terkait: `docs/research/ollama-tool-calling.md`

## Konteks
AIUTOCAD memberi pengguna AutoCAD / Civil 3D panel chat yang menjalankan perintah bahasa natural. Model LLM berjalan lokal lewat Ollama. Ada tiga cara umum menghubungkan LLM dengan aplikasi desain:
- LLM menulis kode (LISP, C#, script) lalu kode itu dijalankan.
- LLM memilih tool dari daftar tetap dan mengisi parameternya (function calling); kode plugin yang mengeksekusi.
- Plugin membuka server MCP (Model Context Protocol) dan klien LLM eksternal memanggilnya.

Prinsip proyek: drawing pengguna tidak boleh rusak, hasil harus benar dan presisi, dan semua inferensi lokal (AGENTS.md §1–§2). Uji lokal menunjukkan `qwen3:30b` di Ollama 0.40.21 menghasilkan `tool_calls` dengan argumen JSON yang valid, baik dalam mode streaming maupun non-streaming (diamati lokal, lihat riset).

## Pilihan
1. **Tool internal in-process dengan function calling (jalur A).** Plugin memegang registry tool, mengirim definisi tool ke Ollama, menerima `tool_calls`, memvalidasi parameter, lalu mengeksekusi. Kelebihan: kendali penuh atas validasi, preview, konfirmasi, dan transaksi; tidak ada proses lain; bekerja offline. Kekurangan: loop agen dan klien LLM ditulis sendiri.
2. **Server MCP sejak awal (jalur B).** Plugin hanya mengekspos tool; loop agen ada di klien MCP eksternal. Kelebihan: bisa dipakai klien MCP lain. Kekurangan: pengguna perlu klien tambahan; dialog klarifikasi, preview, dan konfirmasi di dalam AutoCAD jadi lebih sulit; menambah dependensi sejak awal.
3. **LLM menghasilkan kode yang dieksekusi.** Fleksibel, tetapi tidak bisa divalidasi sebelum jalan dan berisiko merusak drawing. Dilarang oleh AGENTS.md §15 (lihat ADR-004).

## Keputusan
Diterima pemilik 2026-12-15: usulan di bawah menjadi keputusan.

**Pilihan 1 (jalur A)** untuk MVP. Antarmuka tool (nama, deskripsi, JSON schema parameter, hasil terstruktur) dirancang netral dari Ollama, supaya nanti bisa diekspos sebagai MCP tanpa menulis ulang tool (ADR-007).

Pertanyaan terbuka: tidak ada.

## Konsekuensi
- Proyek menulis sendiri registry tool, loop agen, router niat, dan klien Ollama (AGENTS.md §5, bagian "memang harus ditulis sendiri").
- Akurasi pemilihan tool bergantung pada model lokal; karena itu benchmark (`Bench/`) menjadi gerbang mutu (AGENTS.md §9–§10).
- Jalur B tetap terbuka lewat ADR-007 setelah MVP.
