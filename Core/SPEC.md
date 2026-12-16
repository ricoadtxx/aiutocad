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
Namespace `Aiutocad.Core.AskUser` (tool `ask_user`, ADR-008; logika murni, tanpa UI):
- `Quantity`: Length, Elevation, Area, Volume, Angle, Dimensionless.
- `Units`: `TryParse`, `IsImperial`, `TryResolve`. Ejaan satuan metrik (mm, cm, m, km, m2, ha, km2, m3, l, deg, rad, grad) ke simbol kanonik; satuan imperial ditolak dengan pesan khusus. Belum ada faktor konversi.
- `NumberText.TryParse`: angka ketikan; koma dan titik sama-sama desimal; ribuan, spasi, eksponen, NaN ditolak.
- `QuantityText.TryParse`: memecah "2,5 m" jadi angka + satuan dan menerapkan aturan satuan per `Quantity` (dipakai kotak angka di Host).
- `QuestionType`, `Question`, `AskUserParams` (`IToolParameters`, maks 4 pertanyaan), `AskUserTool.Definition` (kategori Util, `Writes` false).
- `Answer` (`ChoiceAnswer`, `MultiChoiceAnswer`, `NumberAnswer`, `TextAnswer`, `ConfirmAnswer`) dan `AskUserAnswers.Validate` / `ToResult` (hasil tool untuk model). Batal ditangani loop agen (`ToolOutcome.UserCancelled`), bukan Core.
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
- Logika geometri baru punya property-based test.

## Non-goals
- Memanggil API AutoCAD/Civil 3D atau menyentuh UI.
- Berbicara dengan LLM.
