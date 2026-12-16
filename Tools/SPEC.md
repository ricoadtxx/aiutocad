# Tools

## Tujuan
Implementasi tool yang memanggil API AutoCAD dan Civil 3D (query, gambar 2D/3D, survei, util termasuk `ask_user`). Assembly Autodesk dirujuk dari folder instalasi lewat `AutodeskRefDir` dengan Copy Local = No (ADR-009).

## API publik
Namespace `Aiutocad.Tools.Query`: `QueryRunner` (static) membaca drawing aktif untuk empat tool query dan mengembalikan `ToolResult`:
- `GetDrawingInfo()`: nama file, `Insunits`, extents model space (gabungan `GeometricExtents` entity, null bila kosong; objek yang kotak batasnya gagal dibaca dihitung terpisah), jumlah objek, status dan kode CRS Civil 3D (status `not_civil3d`, `not_set`, `unreadable`, atau `set` beserta kodenya).
- `ListLayers()`: nama, warna (indeks ACI atau "r,g,b"), on/frozen/locked, jumlah objek model space.
- `CountObjects(CountObjectsParams)`: hitung model space per tipe DXF dan layer.
- `ListCivilObjects()`: surface (nama, tipe), alignment, point group (nama, jumlah titik); tiap daftar maks 200 dengan total. Gagal dengan pesan jelas bila Civil 3D tidak ada.
Dipanggil dari main thread (oleh `HostToolExecutor`).

## Invariant
- Setiap tool memvalidasi parameter terhadap schema dan batas wajar sebelum eksekusi, dan mengembalikan hasil terstruktur serta pesan error yang bisa dipahami model.
- Tool read-only tidak perlu konfirmasi, tidak mengambil `DocumentLock` (keputusan pemilik 2026-12-16, sesuai AGENTS §6, meski panduan umum Autodesk untuk UI modeless menyarankan lock juga saat membaca), hanya membuka objek `OpenMode.ForRead`, dan tidak pernah melempar exception ke loop agen (semua kegagalan jadi `ToolResult.Failure`).
- Tipe Civil 3D (`Aecc*`) hanya dipakai di metode terpisah bertanda `NoInlining`, dengan `FileNotFoundException`/`FileLoadException`/`TypeLoadException` ditangkap di pemanggil, supaya AutoCAD biasa tidak crash.
- Tool penulis: berjalan di main thread dengan `DocumentLock`, dalam satu transaksi (undo satu langkah), dengan preview dan konfirmasi pengguna lebih dulu.
- Tidak ada DLL Autodesk di repo atau di output build.

## Non-goals
- UI dan PaletteSet (ada di `Host`).
- Memanggil LLM.
