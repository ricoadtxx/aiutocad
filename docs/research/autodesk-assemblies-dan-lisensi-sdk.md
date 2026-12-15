# Riset Tahap 0: Assembly Autodesk, Lisensi SDK, dan Lisensi AGPL

Tanggal: 2026-12-15. Bahan untuk ADR-005 (lisensi) dan ADR-009 (cara merujuk assembly Autodesk). Ini bukan nasihat hukum, hanya fakta dan sumber. Klaim tanpa sumber ditandai "asumsi".

## Pertanyaan

1. Assembly terkelola apa yang dibutuhkan plugin AutoCAD dan Civil 3D (COGO point, TIN surface, alignment, profile), di mana letaknya (ObjectARX SDK `inc` atau folder instalasi), dan adakah paket referensi resmi dari Autodesk?
2. Apa yang ada di mesin ini (inspeksi read-only), termasuk soal `AecBaseMgd.dll` yang tampak hanya di folder Object Enabler?
3. Pengaturan csproj yang disarankan (Copy Local = No, `ExcludeAssets=runtime`), dan apakah ada paket NuGet resmi Autodesk untuk AutoCAD 2025+?
4. Isi lisensi ObjectARX SDK: gratis atau tidak, redistribusi, proyek open source, CI/build server, penyalinan SDK.
5. AGPL/GPL dan penautan ke API proprietary: pengecualian "System Libraries", AGPL pasal 7, dan preseden nyata.
6. Pedoman merek dagang Autodesk untuk aplikasi pihak ketiga (nama `AIUTOCAD` mengandung "AUTOCAD").

## Temuan

### 1. Assembly yang dibutuhkan dan lokasinya

1.1 Panduan developer Civil 3D 2025 menyuruh menambah referensi dari direktori instalasi Civil 3D ke lima DLL dasar: `AcDbMgd.dll`, `AcMgd.dll`, `AcCoreMgd.dll`, `AecBaseMgd.dll`, `AeccDbMgd.dll`, dengan target .NET 8.0. Panduan menyebut assembly bisa memakai kelas dari library lain juga. Sumber: https://help.autodesk.com/cloudhelp/2025/ENU/Civil3D-DevGuide/files/GUID-267E68C8-AD2D-4F7F-87DF-831018D56CDB.htm
1.2 Jadi Autodesk sendiri menunjuk folder instalasi Civil 3D sebagai sumber referensi Civil 3D. Saya tidak menemukan SDK atau paket referensi resmi Civil 3D terpisah (lihat 3.3). Pencarian "Civil 3D NuGet" hanya menemukan paket pihak ketiga.
1.3 Autodesk menyebut Civil 3D engine di Design Automation mendukung referensi `AeccDbMgd` dan `AecBaseMgd` di samping `AcCoreMgd` dan `AcDbMgd`. Sumber: https://aps.autodesk.com/node/1697
1.4 Untuk AutoCAD, ObjectARX SDK dan folder instalasi sama-sama bisa jadi sumber `AcCoreMgd`/`AcDbMgd`/`AcMgd`. Saya tidak memeriksa isi folder `inc` SDK karena SDK tidak ada di mesin ini (lihat bagian inspeksi). Klaim "SDK `inc` memuat DLL terkelola" dari AGENTS.md tetap asumsi sampai SDK diunduh dan dicek.
1.5 Letak COGO point, TIN surface, alignment, profile: asumsi bahwa semuanya ada di `AeccDbMgd` (namespace `Autodesk.Civil.DatabaseServices`) dan `AecBaseMgd` untuk basis. Tidak ada sumber yang saya buka untuk pemetaan tipe per assembly. Verifikasi dengan membuat proyek uji kecil. `AeccLandMgd` tidak ada di instalasi 2025 ini dan tidak disebut di dokumen mana pun yang saya temukan.
1.6 Assembly UI Civil 3D (`AeccUiMgd`) dan `AeccCogoMgd` ada di folder `C3D` (lihat tabel). Perlu tidaknya untuk fitur kita: asumsi, tentukan saat tool disusun.

### 2. Inspeksi mesin lokal

Lihat tabel di bagian berikutnya. Ringkasan:
- Instalasi Civil 3D 2025 menaruh DLL Civil 3D di dalam `AutoCAD 2025\C3D\` (versi 13.7.1542.0). Folder `AutoCAD 2025\` berisi `acad.exe`, `accoremgd.dll`, `acdbmgd.dll`, `acmgd.dll` (versi 25.0.189.0.0).
- `AecBaseMgd.dll` ada di dua tempat: `AutoCAD 2025\ACA\` (8.7.86.0) dan `Civil 3D 2025 Object Enabler\` (8.7.49.0). Tidak ada di `AutoCAD 2025\C3D\` maupun di folder utama.
- Salinan mana yang dimuat Civil 3D saat runtime: belum bisa ditentukan dari dokumentasi yang saya temukan (asumsi). Petunjuk tidak langsung: salinan ACA lebih baru (8.7.86 vs 8.7.49) dan versi Aecc di folder C3D (13.7.1542) lebih baru dari Object Enabler (13.7.145), sehingga salinan instalasi penuh tampak yang dipakai produk. Ini inferensi dari nomor versi saja. Cara memastikan (belum dilakukan, butuh menjalankan Civil 3D): `netload` plugin uji lalu cetak `typeof(Autodesk.AutoCAD.DatabaseServices.AecBase...).Assembly.Location`, atau lihat daftar modul proses `acad.exe`.
- Folder Object Enabler adalah untuk membuka DWG berisi objek Civil 3D di AutoCAD biasa, bukan sumber referensi build. Itu pemahaman umum, tidak saya verifikasi dengan sumber (asumsi).
- Folder SDK ObjectARX tidak ditemukan di C:, D:, F: (pencarian nama folder `*ObjectARX*`).

### 3. Pengaturan csproj dan paket NuGet resmi

3.1 Panduan Civil 3D 2025 menyuruh Copy Local = False pada lima DLL di atas "untuk debugging dan menghemat disk". Sumber: URL di 1.1. Panduan interop COM 2023 menyarankan sebaliknya, tetapi khusus untuk DLL interop COM, dan itu bukan jalur kita: https://help.autodesk.com/cloudhelp/2023/ENU/Civil3D-DevGuide/files/GUID-DD447A5A-DF8B-4905-8BFC-4CBFA1C7C121.htm
3.2 Untuk referensi file (`<Reference Include=... HintPath=...>`) di SDK-style csproj, padanan Copy Local = No adalah `<Private>false</Private>`. Ini pengetahuan umum MSBuild yang tidak saya verifikasi lewat sumber di sesi ini (asumsi).
3.3 FAKTA PENTING: Autodesk sendiri menerbitkan paket NuGet untuk AutoCAD. Dari nuspec yang diunduh dari API nuget.org (https://api.nuget.org/v3-flatcontainer/autocad.net/index.json), paket `AutoCAD.NET`, `AutoCAD.NET.Core`, dan `AutoCAD.NET.Model` memiliki `<owners>Autodesk, Inc.</owners>` dan `<authors>AutoCAD Team</authors>`. Halaman paket: https://www.nuget.org/packages/AutoCAD.NET dan https://www.nuget.org/packages/AutoCAD.NET.Core
   - Versi 25.0.0 = "AutoCAD 2025", target net8.0. Versi 25.0.1/25.0.2 lanjutan 2025. Versi 25.1.0 = "AutoCAD 2026", target net8.0. Versi 25.1.1 dan 26.0.0 (AutoCAD 2027) menargetkan net10.0 menurut nuspec/halaman NuGet. Jadi untuk net8.0 hanya sampai 25.1.0 (asumsi dari nuspec 25.1.0 dan 25.1.1 yang saya baca; 25.0.1, 25.0.2 tidak saya buka).
   - Isi 25.0.0 (saya unduh dan lihat isi zip, tidak dipasang): `AutoCAD.NET.Model` = `AcDbMgd.dll`, `acdbmgdbrep.dll`; `AutoCAD.NET.Core` = `AcCoreMgd.dll`; `AutoCAD.NET` = `AcMgd.dll`, `AcCui`, `AcDx`, `AcMr`, `AcSeamless`, `AcTcMgd`, `AcWindows`, `AdUIMgd`, `AdUiPalettes`, `AdWindows`. Semua di `lib/net8.0/` beserta XML dokumentasi.
   - Lisensi paket: file `LICENSE.txt` di dalam paket, yaitu teks perjanjian ObjectARX (lihat 4.1), bukan lisensi open source. Paket ditandatangani (`.signature.p7s`).
   - Skrip `install.ps1` di paket (untuk packages.config) menyetel `CopyLocal = false` pada referensi `accoremgd`. Untuk PackageReference gaya SDK, skrip itu tidak berlaku.
   - Tidak ada paket resmi Autodesk untuk Civil 3D (`AeccDbMgd`, `AecBaseMgd`) yang saya temukan. Yang ada hanya pihak ketiga: `Chuongmep.Civil3D.Api.AeccDbMgd`, `ChristianDimitri.Autodesk.Civil3D`, `Digi-Ants.Civil3D.API.Core`, `Speckle.Civil3D.API` (hasil pencarian: https://www.nuget.org/packages/Chuongmep.Civil3D.Api.AeccDbMgd, https://www-0.nuget.org/packages/ChristianDimitri.Autodesk.Civil3D, https://feed.nuget.org/packages/Digi-Ants.Civil3D.API.Core, https://www-0.nuget.org/packages/Speckle.Civil3D.API/). Sesuai aturan proyek, paket ini tidak dipakai.
3.4 Pengaturan aset NuGet: `ExcludeAssets` dengan nilai `runtime` mencegah assembly disalin ke output build; `PrivateAssets` mengatur aliran ke proyek induk. Sumber: https://learn.microsoft.com/en-us/nuget/consume-packages/package-references-in-project-files (bagian "Controlling dependency assets"). Contoh bentuk: `<PackageReference Include="AutoCAD.NET" Version="25.0.0" ExcludeAssets="runtime" />`. Apakah ini bekerja benar untuk paket Autodesk di .NET 8: belum diuji (asumsi).

### 4. Lisensi ObjectARX SDK

4.1 Teks perjanjian dapat diakses publik di https://aps.autodesk.com/node/3112 ("AutoCAD ObjectARX SDK licensing", mencakup ObjectARX untuk AutoCAD 2027, 2026, 2025, 2024) dan juga ada di `LICENSE.txt` paket NuGet `AutoCAD.NET.Model` 25.0.0 (https://api.nuget.org/v3-flatcontainer/autocad.net.model/25.0.0/autocad.net.model.25.0.0.nupkg). Kutipan singkat:
   - Hibah: "Autodesk grants to you a nonexclusive limited license to use and copy the Software."
   - Penyalinan dan pembagian: "You may make unlimited copies of the Software and give copies to other persons or entities so long as (i) all such copies are used to develop applications for Autodesk products based on the AutoCAD platform and excluding AutoCAD LT, DWG TrueConvert, and DWG TrueView and (ii) all such copies contain this Agreement and the same copyright and other proprietary notices."
   - Larangan: tidak boleh dipakai mengembangkan aplikasi untuk AutoCAD LT, DWG TrueConvert, DWG TrueView.
   - Hak terbatas: "You have only the limited rights with respect to the Software expressly set forth in this Agreement." Struktur dan kode SDK disebut trade secret yang harus dirahasiakan.
   - Merek: "You may use trademarks only to identify printed output produced by the Software" (lihat butir 6).
   - Perjanjian berakhir otomatis jika syarat dilanggar.
4.2 Gratis atau tidak: halaman lisensi tidak menyebut biaya. Paket NuGet resmi gratis diunduh dari nuget.org. Soal unduhan SDK dari portal APS: halaman https://aps.autodesk.com/developer/overview/autocad tidak menyatakan gratis atau tidak (asumsi: gratis, perlu dikonfirmasi pemilik dengan mengunduhnya).
4.3 Open source: teks perjanjian tidak menyebut open source sama sekali. Tidak ada larangan eksplisit, tetapi juga tidak ada izin eksplisit. Hibah penyalinan dibatasi ke pengembangan aplikasi untuk platform AutoCAD dengan menyertakan perjanjian dan notice yang sama.
4.4 CI/build server: tidak disebut. Klausul terdekat: boleh dipasang di satu lokasi pada satu disk, dan boleh dipasang di file server jaringan "untuk instalasi ke disk atau untuk dipakai lewat jaringan". Runner CI yang mengunduh SDK/paket per build adalah penyalinan ke pihak lain (jika runner dikelola GitHub); apakah itu sesuai syarat "develop applications for Autodesk products" kemungkinan ya, tetapi ini tafsiran, bukan jaminan (asumsi).
4.5 Redistribusi: yang boleh disalin adalah "Software" (SDK) dengan perjanjian dan notice. Perjanjian tidak membahas pendistribusian DLL hasil kompilasi plugin kita. Perjanjian juga tidak membahas pendistribusian DLL host (`acdbmgd.dll` dsb.), yang berada di instalasi AutoCAD dan tunduk pada lisensi AutoCAD, bukan lisensi ini (asumsi).
4.6 Lisensi AutoCAD/Civil 3D itu sendiri (EULA produk) tidak saya baca di sesi ini. Perlu dibaca terpisah bila ADR-005 menyentuh penautan ke `AeccDbMgd`/`AecBaseMgd`, karena DLL Civil 3D tidak datang dari ObjectARX SDK.

### 5. AGPL/GPL dan API proprietary

5.1 Teks GPL/AGPL dan FAQ GNU (https://www.gnu.org/licenses/agpl-3.0.html, https://www.gnu.org/licenses/gpl-faq.html) tidak berhasil saya buka (koneksi timeout dari mesin ini). Maka butir berikut dari pengetahuan umum, ditandai asumsi dan perlu dicek langsung di URL itu: (a) definisi "System Libraries" di pasal 1 mencakup komponen standar platform tempat program dijalankan yang bukan bagian dari karya itu sendiri dan tidak termasuk "Corresponding Source"; (b) pasal 7 memperbolehkan pemegang hak cipta menambah "additional permissions", termasuk izin tautan ke komponen tertentu; (c) FAQ GNU membedakan plugin untuk program non-bebas. Apakah DLL Autodesk memenuhi "System Library" tidak jelas dan tidak dijawab sumber yang saya buka.
5.2 Preseden 1: plugin Revit berlisensi GPL-3.0 terdaftar di wiki OSArch: BCFier, OpenProject Revit Add-In, pyRevit, Relay for Revit (GPL-3.0-only), Qex, UniversoBIM Tablas. Halaman itu tidak membahas pengecualian tautan. Sumber: https://wiki.osarch.org/free-software-extensions-to-proprietary-software/ . Tidak ada entri AGPL dan tidak ada plugin AutoCAD di daftar itu.
5.3 Preseden 2: pyRevit dilabeli GPL-3.0 di repo-nya; halaman repo tidak menyatakan pengecualian khusus untuk API Revit (halaman juga memuat footer "All Rights Reserved" yang tampak tidak konsisten dengan GPL; cek `LICENSE.txt` langsung). Sumber: https://github.com/pyrevitlabs/pyRevit
5.4 Preseden 3 (bukan preseden pasti, tetapi relevan): Autodesk sendiri merilis Revit IFC exporter di bawah LGPL v2.1 (2011) dan notice Revit 2024.1 memuat pengecualian lisensi opsional untuk bentuk objek terkompilasi. Itu kode Autodesk sendiri, bukan plugin pihak ketiga. Sumber: https://up1.autodesk.com/2024/RVT/Revit-2024_1-Copyrights.pdf (dikutip dari hasil pencarian, halaman tidak saya buka langsung).
5.5 Pendapat informal yang berlawanan: di milis QGIS-Developer (Juni 2026) seorang kontributor ragu plugin AutoCAD bisa berlisensi GPL dan menulis bahwa "you cannot have `from pyautocad import Autocad` in a GPL-licenced plugin"; ia mengaku tidak yakin cara kerja plugin AutoCAD. Sumber: https://lists.osgeo.org/pipermail/qgis-developer/2026-June/068321.html . Pengembang plugin GPL AutoCAD di thread itu tidak mencantumkan tautan repo, jadi bukan preseden terverifikasi.
5.6 Forum Autodesk: seorang pengguna menulis bahwa kita boleh membuat tool tambahan untuk produk Autodesk tetapi tidak boleh memberikan API Autodesk ke orang tanpa salinan berlisensi (pendapat komunitas, bukan sikap resmi). Sumber: https://forums.autodesk.com/t5/Installation-Licensing/License-Question/m-p/2768776
5.7 Tidak ditemukan preseden plugin AutoCAD atau Civil 3D berlisensi AGPL dengan pasal 7 tambahan. Preseden Revit semuanya GPL-3.0 tanpa catatan pengecualian yang bisa saya lihat.

### 6. Merek dagang dan penamaan

6.1 Pedoman penggunaan merek Autodesk (https://www.autodesk.com/company/legal-notices-trademarks/trademarks/guidelines-for-use) menolak diambil langsung (HTTP 403). Dari ringkasan hasil pencarian atas halaman yang sama dan cerminannya (bukan kutipan langsung, verifikasi manual diperlukan): pihak ketiga boleh menyebut nama Autodesk dalam frasa referensial ("for", "compatible with", "runs on") selama memakai nama produk sendiri dan tidak menyiratkan produk itu buatan Autodesk; tidak boleh memasukkan merek Autodesk ke nama produk atau memakai nama yang mirip/variasinya; disarankan pernyataan tidak berafiliasi.
6.2 "DWG" diperlakukan lebih ketat: tidak boleh menjadi bagian nama produk/jasa/perusahaan atau logo tanpa izin; "works with DWG files" diperbolehkan. Sumber yang sama dan cerminan: https://www-int.autodesk.com/company/legal-notices-trademarks/trademarks/guidelines-for-use (403 saat dibuka langsung) serta https://styleguide.autodesk.com/product-names/ (dibuka: menyatakan "DWG is also an Autodesk trademark" dan nama DWG yang disetujui, tanpa aturan pihak ketiga).
6.3 Perjanjian ObjectARX: merek hanya boleh dipakai "to identify printed output produced by the Software" (kutipan 4.1).
6.4 Nama `AIUTOCAD` memuat string "AUTOCAD" (A-I-UTOCAD, ejaan "AI" + "UTOCAD" yang membentuk "AIUTOCAD"; sekilas mirip "AUTOCAD" dengan sisipan). Apakah ini "nama mirip atau variasi" merek AutoCAD adalah penilaian hukum yang tidak bisa dijawab dari sumber; ini risiko yang perlu dicatat. Aturan "dilarang memakai merek Autodesk dalam nama" bersumber dari ringkasan, bukan dari halaman yang bisa saya baca penuh.

## Hasil inspeksi mesin lokal

Perintah read-only (`Get-ChildItem` dan `VersionInfo.FileVersion`). Tidak ada yang diubah.

| Assembly | Path | Versi file |
|---|---|---|
| AcCoreMgd (accoremgd.dll) | `C:\Program Files\Autodesk\AutoCAD 2025\accoremgd.dll` | 25.0.189.0.0 |
| AcDbMgd (acdbmgd.dll) | `C:\Program Files\Autodesk\AutoCAD 2025\acdbmgd.dll` | 25.0.189.0.0 |
| AcMgd (acmgd.dll) | `C:\Program Files\Autodesk\AutoCAD 2025\acmgd.dll` | 25.0.189.0.0 |
| AcWindows / AcCui / AcDx / AcTcUi | `C:\Program Files\Autodesk\AutoCAD 2025\` | 25.0.189.0.0 |
| AdWindows | `C:\Program Files\Autodesk\AutoCAD 2025\AdWindows.dll` (juga di `Map\bin\`) | 5.4.3.1 |
| AeccDbMgd | `C:\Program Files\Autodesk\AutoCAD 2025\C3D\AeccDbMgd.dll` | 13.7.1542.0 |
| AeccDbMgd | `C:\Program Files\Autodesk\Civil 3D 2025 Object Enabler\AeccDbMgd.dll` | 13.7.145.0 |
| AecBaseMgd | `C:\Program Files\Autodesk\AutoCAD 2025\ACA\AecBaseMgd.dll` | 8.7.86.0 |
| AecBaseMgd | `C:\Program Files\Autodesk\Civil 3D 2025 Object Enabler\AecBaseMgd.dll` | 8.7.49.0 |
| AecBaseMgd | `...\AutoCAD 2025\C3D\` dan folder utama | tidak ada |
| AeccCogoMgd | `C:\Program Files\Autodesk\AutoCAD 2025\C3D\AeccCogoMgd.dll` | 13.7.1542.0 |
| AeccUiMgd | `C:\Program Files\Autodesk\AutoCAD 2025\C3D\AeccUiMgd.dll` | 13.7.1542.0 |
| AeccDataShortcutMgd | `...\AutoCAD 2025\C3D\` (dan Object Enabler 13.7.145.0) | 13.7.1542.0 |
| AeccHydroCalcsMgd, AeccLogMgd | `...\AutoCAD 2025\C3D\` (dan Object Enabler) | 13.7.1542.0 |
| AeccPressurePipesMgd | `...\AutoCAD 2025\C3D\` (tidak dibutuhkan) | 13.7.1542.0 |
| Aec*Mgd lain (AecCoreMgd, AecPropDataMgd, AecArchMgd, dst.) | `...\AutoCAD 2025\ACA\` | 8.7.86.0 |
| ObjectARX SDK | tidak ditemukan (C:, D:, F:) | n/a |

Catatan: `AeccLandMgd.dll` tidak ada. `AecBaseMgd` di ACA dan di Object Enabler adalah dua versi berbeda (8.7.86.0 vs 8.7.49.0).

## Asumsi dan yang belum terverifikasi

1. Letak tipe COGO point, TIN surface, alignment, profile per assembly (hanya `AeccDbMgd` + `AecBaseMgd`?) belum dicek; hanya lima DLL dasar yang disebut panduan Autodesk.
2. Salinan `AecBaseMgd` yang dimuat Civil 3D saat runtime belum ditentukan (ACA 8.7.86 atau Object Enabler 8.7.49). Perlu uji `Assembly.Location` di Civil 3D.
3. Isi folder `inc` ObjectARX SDK untuk DLL terkelola belum dilihat (SDK tidak terpasang). Apakah SDK gratis diunduh belum dikonfirmasi.
4. Teks GPL/AGPL dan FAQ GNU tidak bisa dibuka; butir 5.1 dari pengetahuan umum.
5. Pedoman merek Autodesk resmi tidak bisa dibuka (403); butir 6 dari ringkasan pencarian atas halaman itu.
6. EULA AutoCAD/Civil 3D (bukan SDK) belum dibaca, padahal DLL Civil 3D bukan bagian dari SDK.
7. Apakah rilis AGPL yang menautkan DLL Autodesk sah belum terjawab; tidak ada preseden AGPL atau AutoCAD yang terverifikasi.
8. Versi NuGet resmi 25.0.1/25.0.2 tidak diperiksa; paket resmi untuk Civil 3D tidak ditemukan.
9. Apakah paket resmi `AutoCAD.NET` memuat versi sama dengan build AutoCAD 2025 yang dipasang pengguna (25.0.189 di mesin ini) belum dibandingkan.

## Implikasi untuk ADR-005 dan ADR-009 (opsi, bukan keputusan)

ADR-009 (cara merujuk assembly):
- Opsi A, HintPath ke instalasi lokal lewat `AutodeskRefDir` (rencana saat ini): sesuai panduan Autodesk untuk Civil 3D. Cocok untuk Civil 3D (`AeccDbMgd`, `AecBaseMgd`) karena tidak ada paket resmi. Konsekuensi: CI di runner GitHub biasa tidak bisa membangun `Tools`/`Host`.
- Opsi B, paket NuGet resmi `AutoCAD.NET` (owner Autodesk, net8.0, sampai 25.1.0) untuk bagian AutoCAD (`AcCoreMgd`, `AcDbMgd`, `AcMgd`) plus HintPath hanya untuk dua DLL Civil 3D. Membuat build `Tools` sebagian bisa jalan di CI. Perlu: aturan proyek saat ini melarang paket NuGet pembungkus yang tidak resmi, tetapi ini resmi (perlu persetujuan manusia karena menambah dependensi, AGENTS.md pasal 14, dan ADR dependensi baru). Lisensi paketnya = perjanjian ObjectARX, bukan open source.
- Dalam kedua opsi: `ExcludeAssets="runtime"` atau `<Private>false</Private>`, jangan salin DLL ke output/bundle, dan jangan masukkan DLL ke repo.
- Untuk CI penuh, opsi lain: runner self-hosted dengan instalasi Civil 3D (mengikuti isi 4.4: lisensi tidak membahas build server).
- Folder referensi disarankan `AutoCAD 2025\` dan `AutoCAD 2025\C3D\` plus `AutoCAD 2025\ACA\` untuk `AecBaseMgd` (versi terbaru di mesin ini); bukan folder Object Enabler (asumsi: itu untuk runtime viewer).

ADR-005 (lisensi):
- Opsi 1, AGPL-3.0 murni: preseden Revit GPL-3.0 ada, tetapi tidak ada pengecualian tertulis yang terlihat. Risiko: DLL Autodesk bukan "System Library" yang jelas, dan perjanjian ObjectARX tidak mengizinkan atau melarang open source secara eksplisit.
- Opsi 2, AGPL-3.0 + izin tambahan pasal 7 untuk menautkan API Autodesk: menutup celah dari sisi kita sebagai pemegang hak cipta, tetapi tidak mengikat Autodesk. Butuh teks pasal 7 yang diperiksa dari gnu.org (belum terverifikasi di sini).
- Opsi 3, lisensi permisif (MIT/Apache-2.0) untuk plugin: menghindari konflik copyleft dengan DLL proprietary, tetapi berbeda dari keputusan awal pemilik.
- Hal yang perlu dipastikan sebelum rilis publik: EULA AutoCAD/Civil 3D untuk menautkan `AeccDbMgd`; apakah pemilik mau menanyakan ke Autodesk (portal APS) soal open source; tidak mendistribusikan DLL atau SDK Autodesk di repo atau bundle (konsisten dengan 4.1 butir "salinan harus menyertakan perjanjian").
- Penamaan: `AIUTOCAD` mirip "AutoCAD" dan bisa dinilai sebagai variasi merek (6.4). Opsi: ganti nama (tanpa "autocad"), atau pertahankan dengan pernyataan non-afiliasi dan frasa "for AutoCAD / Civil 3D" di deskripsi. Jangan memakai "DWG" dalam nama. Jangan memakai logo/ikon Autodesk. Tinjau juga identifier `aiutocad` di namespace, nama bundle, dan repo.

## Sumber

- https://help.autodesk.com/cloudhelp/2025/ENU/Civil3D-DevGuide/files/GUID-267E68C8-AD2D-4F7F-87DF-831018D56CDB.htm (referensi DLL Civil 3D 2025, Copy Local)
- https://help.autodesk.com/cloudhelp/2023/ENU/Civil3D-DevGuide/files/GUID-DD447A5A-DF8B-4905-8BFC-4CBFA1C7C121.htm (interop COM, Copy Local)
- https://aps.autodesk.com/node/1697 (Design Automation Civil 3D)
- https://aps.autodesk.com/node/3112 (lisensi ObjectARX SDK AutoCAD)
- https://aps.autodesk.com/developer/overview/autocad (ringkasan APS AutoCAD)
- https://www.nuget.org/packages/AutoCAD.NET , https://www.nuget.org/packages/AutoCAD.NET.Core (paket resmi, owner Autodesk)
- https://api.nuget.org/v3-flatcontainer/autocad.net/index.json (daftar versi, nuspec dan nupkg dari API yang sama)
- https://learn.microsoft.com/en-us/nuget/consume-packages/package-references-in-project-files (ExcludeAssets/PrivateAssets)
- Paket Civil 3D pihak ketiga: https://www.nuget.org/packages/Chuongmep.Civil3D.Api.AeccDbMgd , https://www-0.nuget.org/packages/ChristianDimitri.Autodesk.Civil3D , https://feed.nuget.org/packages/Digi-Ants.Civil3D.API.Core , https://www-0.nuget.org/packages/Speckle.Civil3D.API/
- https://wiki.osarch.org/free-software-extensions-to-proprietary-software/ (plugin Revit GPL)
- https://github.com/pyrevitlabs/pyRevit
- https://up1.autodesk.com/2024/RVT/Revit-2024_1-Copyrights.pdf (IFC exporter LGPL, dari hasil pencarian)
- https://lists.osgeo.org/pipermail/qgis-developer/2026-June/068321.html (diskusi GPL plugin AutoCAD)
- https://forums.autodesk.com/t5/Installation-Licensing/License-Question/m-p/2768776 (pendapat komunitas)
- https://www.autodesk.com/company/legal-notices-trademarks/trademarks/guidelines-for-use (pedoman merek, 403 saat dibuka)
- https://styleguide.autodesk.com/product-names/ , https://styleguide.autodesk.com/trademarks/ (gaya penulisan merek, DWG)
- https://www.gnu.org/licenses/agpl-3.0.html , https://www.gnu.org/licenses/gpl-faq.html (tidak terbuka; perlu dicek manual)
