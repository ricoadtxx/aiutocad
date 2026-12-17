# Spike: API survei Civil 3D 2025 (rencana v0.2 langkah 0)

Tanggal: 2026-12-17. Branch: `spike/civil3d-survei` (tidak di-merge; hanya laporan ini yang masuk `main`).
Tujuan: membuktikan di Civil 3D 2025 API yang dipakai tool survei v0.2, sebelum kode produk ditulis.

## Sudah terbukti saat kompilasi
Spike dikompilasi terhadap `AeccDbMgd.dll` Civil 3D 2025 lokal (13.7). Anggota berikut ada dengan signature yang dipakai:
- `CogoPointCollection.Add(Point3dCollection, bool)` mengembalikan `ObjectIdCollection`; `Add(Point3d, string, bool)`; `SetPointNumber(ObjectId, uint)`; `Count` bertipe `uint`.
- `CogoPoint.PointNumber`, `Easting`, `Northing`, `Elevation`, `RawDescription`.
- `PointGroupCollection.Add(string)`, `Contains`, indexer nama; `PointGroup.SetQuery(StandardPointGroupQuery)`, `Update()`, `PointsCount`.
- `TinSurface.Create(Database, string)`, `PointGroupsDefinition.AddPointGroup`, `AddVertices(Point3dCollection)`, `Rebuild()`, `GetGeneralProperties()`, `GetTerrainProperties()`, `GetTinProperties()`.
- `SurfaceStyle.ContourStyle.MinorContourInterval` dan `MajorContourInterval` (bisa ditulis), `GetDisplayStylePlan(SurfaceDisplayStyleType)`.
- `TinVolumeSurface.Create(string, ObjectId, ObjectId)`, `GetVolumeProperties()` dengan `UnadjustedCutVolume`, `UnadjustedFillVolume`, `UnadjustedNetVolume`.
- `PointFileFormatCollection.GetPointFileFormats(Database)` bisa di-enumerate sebagai `PointFileFormat` (format impor bawaan Civil 3D).

Kompilasi tidak membuktikan perilaku. Itu diuji di bawah.

## Persiapan
1. DLL sudah dibangun: `C:\Users\User\AppData\Local\Temp\claude\s\428294785728\scratchpad\survspike\AiutocadSurveySpike.dll`. Bangun ulang bila perlu: `dotnet build spike/SurveySpike.csproj -c Release -o <folder scratchpad>`.
2. Buka Civil 3D 2025 dengan drawing **baru** dari template metrik (satuan meter), bukan drawing kerja.
3. `NETLOAD`, pilih DLL di atas.
4. Setiap perintah menulis baris `[AIUS]` di command line dan ke file log `%TEMP%\aiutocad-survei-spike.log`. Kirim isi file log itu setelah uji.

## Checklist uji
Jalankan berurutan di drawing yang sama.

| # | Perintah | Yang diamati | Pertanyaan yang dijawab |
|---|---|---|---|
| 1 | `AIUS_POINTS` | 9 titik bernomor 9001–9009 dan point group `AIUS_PG` berisi 9 titik; waktu di log | Tambah titik massal, nomor, deskripsi, point group dalam satu transaksi |
| 2 | Ketik `U` sekali | Apakah 9 titik **dan** point group hilang bersama? | Undo satu langkah untuk COGO point |
| 3 | `REDO`, lalu `AIUS_ABORT` | Jumlah titik setelah `Abort` sama dengan sebelumnya? | Apakah COGO point ikut transaksi yang dibatalkan |
| 4 | `AIUS_SURF` | Statistik di log dibandingkan nilai harapan yang dicetak | TIN surface dari point group dan statistik surface |
| 5 | `AIUS_CONTOUR` | Interval lama dan baru, jumlah surface pemakai gaya; kontur tampak di drawing? | Interval kontur lewat gaya surface (dipakai bersama) |
| 6 | `AIUS_VOL` | cut/fill/net dibandingkan 0/200/200 | Volume dua surface |
| 7 | Ketik `U` sekali | Apakah ketiga surface volume (`AIUS_BASE`, `AIUS_COMP`, `AIUS_VOL`) hilang bersama? | Undo satu langkah untuk surface |
| 8 | `AIUS_EXPORT` | Daftar titik dan nama format file titik bawaan | Membaca titik untuk ekspor; format bawaan apa saja yang ada |

## Hasil
Diisi setelah uji.

| # | Hasil | Catatan |
|---|---|---|
| 1 | | |
| 2 | | |
| 3 | | |
| 4 | | |
| 5 | | |
| 6 | | |
| 7 | | |
| 8 | | |

## Kesimpulan untuk rencana v0.2
Diisi setelah uji.
