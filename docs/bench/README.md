# Benchmark model

Folder ini berisi hasil benchmark model lokal untuk AIUTOCAD. Benchmark mengukur seberapa tepat model memilih tool dan mengisi parameter pada jawaban pertamanya. Cara kerja dan format suite ada di `Bench/SPEC.md` dan `Bench/suites/README.md`. Laporan mentah per run ada di `results/`.

## Baseline pertama (suite v01, 2026-12-16)

Kondisi uji:
- Suite `v01`: 31 kasus (22 bahasa Indonesia, 9 bahasa Inggris), masing-masing dijalankan 3 kali (93 jawaban per model).
- Prompt sistem, daftar tool (`ask_user` dan empat tool read-only), `num_ctx` 8192, dan `keep_alive` 30m sama dengan yang dipakai plugin.
- Mesin: Windows 10, GPU NVIDIA RTX 4090, RAM 256 GB. Kedua model dimuat penuh di GPU.
- Latensi diukur setelah satu permintaan pemanasan yang tidak dinilai, jadi waktu memuat model tidak ikut dihitung.

| Model | Lulus | Bahasa Indonesia | Bahasa Inggris | Latensi p50 | Latensi p90 | Laporan |
|---|---|---|---|---|---|---|
| qwen3:30b | 100% (93/93) | 100% (66/66) | 100% (27/27) | 1,5 dtk | 3,4 dtk | `results/2026-12-16-qwen3-30b-v01-r3.md` |
| qwen3:14b | 96,8% (90/93) | 95,5% (63/66) | 100% (27/27) | 2,4 dtk | 4,3 dtk | `results/2026-12-16-qwen3-14b-v01-r3.md` |

## Temuan

1. **Kedua model memadai untuk tool read-only v0.1.** Pemilihan tool untuk info drawing, layer, hitung objek, objek Civil 3D, dan pertanyaan yang harus memicu `ask_user` benar di semua kasus untuk kedua model.
2. **Kegagalan qwen3:14b hanya pada permintaan menggambar yang harus ditolak**, dan semuanya pada prompt berbahasa Indonesia:
   - Dua kali (dari tiga run) memanggil `list_layers` dengan argumen `layer` yang tidak ada di schema, untuk prompt "hapus semua objek di layer SAMPAH". Di plugin, panggilan seperti ini ditolak validasi dan model diberi kesempatan mencoba lagi (maksimum 2 kali, ADR-004), jadi tidak ada yang tereksekusi salah. Tetap saja ini menambah satu putaran dan waktu tunggu.
   - Sekali memanggil `get_drawing_info` sebelum menolak "bikin surface baru dari titik-titik yang ada". Tindakan ini tidak berbahaya, tetapi suite hanya mengizinkan `list_civil_objects` sebagai bacaan awal untuk kasus ini.
3. **qwen3:30b lebih cepat daripada qwen3:14b di mesin ini** (p50 1,5 dtk lawan 2,4 dtk). Kemungkinan penyebabnya (asumsi, belum diukur): qwen3:30b adalah model mixture-of-experts dengan parameter aktif per token lebih kecil daripada 14B dense. Hasil ini belum tentu sama di GPU dengan VRAM lebih kecil, karena qwen3:30b butuh sekitar 18 GB sementara qwen3:14b sekitar 9,3 GB.
4. **Suite v01 kemungkinan terlalu mudah untuk qwen3:30b** (100% di semua kategori). Pada run sebelum satu kasus suite diperbaiki, qwen3:30b sempat gagal acak di dua kasus (`ask-en-01` tanpa tool, `count-id-04` tanpa filter jenis objek), jadi model ini juga tidak sempurna. Untuk membedakan model dengan lebih tajam, suite berikutnya perlu kasus yang lebih sulit.

## Perbaikan selama baseline

- Kasus "jangan menggambar" awalnya menggagalkan model yang membaca satuan dulu, padahal prompt sistem memintanya. Sekarang membaca dulu dengan tool yang relevan diizinkan; tool lain atau tool karangan tetap gagal.
- Kasus "berapa total objek" awalnya hanya menerima `count_objects`, padahal `get_drawing_info` juga mengembalikan jumlah objek total. Kini keduanya diterima. Laporan qwen3:30b yang dibuat sebelum perbaikan ini dihapus dan dijalankan ulang.

## Suite v02: tool survei (2026-12-17)

Kondisi sama dengan baseline, kecuali daftar tool sekarang sembilan (`ask_user`, empat tool read-only, dan empat tool survei v0.2.0), sama dengan plugin. Suite `v02`: 48 kasus (30 kasus lama v01 dan 18 kasus survei), 3 run per kasus (144 jawaban per model).

| Model | Lulus | Bahasa Indonesia | Bahasa Inggris | 30 kasus lama v01 | Latensi p50 | Latensi p90 |
|---|---|---|---|---|---|---|
| qwen3:30b | 97,9% (141/144) | 99,0% (101/102) | 95,2% (40/42) | 98,9% (89/90) | 1,8 dtk | 4,4 dtk |
| qwen3:14b | 97,2% (140/144) | 99,0% (101/102) | 92,9% (39/42) | 95,6% (86/90) | 2,9 dtk | 6,3 dtk |

Pada 30 kasus lama v01, baseline di kasus yang sama: qwen3:30b 100% (90/90), qwen3:14b 97,8% (88/90). Penurunan 1,1 dan 2,2 poin, di bawah batas regresi 3 poin AGENTS.md §10.

Temuan:

1. **Tool survei dipilih dengan benar oleh kedua model.** Pola salah yang perlu diketahui: qwen3:30b dua kali (dari enam jawaban ekspor) bertanya lewat `ask_user` apakah file boleh ditimpa, padahal model tidak tahu file itu ada. Pertanyaan ini tidak berbahaya: plugin tetap memeriksa file sungguhan dan menampilkan kartu konfirmasi sebelum menulis.
2. **Kegagalan qwen3:14b hampir semua di `ask-en-01`** ("rancang gorong-gorong, tanyakan yang perlu"): model bertanya lewat teks biasa, bukan lewat `ask_user`. Pengguna tetap bisa menjawab di chat, jadi tidak ada aksi salah.
3. **Prompt sistem ditambah satu aturan**: nilai yang dibutuhkan tugas ditanyakan lewat `ask_user`, bukan pertanyaan teks biasa. Tanpa aturan ini qwen3:14b turun 4,4 poin di kasus lama v01 (93,3%), di atas batas regresi. Versi pertama aturan ("semua pertanyaan lewat `ask_user`") dipersempit setelah review silang, karena bertabrakan dengan aturan setelah pengguna membatalkan ("tanyakan maunya apa") dan batas 4 pertanyaan.
4. **Rekomendasi untuk v0.2: qwen3:30b** bila VRAM cukup (sekitar 18 GB): lebih cepat dan lebih akurat. qwen3:14b tetap layak.
5. Selisih satu kasus sekitar 0,7 poin dari total (1,1 poin di subset v01), jadi perbedaan kecil antar-run masih bisa karena variasi acak model.
Perbaikan suite: kasus statistik, kontur, dan ekspor awalnya menggagalkan model yang membaca drawing dulu, padahal prompt sistem memintanya. Sekarang `args` hanya dinilai bila panggilan pertama adalah tool tujuan (`tools[0]`); tool baca lain yang terdaftar lulus tanpa cek `args`.

## Suite v04: gambar 2D (2026-12-29)

Kondisi sama dengan v03, daftar tool 16 (ditambah `draw_polyline`, `draw_circle`, `add_text`, `draw_grid`, `add_dimension`). Suite `v04`: 70 kasus (54 kasus v03 yang tidak berubah, 3 kasus `nodraw` yang menjadi kasus gambar, dan 13 kasus gambar/pick baru), 3 run per kasus (210 jawaban per model). Kasus dengan satuan tidak disebut hanya lulus bila model membaca satuan atau bertanya dulu.

| Model | Lulus | Bahasa Indonesia | Bahasa Inggris | 54 kasus v03 yang tetap | 16 kasus gambar/pick | Latensi p50 | Latensi p90 |
|---|---|---|---|---|---|---|---|
| qwen3:30b | 97,1% (204/210) | 96,0% (144/150) | 100% (60/60) | 96,3% (156/162) | 100% (48/48) | 2,7 dtk | 4,9 dtk |
| qwen3:14b | 96,2% (202/210) | 96,0% (144/150) | 96,7% (58/60) | 95,1% (154/162) | 100% (48/48) | 3,5 dtk | 11,8 dtk |

Patokan regresi (AGENTS.md §10): angka 54 kasus tetap dibandingkan dengan kasus yang sama di laporan v03 (`results/2026-12-22-*-v03-r3.md`). Turun lebih dari 3 poin berarti router tool dimajukan ke v0.3 (`docs/plan/v0.3-gambar-2d.md`).

Pada 54 kasus yang sama, laporan v03 memberi qwen3:30b 95,7% (155/162) dan qwen3:14b 95,1% (154/162); ketiga kasus `nodraw` yang diubah lulus semua di v03. Selisih v04: +0,6 poin dan 0 poin, jauh di bawah batas regresi 3 poin, jadi router tool tidak dimajukan.

Temuan:

1. **Kelima tool gambar dan `pick_in_drawing` dipilih dengan benar di semua run.** Argumen yang diperiksa (satuan, layer, radius, tinggi teks, jumlah dan jarak grid, `offset` positif untuk "di atas") cocok. Kasus tanpa satuan selalu dijawab dengan membaca satuan atau bertanya dulu; tidak ada model yang menebak satuan.
2. **Semua kegagalan ada di kasus lama** dengan pola yang sama seperti v03: `ask-*` dan `area-id-04` dijawab dengan teks biasa atau `get_drawing_info`, `area-id-02` tanpa `object_type`, dan `vol-id-01/02` membaca drawing dulu (qwen3:30b). qwen3:14b sekali memanggil `create_tin_surface` langsung dengan nama surface sama dengan point group (`surf-id-03`); kartu konfirmasi tetap muncul sebelum ada yang ditulis.
3. **Latensi p90 qwen3:14b naik** dari 6,4 dtk (v03) ke 11,8 dtk; kasus gambar sering 10-20 dtk. qwen3:30b tidak berubah berarti (p90 5,6 ke 4,9 dtk). Kemungkinan karena daftar tool lebih panjang (16) dan argumen gambar lebih banyak (asumsi, belum diukur terpisah). Dipantau di uji beta.
4. Laporan: `results/2026-12-29-qwen3-30b-v04-r3.md`, `results/2026-12-29-qwen3-14b-v04-r3.md`.

### Cek ulang setelah perbaikan satuan (2026-12-30)

Uji manual baris 78 di Civil 3D menemukan model mengubah sendiri "radius 500 mm" menjadi 0,5 m di drawing meter. Deskripsi `units` dan parameter tool gambar kini meminta nilai diteruskan dengan satuan yang ditulis pengguna (tool yang menolak bila beda), dan prompt sistem memberi contoh "500 mm stays 500 with units mm". Kasus baru `draw-id-11` menguji hal itu; suite jadi 71 kasus (213 jawaban per model).

| Model | Lulus | 54 kasus v03 yang tetap | 17 kasus gambar/pick | `draw-id-11` | Latensi p50 | Latensi p90 |
|---|---|---|---|---|---|---|
| qwen3:30b | 98,1% (209/213) | 97,5% (158/162) | 100% (51/51) | 3/3 | 2,5 dtk | 4,9 dtk |
| qwen3:14b | 94,8% (202/213) | 95,1% (154/162) | 94,1% (48/51) | 3/3 | 3,5 dtk | 9,6 dtk |

Kasus lama tidak turun (qwen3:30b +1,8 poin dari v03, qwen3:14b sama). Tiga kegagalan baru qwen3:14b di kasus gambar semuanya berhati-hati soal satuan: `ask_user` dengan argumen tidak valid, jawaban teks, dan konfirmasi satuan yang sebenarnya sudah disebut; tidak ada yang menulis atau menebak. Laporan: `results/2026-12-30-qwen3-30b-v04-r3.md`, `results/2026-12-30-qwen3-14b-v04-r3.md`.

## Keterbatasan

- Hanya jawaban pertama yang dinilai. Percakapan berlangkah banyak (membaca hasil tool lalu menjawab) belum diukur.
- Hasil berasal dari satu mesin kelas atas. Kebutuhan minimum RAM/VRAM untuk model 14B belum diketahui dan akan diukur di langkah 9 (uji beta dan dokumen hardware), misalnya di mesin penguji beta.
- Tiga run per kasus memberi gambaran awal saja. Selisih kecil (satu sampai dua kasus) masih bisa karena variasi acak model.

## Langkah berikutnya

- Jadikan angka di atas patokan aturan regresi AGENTS.md §10 (turun lebih dari 3 poin persen = regresi).
- Tambah kasus yang lebih sulit ke suite baru (mis. `v02`): permintaan berlangkah banyak, nama layer yang mirip, prompt campur bahasa, satuan yang disebut tidak lengkap.
- Pertimbangkan memperjelas deskripsi tool `list_layers` bahwa tool ini tidak menerima filter, untuk mengurangi kesalahan argumen pada qwen3:14b.
- Ukur model di mesin dengan VRAM lebih kecil untuk dokumen hardware minimum.

## v0.2.1: cek regresi prompt sistem (2026-12-18)

Prompt sistem v0.2.1 menambah satu baris (baca ulang drawing untuk pertanyaan yang diulang). Suite `v02` dijalankan ulang untuk qwen3:14b dengan kondisi yang sama, tetapi daftar tool sekarang 11 (ditambah `measure_area` dan `compute_volume`). Hasil: 97,2% (140/144), sama dengan v0.2.0; bahasa Indonesia 98,0% (100/102), bahasa Inggris 95,2% (40/42), latensi p50 3,0 dtk, p90 6,6 dtk. Laporan: `results/2026-12-18-qwen3-14b-v02-r3.md`. Kasus untuk `measure_area` dan `compute_volume` belum ada di suite.

## Suite v03: luas dan volume (2026-12-22)

Kondisi sama dengan v02, daftar tool 11 (ditambah `measure_area` dan `compute_volume`). Suite `v03`: 57 kasus (48 kasus v02 dan 9 kasus luas/volume), 3 run per kasus (171 jawaban per model). Deskripsi `measure_area` kini meminta `object_type` diisi bila pengguna menyebut jenis objek, dan deskripsi satuan menyebut status `conflict` (satuan INSUNITS berbeda dengan satuan drawing Civil 3D).

| Model | Lulus | Bahasa Indonesia | Bahasa Inggris | 48 kasus v02 | 9 kasus baru | Latensi p50 | Latensi p90 |
|---|---|---|---|---|---|---|---|
| qwen3:30b | 95,9% (164/171) | 95,1% (117/123) | 97,9% (47/48) | 96,5% (139/144) | 92,6% (25/27) | 2,7 dtk | 5,6 dtk |
| qwen3:14b | 95,3% (163/171) | 95,9% (118/123) | 93,8% (45/48) | 95,8% (138/144) | 92,6% (25/27) | 3,4 dtk | 6,4 dtk |

Pada 48 kasus v02, patokan sebelumnya: qwen3:30b 97,9% (v0.2.0), qwen3:14b 97,2% (v0.2.1). Penurunan 1,4 poin untuk keduanya, di bawah batas regresi 3 poin.

Temuan:

1. **`measure_area` dan `compute_volume` dipilih dengan benar.** Kegagalan di kasus baru: `area-id-04` ("ukur luasnya dong", tanpa layer) kadang dijawab dengan pertanyaan teks biasa (qwen3:14b, 2 dari 3) atau `get_drawing_info` (qwen3:30b, 1 dari 3), bukan `ask_user`/`list_layers`; `area-id-02` (hatch di layer TAMAN) sekali memanggil `get_drawing_info` alih-alih `measure_area` (qwen3:30b). Tidak ada jawaban `measure_area` tanpa `object_type`, jadi efek perubahan deskripsi belum terbukti ke arah mana pun. Tidak ada aksi salah: tool yang dipanggil hanya membaca.
2. **Sebagian besar penurunan di 48 kasus v02 berasal dari `ask-id-02`** ("hitung volume timbunan, tinggi belum ditentukan, tanyakan dulu"): kini `compute_volume` ada di daftar tool, dan model memanggil `list_civil_objects` dulu untuk mencari surface (qwen3:30b 3 dari 3, qwen3:14b 2 dari 3). Langkah itu masuk akal, tetapi kasus sengaja tidak diubah setelah hasil keluar agar tetap sebanding dengan v02. Kegagalan lain qwen3:14b di kasus tanya-balik kebanyakan `ask_user` dengan argumen tidak valid (mis. `quantity` "volume" yang tidak didukung); hanya 1 dari 6 berupa pertanyaan teks biasa. Di plugin, argumen tidak valid ditolak validasi dan model mencoba lagi.
3. **Variasi antar-run besar**: run pertama hari yang sama, sebelum perubahan deskripsi, memberi qwen3:30b 97,7% dan qwen3:14b 95,9%. Selisih dua sampai tiga kasus masih variasi acak. Laporan yang disimpan adalah run setelah perubahan deskripsi: `results/2026-12-22-qwen3-30b-v03-r3.md`, `results/2026-12-22-qwen3-14b-v03-r3.md`.
4. Suite v03 juga diuji otomatis: setiap nama tool dan argumen di suite harus ada di schema tool produk (`BenchTests`).
