# Host

## Tujuan
Entry plugin di dalam AutoCAD/Civil 3D: `PaletteSet` dockable, chat view WPF, komponen dialog klarifikasi, dan penyambung antara loop agen dengan tool. Penulisan ke drawing dijalankan lewat write executor serial di main thread (ADR-002).

## API publik
Namespace `Aiutocad.Host`.
- Perintah `AIUTOCAD` (`Commands.Open`): membuat `PaletteSet` sekali (Guid tetap, judul dari resource, ukuran minimum 360 x 500 px, ukuran awal 440 x 680 px; ukuran yang disimpan AutoCAD dipakai, kecuali palet melayang yang ukurannya di bawah minimum: dikembalikan ke ukuran awal setelah tampil pertama, karena AutoCAD tidak menerapkan minimum pada ukuran yang dipulihkan) berisi `ChatView`, lalu menampilkannya; dipanggil lagi hanya menampilkan panel yang sama. Perakitan: `HttpClient` (timeout 10 menit), `OllamaProvider`, `ToolRegistry` dengan `ask_user`, empat tool query (`QueryTools.All`), enam tool survei (`SurveyTools.All`), dan lima tool gambar 2D (`DrawTools.All`), `SettingsStore`, `ChatViewModel`, serta `FormsViewModel` untuk tab Form dengan `HostToolExecutor` kedua (`Confirmation` = `FormsViewModel`, supaya kartunya tampil di tab Form) dan satu `BusyState` bersama. Daftar model dimuat sekali saat panel dibuat. Tema panel mengikuti variabel sistem `COLORTHEME` (0 = gelap, 1 = terang) saat panel dibuat dan setiap kali variabel itu berubah (`Application.SystemVariableChanged`); nilai lain atau gagal dibaca = terang, tanpa pesan ke pengguna.
- `HostToolExecutor : IToolExecutor`: memetakan nama tool ke `QueryRunner` (empat tool query read-only, dijalankan di thread pemanggil = main thread, tanpa `DocumentLock`). Tool survei: `get_surface_stats` lewat `SurveyRunner` dan `measure_area` lewat `AreaRunner` (keduanya read-only); `compute_volume` disiapkan dulu (`PrepareComputeVolume`) lalu `RunWriteAsync`; `create_tin_surface` dan `set_contour_interval` disiapkan dulu (`Prepare*`, tanpa lock), lalu `RunWriteAsync`; `export_points_csv` disiapkan dulu dan bila berkas lama akan ditimpa (`ConfirmPlan`) lewat `ConfirmThenAsync` tanpa `WriteExecutor` (menulis berkas tidak butuh `DocumentLock`), selain itu langsung menulis. Tool gambar 2D (`draw_polyline`, `draw_circle`, `add_text`, `draw_grid`, `add_dimension`) disiapkan lewat `DrawRunner.Prepare*` lalu `RunWriteAsync`; `PreparedWrite.Preview` belum dipakai (preview menyusul). Tool lain mengembalikan kegagalan "tool belum tersedia" untuk model. `ask_user` tidak sampai ke sini (ditangani `ChatViewModel`). `Confirmation` (`IUserConfirmation?`) diisi `Commands` dengan `ChatViewModel` setelah VM dibuat. Helper privat `ConfirmThenAsync(plan, run, ct)`: tanpa `Confirmation` = kegagalan untuk model; `ConfirmAsync` false = `UserCancelled`; true = `run()`. `RunWriteAsync(plan, planned, body, ct)` = `ConfirmThenAsync` dengan `WriteExecutor.Run(planned, body)`.
- `WriteExecutor.Run(Document planned, Func<Transaction, ToolResult> body)` (internal): bila dokumen aktif bukan `planned`, kegagalan untuk model dan tidak menulis apa pun. Selain itu `DocumentLock` + satu `Transaction` (satu langkah undo); `body` di-commit hanya bila hasilnya sukses, selain itu di-abort. Exception apa pun menjadi kegagalan dengan abort, tidak pernah dilempar ke loop. `body` wajib memeriksa ulang keadaan drawing di dalam transaksi.

## Invariant
- Penulisan ke drawing hanya lewat write executor serial di main thread, tidak dari thread lain.
- `DocumentLock` hanya diambil saat tool penulis dieksekusi, tidak selama menunggu jawaban pengguna.
- Kunci dan transaksi hanya dibuka setelah pengguna menekan Jalankan, dan hanya bila dokumen aktif masih dokumen yang direncanakan saat preview.
- Giliran agen dan form yang berjalan dibatalkan saat palet disembunyikan/ditutup dan saat dokumen aktif berganti. Saat dokumen berganti, daftar dan pilihan form juga dikosongkan (`FormsViewModel.Reset`).
- Kegagalan di perintah dilaporkan di command line lewat resource (`ErrorUnexpected`), tidak pernah melempar ke AutoCAD.
- Teks yang dilihat pengguna selalu lewat resource, bukan string literal.
- Tidak ada DLL Autodesk di output build.

## Non-goals
- Logika bisnis geometri atau validasi (ada di `Core` dan `Tools`).
- Klien LLM (ada di `Llm`).
- Test otomatis di AutoCAD untuk saat ini; Host diuji manual lewat `docs/user/host-manual-test.md`.
