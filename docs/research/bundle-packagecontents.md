# Riset: PackageContents.xml dan distribusi .bundle (input ADR-006)

Tanggal: 2026-12-15. Tahap 0. Status: riset, bukan keputusan.

> Catatan susulan (2026-12-15): tabel di butir 3 menunjukkan .NET bawaan saat rilis. Autodesk kemudian memindahkan lini 2025 dan 2026 ke .NET 10 lewat update (https://blog.autodesk.io/autodesk-desktop-products-2025-2026-net-10-updates/). Lihat ADR-001.

## Pertanyaan
1. Struktur `PackageContents.xml` dan atribut mana yang wajib.
2. Semantik SeriesMin/SeriesMax; apa arti SeriesMax dihilangkan.
3. Nomor rilis R-series AutoCAD 2025/2026/2027 dan versi .NET masing-masing.
4. Cara membatasi bundle ke Civil 3D vs AutoCAD biasa; komponen terpisah dalam satu bundle.
5. Lokasi instalasi yang dipindai, per-user vs all-users, pengaruh SECURELOAD/trusted locations.
6. Tanda tangan digital DLL: wajib atau hanya menghindari peringatan; opsi gratis.
7. Inspeksi read-only mesin lokal.

## Temuan

### 1. Struktur PackageContents.xml
- Elemen utama: `ApplicationPackage` (wajib ada), `CompanyDetails`, `Components`. Sumber: https://help.autodesk.com/cloudhelp/2025/ENU/AutoCAD-Customization/files/GUID-BC76355D-682B-46ED-B9B7-66C95EEF2BD0.htm
- Atribut `ApplicationPackage`: wajib untuk semua kasus: `SchemaVersion`, `AppVersion`, `ProductCode`. Wajib untuk distribusi unduhan, opsional untuk deploy lokal: `Author`, `UpgradeCode`. Wajib untuk unduhan, disarankan untuk lokal: `Name`, `Description`, `Icon`, `Helpfile`. (Sumber sama.)
- `CompanyDetails`: untuk unduhan `Name` dan `Email` wajib; `Phone`, `URL` opsional. (Sumber sama.)
- `Components`: bila ada, `RuntimeRequirements` dan `ComponentEntry` wajib. `ComponentEntry`: `AppName` dan `ModuleName` wajib; `AppDescription`, `AppType`, `PerDocument`, `LoadReasons` opsional. `Commands` butuh `GroupName` (wajib unduhan); tiap `Command` butuh `Global` dan `Local`. (Sumber sama.) Catatan: halaman 2025 itu sendiri tidak menyebut nama atribut `LoadOnAutoCADStartup`/`LoadOnCommandInvocation`.
- Pemuatan: pencarian ke referensi Components menyebut parameter `LoadOnCommandInvocation`, `LoadOnAutoCADStartup`, `LoadOnAppearance`, `LoadOnProxy`; mengaktifkan `LoadOnCommandInvocation` mematikan startup/appearance kecuali diaktifkan eksplisit, dan butuh elemen `Commands`; urutan muat dari bawah ke atas. Sumber: https://help.autodesk.com/cloudhelp/2025/ENU/AutoCAD-Customization/files/GUID-3C25E517-8660-4BB7-9447-2310462EF06F.htm (hanya dibaca lewat ringkasan hasil pencarian, teks halaman belum dibaca langsung: tandai asumsi untuk detail default).
- Bukti nyata: bundle Autodesk di mesin ini memakai `LoadOnAutoCADStartup="True"` sebagai atribut langsung di `ComponentEntry` (lihat bagian inspeksi lokal). Sintaks ini juga terkonfirmasi dari bundle nyata, bukan dari halaman 2025.

### 2. SeriesMin / SeriesMax (pertanyaan kunci)
- Dokumen resmi: SeriesMin "Defines the minimum product release number that the set of components supports"; SeriesMax "Defines the maximum product release number that the set of components supports". **"If you omit this value [SeriesMax], any version after the SeriesMin value is allowed."** Jika SeriesMin dihilangkan, versi apa pun sebelum SeriesMax diizinkan. Jika keduanya tidak ada, semua rilis dianggap kompatibel. Nilai bisa mayor (R24) atau spesifik (R24.1); versi ada di registry atau variabel `ACADVER`. Sumber: https://help.autodesk.com/cloudhelp/2025/ENU/AutoCAD-Customization/files/GUID-1591CA01-EF87-48CD-952B-772FE26037F1.htm
- Jadi asumsi proyek "SeriesMax dihilangkan = tanpa batas atas" **sesuai dokumen resmi**. Namun itu hanya aturan filter bundle: bundle akan DICOBA dimuat di rilis lebih baru. Apakah DLL benar-benar jalan tergantung runtime (lihat butir 3).
- Kontras: dokumentasi 3ds Max mewajibkan SeriesMax. Itu produk lain, tidak berlaku untuk AutoCAD. Sumber: https://help.autodesk.com/cloudhelp/2026/ENU/MAXDEV-Developer/files/writing_plug-ins/plugin_package/packagexml_format.html (dari ringkasan pencarian).
- Panduan Civil 3D 2025 sendiri mengarahkan SeriesMin dan SeriesMax keduanya "R25.0" agar bundle dimuat HANYA di Civil 3D 2025. Sumber: https://help.autodesk.com/cloudhelp/2025/ENU/Civil3D-DevGuide/files/GUID-6FDC9D3D-FAB2-453E-A7BF-F1CC82F4AE18.htm
- Autodesk APS menyebut untuk engine 2027 perlu memperbarui SeriesMin dan SeriesMax di PackageContents.xml. Sumber: https://aps.autodesk.com/blog/end-autocad-2021-engine-new-autocad-2027-engine-released (dari ringkasan pencarian).

### 3. Nomor rilis dan runtime .NET
Tabel kompatibilitas resmi (API version / .NET): https://help.autodesk.com/cloudhelp/2027/ENU/AutoCAD-Customization/files/GUID-A6C680F2-DE2E-418A-A182-E4884073338A.htm

| Rilis | API (R-series) | .NET |
|---|---|---|
| AutoCAD 2025 | 25.0 (R25.0) | 8.0 |
| AutoCAD 2026 | 25.1 (R25.1) | 8.0 (SDK 2025 juga didukung) |
| AutoCAD 2027 | 26.0 (R26.0) | 10.0 |

- Blog Autodesk: kunci registry 2027 adalah R26.0 ("was R25.1"); "AutoCAD 2027 is not binary compatible with 2026 or 2025"; proyek terkelola memakai `net10.0-windows`; 2025 dan 2026 memakai .NET 8.0 LTS. Sumber: https://blog.autodesk.io/autocad-2027-sdk-what-every-plugin-developer-needs-to-know/
- Catatan: tabel di atas tentang AutoCAD. Nomor R-series Civil 3D 2025/2026 mengikuti AutoCAD dasarnya (R25.0 terkonfirmasi untuk Civil 3D 2025 oleh panduan Civil 3D dan bundle lokal). Civil 3D 2026 = R25.1 hanya dari forum (anekdotal), tandai asumsi.
- Konsekuensi untuk plugin net8.0-windows: berjalan di 2025 dan 2026; TIDAK kompatibel biner dengan 2027 (butuh build net10.0-windows terhadap API 26.0). Bila SeriesMax dihilangkan, 2027 akan mencoba memuat DLL net8 dan kemungkinan gagal atau memunculkan error muat. Halaman tabel tidak menyatakan eksplisit perilaku memuat plugin .NET lama ("compatibility ... is subject to change between releases"), jadi kegagalan di 2027 adalah inferensi dari pernyataan "not binary compatible", bukan perilaku teruji (asumsi).
- Catatan lain: ada tag blog "AutoCAD 2026 .NET 10 Update Beta Preview" yang belum terverifikasi; jangan diandalkan.
- Civil 3D 2027 belum diverifikasi di riset ini (asumsi: mengikuti AutoCAD 2027, R26.0, .NET 10).

### 4. Membatasi ke Civil 3D vs AutoCAD
- Nilai `Platform` resmi (dipisah `|`): `AutoCAD`, `AutoCAD*` (semua produk berbasis AutoCAD), `Civil3D`, `Civil`, `Map`, `ACADLT`, `ACADE`, `ACADM`, `MEP`, `Plant3D`, `PNID`, dll. `OS`: `Mac`, `Win32`, `Win64`. Sumber: https://help.autodesk.com/cloudhelp/2025/ENU/AutoCAD-Customization/files/GUID-1591CA01-EF87-48CD-952B-772FE26037F1.htm
- Contoh resmi Civil 3D 2025: `Platform="Civil3D"`, `SeriesMin="R25.0"`, `SeriesMax="R25.0"`, `OS="Win64"`. Sumber: panduan Civil 3D (URL butir 2).
- Satu bundle boleh berisi banyak elemen `Components`, masing-masing dengan `RuntimeRequirements` sendiri dan DLL berbeda. Bukti nyata di mesin ini: bundle "Autodesk Save to Web and Mobile" punya beberapa blok `Components` (AutoCAD x64 untuk R23-R24.3, AutoCAD LT, dan versi 2.0 untuk R25.0+) dengan `ModuleName` berbeda. Ini bukti observasi, bukan teks spesifikasi.
- Catatan: `AutoCAD*` juga mencakup Civil 3D (berbasis AutoCAD), jadi komponen AutoCAD-only dan Civil 3D-only perlu `Platform` yang tidak tumpang tindih, atau satu DLL yang mendeteksi Civil 3D saat runtime. Perilaku bila dua komponen sama-sama cocok belum diverifikasi (asumsi).

### 5. Lokasi pemindaian dan trust
- Resmi: plugin dapat ditaruh di salah satu folder `ApplicationPlugins`/`ApplicationAddins` di drive lokal. All users: `%ALLUSERSPROFILE%\Autodesk\ApplicationPlugins` (= `%PROGRAMDATA%`); per-user: `%APPDATA%\Autodesk\ApplicationPlugins`. Sumber: https://help.autodesk.com/cloudhelp/2025/ENU/AutoCAD-Customization/files/GUID-5E50A846-C80B-4FFD-8DD3-C20B22098008.htm
- Resmi: plugin di `%PROGRAMFILES%\Autodesk\ApplicationPlugins` "trusted and not checked for digital signature"; folder ApplicationPlugins lain harus dipercaya di preferensi aplikasi dan sebaiknya ditandatangani. Sumber: URL sama (kutipan dari ringkasan pencarian; halaman 2025 yang dibaca langsung mengonfirmasi bagian Program Files dan "must be trusted as part of the application's preferences").
- SECURELOAD (nilai awal 1): 0 muat dari lokasi mana pun tanpa peringatan; 1 muat dari trusted location dan memperingatkan untuk lokasi lain; 2 hanya muat dari trusted location (TRUSTEDPATHS). Pada AutoCAD 2026+, bila PROJECTAWARE=1, SECURELOAD read-only dan bernilai 2. Mencakup assembly .NET dan DLL. Halaman ini tidak mendaftar trusted location bawaan. Sumber: https://help.autodesk.com/cloudhelp/2027/ENU/AutoCAD-LT/files/GUID-541566C6-2738-49DD-87C3-C1490E924A02.htm
- Laporan forum (non-resmi, 2026): hanya Program Files yang dipercaya otomatis; bundle di ProgramData berhenti auto-load di AutoCAD 2026; AppData bervariasi (satu pengguna gagal bahkan dengan SECURELOAD 0). Sumber: https://forums.autodesk.com/t5/objectarx-forum/plugin-not-auto-loading-in-autocad-architecture-2026-from/m-p/13423920 dan https://forums.autodesk.com/t5/autocad-forum/trusted-locations-don-t-include-plugin-directory/td-p/13838737 (hanya dari ringkasan pencarian, halaman tidak dibuka langsung; asumsi).
- Bukti lokal: bundle Autodesk Project Explorer 2025 ada di Program Files; "Save to Web and Mobile" di %APPDATA%.
- Konsekuensi: Program Files butuh hak admin saat instal.

### 6. Tanda tangan digital
- Resmi: sejak AutoCAD 2016 di Windows "recommended to digitally sign"; bila tanda tangan valid tidak ada, pengguna diperingatkan bahwa file mungkin tidak aman. Jadi bukan wajib mutlak: efeknya peringatan (SECURELOAD 1) atau penolakan (SECURELOAD 2, di luar trusted path). Sumber: https://help.autodesk.com/cloudhelp/2025/ENU/AutoCAD-Customization/files/GUID-5E50A846-C80B-4FFD-8DD3-C20B22098008.htm
- AutoCAD memakai Authenticode, bukan strong-name signing; sertifikat harus ada di Trusted Root agar terverifikasi. Sumber: https://help.autodesk.com/cloudhelp/2016/ENU/AutoCAD-Customization/files/GUID-3DA95353-9EF3-4E29-9671-6AEB7704EBE6.htm dan thread forum https://forums.autodesk.com/t5/net-forum/code-signing/m-p/5571517 (ringkasan pencarian).
- Dialog peringatan punya opsi "trust this app" yang menekan peringatan berikutnya (forum, non-resmi).
- Opsi gratis: sertifikat self-signed (Autodesk menyebut boleh untuk distribusi internal) tapi tiap mesin harus memasang sertifikat ke trusted store, tidak cocok untuk publik. Layanan penandatanganan gratis untuk OSS (mis. SignPath Foundation) dan Azure Trusted Signing: **tidak diverifikasi** di riset ini, tidak ada sumber; asumsi, perlu riset terpisah.
- Petunjuk build: Autodesk punya panduan post-build signing: https://help.autodesk.com/cloudhelp/2023/ENU/AutoCAD-Customization/files/GUID-AA7BBBED-98D0-4003-8C80-D66173664DBA.htm

## Hasil inspeksi mesin lokal (read-only)
- `C:\Program Files\Autodesk\ApplicationPlugins`: `ADSK-ProjectExplorer-2025.bundle`.
- `%APPDATA%\Autodesk\ApplicationPlugins` (C:\Users\User\AppData\Roaming): `Autodesk Save to Web and Mobile.bundle`.
- `%PROGRAMDATA%\Autodesk\ApplicationPlugins`: tidak ada.
- Project Explorer 2025: `RuntimeRequirements` Platform="Civil3D", SeriesMin="R25.0", SeriesMax="R25.0", OS="Win64"; `ComponentEntry` AppType=".NET", `LoadOnAutoCADStartup="True"`, `LoadOnRequest="True"`; ModuleName relatif `./Contents/Windows/Dlls/...dll`. (Terkonfirmasi: Civil 3D 2025 = R25.0 dan Autodesk sendiri mengunci SeriesMax.)
- Save to Web and Mobile: beberapa blok; Platform="AutoCAD*|ACADLT" dengan SeriesMin="R23.0" tanpa SeriesMax di tingkat atas; komponen versi lama SeriesMin R23.0 SeriesMax R24.3; komponen baru Platform="AutoCAD*" SeriesMin="R25.0" tanpa SeriesMax; `LoadOnAutoCADStartup="True"`; path memakai makro `$(OS)`. Memperlihatkan pola praktik Autodesk: SeriesMax dihilangkan untuk komponen "terbaru", dan dibatasi untuk komponen lama.
- Tidak ada perubahan pada mesin.

## Asumsi dan yang belum terverifikasi
- Perilaku nyata AutoCAD/Civil 3D 2027 saat memuat bundle dengan SeriesMax kosong yang berisi DLL net8.0 (kemungkinan gagal; belum diuji).
- Civil 3D 2026 = R25.1 dan Civil 3D 2027 = R26.0 (hanya inferensi/forum).
- Daftar trusted location bawaan di 2025/2026 dan apakah ProgramData/AppData masih auto-load (hanya forum). Perlu uji di mesin target dengan `TRUSTEDPATHS` dan `SECURELOAD`.
- Teks langsung halaman Components/ComponentEntry (nama atribut load dan default) belum dibaca penuh; verifikasi dengan halaman resmi sebelum menulis XML final.
- Perilaku bila dua `Components` sama-sama cocok (mis. `AutoCAD*` dan `Civil3D`).
- Opsi tanda tangan gratis untuk OSS (SignPath, Azure Trusted Signing) dan perlakuan AutoCAD terhadapnya.
- Apa yang berubah di "plugin automatic loading" Civil 3D 2026 (disebut forum tanpa detail): https://forums.autodesk.com/t5/civil-3d-customization-forum/civil-3d-2025-to-2026-update/m-p/13992675

## Implikasi untuk ADR-006 (opsi, bukan keputusan)
- Pembatasan versi:
  - A. SeriesMin="R25.0", SeriesMax="R25.1": aman, hanya 2025-2026 (satu build net8.0). Rilis baru butuh update bundle.
  - B. SeriesMin="R25.0" tanpa SeriesMax: sesuai dokumen akan dicoba di semua rilis; di 2027 (.NET 10, tidak kompatibel biner) berisiko gagal muat dan merusak kesan pengguna. Tidak disarankan tanpa uji.
  - C. Dua komponen dalam satu bundle: R25.0-R25.1 (net8.0) dan R26.0+ (net10.0). Butuh keputusan pemilik soal target framework (AGENTS.md §14) dan SDK 2027.
- Platform: `Civil3D` (selaras produk target) vs `AutoCAD*` (mencakup Civil 3D tapi juga AutoCAD polos, yang mungkin tidak punya API Civil). Opsi: dua komponen terpisah bila ada tool Civil-only, atau muat satu DLL dan nonaktifkan tool Civil saat runtime.
- Lokasi instal:
  - Program Files (all users, trusted tanpa cek tanda tangan; butuh admin) paling andal.
  - AppData (per-user, tanpa admin) mungkin memunculkan peringatan atau gagal di SECURELOAD 2; butuh uji.
  - ProgramData: laporan 2026 bahwa tidak auto-load; hindari sampai diverifikasi.
- Tanda tangan: tidak wajib bila di Program Files; untuk lokasi lain disarankan agar tidak ada peringatan. Opsi: tanpa tanda tangan + panduan "trust this app" di docs/user, self-signed (hanya penguji beta), atau riset layanan gratis OSS.
- Instalasi: skrip PowerShell yang menyalin ke lokasi dipilih; `.bundle` tidak butuh installer MSI.
- Uji wajib di beta: Civil 3D 2025 dan 2026, SECURELOAD 1 dan 2, tiap lokasi.

## Sumber
- https://help.autodesk.com/cloudhelp/2025/ENU/AutoCAD-Customization/files/GUID-1591CA01-EF87-48CD-952B-772FE26037F1.htm (RuntimeRequirements)
- https://help.autodesk.com/cloudhelp/2025/ENU/AutoCAD-Customization/files/GUID-BC76355D-682B-46ED-B9B7-66C95EEF2BD0.htm (PackageContents.xml)
- https://help.autodesk.com/cloudhelp/2025/ENU/AutoCAD-Customization/files/GUID-3C25E517-8660-4BB7-9447-2310462EF06F.htm (Components)
- https://help.autodesk.com/cloudhelp/2025/ENU/AutoCAD-Customization/files/GUID-5E50A846-C80B-4FFD-8DD3-C20B22098008.htm (instal plugin, trust, signature)
- https://help.autodesk.com/cloudhelp/2025/ENU/Civil3D-DevGuide/files/GUID-6FDC9D3D-FAB2-453E-A7BF-F1CC82F4AE18.htm (Civil 3D PackageContents)
- https://help.autodesk.com/cloudhelp/2027/ENU/AutoCAD-Customization/files/GUID-A6C680F2-DE2E-418A-A182-E4884073338A.htm (kompatibilitas .NET)
- https://help.autodesk.com/cloudhelp/2027/ENU/AutoCAD-LT/files/GUID-541566C6-2738-49DD-87C3-C1490E924A02.htm (SECURELOAD)
- https://help.autodesk.com/cloudhelp/2016/ENU/AutoCAD-Customization/files/GUID-3DA95353-9EF3-4E29-9671-6AEB7704EBE6.htm (tanda tangan digital)
- https://help.autodesk.com/cloudhelp/2023/ENU/AutoCAD-Customization/files/GUID-AA7BBBED-98D0-4003-8C80-D66173664DBA.htm (post-build signing)
- https://blog.autodesk.io/autocad-2027-sdk-what-every-plugin-developer-needs-to-know/
- https://aps.autodesk.com/blog/end-autocad-2021-engine-new-autocad-2027-engine-released
- https://help.autodesk.com/cloudhelp/2026/ENU/MAXDEV-Developer/files/writing_plug-ins/plugin_package/packagexml_format.html (3ds Max, pembanding)
- Forum (non-resmi): forums.autodesk.com thread 13423920, 13838737, 13607310 (403 saat dibuka), 5571517, 13992675
- Inspeksi lokal: dua PackageContents.xml di mesin ini (hanya nilai atribut).

## Catatan verifikasi atribut muat (2026-12-16)
Halaman Components (GUID-3C25E517...) dibaca langsung. Halaman menyebut parameter `LoadOnCommandInvocation`, `LoadOnAutoCADStartup`, `LoadOnProxy`, `LoadOnAppearance` (di bawah `LoadReasons`), nilai `AppType` termasuk `.Net`, dan elemen `Commands` hanya wajib bila `LoadOnCommandInvocation` aktif. Halaman TIDAK menunjukkan sintaks XML atribut muat. Sumber sintaks yang dipakai di `bundle/PackageContents.xml`: bundle Autodesk nyata di mesin ini (`LoadOnAutoCADStartup="True"` langsung di `ComponentEntry`, `AppType=".NET"`, `ModuleName` relatif `./Contents/...`). Tanpa elemen `Commands`. Belum diuji muat di Civil 3D (asumsi sampai uji beta).
