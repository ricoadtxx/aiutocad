# Host

## Tujuan
Entry plugin di dalam AutoCAD/Civil 3D: `PaletteSet` dockable, chat view WPF, komponen dialog klarifikasi, dan penyambung antara loop agen dengan tool. Penulisan ke drawing dijalankan lewat write executor serial di main thread (ADR-002).

## API publik
Belum ada.

## Invariant
- Penulisan ke drawing hanya lewat write executor serial di main thread, tidak dari thread lain.
- `DocumentLock` hanya diambil saat tool penulis dieksekusi, tidak selama menunggu jawaban pengguna.
- Teks yang dilihat pengguna selalu lewat resource, bukan string literal.
- Tidak ada DLL Autodesk di output build.

## Non-goals
- Logika bisnis geometri atau validasi (ada di `Core` dan `Tools`).
- Klien LLM (ada di `Llm`).
