# ADR-006: Distribusi sebagai `.bundle`

- Status: Diterima (pemilik, 2026-12-15)
- Tanggal: 2026-12-15
- Pemutus: pemilik proyek
- Riset terkait: `docs/research/bundle-packagecontents.md`

## Konteks
Plugin harus dimuat otomatis tanpa `NETLOAD` manual. Autodesk mendukung folder `.bundle` dengan `PackageContents.xml` di folder `ApplicationPlugins`. Fakta dari dokumen resmi (URL di riset):
- `RuntimeRequirements` punya `SeriesMin`/`SeriesMax`; bila `SeriesMax` dihilangkan, semua versi setelah `SeriesMin` diizinkan.
- AutoCAD 2025 = R25.0, 2026 = R25.1, 2027 = R26.0 (API tidak kompatibel biner dengan 2025/2026). Lini 2025 dan 2026 pindah dari .NET 8 ke .NET 10 lewat update Autodesk (ADR-001).
- `Platform` bisa `Civil3D`, `AutoCAD*` (semua produk berbasis AutoCAD, termasuk Civil 3D), dll.
- Plugin di `%PROGRAMFILES%\Autodesk\ApplicationPlugins` dipercaya tanpa pemeriksaan tanda tangan. Lokasi lain harus dipercaya lewat setelan, dan sebaiknya ditandatangani.
- `SECURELOAD` (default 1) memperingatkan untuk lokasi yang tidak dipercaya; nilai 2 menolak.
- Laporan forum (belum diverifikasi): bundle di `%PROGRAMDATA%` berhenti auto-load di 2026.
- Tanda tangan digital disarankan, bukan wajib.

## Pilihan
Rentang versi: sudah diputuskan pemilik (lihat Keputusan).

Platform:
1. `Civil3D` saja.
2. `AutoCAD*`, lalu tool khusus Civil 3D dinonaktifkan saat runtime bila Civil 3D tidak ada.
3. Dua komponen dalam satu bundle (AutoCAD-only dan Civil 3D-only).

Lokasi instal:
- a. `%PROGRAMFILES%\Autodesk\ApplicationPlugins`: dipercaya otomatis, butuh hak admin.
- b. `%APPDATA%\Autodesk\ApplicationPlugins`: tanpa admin, tetapi kemungkinan muncul peringatan keamanan atau ditolak bila `SECURELOAD=2`.
- c. `%PROGRAMDATA%`: dihindari sampai laporan 2026 diverifikasi.

Tanda tangan: tanpa tanda tangan; self-signed (hanya untuk penguji); atau layanan gratis untuk open source (belum diriset).

## Keputusan
Keputusan pemilik yang sudah ada (2026-12-15): `SeriesMin="R25.0"`, `SeriesMax="R25.1"`, `OS="Win64"`. Dukungan 2027 lewat komponen terpisah yang dibangun terhadap API 2027, di ADR baru. `PackageContents.xml` tidak bisa memeriksa apakah update .NET 10 sudah terpasang (asumsi), jadi syarat itu dijelaskan di panduan instal.

Diterima pemilik 2026-12-15: usulan di bawah menjadi keputusan.

- **Platform pilihan 1 (`Civil3D`)** untuk v0.1–v0.2. Penguji beta memakai Civil 3D, dan `Tools` merujuk `AeccDbMgd` yang tidak ada di AutoCAD biasa. Dukungan AutoCAD biasa ditinjau ulang sebelum v0.3 (tool gambar 2D/3D).
- **Lokasi a (Program Files)** sebagai cara instal utama, lewat skrip PowerShell yang menyalin folder bundle (butuh admin). Lokasi b didokumentasikan sebagai alternatif tanpa admin, setelah diuji.
- **Tanpa tanda tangan** dulu, karena lokasi a tidak memeriksa tanda tangan. Riset penandatanganan gratis dilakukan sebelum rilis publik.
- `ComponentEntry`: `AppType=".NET"`, muat saat startup. Nama atribut pemuatan diverifikasi ke halaman resmi Components sebelum XML final ditulis (riset baru melihatnya di bundle nyata).
- Rilis: zip berisi folder `aiutocad.bundle` plus berkas `.sha256` (AGENTS.md §13).

Pertanyaan terbuka: tidak ada (Platform `Civil3D` dan instal ke Program Files disetujui pemilik, 2026-12-15).

## Konsekuensi
- Pengguna AutoCAD biasa belum bisa memakai plugin sampai ada keputusan baru.
- Instalasi butuh hak admin; panduan instal di `docs/user/` harus menjelaskannya.
- Uji beta wajib: Civil 3D 2025 dan 2026, `SECURELOAD` 1 dan 2, dan setiap lokasi instal yang didukung.
- Rilis dibuat lokal oleh `scripts/release.ps1` (runner GitHub tidak punya DLL Autodesk), menghasilkan DRAFT GitHub Release; pemilik yang mempublikasikan (keputusan pemilik, 2026-12-16).
