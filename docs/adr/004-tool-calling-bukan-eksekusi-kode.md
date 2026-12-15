# ADR-004: Tool calling, bukan eksekusi kode dari LLM

- Status: Diterima (pemilik, 2026-12-15)
- Tanggal: 2026-12-15
- Pemutus: pemilik proyek
- Riset terkait: `docs/research/ollama-tool-calling.md`

## Konteks
LLM lokal 14B+ bisa salah: memilih tool yang keliru, salah satuan, atau mengarang nama layer. Untuk survei, salah satuan atau koordinat merusak pekerjaan (AGENTS.md §2). AGENTS.md §15 melarang mengeksekusi kode (C#, LISP, script) yang dihasilkan LLM.

Fakta: Ollama mengembalikan argumen tool sebagai objek JSON terstruktur. Di uji lokal, tool call datang utuh dalam satu chunk streaming, setelah seluruh token thinking (diamati lokal di 0.40.21).

## Pilihan
1. **Tool calling dengan schema dan validasi di kode.** LLM hanya memilih tool dan mengisi parameter; parameter di-deserialisasi ke record C# bertipe dan divalidasi sebelum eksekusi: tipe, rentang, dan satuan eksplisit di `Core`; keberadaan objek/layer di `Tools`, karena `Core` tidak mereferensi API Autodesk.
2. **LLM menulis kode, kode dieksekusi di sandbox.** Ditolak: tidak ada sandbox yang menjamin drawing tidak rusak, dan dilarang AGENTS.md §15.
3. **Structured output (`format`) saja tanpa tools.** Mungkin, tetapi kombinasi `format` + `tools` belum terdokumentasi dan belum diuji; tools sudah membawa schema parameter.

## Keputusan
Diterima pemilik 2026-12-15: usulan di bawah menjadi keputusan.

**Pilihan 1**.

Rincian:
- Setiap tool punya nama stabil, deskripsi, JSON schema parameter, record C# bertipe, dan validator. Validator murni (tipe, rentang, satuan) ada di `Core`. Pemeriksaan terhadap isi drawing (layer, objek, satuan drawing) dilakukan di `Tools`, atau lewat antarmuka baca-drawing yang didefinisikan di `Core` dan diimplementasikan di `Tools`, sehingga tetap bisa diuji dengan data palsu.
- Argumen yang tidak lolos validasi tidak dieksekusi. Model menerima hasil tool berupa error terstruktur (apa yang salah dan nilai yang diharapkan), lalu boleh mencoba lagi sampai batas tertentu; setelah itu loop berhenti dan pengguna diberi tahu.
- Satu respons bisa berisi beberapa tool call; dieksekusi berurutan. Tool penulis tetap melewati preview dan konfirmasi satu per satu (AGENTS.md §6).
- Router niat membatasi tool yang dikirim ke model menjadi 5–8 per kategori.
- `format` (structured output) tidak dipakai di jalur tool. Boleh dipertimbangkan untuk router niat setelah diuji.
- Hasil tool dikirim balik sebagai pesan `role: "tool"` dengan `tool_name`.

Batas retry setelah argumen ditolak: 2 kali per tool call (pemilik, 2026-12-15); angka ini ditinjau ulang dari hasil benchmark.

## Konsekuensi
- Kemampuan plugin terbatas pada tool yang sudah ditulis dan diuji; permintaan di luar itu dijawab dengan penjelasan, bukan improvisasi.
- Mengubah nama atau schema tool publik butuh persetujuan pemilik (AGENTS.md §14) dan menjalankan benchmark ulang.
- Bergantungnya UI pada "tool call datang utuh" dibungkus di adaptor Ollama, supaya perubahan perilaku antar versi tidak bocor ke loop agen.
