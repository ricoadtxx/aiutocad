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

Namespace `Aiutocad.Tools.Survey`: `SurveyRunner` (static), tool survei (kelas terpisah dari query supaya tipe Civil 3D tetap terisolasi):
- `GetSurfaceStats(p)`: read-only. Surface dicari tanpa peduli huruf besar-kecil (ambigu = error); hanya TIN dan grid (tipe lain ditolak dengan pesan). Hasil: nama, tipe, jumlah titik, elevasi min/maks/rata-rata, luas 2D/3D, jumlah segitiga (TIN saja), satuan drawing atau `units_status` "unknown".
- `PrepareCreateTin(p)`, `PrepareSetContour(p)`: read-only, tanpa lock. Mengembalikan `PreparedWrite` (kegagalan untuk model, atau `ActionPlan` + dokumen + `body` untuk `WriteExecutor`). `body` memeriksa ulang keadaan di dalam transaksi.
  - `create_tin_surface`: nama surface harus belum ada, point group harus ada dan berisi minimal 3 titik. Eksekusi: `TinSurface.Create`, `PointGroupsDefinition.AddPointGroup`, `Rebuild`, lalu statistik yang sama dengan `get_surface_stats`.
  - `set_contour_interval`: satuan drawing harus diketahui dan sama dengan `units` (tanpa konversi; beda = gagal dengan saran bertanya ke pengguna); jumlah kontur maks 5000. Gaya surface dipakai bersama, jadi gaya lama TIDAK diubah: gaya baru dibuat dengan `StyleBase.CopyAsSibling` (nama `AIUTOCAD {surface} {minor}-{major} {units}`). Bila gaya bernama itu sudah ada, ia tidak pernah diedit: bila intervalnya sama (`Tolerance.Relative`) hanya dipasang ke surface (rencana memuat peringatan `PlanStyleReused`), bila beda = gagal dengan saran mengganti nama atau menghapusnya. Semua pemeriksaan prepare (satuan drawing, batas kontur, gaya) diulang di dalam transaksi, interval minor/major diisi, kontur minor dan major plan dibuat terlihat, lalu gaya itu dipasang ke surface.
- `PrepareExport(p)`: read-only. Folder harus ada; berkas ada tanpa `overwrite` = gagal. Titik: semua `CogoPoints`, atau titik milik point group (`PointGroup.GetPointNumbers` + `CogoPointCollection.GetPointByPointNumber`). `PreparedExport.ConfirmPlan` hanya ada bila berkas lama akan ditimpa (kartu konfirmasi dulu); `Write` menulis atomik lewat `ExportFile.WriteAtomic` dengan flag timpa HASIL prepare (bukan `overwrite` dari model), jadi berkas yang muncul setelah preview tidak pernah ditimpa diam-diam, dan tidak pernah melempar, tanpa `DocumentLock` karena drawing tidak berubah.
- Dokumen Civil 3D diambil lewat `CivilDocument.GetCivilDocument(doc.Database)` dari dokumen yang direncanakan, bukan `CivilApplication.ActiveDocument` (terbukti lewat uji manual 2026-12-17).
- API Civil 3D yang terbukti di spike: `TinSurface.Create`, `AddPointGroup`, `Rebuild`, `GetGeneralProperties`, `GetTerrainProperties`, `GetTinProperties`, `ContourStyle.Minor/MajorContourInterval`, `GetDisplayStylePlan(...).Visible`. Terbukti lewat checklist manual Host langkah 32-45 (pemilik, Civil 3D 2025, 2026-12-17): `StyleBase.CopyAsSibling` (pada gaya yang dibuka ForRead), `Surface.StyleId` setter, `PointGroup.GetPointNumbers`, `CogoPointCollection.GetPointByPointNumber`, `CivilDocument.Styles.SurfaceStyles`. Terkompilasi tetapi belum dijalankan: `GridSurface.GetTerrainProperties` (checklist hanya memakai TIN surface).

## Invariant
- Setiap tool memvalidasi parameter terhadap schema dan batas wajar sebelum eksekusi, dan mengembalikan hasil terstruktur serta pesan error yang bisa dipahami model.
- Tool read-only tidak perlu konfirmasi, tidak mengambil `DocumentLock` (keputusan pemilik 2026-12-16, sesuai AGENTS §6, meski panduan umum Autodesk untuk UI modeless menyarankan lock juga saat membaca), hanya membuka objek `OpenMode.ForRead`, dan tidak pernah melempar exception ke loop agen (semua kegagalan jadi `ToolResult.Failure`).
- Tipe Civil 3D (`Aecc*`) hanya dipakai di metode terpisah bertanda `NoInlining`, dengan `FileNotFoundException`/`FileLoadException`/`TypeLoadException` ditangkap di pemanggil, supaya AutoCAD biasa tidak crash.
- Tool penulis: berjalan di `WriteExecutor` (Host) di main thread dengan `DocumentLock`, dalam satu transaksi (undo satu langkah), dengan preview dan konfirmasi pengguna lebih dulu.
- Tidak ada DLL Autodesk di repo atau di output build.

## Non-goals
- UI dan PaletteSet (ada di `Host`).
- Memanggil LLM.
