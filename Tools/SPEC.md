# Tools

## Tujuan
Implementasi tool yang memanggil API AutoCAD dan Civil 3D (query, gambar 2D/3D, survei, util termasuk `ask_user`). Assembly Autodesk dirujuk dari folder instalasi lewat `AutodeskRefDir` dengan Copy Local = No (ADR-009).

## API publik
Belum ada.

## Invariant
- Setiap tool memvalidasi parameter terhadap schema dan batas wajar sebelum eksekusi, dan mengembalikan hasil terstruktur serta pesan error yang bisa dipahami model.
- Tool read-only tidak perlu konfirmasi.
- Tool penulis: berjalan di main thread dengan `DocumentLock`, dalam satu transaksi (undo satu langkah), dengan preview dan konfirmasi pengguna lebih dulu.
- Tidak ada DLL Autodesk di repo atau di output build.

## Non-goals
- UI dan PaletteSet (ada di `Host`).
- Memanggil LLM.
