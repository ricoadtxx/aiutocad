# ADR-002: UI — WPF di dalam PaletteSet, dan aturan thread

- Status: Diterima (pemilik, 2026-12-15, setelah spike)
- Tanggal: 2026-12-15
- Pemutus: pemilik proyek
- Riset terkait: `docs/research/paletteset-wpf-threading.md`, `docs/research/spike-paletteset-ollama.md`

## Konteks
Panel chat harus bisa di-dock, modeless (pengguna tetap bisa menggambar), dan tidak membekukan AutoCAD saat menunggu jawaban LLM yang bisa lama (muat model dingin diamati 227 detik). Tool yang menulis ke drawing wajib jalan di main thread dengan `DocumentLock`, satu transaksi, preview, dan konfirmasi (AGENTS.md §6).

Fakta dari riset (sebagian besar bersumber forum dan blog Autodesk, belum diuji di 2025):
- `PaletteSet.AddVisual` bisa menampung `UserControl` WPF langsung; `ElementHost` adalah cara lama.
- `PaletteSet` dengan GUID tetap membuat AutoCAD menyimpan status dock (forum).
- Panduan resmi: dari UI modeless, dokumen wajib dikunci sebelum diubah.
- API .NET AutoCAD tidak thread-safe; I/O jaringan dikerjakan async lalu hasilnya kembali ke main thread (blog Autodesk).
- `ExecuteInCommandContextAsync` dilaporkan bisa membuat AutoCAD crash bila exception tidak ditangkap (forum).
- Satu transaksi di bawah satu lock dilaporkan menghasilkan satu langkah undo (forum, belum resmi).

## Pilihan
UI:
1. **`PaletteSet` + `AddVisual(UserControl WPF)`**: paling sederhana.
2. **`PaletteSet` + `ElementHost` + `Add`**: lapisan tambahan, cadangan bila pilihan 1 bermasalah dengan input teks atau IME.
3. **Jendela WPF terpisah**: tidak bisa di-dock seperti palette bawaan.

Eksekusi tool penulis dari palette:
- a. Command terdaftar yang dipanggil dari palette (`SendStringToExecute`); lock implisit, tetapi hasil tidak langsung kembali ke loop agen.
- b. `ExecuteInCommandContextAsync` + `LockDocument` + satu `Transaction`; hasil bisa di-await, wajib `try/catch` di semua jalur.
- c. `SynchronizationContext.Post` ke konteks AutoCAD lalu `LockDocument` + transaksi (pola blog Autodesk).

## Keputusan
Hasil spike di Civil 3D 2025 (lihat laporan spike): `await` di handler palette kembali ke main thread (`DispatcherSynchronizationContext`); menulis tanpa lock gagal dengan `eLockViolation`; mekanisme b dan c sama-sama berhasil menulis 3 objek dalam satu transaksi dan undo aman menurut pemilik; streaming Ollama berjalan tanpa membekukan Civil 3D pada uji ulang.

UI: **pilihan 1**, dengan GUID tetap. Tema: baca `COLORTHEME` saat palette dibuka, sediakan dua `ResourceDictionary` (gelap/terang).

Eksekusi: **satu "write executor" serial** di `Host`, dengan satu antrean sehingga tidak ada dua penulisan bersamaan. Semua panggilan API AutoCAD lainnya juga berjalan di main thread: tool read-only (membaca layer, objek, satuan) dan operasi preview `TransientManager` (tambah, hapus, `Dispose`). Hanya HTTP ke Ollama dan logika `Core`/`Llm` yang boleh berjalan di luar main thread. Mekanisme: **c**, yaitu `LockDocument` + satu `Transaction` langsung dari handler di main thread, karena paling sederhana dan terbukti di spike. Mekanisme b (`ExecuteInCommandContextAsync`) dipakai hanya bila sebuah tool butuh `Editor.CommandAsync`.

Aturan yang berlaku apa pun mekanismenya:
- Streaming LLM berjalan async tanpa `.Result`/`.Wait()`; lock tidak dipegang saat menunggu LLM atau `ask_user`.
- Satu `CancellationTokenSource` per giliran agen, dipicu tombol Stop, penutupan palette, atau pergantian dokumen.
- Dokumen sasaran dicatat di awal tugas dan diperiksa masih aktif sebelum menulis.
- Karena lock dilepas selama menunggu `ask_user` dan konfirmasi, pengguna bisa mengubah drawing di sela-selanya. Setelah konfirmasi, di dalam transaksi tulis, semua prasyarat divalidasi ulang (objek belum dihapus, layer masih ada, satuan tidak berubah). Bila ada yang berubah, transaksi dibatalkan bersih dan pengguna diberi tahu; preview dibuat ulang bila perlu.
- Semua exception di jalur penulisan ditangkap dan dilaporkan sebagai hasil tool yang gagal.

Pertanyaan terbuka: tidak ada. Belum terbukti di spike dan wajib dicakup test `RequiresAutoCAD` saat `Host` dibuat: Stop di tengah streaming, penulisan setelah drawing aktif berganti, dan transient preview bersih setelah batal.

## Konsekuensi
- Menampilkan teks streaming per potongan memicu ribuan pembaruan UI di main thread (3923 pada satu jawaban di spike). Panel chat sebaiknya menampilkan teks per kelompok (misalnya tiap 50–100 ms) bila tersendat.
- Preview memakai `TransientManager`; objek preview dibersihkan di satu tempat (`Dispose`).
- Keputusan ini ditinjau ulang bila test `RequiresAutoCAD` di atas gagal.
