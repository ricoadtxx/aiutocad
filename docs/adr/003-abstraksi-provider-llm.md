# ADR-003: Abstraksi provider LLM — antarmuka sendiri, implementasi Ollama native

- Status: Diterima (pemilik, 2026-12-15)
- Tanggal: 2026-12-15
- Pemutus: pemilik proyek
- Riset terkait: `docs/research/ollama-tool-calling.md`

## Konteks
Provider satu-satunya untuk MVP adalah Ollama di `localhost:11434`. Provider non-lokal hanya boleh diaktifkan dengan persetujuan pemilik dan pengguna (AGENTS.md §14–§15). Fakta yang relevan (sumber di riset):
- `/api/chat` menerima `tools`; `tool_calls[].function.arguments` berupa objek JSON, bukan string seperti di API OpenAI.
- Model thinking mengirim field `thinking` terpisah dari `content`; parameter `think` bisa `true`/`false` atau level.
- `/api/show` mengembalikan `capabilities` (mis. `tools`, `thinking`). Di 0.40.21, `/api/tags` juga memuatnya (diamati lokal, tidak terdokumentasi).
- Default `num_ctx` tidak konsisten di dokumen (4096 vs bergantung VRAM).
- Request pertama saat model belum dimuat bisa memakan menit (227 detik diamati lokal).
- Model tidak ada: HTTP 404 dengan `{"error": "..."}` (diamati lokal).

## Pilihan
1. **Antarmuka sendiri + implementasi Ollama native (`/api/chat`).** Model data netral: pesan, definisi tool, tool call dengan argumen `JsonElement`, dan event stream (ThinkingDelta, ContentDelta, ToolCall, Done). Kelebihan: `thinking`, `capabilities`, `num_ctx`, `keep_alive` tersedia langsung; tanpa dependensi. Kekurangan: provider lain butuh adaptor sendiri.
2. **Endpoint OpenAI-compatible milik Ollama.** Lebih mudah ganti provider, tetapi kehilangan sebagian parameter khusus Ollama (asumsi, belum diperiksa).
3. **Library klien pihak ketiga** (mis. OllamaSharp, Microsoft.Extensions.AI). Mengurangi kode, tetapi menambah dependensi yang bisa bentrok dengan assembly yang dimuat AutoCAD (riset PaletteSet butir 6) dan butuh ADR dependensi.

## Keputusan
Diterima pemilik 2026-12-15: usulan di bawah menjadi keputusan.

**Pilihan 1**, memakai `HttpClient` dan `System.Text.Json` bawaan .NET 8 di proyek `Llm`.

Aturan runtime:
- Sebelum dipakai, model diperiksa: hanya model dengan `tools` di `capabilities` yang bisa dipilih; selain itu tampilkan peringatan. Ambil `capabilities` dari `/api/show` (yang terdokumentasi), `/api/tags` hanya untuk daftar.
- Selalu kirim `num_ctx` eksplisit; jangan bergantung pada default.
- Kirim `keep_alive` agar model tidak dibongkar di tengah sesi.
- Tampilkan status "memuat model" dan pakai timeout panjang untuk request pertama.
- Semua panggilan menerima `CancellationToken`.
- Error koneksi (Ollama mati) dan 404 (model hilang) diterjemahkan ke pesan yang dipahami pengguna, lewat resource (ADR-010).

Pertanyaan terbuka (diputuskan dari benchmark, bukan ditebak):
- Nilai `num_ctx` dan `keep_alive` bawaan.
- `think` aktif, mati, atau per model. Thinking menambah ratusan token per tool call (diamati lokal), tetapi efeknya pada akurasi belum diukur.

## Konsekuensi
- Menambah provider lain berarti menulis adaptor baru plus persetujuan pemilik.
- Pembatalan dengan menutup koneksi HTTP belum terdokumentasi di Ollama; perlu test di spike.
