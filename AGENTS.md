# AGENTS.md — Aturan Bersama Semua Agen (Claude Code, Gemini)

Sumber kebenaran tunggal. CLAUDE.md dan GEMINI.md hanya mengimpor file ini.
Bagian bertanda `TODO` diisi setelah riset (Tahap 0) dan ADR selesai. Jangan menebak nilainya.

## 1. Proyek
- Nama: **AIUTOCAD** (identifier: `aiutocad`). Open source, lisensi: **AGPL-3.0-or-later dengan izin tambahan §7 untuk API Autodesk** (ADR-005; risiko menautkan API Autodesk, lihat §5).
- Tujuan: plugin AutoCAD / Civil 3D dengan panel chat AI. Pengguna memberi perintah bahasa natural, model LLM lokal (Ollama) memilih tool dan mengisi parameter, kode kita yang mengeksekusi. Lingkup: menggambar 2D dan 3D, serta tool survei dan sipil (titik, surface, kontur, alignment, luas/volume, laporan). Untuk perintah ambigu (mis. "gambarkan 3D dari siteplan ini"), LLM bertanya balik dan memberi saran lewat dialog klarifikasi di chat, bukan menebak (ADR-008).
- Platform: Windows saja (AutoCAD/Civil 3D hanya Windows). Versi target: **AutoCAD / Civil 3D 2025 dan 2026** (R25.0–R25.1, dengan update .NET 10 dari Autodesk; keputusan pemilik, 2026-12-15). Versi 2024 ke bawah tidak didukung. Versi 2027 ke atas (R26.0, API tidak kompatibel biner dengan 2025/2026) belum didukung; dukungannya butuh build terpisah lewat ADR. Pengguna wajib memasang Ollama sendiri.
- Pelaksana: 1 manusia (pemilik, pengambil keputusan) + agen AI. Penguji beta: seorang insinyur sipil, menguji plugin di Civil 3D dan memberi umpan balik langsung. Tidak ada budget uang.
- Strategi: tool internal in-process dengan function calling (ADR-000, jalur A). Antarmuka tool dirancang agar bisa diekspos sebagai MCP kemudian (jalur B, opsional).
- Status: Tahap 0 (riset dan ADR) selesai 2026-12-15. Berikutnya v0.1, dimulai dari kerangka solution. Belum ada kode produk.
- Privasi: semua inferensi lokal. Tidak ada data drawing yang keluar dari komputer pengguna secara default.
- Clean-room: pakai API resmi Autodesk lewat referensi assembly dari instalasi pengguna. JANGAN salin kode sampel, aset, ikon, atau merek Autodesk. DLL Autodesk tidak masuk repo.

## 2. Prinsip (urutan prioritas)
1. Drawing pengguna tidak boleh rusak, dan hasil harus benar dan presisi sebelum cepat. Salah satuan, CRS, atau koordinat merusak pekerjaan survei.
2. Reuse API Autodesk dan library matang sebelum menulis sendiri (lihat §5).
3. Sederhana, kecil, mudah dipahami. Pemilik tidak mereview kode baris per baris. Karena itu kebenaran dijaga oleh test otomatis, review silang agen lain (§12), dan uji beta. Ringkasan PR tetap wajib bisa dipahami pemilik.
4. Setiap perilaku punya test otomatis. Tanpa test, fitur dianggap belum ada.
5. Jangan mengarang. Jika tidak tahu (termasuk detail API Civil 3D), baca dokumen, cari sumber, atau tanya manusia.

## 3. Stack
- Bahasa: C# (ADR-001). Target framework (ADR-001): `Core` dan `Llm` **net10.0**, `Tools` dan `Host` **net10.0-windows** (AutoCAD/Civil 3D 2025–2026 berjalan di .NET 10 setelah update Autodesk; keputusan pemilik, 2026-12-15). Tidak ada multi-target ke .NET Framework 4.8.
- Referensi assembly Autodesk (ADR-009): `Tools` dan `Host` merujuk `AcCoreMgd`, `AcDbMgd`, `AcMgd` hanya dari folder instalasi AutoCAD/Civil 3D, lewat satu properti `AutodeskRefDir` di `Directory.Build.props` (nilai per mesin, bukan di repo). Copy Local = No. Assembly khusus Civil 3D dirujuk dari folder instalasi (`AeccDbMgd` dari subfolder `C3D\`, `AecBaseMgd` dari subfolder `ACA\`; terbukti di spike, lihat ADR-009). Paket NuGet tidak dipakai, termasuk paket resmi `AutoCAD.NET`, karena Civil 3D tidak punya paket resmi dan satu sumber referensi lebih sederhana (keputusan pemilik, 2026-12-15). DLL tidak masuk repo.
- CI: `Core`, `Llm`, dan test-nya dibangun di runner GitHub biasa. `Tools` dan `Host` hanya dibangun di mesin yang punya SDK/instalasi (lokal atau runner self-hosted). Status lisensi SDK untuk CI belum dijelaskan Autodesk (asumsi, periksa di ADR-009).
- UI: WPF di dalam `PaletteSet` (panel dockable, modeless) (ADR-002). View, view model, dan resource ada di proyek `Ui` (net10.0-windows, tanpa referensi Autodesk, diuji di CI); `Host` hanya lem AutoCAD (keputusan pemilik, 2026-12-15).
- LLM: Ollama via `HttpClient` ke `localhost:11434` (`/api/chat` streaming, `/api/tags` untuk deteksi model). Provider dibungkus satu antarmuka agar bisa diganti (ADR-003).
- Eksekusi: tool calling dengan JSON schema, dan structured output (`format`) bila model mendukung. LLM tidak pernah menghasilkan kode untuk dieksekusi (ADR-004).
- Dialog klarifikasi: tool khusus `ask_user` (tipe `choice`, `multi_choice`, `number`, `text`, `confirm`, `pick_in_drawing`). LLM memanggilnya seperti tool biasa, UI merender pertanyaan, jawaban pengguna kembali ke LLM sebagai hasil tool (ADR-008).
- Model: Qwen3 atau lebih baru, parameter minimal 14B (keputusan pemilik, 2026-12-15). Dukungan tool calling dan structured output tiap model diverifikasi lewat benchmark (§9), tidak diasumsikan.
- MCP: opsional, setelah MVP. Paket `ModelContextProtocol` hanya lewat ADR (ADR-007).
- Distribusi: `.bundle` dengan `PackageContents.xml` agar auto-load (ADR-006).
- Teks UI: resource `.resx`, hanya id dan en (ADR-010). Bahasa lain tidak didukung sampai ada keputusan pemilik.
- Test: xUnit + FsCheck (property-based).
- Build/CI: GitHub Actions `windows-latest`. Workflow `ci` untuk build dan test, `release` untuk paket `.bundle` dan draft release.

## 4. Struktur repo
Rencana awal (solution `.sln`, belum ada kode):
```
Core/        logika murni TANPA referensi Autodesk: registry tool, schema, validasi parameter, satuan/CRS, toleransi, geometri
Llm/         klien Ollama, loop agen (menunggu jawaban pengguna tanpa memblokir), router niat, prompt sistem, state percakapan dan rencana
Tools/       implementasi tool yang memanggil API AutoCAD/Civil 3D: query/, draw2d/, draw3d/, survey/, util/ (bagian murni `ask_user` ada di Core)
Ui/          WPF chat view dan view model, komponen dialog (tombol pilihan, input angka+satuan, kartu konfirmasi), resource id/en, pengaturan pengguna; TANPA referensi Autodesk
Host/        entry plugin dan perintah, PaletteSet, executor tool (marshaling main thread, DocumentLock, transaksi, preview, "Pilih di drawing")
Bench/       himpunan prompt uji + runner benchmark model
docs/        adr/, plan/, research/, sessions/, user/
bundle/      PackageContents.xml dan tata letak .bundle
tests/       unit test Core/Llm, fixtures bersama, integration test (butuh AutoCAD)
```
Modul rencana yang belum ada: semua di atas, plus adaptor MCP (`mcp/`, opsional) dan RAG dokumentasi (`rag/`, opsional).
Pemisahan wajib: `Core`, `Llm`, dan `Ui` tidak boleh mereferensi assembly Autodesk supaya bisa diuji di CI tanpa AutoCAD. Hanya `Tools` dan `Host` yang menyentuh API Autodesk.

Setiap modul punya `SPEC.md` (tujuan, API publik, invariant, non-goals). Ubah kode publik = ubah SPEC.md di PR yang sama.

Teks yang dilihat pengguna:
- Selalu lewat resource, tidak pernah string literal di UI.
- Kunci baru ditambahkan ke kedua file resource (id dan en). `id` adalah sumber set kunci. Test menolak kunci hilang atau tidak terpakai.
- Terjemahan en mengikuti glosarium `docs/user/GLOSSARY.md` (padanan istilah id-en, dibuat bersama resource pertama). Bila istilah berubah, ubah glosarium dulu.

## 5. Reuse vs tulis sendiri
Wajib pakai (jangan tulis ulang):
- Semua operasi drawing, COGO point, surface, alignment, profile: API .NET AutoCAD dan Civil 3D.
- JSON: `System.Text.Json`. Validasi parameter tool memakai record C# bertipe dan validator kita di `Core` (aturan satuan/rentang perlu ditulis sendiri). Tidak ada impor data ke drawing (keputusan pemilik 2026-12-17); penulis CSV ekspor titik ditulis sederhana di `Core`. Tahap awal tanpa library schema, CSV, atau Excel (ekspor CSV dulu). Bila nanti perlu, tiap paket lewat ADR dan lisensinya diperiksa dulu. Kandidat: JsonSchema.Net (MIT, tapi baca syarat biner rilisnya), CsvHelper dan ClosedXML (lisensi belum diverifikasi).
- Klien MCP/server (bila jalur B): SDK C# resmi, lewat ADR.

Memang harus ditulis sendiri (inti diferensiasi):
- Registry tool dan definisi schema, loop agen, router niat, prompt sistem, konteks ringkas drawing.
- Panel chat dan form non-chat untuk tugas berulang (surface, ekspor titik, dst.).
- Preview/konfirmasi/undo, marshaling main thread, validasi satuan dan CRS.
- Tool parametrik (saluran, culvert, patok, dst.) dan benchmark model.

Menambah dependensi baru: tulis ADR singkat (lisensi kompatibel, ukuran, aktivitas proyek, alternatif). Dependensi proprietary/berbayar dilarang (API Autodesk dikecualikan karena syarat platform, tidak didistribusikan ulang).
Risiko lisensi (bahas di ADR-005, bukan nasihat hukum): lisensi ObjectARX SDK tidak membahas proyek open source, dan melarang menyalin SDK tanpa menyertakan perjanjiannya. Proyek memakai izin tambahan AGPL §7 bagi API Autodesk (ADR-005). Jangan merilis publik sebelum teks izin §7 ditulis dan EULA Civil 3D diperiksa (ADR-005).

## 6. Aturan geometri
- LLM adalah penerjemah niat, bukan penghitung. Semua perhitungan koordinat, transformasi, dan pembuatan entity dilakukan kode, bukan model.
- Koordinat: `double`. Satuan dan CRS drawing dibaca dari drawing dan divalidasi di kode. Parameter dengan satuan ambigu ditolak atau ditanyakan, tidak ditebak.
- Dilarang membandingkan float dengan `==` atau epsilon ad hoc. Toleransi dipusatkan di satu modul (`Core`) dan didokumentasikan.
- Setiap tool wajib: validasi parameter terhadap schema dan batas wajar sebelum eksekusi, hasil terstruktur dan pesan error yang bisa dipahami model.
- Tool yang menulis ke drawing: jalan di main thread dengan `DocumentLock`, dalam satu transaksi (undo satu langkah), preview dulu lalu konfirmasi pengguna. Tool read-only tidak perlu konfirmasi.
- Jumlah tool yang dilihat model per percakapan dibatasi (router: 5–8 tool per kategori).
- Dialog klarifikasi (`ask_user`):
  - LLM hanya bertanya soal yang tidak bisa dibaca dari drawing. Yang bisa dibaca (layer, objek, satuan, CRS) dijawab tool read-only lebih dulu.
  - Prompt sistem membatasi pertanyaan: maks 3–4 per tugas, digabung dalam satu kartu bila bisa.
  - Setiap jawaban divalidasi seperti parameter tool lain (tipe, rentang, satuan eksplisit, layer/objek benar-benar ada). Pilihan bersifat saran, tidak mengurangi validasi.
  - Jangan memegang `DocumentLock` selama menunggu jawaban. Lock hanya diambil saat tool penulis dieksekusi.
  - Pengguna selalu bisa menjawab bebas (ketik sendiri), membatalkan, atau mengubah jawaban sebelum konfirmasi akhir.
  - Aksi penulisan setelah dialog tetap lewat preview, kartu konfirmasi (ringkasan aksi dan jumlah objek terdampak), dan satu transaksi.
- Siteplan sebagai objek DWG (polyline, hatch, teks, layer) didukung. Siteplan berupa gambar/PDF di luar lingkup awal (butuh model vision dan kalibrasi skala), tolak dengan penjelasan dan sarankan menjiplak dulu ke drawing.
- Operasi baru wajib punya property-based test untuk logika geometri di `Core` (input acak tidak boleh menghasilkan geometri invalid atau mengubah satuan diam-diam).
- Tool survei yang diekspor/dihitung (luas, volume, kontur) dibandingkan dengan data referensi bernilai diketahui dalam test.

## 7. PROTOKOL SKILL (WAJIB)
Skill `caveman` dan `ponytail` terpasang di Claude Code. Agen lain pakai padanan (`.gemini/skills` atau aturan setara); jika tidak setara, catat di log sesi.
Versi dan mode skill belum diverifikasi untuk repo ini: sesi pertama wajib memverifikasi dan mencatat hasilnya di log sesi (jangan menyalin angka dari proyek lain). Gemini memakai padanan berbentuk aturan di `GEMINI.md`.

Awal setiap sesi (maks 10 baris):
1. Daftar skill/plugin aktif. Baca SKILL.md `caveman` dan `ponytail` (dan turunannya: review/audit/debt/gain bila ada).
2. Ringkas 3 baris per skill: fungsi, mode, perintah. Jangan mengarang. Tidak ditemukan = katakan dan catat.
3. Pastikan mode yang diinginkan benar-benar aktif; jangan percaya perintah ganti mode tanpa verifikasi.

Pembagian:
| Skill | Berlaku | TIDAK berlaku |
|---|---|---|
| caveman (output ringkas) | status, log sesi, ringkasan antar-sesi, komentar review, laporan debug | SPEC.md, ADR, README, dokumen pengguna, laporan riset, pesan error untuk pengguna, kode dan identifier, peringatan keamanan/aksi destruktif/ambigu (pakai bahasa normal penuh) |
| ponytail (kode minimal, reuse dulu) | semua implementasi, refactor, review | mengurangi test, validasi input, error handling, validasi satuan/CRS, toleransi numerik, konfirmasi dan undo pada tool penulis, aksesibilitas UI |

Tangga ponytail sebelum menulis kode: perlu ada? sudah ada di BCL/dependensi/API Autodesk? ada fitur platform? baru tulis versi paling kecil yang benar.
Mode usulan (verifikasi setelah baca SKILL.md): ringan untuk `Core` (geometri, toleransi, validasi) dan tool penulis, standar untuk fitur umum, agresif untuk boilerplate, klien HTTP, glue WPF.
Ukur dampak, jangan percaya klaim: catat baris kode (`tokei`), jumlah dependensi (`dotnet list package`), waktu build CI, dan token per sesi per fase.

## 8. Alur setiap tugas
1. Baca SPEC.md modul terkait dan test yang ada.
2. Rencana 5 baris (caveman). Tugas > 1 sesi: pecah dulu.
3. Tangga ponytail → implementasi minimal yang benar.
   3a. Cek apakah fitur sudah ada di API Autodesk (AutoCAD/Civil 3D) atau library terpilih sebelum menulis.
4. Tulis/ubah test dulu atau bersamaan. Jalankan test lokal.
5. `ponytail-review` (bila ada) untuk over-engineering.
6. Review silang agen lain khusus KEBENARAN (satuan/CRS, threading, transaksi, edge case, presisi), bukan hanya ukuran kode.
7. CI hijau.
8. Update SPEC.md/ADR bila perlu. Tulis log sesi (§11).

## 9. Perintah (isi setelah scaffold)
- Build: `dotnet build -c Release`
- Test semua (tanpa AutoCAD): `dotnet test --filter "Category!=RequiresAutoCAD"`
- Test satu modul: `dotnet test tests/<Modul>.Tests`
- Test integrasi (butuh AutoCAD/Civil 3D terpasang, lokal saja): `dotnet test --filter "Category=RequiresAutoCAD"`
- Lint/format: `dotnet format --verify-no-changes`
- Gerbang lokal sebelum commit (sama dengan CI): format, build, lalu test tanpa AutoCAD.
- Paket bundle: `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/pack-bundle.ps1` → `dist/aiutocad.bundle`, `dist/aiutocad-<versi>.zip` + `.sha256`
- Rilis (lokal, butuh persetujuan pemilik §14): `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/release.ps1 -Tag vX.Y.Z-rc.N`
- Benchmark model (rencana, berlaku setelah `Bench` ada; akurasi pemilihan tool dan parameter per model Ollama): `dotnet run -c Release --project Bench -- --model <nama-model> --suite <nama-suite>`
- Hardware minimum (RAM/VRAM untuk model 14B) dicatat di `docs/user/HARDWARE.md` dari hasil benchmark dan uji beta (`bundle/hw-report.ps1`), bukan ditebak. **TODO** sampai ada data beta.

## 10. Definisi selesai (semua wajib)
- [ ] Test unit + property-based untuk perilaku baru lulus
- [ ] CI hijau
- [ ] Tidak ada regresi akurasi benchmark model > 3 poin persen (berlaku setelah baseline benchmark pertama ada; tinjau angka ini saat itu)
- [ ] Tool penulis baru: preview, konfirmasi, undo satu langkah, dan validasi parameter teruji
- [ ] Alur `ask_user` baru: jawaban divalidasi, batal/ubah jawaban teruji, tanpa `DocumentLock` saat menunggu, loop agen tidak memblokir UI
- [ ] SPEC.md/ADR diperbarui, bahasa normal
- [ ] Checklist skill di bawah lulus
- [ ] Manusia dapat menjelaskan perubahan dari ringkasan PR (jika tidak, sederhanakan)

Checklist skill akhir tugas: skill dibaca/aktif? tangga ponytail dijalankan dan dicatat? test tidak berkurang? dokumen manusia ditulis bahasa normal? Laporkan lulus/gagal.

## 11. Log sesi
Tulis di `docs/sessions/YYYY-MM-DD-<topik>.md` (gaya caveman, maks 15 baris): tujuan, yang selesai, keputusan, yang gagal, langkah berikut. Dipakai sebagai konteks sesi berikutnya, jangan mengandalkan memori percakapan.

## 12. Peran agen
- Claude Code: perancangan, implementasi modul inti (`Core`, `Llm`, `Tools`), refactor besar, ADR, SPEC.
- Gemini: implementasi modul pendukung (ekspor data, form non-chat), test tambahan, benchmark, dokumentasi, review silang pekerjaan Claude.
- Aturan: agen yang menulis kode tidak jadi satu-satunya reviewer kodenya. Tukar peran per PR.
- Delegasi di dalam Claude Code: coding dan tugas repetitif ke subagen Sonnet (effort medium); Opus merancang, menulis brief, membaca diff, menjalankan gerbang, commit, dan membuka PR. Subagen tidak menulis ke git.
- Batas agen lain: agen headless hanya me-review kecuali pemilik menyetujui izin menulis. Agen tanpa akses AutoCAD tidak menjalankan test `RequiresAutoCAD` dan tidak commit.
- Laporan "hijau" dari agen mana pun tidak cukup: baca diff dan jalankan gerbang sendiri.
- Pembagian ini boleh diubah manusia sesuai hasil.

## 13. Git
- Branch: `feat/<modul>-<topik>`, `fix/...`, `refactor/...`, `docs/...`, `spike/...` (spike tidak di-merge ke main; hanya hasil tulisannya)
- Commit kecil, Conventional Commits (`feat(tools): ...`).
- Main selalu hijau. Tidak ada push langsung ke main.
- PR: ringkasan 3–5 baris, risiko, test yang ditambah, hasil benchmark bila relevan.
- Perubahan yang terlihat pengguna dicatat di `CHANGELOG.md` bagian versi berikut.
- Rilis: versi di properti proyek (`Directory.Build.props`). Tag `vX.Y.Z-rc.N` (prerelease) lalu `vX.Y.Z` dibuat oleh `scripts/release.ps1` yang dijalankan lokal di mesin yang punya Civil 3D (runner GitHub tidak punya DLL Autodesk; keputusan pemilik 2026-12-16). Skrip membuat tag dan DRAFT GitHub Release berisi `.zip` (folder `.bundle`, skrip instal) + `.sha256` dan catatan dari `CHANGELOG.md`. Pemilik yang mempublikasikan. Tag non-rc ditolak tanpa `-AllowFinal` (ADR-005).

## 14. Checkpoint manusia
Wajib persetujuan manusia sebelum: menambah dependensi, mengubah target framework atau versi AutoCAD/Civil 3D minimum (saat ini 2025), menambah tool yang menulis ke drawing, mengubah schema/nama tool publik, mengubah toleransi geometri atau aturan satuan/CRS, mengaktifkan provider LLM non-lokal, menghapus test, perubahan lisensi, membuat atau mendorong tag rilis, atau menghapus branch. Review manusia rutin: tiap akhir fase + tiap 2 minggu baca ulang SPEC.md modul inti.

## 15. Dilarang
- Menyalin kode/aset/ikon/merek Autodesk atau software proprietary lain, atau menyertakan DLL Autodesk di repo.
- Dependensi proprietary/berbayar.
- Mengeksekusi kode (C#, LISP, script) yang dihasilkan LLM.
- Tool penulis tanpa konfirmasi pengguna, tanpa transaksi, atau tanpa validasi parameter.
- Mengirim data drawing atau percakapan keluar dari komputer pengguna tanpa persetujuan eksplisit pemilik dan pengguna.
- Menghapus atau melemahkan test agar CI hijau.
- Mengarang fakta (API Civil 3D, fitur Ollama, benchmark model). Tanpa sumber = tandai "asumsi".
- Aksi destruktif (hapus file/branch, force push, ubah CI secret) tanpa konfirmasi manusia.

## 16. Anggaran konteks dan token
- Satu sesi = satu tugas kecil dengan konteks terfokus (modul + SPEC + test terkait). Jangan muat seluruh repo.
- Simpan hasil riset ke `docs/research/` supaya tidak diulang.
- Akhir sesi: log sesi + ringkasan 5 baris untuk sesi berikutnya.