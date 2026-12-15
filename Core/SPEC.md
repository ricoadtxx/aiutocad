# Core

## Tujuan
Logika murni proyek: registry tool, schema, validasi parameter, satuan dan CRS, toleransi, dan geometri. Modul ini bisa diuji di CI tanpa AutoCAD.

## API publik
Belum ada.

## Invariant
- Tidak ada referensi ke assembly Autodesk (dijaga oleh architecture test).
- Koordinat memakai `double`. Satuan dan CRS divalidasi di kode, tidak ditebak.
- Toleransi numerik dipusatkan di satu tempat di modul ini dan didokumentasikan. Float tidak dibandingkan dengan `==` atau epsilon ad hoc.
- Logika geometri baru punya property-based test.

## Non-goals
- Memanggil API AutoCAD/Civil 3D atau menyentuh UI.
- Berbicara dengan LLM.
