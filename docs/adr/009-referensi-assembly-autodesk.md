# ADR-009: Referensi assembly Autodesk di build dan CI

- Status: Diusulkan
- Tanggal: 2026-12-15
- Pemutus: pemilik proyek
- Riset terkait: `docs/research/autodesk-assemblies-dan-lisensi-sdk.md`

## Konteks
`Tools` dan `Host` butuh assembly Autodesk. DLL itu tidak boleh masuk repo (AGENTS.md §1, §15). Fakta dari riset:
- Panduan developer Civil 3D 2025 menyuruh merujuk `AcDbMgd`, `AcMgd`, `AcCoreMgd`, `AecBaseMgd`, `AeccDbMgd` dari folder instalasi Civil 3D, dengan Copy Local = False.
- Autodesk menerbitkan paket NuGet resmi `AutoCAD.NET` (lisensi ObjectARX), tetapi tidak ada paket resmi untuk Civil 3D.
- Di mesin pemilik: `AcCoreMgd`, `AcDbMgd`, `AcMgd` ada di `C:\Program Files\Autodesk\AutoCAD 2025\`; `AeccDbMgd` di subfolder `C3D\`; `AecBaseMgd` di subfolder `ACA\` (8.7.86.0) dan di folder Civil 3D Object Enabler (8.7.49.0). Salinan mana yang dimuat Civil 3D belum diketahui.
- ObjectARX SDK tidak terpasang di mesin pemilik.
- Menurut tabel Autodesk, AutoCAD 2026 menerima plugin yang dibangun dengan SDK 2025.

## Pilihan
1. **Folder instalasi lewat satu properti `AutodeskRefDir`.** `<Reference>` dengan `HintPath` dan `<Private>false</Private>`.
2. **NuGet resmi `AutoCAD.NET` untuk bagian AutoCAD + folder instalasi untuk Civil 3D.** Dua sumber referensi; menambah dependensi.
3. **Folder `inc` ObjectARX SDK.** SDK belum terpasang dan tetap tidak memuat DLL Civil 3D.

## Keputusan
Keputusan pemilik yang sudah ada (2026-12-15): **pilihan 1**, tanpa NuGet, karena Civil 3D tidak punya paket resmi dan satu sumber referensi lebih sederhana.

Usulan rincian:
- `Directory.Build.props` di repo mendefinisikan `AutodeskRefDir` kosong secara default dan mengimpor berkas lokal opsional `Directory.Build.local.props` (masuk `.gitignore`) yang berisi path mesin. Nilai dari variabel lingkungan `AUTODESK_REF_DIR` juga diterima.
- Folder yang dipakai: `$(AutodeskRefDir)` untuk `AcCoreMgd`, `AcDbMgd`, `AcMgd`; `$(AutodeskRefDir)\C3D` untuk `AeccDbMgd`; folder `AecBaseMgd` ditetapkan setelah spike mencetak `Assembly.Location` di Civil 3D.
- Semua referensi Autodesk memakai `<Private>false</Private>`, sehingga DLL tidak tersalin ke output maupun bundle. Test build memeriksa bahwa folder output tidak berisi DLL Autodesk.
- Bila `AutodeskRefDir` kosong, `Tools` dan `Host` tidak dibangun (dikecualikan dari solution build). `Core`, `Llm`, dan test-nya tetap jalan di runner GitHub biasa.
- Build dilakukan terhadap instalasi 2025; hasilnya diuji juga di 2026.
- AGENTS.md §3 masih menyebut folder `inc` ObjectARX SDK sebagai alternatif. Bahwa folder itu memuat assembly terkelola ini masih asumsi (SDK belum diperiksa), dan folder itu tetap tidak memuat DLL Civil 3D. Usulan: hapus opsi itu dari AGENTS.md supaya hanya ada satu sumber.

Pertanyaan terbuka untuk pemilik: setuju opsi folder `inc` SDK dihapus dari AGENTS.md §3?

## Konsekuensi
- CI di GitHub hanya membangun dan menguji `Core` dan `Llm`. Build `Tools`/`Host` di CI butuh runner self-hosted dengan Civil 3D, dan itu keputusan terpisah.
- Kontributor tanpa Civil 3D tetap bisa bekerja di `Core`, `Llm`, dan `Bench`.
