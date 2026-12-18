# Core

## Tujuan
Logika murni proyek: registry tool, schema, validasi parameter, satuan dan CRS, toleransi, dan geometri. Modul ini bisa diuji di CI tanpa AutoCAD.

## API publik
Namespace `Aiutocad.Core.Tools` (kontrak tool; tidak mengeksekusi apa pun):
- `ToolCategory`: Query, Draw2d, Draw3d, Survey, Util.
- `ToolError(Path, Message, Expected?)`: error untuk model (bahasa Inggris, path JSON seperti `$.radius`).
- `IToolParameters`: `Validate()` untuk cek rentang/konsistensi setelah deserialisasi.
- `ToolDefinition`: nama, deskripsi, kategori, `Writes`, tipe parameter, dan JSON Schema (di-cache). Dibuat lewat `ToolDefinition.Create<TParams>(...)`; nama harus `^[a-z][a-z0-9_]{0,63}$`, kalau tidak `ArgumentException`.
- `ToolJson.Options`: satu-satunya `JsonSerializerOptions` (snake_case, enum string, properti tak dikenal ditolak, angka ketat, read-only).
- `ToolRegistry`: `Add`, `TryGet`, `All`, `InCategory`, `Parse(nama, argumen)`. Urutan = urutan penambahan. Dibangun sekali saat startup, tidak thread-safe.
- `ToolCall.Parse(def, argumen)` mengembalikan `ParseResult`: `Parameters` (record bertipe) atau `Errors` (tidak kosong).
- `ToolResult`: `Success`, `Failure`, `ToJson()` (isi pesan `role:"tool"` ke model).
- `ActionPlan(Tool, ObjectCount, Facts, Warnings)` dan `PlanItem(Key, Args)`: rencana aksi tool penulis yang ditampilkan ke pengguna sebelum dijalankan. `Key` adalah kunci resource Ui yang wajib berawalan `Plan` (`^Plan[A-Za-z0-9]+\z`); `Args` adalah string yang sudah diformat invarian oleh pembuatnya (Core tidak memuat teks UI). Tool kosong, `ObjectCount` negatif, atau kunci tidak sesuai melempar `ArgumentException` (kesalahan programmer). `ActionPlanKeys` menampung konstanta kunci (kini `FileName` = `PlanFileName`). Test Ui menolak kunci `"Plan..."` di kode Core yang tidak ada di resource, dan menghitungnya sebagai terpakai.
Namespace `Aiutocad.Core.Tools.Survey` (tool survei, plan v0.2 langkah 3; kategori `Survey`):
- `SurveyTools.All`: `create_tin_surface` (menulis), `get_surface_stats` (baca), `set_contour_interval` (menulis), `export_points_csv` (menulis berkas, bukan drawing; `Writes` false). Parameter: `CreateTinSurfaceParams(Name, PointGroup)`, `GetSurfaceStatsParams(Surface)`, `SetContourIntervalParams(Surface, Minor, Major, Units)` + `CanonicalUnits()`, `ExportPointsCsvParams(Path, Format, PointGroup?, Overwrite=false)`. Semuanya `IToolParameters`.
- Aturan validasi: nama (surface, point group) tidak kosong, maks 255 karakter, tanpa karakter kontrol atau salah satu dari `< > / \ " : ; ? * | , = ` ` (asumsi: aturan nama objek Civil 3D, satu tempat di `SurveyRules.NameError`). `Units` wajib dan lolos `Units.TryResolve(..., Quantity.Length)` (metrik saja). Minor > 0 dan terhingga, major > minor, major kelipatan bulat minor (k >= 2, rasio harus terhingga) dalam `Tolerance.Relative` (asumsi: menjaga kontur minor dan major tetap selaras di Civil 3D). `Path` mutlak (`Path.IsPathFullyQualified`), maks 200 karakter (sisakan ruang untuk berkas sementara), tanpa segmen `..`, ekstensi `.csv` atau `.txt`, tanpa karakter path terlarang; nama berkas tanpa karakter `Path.GetInvalidFileNameChars()` (menolak `:` sehingga alternate data stream ditolak), bukan nama perangkat Windows (CON, PRN, AUX, NUL, COM1-9, LPT1-9, dengan atau tanpa ekstensi), tidak berakhir spasi atau titik. `Format` harus nilai enum yang terdefinisi (JSON dengan angka sudah ditolak `ToolJson`).
- `SurveyRules`: `NameError`, `IsMultiple`, `ContourCountOk` (batas `MaxContours` = 5000 kontur: (Zmax - Zmin) / minor, supaya drawing tidak membeku; Zmax < Zmin atau hasil tak terhingga = false), `IntervalsMatch` (gaya lama dengan nama sama dipakai ulang hanya bila interval sama dalam `Tolerance.Relative`), `ContourStyleName` (`AIUTOCAD {surface} {minor}-{major} {units}`, angka invarian format "R"), `AreaSymbol` (mm2/cm2/m2/km2 hanya bila simbol panjang diketahui), `SurfaceKind` (TIN/grid/volume/other), `Resolve` (cocok tanpa peduli huruf besar-kecil, unik; gagal menyebut maks 20 nama yang ada), `NameTaken`, pembuat rencana (`CreateTinPlan`, `ContourPlan`, `OverwritePlan`) dan hasil (`StatsResult`, `ContourResult`, `ExportResult`). Nilai tak terhingga atau NaN di hasil menjadi JSON null (tidak pernah NaN/Infinity). `ContourPlan(..., reuse)`: bila gaya sudah ada, `ObjectCount` 1 dan ada peringatan `PlanStyleReused`. Satuan tidak pernah ditebak: `units` null dan `units_status` "unknown" bila INSUNITS bukan 4/5/6/7.
- `measure_area` (baca) dan `compute_volume` (menulis), ditambahkan ke `SurveyTools.All` (kini 6 tool). `MeasureAreaParams(Layer, ObjectType?)` (layer wajib, `ObjectType` opsional tidak kosong, maks 255) dan `ComputeVolumeParams(BaseSurface, ComparisonSurface, Name)` (nama valid; base dan comparison harus beda tanpa peduli huruf besar-kecil, error di `$.comparison_surface`). `SurveyRules.AreaResult(layer, objek, skippedOpen, skippedError, insunits)` (record `AreaObject(Handle, Type, Area, Perimeter?)`; daftar objek maks 50 (`MaxAreaObjectsListed`) sesuai urutan drawing, `truncated` + `total_objects`, total luas/keliling dijumlah apa adanya tanpa union, NaN/Infinity jadi null, nol objek = sukses dengan `note`), `VolumeResult`, `VolumePlan`, `VolumeSymbol` (`length + "3"`, null bila satuan tak dikenal), `PlanBox` + `NoOverlapError(base, box, comparison, box)` (null bila batas denah kedua surface berbagi luas lebih dari `Tolerance.Length` di X dan Y; selain itu pesan untuk model berisi batas keduanya, angka invariant culture).
- `ActionPlanKeys` kini juga: `VolumeBase`, `VolumeComparison`, `VolumeName`, `SurfaceName`, `PointGroup`, `ContourInterval`, `NewStyle`, `StyleUnchanged`, `PointCount`, `FileOverwrite`, `StyleReused`.
Namespace `Aiutocad.Core.Survey` (tambahan): `ExportFile.PathError`, `CheckTarget` (folder harus ada, berkas ada tanpa `overwrite` ditolak), `WriteAtomic(path, content, overwrite)` (tulis UTF-8 tanpa BOM ke berkas sementara di folder yang sama lalu `File.Move`; berkas sementara dihapus bila gagal; semua exception non-fatal, termasuk keamanan, jadi pesan dan tidak dilempar).
Namespace `Aiutocad.Core.AskUser` (tool `ask_user`, ADR-008; logika murni, tanpa UI):
- `Quantity`: Length, Elevation, Area, Volume, Angle, Dimensionless.
- `Units`: `TryParse`, `IsImperial`, `TryResolve`. Ejaan satuan metrik (mm, cm, m, km, m2, ha, km2, m3, l, deg, rad, grad) ke simbol kanonik; satuan imperial ditolak dengan pesan khusus. Belum ada faktor konversi. `LengthSymbolForInsunits(kode)`: kode INSUNITS 4/5/6/7 menjadi mm/cm/m/km, selain itu null (tanpa satuan, imperial, tak dikenal: pemanggil menolak, tidak menebak).
- `NumberText.TryParse`: angka ketikan; koma dan titik sama-sama desimal; ribuan, spasi, eksponen, NaN ditolak.
- `QuantityText.TryParse`: memecah "2,5 m" jadi angka + satuan dan menerapkan aturan satuan per `Quantity` (dipakai kotak angka di Host).
- `QuestionType`, `Question`, `AskUserParams` (`IToolParameters`, maks 4 pertanyaan), `AskUserTool.Definition` (kategori Util, `Writes` false).
- `Answer` (`ChoiceAnswer`, `MultiChoiceAnswer`, `NumberAnswer`, `TextAnswer`, `ConfirmAnswer`) dan `AskUserAnswers.Validate` / `ToResult` (hasil tool untuk model). Batal ditangani loop agen (`ToolOutcome.UserCancelled`), bukan Core.
Namespace `Aiutocad.Core.Geometry`:
- `Tolerance`: `Length` (1e-6 m), `Relative` (1e-6), `LengthEquals`, `RelativeEquals`. NaN tidak pernah sama.
Namespace `Aiutocad.Core.Survey` (logika murni titik survei):
- `PointCsv.Write(titik, format, pemisah)`: ekspor titik (`SurveyPoint`) yang sudah ada di drawing. Format `Pnezd` (P,N,E,Z,D) atau `Penzd` (P,E,N,Z,D); D opsional. Pemisah: koma, titik koma, atau tab; selain itu `ArgumentException`. Tidak ada impor/parser (keputusan pemilik 2026-12-17: plugin membantu drawing yang sudah ada).
- `Write`: satu baris per titik, akhir baris `\n`, tanpa judul. Angka invarian tanpa eksponen dan persis (dibaca balik menjadi double yang sama). Deskripsi yang berisi pemisah apa pun, kutip, atau spasi di tepi diberi kutip; \r dan \n di deskripsi diganti spasi. Deskripsi yang diawali `=`, `+`, `-`, `@`, atau tab diberi awalan `'` supaya spreadsheet tidak menjalankannya sebagai formula (injeksi formula CSV). Format tak dikenal melempar `ArgumentOutOfRangeException`.
Namespace `Aiutocad.Core.Tools.Query` (tool query read-only, ADR-004; logika murni tanpa Autodesk):
- `QueryTools`: `GetDrawingInfo`, `ListLayers`, `CountObjects`, `ListCivilObjects`, dan `All` (kategori Query, `Writes` false). Nama tool adalah kontrak publik.
- `NoParams` (tanpa parameter), `CountObjectsParams(Layer?, ObjectType?)`: filter cocok persis, tidak peka huruf besar/kecil; string kosong/spasi ditolak, maks 255 karakter.
- `QueryShaping`: `DescribeInsunits(kode)` (kode INSUNITS ke nama + simbol; kode tak dikenal = "Unknown", tidak ditebak), `ShapeLayers` (ringkas: `layers` berisi detail penuh hanya untuk layer non-default, yaitu mati/beku/terkunci/berisi objek, urut jumlah objek turun lalu nama, maks `MaxDetailedLayers` = 50; `default_layers_by_color` memetakan warna ke nama layer berstatus default (nyala, tidak beku, tidak terkunci, kosong), maks 200 nama; seluruh JSON dibatasi `MaxResultChars` = 6000 karakter (nama default dibuang dari belakang dulu, lalu layer detail); `total`, `truncated`, dan `not_listed` bila ada layer yang tidak tercantum), `CountObjects` (kelompok per tipe DXF dan per layer), serta `*Result` yang membentuk `ToolResult` snake_case. `ExtentsBox.TryCreate` mengembalikan null untuk extents kosong/tidak valid.

## Invariant
- Tidak ada referensi ke assembly Autodesk (dijaga oleh architecture test).
- Koordinat memakai `double`. Satuan dan CRS divalidasi di kode, tidak ditebak.
- Toleransi numerik dipusatkan di satu tempat di modul ini dan didokumentasikan. Float tidak dibandingkan dengan `==` atau epsilon ad hoc.
- Argumen dari model tidak pernah dieksekusi tanpa lolos parse + `Validate`.
- `ToolCall.Parse` tidak pernah melempar exception untuk input model; hasilnya selalu `Parameters` atau `Errors`.
- `ask_user`: besaran fisik wajib bersatuan eksplisit (tidak ditebak), tanpa dimensi tidak boleh bersatuan. Satuan metrik saja di v0.1; imperial lewat ADR nanti.
- Angka ketikan: koma dan titik sama-sama pemisah desimal ("1,234" = 1.234); pemisah ribuan ditolak.
- `ask_user` maksimal 4 pertanyaan per panggilan (schema dan validasi).
- `Min`/`Max` pertanyaan angka hanya untuk angka tanpa dimensi sampai konversi satuan ada.
- Hasil tool query: kunci snake_case; extents dan kode CRS bernilai `null` (bukan 0 atau string kosong) bila tidak tersedia. `coordinate_system_status` (`set`, `not_set`, `not_civil3d`, `unreadable`) menjelaskan alasannya, dan kode CRS hanya dikirim bila statusnya `set`. `extents_skipped_objects` menghitung objek yang kotak batasnya tidak terbaca (tidak termasuk extents).
- Setiap daftar dalam hasil tool query dibatasi 200 item (`MaxItems`; `list_layers` memakai 50 layer detail + 200 nama default, `measure_area` 50 objek) dengan jumlah total dan penanda `truncated`, supaya satu jawaban tidak memenuhi konteks model. `count_objects` menyimpan 200 layer dengan objek terbanyak.
- Toleransi (disetujui pemilik 2026-12-17): `Tolerance.Length` = 1e-6 m (0,001 mm), jauh di bawah presisi survei (mm) dan jauh di atas galat pembulatan double untuk koordinat sampai 1e7 m (sekitar 2e-9 m). `Tolerance.Relative` = 1e-6 untuk luas dan volume yang besarnya sangat bervariasi.
- Logika geometri baru punya property-based test.

## Non-goals
- Memanggil API AutoCAD/Civil 3D atau menyentuh UI.
- Berbicara dengan LLM.
