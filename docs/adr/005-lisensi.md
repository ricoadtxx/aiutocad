# ADR-005: Lisensi AGPL-3.0, API Autodesk, dan nama proyek

- Status: Diterima (pemilik, 2026-12-15)
- Tanggal: 2026-12-15
- Pemutus: pemilik proyek
- Riset terkait: `docs/research/autodesk-assemblies-dan-lisensi-sdk.md`

Ini bukan nasihat hukum. ADR ini mencatat fakta, risiko, dan pilihan.

## Konteks
Pemilik memilih AGPL-3.0, dan berkas `LICENSE` berisi teks AGPL-3.0 standar. Plugin harus merujuk assembly proprietary Autodesk (`AcDbMgd`, `AcMgd`, `AcCoreMgd`, `AeccDbMgd`, `AecBaseMgd`), yang tidak didistribusikan oleh proyek.

Fakta dari riset:
- Perjanjian lisensi ObjectARX SDK dapat dibaca publik (https://aps.autodesk.com/node/3112). SDK boleh disalin dan dibagikan hanya untuk mengembangkan aplikasi platform AutoCAD, dan setiap salinan harus menyertakan perjanjian beserta notice-nya. Perjanjian tidak menyebut proyek open source maupun build server.
- DLL Civil 3D tidak berasal dari ObjectARX SDK, melainkan dari instalasi produk. EULA Civil 3D belum dibaca.
- Contoh yang ditemukan hanya plugin Revit berlisensi GPL-3.0 (mis. pyRevit) tanpa pengecualian tertulis yang terlihat. Tidak ditemukan plugin AutoCAD berlisensi AGPL.
- Teks AGPL-3.0 di berkas `LICENSE` lokal: "System Libraries" (§1) hanya mencakup bagian dari "Major Component", yaitu komponen inti sistem operasi (kernel, sistem jendela), kompiler, atau interpreter. AutoCAD bukan salah satunya, jadi DLL Autodesk kemungkinan besar tidak tergolong System Library (tafsiran, bukan nasihat hukum). §7 membolehkan pemegang hak cipta menambah "additional permissions" yang membuat pengecualian dari syarat lisensi, dan pernyataan izin itu harus dicantumkan di berkas sumber terkait atau dirujuk dari sana.
- Pedoman merek Autodesk (halaman resmi 403, dibaca dari ringkasan pencarian): merek Autodesk tidak boleh dipakai sebagai bagian nama produk atau variasinya; frasa "for AutoCAD" dan pernyataan tidak berafiliasi diperbolehkan.

## Pilihan
Lisensi:
1. **AGPL-3.0 tanpa tambahan.** Paling sederhana. Risiko: menurut definisi §1, DLL Autodesk kemungkinan bukan "System Library", sehingga penautannya tidak tercakup pengecualian bawaan.
2. **AGPL-3.0 + izin tambahan §7** yang mengizinkan menautkan dan menjalankan plugin dengan API Autodesk. Menutup celah dari sisi pemegang hak cipta proyek, tetapi tidak mengikat Autodesk.
3. **Lisensi permisif (MIT / Apache-2.0).** Menghindari konflik copyleft, tetapi berbeda dari keputusan awal pemilik.

Varian AGPL: "only" (hanya versi 3) atau "or later" (boleh versi FSF berikutnya).

Nama:
- a. Pertahankan `AIUTOCAD`.
- b. Ganti dengan nama yang tidak memuat "autocad".

## Keputusan
Keputusan pemilik yang sudah ada:
- Nama `AIUTOCAD` dipertahankan; risiko merek diterima (2026-12-15). Mitigasi: README dan deskripsi bundle memuat pernyataan tidak berafiliasi dan memakai frasa "for AutoCAD / Civil 3D"; tidak memakai logo, ikon, atau "DWG" dalam nama.

Keputusan pemilik (2026-12-15):
- **AGPL-3.0-or-later + izin tambahan §7** (pilihan 2, varian "or later"), karena mempertahankan AGPL dan memberi izin eksplisit untuk satu-satunya jalur teknis yang mungkin (menautkan API Autodesk). Teks izin ditulis mengikuti aturan §7 (dicantumkan di berkas sumber atau dirujuk dari sana). Pola serupa umum dipakai proyek GPL lain sebagai "linking exception" (asumsi; contoh konkret dicari saat menulis teksnya).
- Tidak ada DLL Autodesk, SDK, atau isi SDK di repo maupun di bundle (sudah menjadi aturan di AGENTS.md).
- Repo tetap privat dan tidak ada rilis publik sampai ADR ini Diterima.

Pekerjaan yang wajib selesai sebelum rilis publik:
- Tulis teks izin tambahan §7 dan pasang di `LICENSE` atau berkas terpisah yang dirujuk; tambahkan header SPDX `AGPL-3.0-or-later` beserta rujukan izinnya di berkas sumber.
- Baca EULA Civil 3D soal plugin yang menautkan `AeccDbMgd`/`AecBaseMgd`; bila perlu, tanyakan ke Autodesk soal plugin open source.
- Dengan "or later", pengguna boleh memakai versi AGPL baru dari FSF; ini diterima pemilik.

## Konsekuensi
- Kontributor menyetujui lisensi yang dipilih (sudah disebut di CONTRIBUTING.md).
- Bila pilihan 2, teks izin tambahan ditaruh di `LICENSE` atau berkas terpisah yang dirujuk, dan header berkas sumber menyebutnya.
- Bila Autodesk atau EULA ternyata melarang, ADR ini dibuka ulang sebelum rilis.
