# 2026-12-18 v0.2.1 luas dan volume

- Tujuan: `measure_area` (per layer) dan `compute_volume` (base, pembanding, nama), disetujui pemilik. Merge PR #39 (CI hijau).
- Selesai: dua tool + uji manual 50-62 lulus (Civil 3D 2025). Benchmark v02 qwen3:14b 97,2%, sama dengan baseline. README: tabel benchmark per versi (tanpa kolom suite, permintaan pemilik). 575 test.
- Bug dari uji, dibuktikan dengan probe Ollama/diagnosa Civil 3D lalu diperbaiki:
  - 200+ layer memotong prompt diam-diam: list_layers ringkas, batas hasil tool 7000 char, ringkas riwayat 8000 char.
  - Jawaban Inggris setelah hasil tool: pengingat bahasa sementara, juga untuk teks `ask_user` (2/15 -> 0/15; 8/8 id).
  - Pertanyaan diulang dijawab dari hasil lama: hasil read-only giliran lama diganti penanda + pengingat + baris prompt (4/9 -> 0/15).
  - Volume "The surface has no point or triangle": surface tidak bertumpuk di denah (diagnosa DLL scratchpad, varian A-H). Cek batas denah sebelum kartu + catch cadangan.
  - Surface out of date ditolak; plugin tidak pernah rebuild (keputusan pemilik). Objek dihapus lalu digambar ulang tidak terdeteksi, hanya dijelaskan.
- Review silang: agy kuota habis di akhir, fallback subagen Sonnet effort low (aturan lama); semua tanpa temuan.
- Terbuka: tag v0.2.1-rc (butuh persetujuan), `**` Markdown di jawaban, INSUNITS vs satuan Civil 3D, kasus benchmark area/volume, beta tester + hardware minimum.
- Berikut: README v0.2.1, tag, lalu v0.2.x form atau v0.3.
