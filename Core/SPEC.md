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
- `PointCsv.Parse(teks, format, pemisah?)` dan `PointCsv.Write(titik, format, pemisah)`. Format `Pnezd` (P,N,E,Z,D) atau `Penzd` (P,E,N,Z,D); D opsional. Pemisah: koma, titik koma, atau tab; null = otomatis dari baris data pertama (tab, lalu titik koma, lalu koma). Pemisah eksplisit selain itu melempar `ArgumentException`.
- Aturan baca: baris kosong dan baris berawalan `#` dilewati. Nomor titik bilangan bulat 1..4294967295. N/E/Z lewat `NumberText` (koma desimal boleh bila pemisah bukan koma). Kutip ganda minimal (`""` = satu kutip, tidak lintas baris). Hanya baris data pertama boleh judul kolom (dilewati). Nomor ganda: yang pertama dipakai, sisanya ditolak.
- Hasil `PointCsvResult`: `Points` (`SurveyPoint`), `Rejected` (`RejectedLine`: nomor baris mulai 1 + alasan bahasa Inggris), `Delimiter`, `HeaderSkipped`. File tidak membawa satuan; pemanggil yang memastikan satuan.
- `Write`: satu baris per titik, akhir baris `\n`, tanpa judul. Angka bisa dibaca balik persis oleh `Parse`. Deskripsi yang berisi pemisah, kutip, atau spasi di tepi diberi kutip; \r dan \n di deskripsi diganti spasi.
Namespace `Aiutocad.Core.Tools.Query` (tool query read-only, ADR-004; logika murni tanpa Autodesk):
- `QueryTools`: `GetDrawingInfo`, `ListLayers`, `CountObjects`, `ListCivilObjects`, dan `All` (kategori Query, `Writes` false). Nama tool adalah kontrak publik.
- `NoParams` (tanpa parameter), `CountObjectsParams(Layer?, ObjectType?)`: filter cocok persis, tidak peka huruf besar/kecil; string kosong/spasi ditolak, maks 255 karakter.
- `QueryShaping`: `DescribeInsunits(kode)` (kode INSUNITS ke nama + simbol; kode tak dikenal = "Unknown", tidak ditebak), `ShapeLayers` (urut nama ordinal-ignore-case, maks 200, `total` dan `truncated`), `CountObjects` (kelompok per tipe DXF dan per layer), serta `*Result` yang membentuk `ToolResult` snake_case. `ExtentsBox.TryCreate` mengembalikan null untuk extents kosong/tidak valid.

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
- Setiap daftar dalam hasil tool query dibatasi 200 item (`MaxLayers`, `MaxItems`) dengan jumlah total dan penanda `truncated`, supaya satu jawaban tidak memenuhi konteks model. `count_objects` menyimpan 200 layer dengan objek terbanyak.
- Toleransi (disetujui pemilik 2026-12-17): `Tolerance.Length` = 1e-6 m (0,001 mm), jauh di bawah presisi survei (mm) dan jauh di atas galat pembulatan double untuk koordinat sampai 1e7 m (sekitar 2e-9 m). `Tolerance.Relative` = 1e-6 untuk luas dan volume yang besarnya sangat bervariasi.
- `PointCsv.Parse` tidak pernah melempar exception untuk teks apa pun dan tidak pernah menghasilkan NaN atau Infinity.
- Logika geometri baru punya property-based test.

## Non-goals
- Memanggil API AutoCAD/Civil 3D atau menyentuh UI.
- Berbicara dengan LLM.
