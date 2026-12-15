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

## Invariant
- Tidak ada referensi ke assembly Autodesk (dijaga oleh architecture test).
- Koordinat memakai `double`. Satuan dan CRS divalidasi di kode, tidak ditebak.
- Toleransi numerik dipusatkan di satu tempat di modul ini dan didokumentasikan. Float tidak dibandingkan dengan `==` atau epsilon ad hoc.
- Argumen dari model tidak pernah dieksekusi tanpa lolos parse + `Validate`.
- `ToolCall.Parse` tidak pernah melempar exception untuk input model; hasilnya selalu `Parameters` atau `Errors`.
- Logika geometri baru punya property-based test.

## Non-goals
- Memanggil API AutoCAD/Civil 3D atau menyentuh UI.
- Berbicara dengan LLM.
