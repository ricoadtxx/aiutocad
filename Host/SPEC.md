# Host

## Tujuan
Entry plugin di dalam AutoCAD/Civil 3D: `PaletteSet` dockable, chat view WPF, komponen dialog klarifikasi, dan penyambung antara loop agen dengan tool. Penulisan ke drawing dijalankan lewat write executor serial di main thread (ADR-002).

## API publik
Namespace `Aiutocad.Host`.
- Perintah `AIUTOCAD` (`Commands.Open`): membuat `PaletteSet` sekali (Guid tetap, judul dari resource, ukuran minimum 360 x 500 px, ukuran awal 440 x 680 px; ukuran yang disimpan AutoCAD dipakai, kecuali palet melayang yang ukurannya di bawah minimum: dikembalikan ke ukuran awal setelah tampil pertama, karena AutoCAD tidak menerapkan minimum pada ukuran yang dipulihkan) berisi `ChatView`, lalu menampilkannya; dipanggil lagi hanya menampilkan panel yang sama. Perakitan: `HttpClient` (timeout 10 menit), `OllamaProvider`, `ToolRegistry` dengan `ask_user` dan empat tool query (`QueryTools.All`), `SettingsStore`, `ChatViewModel`. Daftar model dimuat sekali saat panel dibuat. Tema panel mengikuti variabel sistem `COLORTHEME` (0 = gelap, 1 = terang) saat panel dibuat dan setiap kali variabel itu berubah (`Application.SystemVariableChanged`); nilai lain atau gagal dibaca = terang, tanpa pesan ke pengguna.
- `HostToolExecutor : IToolExecutor`: memetakan nama tool ke `QueryRunner` (empat tool query read-only, dijalankan di thread pemanggil = main thread, tanpa `DocumentLock`). Tool lain mengembalikan kegagalan "tool belum tersedia" untuk model. `ask_user` tidak sampai ke sini (ditangani `ChatViewModel`). Write executor serial datang bersama tool penulis pertama.

## Invariant
- Penulisan ke drawing hanya lewat write executor serial di main thread, tidak dari thread lain.
- `DocumentLock` hanya diambil saat tool penulis dieksekusi, tidak selama menunggu jawaban pengguna.
- Giliran agen yang berjalan dibatalkan saat palet disembunyikan/ditutup dan saat dokumen aktif berganti.
- Kegagalan di perintah dilaporkan di command line lewat resource (`ErrorUnexpected`), tidak pernah melempar ke AutoCAD.
- Teks yang dilihat pengguna selalu lewat resource, bukan string literal.
- Tidak ada DLL Autodesk di output build.

## Non-goals
- Logika bisnis geometri atau validasi (ada di `Core` dan `Tools`).
- Klien LLM (ada di `Llm`).
- Tool penulis, dan test otomatis di AutoCAD untuk saat ini; Host diuji manual lewat `docs/user/host-manual-test.md`.
