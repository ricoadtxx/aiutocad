# Changelog

Perubahan yang terlihat pengguna dicatat di sini.

## [Unreleased]
- Permintaan gambar dengan satuan berbeda dari satuan drawing (mis. "radius 500 mm" di drawing meter) kini diteruskan apa adanya dan ditolak dengan permintaan nilai dalam satuan drawing; sebelumnya model kadang mengonversinya sendiri.

## [0.3.0]
- Saat AIUTOCAD butuh lokasi, kartu pertanyaan kini punya tombol "Pilih di drawing": klik titik di drawing (koordinat WCS, mengikuti UCS yang sedang aktif) atau ketik sendiri `x, y`. Esc membatalkan pemilihan tanpa menutup kartu.
- AIUTOCAD kini bisa menggambar 2D: polyline, lingkaran, teks satu baris, grid garis, dan dimensi aligned. Koordinat memakai satuan drawing (satuan yang berbeda ditolak, tanpa konversi); layer yang belum ada dibuat, layer terkunci atau beku ditolak. Setiap gambar didahului kartu konfirmasi dan bisa dibatalkan dengan satu `U`. Selama kartu terbuka, preview grafis objek yang akan dibuat tampil di drawing; preview hilang saat Anda menekan Jalankan, Batal, atau Hentikan, dan saat berpindah drawing.

## [0.2.2]
- Panel AIUTOCAD kini punya tab Form untuk mengekspor titik CSV, menghitung volume, mengukur luas per layer, dan membuat TIN surface: isi kolom lalu tekan Jalankan, dengan kartu konfirmasi dan undo yang sama seperti di chat. Form tetap jalan walau Ollama mati.
- Di Civil 3D, bila satuan INSUNITS AutoCAD berbeda dengan satuan drawing Civil 3D (Drawing Settings, Units and Zone), hasil survei kini menyatakan satuan tidak diketahui dan meminta Anda menyamakannya, bukan menebak; interval kontur ditolak sampai keduanya sama. Info drawing kini juga menampilkan satuan drawing Civil 3D.
- Jawaban asisten tidak lagi menampilkan tanda bintang `**` dari format tebal.

## [0.2.1]
- Pertanyaan yang diulang (mis. "ukur luas layer UJI-LUAS" setelah Anda menambah atau menghapus objek) kini selalu membaca drawing lagi; sebelumnya asisten kadang mengulang hasil lama.
- AIUTOCAD kini menjawab dalam bahasa pesan Anda setelah membaca data dari drawing; sebelumnya kadang beralih ke bahasa Inggris.
- Drawing dengan banyak layer (ratusan) tidak lagi membuat asisten kehilangan pertanyaan Anda; daftar layer kini lebih ringkas (detail hanya untuk layer yang mati, beku, terkunci, atau berisi objek), dan hasil tool yang terlalu besar tidak lagi dikirim ke model.
- AIUTOCAD kini bisa mengukur luas dan keliling semua objek tertutup (polyline tertutup, lingkaran, elips, spline tertutup, hatch, region) pada satu layer, lengkap dengan total. Objek terbuka dilewati dan dihitung. Hanya baca, tidak mengubah drawing.
- AIUTOCAD kini bisa menghitung galian dan timbunan antara dua surface (TIN atau grid) dengan membuat TIN volume surface baru; ada kartu konfirmasi dan bisa dibatalkan dengan satu `U`. Dua surface yang tidak bertumpuk di denah ditolak dengan pesan jelas beserta batas koordinat keduanya. Surface yang out of date (objek sumbernya berubah tapi belum di-rebuild) juga ditolak dengan saran rebuild, dan statistik surface menandai surface yang out of date.
- Jawaban yang lebih panjang dari tinggi panel kini bisa digulir sampai akhir; sebelumnya gulirnya melompat per pesan dan jawaban tampak terpotong.
- Panel AIUTOCAD tidak lagi terbuka sendiri saat Civil 3D dijalankan ulang (termasuk di tab Start); buka dengan perintah `AIUTOCAD`.

## [0.2.0]
- AIUTOCAD kini bisa membuat TIN surface dari point group yang sudah ada, membaca statistik surface (elevasi, luas 2D/3D, jumlah titik dan segitiga), mengatur interval kontur lewat gaya surface baru (gaya lama tidak diubah), dan mengekspor titik ke CSV (PNEZD/PENZD).
- Setiap aksi yang mengubah drawing kini menampilkan kartu konfirmasi (ringkasan, jumlah objek, peringatan) dengan tombol Jalankan dan Batal, dan bisa dibatalkan dengan satu `U`. Ekspor yang menimpa berkas lama juga meminta konfirmasi.
- Bila tugas butuh nilai dari Anda (misalnya ukuran atau satuan), AIUTOCAD kini bertanya lewat kartu pertanyaan, bukan pertanyaan teks biasa.

## [0.1.1]
- Kartu pertanyaan diperbarui: berbingkai dengan latar sendiri, tombol Kirim biru, kotak pilihan dan centang ikut tema, dan kartu yang selesai menampilkan ikon serta status.
- Bilah atas menampilkan titik status berwarna di samping teks status, tombol Segarkan berupa ikon, dan tombol Kirim berganti Hentikan selama AIUTOCAD menjawab.
- Panel obrolan kini mengikuti tema warna AutoCAD (gelap/terang) dan berganti otomatis saat tema AutoCAD diubah; mode kontras tinggi Windows memakai warna sistem.
- Tampilan pesan diperbarui: jawaban berlabel **AIUTOCAD** (biru, tebal) dalam gelembung di kiri, pesan Anda di kanan, huruf pesan lebih besar, kotak input 3 sampai 10 baris, dan scrollbar mengikuti tema.
- Panel lebih besar saat pertama dibuka (440 x 680 px, minimum 360 x 500 px) dan isinya menyesuaikan lebar panel tanpa terpotong.

## [0.1.0]
- Ditambahkan kerangka solution (Core, Llm, Tools, Host, dan test) tanpa fitur.
- Ditambahkan perintah `AIUTOCAD` yang membuka panel obrolan AI (dockable) di AutoCAD/Civil 3D. Belum ada tool menggambar.
- Asisten kini bisa membaca info drawing (satuan, extents, jumlah objek, kode CRS), daftar layer, jumlah objek per tipe/layer, dan objek Civil 3D (surface, alignment, point group). Semua hanya baca, tidak mengubah drawing.
- Plugin kini bisa dipasang lewat paket `.bundle` (zip dengan `install.ps1`/`uninstall.ps1`) untuk Civil 3D 2025/2026 dan dimuat otomatis saat startup. Panduan di `docs/user/INSTALL.md`.
- Ditambahkan skrip `hw-report.ps1` (mengukur hardware dan kecepatan model, tanpa data drawing), panduan uji beta `docs/user/BETA-TEST.md`, dan `docs/user/HARDWARE.md` (data hardware, belum ada angka minimum).
