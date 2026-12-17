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
Diuji pemilik 2026-12-17 di Civil 3D 2025, drawing baru bersatuan meter (`INSUNITS=Meters`).

| # | Hasil | Catatan |
|---|---|---|
| 1 | Lulus | 9 titik, nomor 9001–9009, deskripsi `AIUS`, point group 9 titik. 517 ms pada run pertama (JIT), 70 ms pada run berikutnya. |
| 2 | Lulus | Satu `U` menghapus 9 titik dan point group (pemilik). Run ulang dengan nomor yang sama berhasil dan jumlah titik tetap 9, jadi tidak ada sisa. |
| 3 | Lulus | Jumlah titik 9, menjadi 10 di dalam transaksi, kembali 9 setelah `Abort`. COGO point ikut transaksi. |
| 4 | Lulus | Persis nilai harapan: 9 titik, 8 segitiga, Z min/maks/rata-rata 100/102/101, luas 2D 400, luas 3D 401,995. |
| 5 | Lulus | Interval 5/25 menjadi 0,5/2,5 dan kontur tampak (pemilik). Gaya yang diubah bernama `Contours 5m and 25m (Background)`. |
| 6 | Lulus | cut 0, fill 200, net 200 (persis). |
| 7 | Lulus | Satu `U` menghapus `AIUS_BASE`, `AIUS_COMP`, dan `AIUS_VOL` bersama (pemilik). |
| 8 | Lulus | Titik terbaca kembali utuh. Ada 23 format file titik bawaan, termasuk `PENZD (comma delimited)` dan `PENZ (comma delimited)`. |

## Kesimpulan untuk rencana v0.2
- Semua API yang direncanakan bekerja di Civil 3D 2025. Surface, statistik, dan volume memakai API Civil 3D, tidak dihitung sendiri.
- COGO point, point group, dan surface ikut transaksi AutoCAD: batal transaksi tidak meninggalkan objek, dan satu transaksi menjadi satu langkah undo. Pola executor tulis (`DocumentLock` + satu transaksi) cukup untuk tool survei.
- Impor titik: tetap memakai parser `Core` sendiri, karena preview, laporan baris yang ditolak, dan validasi satuan dibutuhkan sebelum menulis. Penulisan memakai `CogoPoints.Add(Point3dCollection, false)` lalu `SetPointNumber`. Impor bawaan Civil 3D (format `PENZD`) tidak dipakai karena tidak memberi preview dan laporan baris.
- Nomor titik ganda: `SetPointNumber` ke nomor yang sudah ada perlu ditangani. Tool impor memeriksa nomor yang sudah ada di drawing lebih dulu dan menampilkannya di kartu konfirmasi (perilaku persisnya diusulkan di langkah 3).
- Interval kontur ada di gaya surface yang dipakai bersama, dan nama gaya bawaan memuat intervalnya. Mengubah gaya bawaan membuat namanya menyesatkan dan mengubah surface lain. Usulan untuk v0.2.1: `set_contour_interval` membuat gaya baru (salinan) untuk surface itu, bukan mengubah gaya yang ada. Butuh persetujuan pemilik saat schema v0.2.1 diajukan.
- Volume membutuhkan objek `TinVolumeSurface` baru di drawing (dua surface lain dalam uji ini hanya data uji), jadi `compute_volume` tetap tool penulis.
