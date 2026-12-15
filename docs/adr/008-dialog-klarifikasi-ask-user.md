# ADR-008: Dialog klarifikasi `ask_user`

- Status: Diterima (pemilik, 2026-12-15)
- Tanggal: 2026-12-15
- Pemutus: pemilik proyek
- Riset terkait: `docs/research/ollama-tool-calling.md`, `docs/research/paletteset-wpf-threading.md`

## Konteks
Banyak perintah ambigu, misalnya "gambarkan 3D dari siteplan ini" (layer mana, tinggi berapa, satuan apa). Menebak berisiko merusak drawing. AGENTS.md §1 dan §6 meminta LLM bertanya balik, bukan menebak.

Fakta: Ollama menerima hasil tool dari klien lewat pesan `role: "tool"`, sehingga jawaban pengguna bisa dikirim balik seperti hasil tool biasa (riset Ollama).

## Pilihan
1. **`ask_user` sebagai tool biasa.** LLM memanggilnya dengan pertanyaan dan tipe jawaban; UI menampilkan kartu; jawaban pengguna kembali ke LLM sebagai hasil tool.
2. **LLM bertanya lewat teks bebas** di `content`, lalu pengguna mengetik jawaban di chat. Tidak terstruktur, sulit divalidasi, dan tidak bisa menawarkan pilihan atau "Pilih di drawing".
3. **Form tetap per tool** yang muncul bila parameter kurang. Tidak fleksibel untuk niat yang belum jelas tool-nya.

## Keputusan
Diterima pemilik 2026-12-15: usulan di bawah menjadi keputusan.

**Pilihan 1**.

Rincian:
- Tipe: `choice`, `multi_choice`, `number`, `text`, `confirm` (v0.1); `pick_in_drawing` (v0.3, butuh fokus ke jendela drawing dan uji pan/zoom).
- Satu panggilan `ask_user` boleh berisi beberapa pertanyaan (satu kartu). Prompt sistem membatasi maks 3–4 pertanyaan per tugas.
- Tipe `number` menyatakan apakah nilainya besaran fisik (panjang, luas, volume, sudut, elevasi) atau tanpa dimensi (jumlah, faktor skala, rasio, persen). Besaran fisik wajib bersatuan eksplisit; jawaban tanpa satuan ditolak, bukan ditebak. Angka tanpa dimensi diterima tanpa satuan.
- Setiap jawaban divalidasi seperti parameter tool lain (tipe, rentang, satuan, layer/objek benar-benar ada). Pilihan dari LLM hanya saran: pengguna selalu bisa mengetik jawaban sendiri.
- Pengguna bisa membatalkan atau mengubah jawaban sebelum konfirmasi akhir. Bila dibatalkan, hasil tool berstatus "dibatalkan" hanya dicatat di riwayat percakapan; tidak ada giliran LLM berikutnya dan tidak ada penulisan baru. Penulisan yang sudah dikonfirmasi dan di-commit sebelumnya dalam tugas yang sama tetap ada (masing-masing satu langkah undo).
- Validasi keberadaan layer/objek dilakukan di `Tools` (lihat ADR-004).
- Hal yang bisa dibaca dari drawing (layer, satuan, CRS, objek) dijawab tool read-only lebih dulu, bukan ditanyakan.
- Menunggu jawaban tidak memegang `DocumentLock` dan tidak memblokir UI: loop agen menunggu `Task` yang diselesaikan oleh kartu UI. Tidak ada batas waktu; tombol Stop membatalkan.
- Setelah dialog, aksi penulisan tetap lewat preview, kartu konfirmasi (ringkasan aksi dan jumlah objek terdampak), dan satu transaksi.

Pertanyaan terbuka: tidak ada.

## Konsekuensi
- `ask_user` ikut diukur di benchmark: apakah model bertanya saat perlu dan tidak bertanya saat informasinya bisa dibaca dari drawing.
- Komponen kartu dialog di `Host` menjadi bagian v0.1.
- Test wajib: validasi jawaban, batal, ubah jawaban, dan UI tetap responsif saat menunggu (AGENTS.md §10).
