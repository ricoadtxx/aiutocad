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

## Keterbatasan

- Hanya jawaban pertama yang dinilai. Percakapan berlangkah banyak (membaca hasil tool lalu menjawab) belum diukur.
- Hasil berasal dari satu mesin kelas atas. Kebutuhan minimum RAM/VRAM untuk model 14B belum diketahui dan akan diukur di langkah 9 (uji beta dan dokumen hardware), misalnya di mesin penguji beta.
- Tiga run per kasus memberi gambaran awal saja. Selisih kecil (satu sampai dua kasus) masih bisa karena variasi acak model.

## Langkah berikutnya

- Jadikan angka di atas patokan aturan regresi AGENTS.md §10 (turun lebih dari 3 poin persen = regresi).
- Tambah kasus yang lebih sulit ke suite baru (mis. `v02`): permintaan berlangkah banyak, nama layer yang mirip, prompt campur bahasa, satuan yang disebut tidak lengkap.
- Pertimbangkan memperjelas deskripsi tool `list_layers` bahwa tool ini tidak menerima filter, untuk mengurangi kesalahan argumen pada qwen3:14b.
- Ukur model di mesin dengan VRAM lebih kecil untuk dokumen hardware minimum.
