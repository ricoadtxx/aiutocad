# Uji manual Host (panel AIUTOCAD)

Host belum punya test otomatis di AutoCAD. Panel ini diuji lewat daftar langkah di bawah, dijalankan sekali per perubahan Host dan hasilnya dicatat di kolom terakhir.

## Persiapan
1. Bangun Release: `dotnet build AIUTOCAD.slnx -c Release`.
2. Siapkan **salinan** drawing uji (jangan memakai drawing asli). Siapkan juga salinan kedua untuk uji pindah drawing.
3. Pastikan Ollama berjalan dan punya minimal satu model yang mendukung tool calling (mis. Qwen3 14B atau lebih baru). Cek dengan `ollama list`.
4. Buka Civil 3D 2025, buka salinan drawing pertama, lalu jalankan `NETLOAD` dan pilih `Host/bin/Release/net10.0-windows/Aiutocad.Host.dll`.

## Langkah
| No | Langkah | Hasil yang diharapkan | Hasil |
|---|---|---|---|
| 1 | Ketik `AIUTOCAD` di command line. | Panel "Asisten AIUTOCAD" muncul, status memeriksa Ollama lalu siap. | Lulus |
| 2 | Lihat daftar model di panel. | Model dari Ollama tampil; hanya model dengan dukungan tool yang bisa dipilih. | Lulus |
| 3 | Kirim pesan pendek, mis. "Halo, apa kabar?". | Jawaban muncul bertahap (streaming). Drawing tetap bisa di-pan, zoom, dan dipilih selama menunggu. | Lulus |
| 4 | Kirim pesan panjang, lalu tekan Hentikan di tengah jawaban. Jalankan `ollama ps` di terminal. | Jawaban berhenti, muncul info dibatalkan, status kembali siap. Panel bisa dipakai lagi. | Lulus setelah perbaikan (awalnya prompt berikutnya melanjutkan jawaban yang dihentikan) |
| 5 | Kirim perintah yang memancing pertanyaan, mis. "Gambarkan dinding dengan tinggi yang belum saya tentukan". | Kartu pertanyaan muncul di chat. | Lulus |
| 6 | Pada kartu, isi angka dan pilih satuan, lalu tekan Kirim. | Kartu menjadi read-only, model melanjutkan jawaban memakai nilai tadi. Tanpa satuan, Kirim tidak aktif atau menampilkan error. | Lulus |
| 7 | Pancing kartu lagi, lalu tekan Batal di kartu. | Kartu tertutup sebagai dibatalkan dan model tidak melanjutkan giliran. | Lulus |
| 8 | Pancing kartu lagi, lalu tekan Hentikan saat kartu masih terbuka. | Kartu tertutup, giliran dibatalkan, status siap. | Lulus |
| 9 | Kirim pesan panjang, lalu tutup (sembunyikan) panel saat jawaban berjalan. Buka lagi dengan `AIUTOCAD`. | Giliran berhenti saat panel ditutup. Saat dibuka lagi, status siap dan ada info dibatalkan. | Lulus |
| 10 | Kirim pesan panjang, lalu pindah ke drawing salinan kedua saat jawaban berjalan. | Giliran berhenti saat drawing aktif berganti. | Lulus |
| 11 | Ketik `AIUTOCAD` lagi saat panel sudah terbuka. | Panel yang sama ditampilkan, tidak ada panel kedua. | Lulus |
| 12 | Dock panel ke tepi jendela, tutup Civil 3D, buka lagi, NETLOAD ulang, ketik `AIUTOCAD`. | Posisi dock diingat. | Lulus |
| 13 | Ganti bahasa id lalu en (dan sebaliknya). | Seluruh teks panel berganti; pilihan bertahan setelah restart. | Lulus |
| 14 | Hentikan Ollama, lalu tekan Segarkan. | Status menunjukkan Ollama tidak terjangkau; tidak ada crash. | Belum diuji |
| 15 | Kirim pesan panjang, lalu pindah ke aplikasi Windows lain (Alt+Tab) dan kembali ke Civil 3D saat jawaban berjalan. | Jawaban tetap berjalan; giliran tidak berhenti karena drawing tidak berganti. | Lulus |
| 16 | Aktifkan auto-hide pada panel, kirim pesan panjang, lalu biarkan panel tergulung (roll-up) saat jawaban berjalan. | Catat apakah giliran berhenti. Bila berhenti, laporkan: tergulung tidak sama dengan menutup panel. | Lulus |
| 17 | Tanyakan "apa satuan drawing ini?". | Model memanggil `get_drawing_info` dan menjawab satuan yang sama dengan perintah `UNITS` (INSUNITS). | Lulus |
| 18 | Minta "tampilkan daftar layer". | Model memanggil `list_layers`; nama layer, status nyala/beku/kunci, dan jumlah objek sesuai Layer Manager. | Lulus setelah perbaikan prompt sistem (awalnya jawaban berbahasa Inggris, berlebihan, dengan tabel dan emoji) |
| 19 | Tanyakan "ada berapa LINE di layer <nama layer>?". | Model memanggil `count_objects`; angka sama dengan hasil `QSELECT` atau `SELECTSIMILAR` pada layer itu di model space. | Lulus |
| 20 | Di drawing Civil 3D yang punya surface dan alignment, tanyakan "surface dan alignment apa saja di drawing ini?". | Model memanggil `list_civil_objects`; nama surface, tipe, alignment, dan point group sesuai Prospector. | Lulus |
| 21 | Set `COLORTHEME` ke `0` (gelap), lalu buka panel dengan `AIUTOCAD`. | Panel bertema gelap: latar gelap, teks terang, semua tombol, kotak model/bahasa, daftar pilihan (dropdown), dan kotak input terbaca. Scrollbar dan kotak radio/centang yang masih terang sudah diketahui. | Lulus |
| 22 | Dengan panel terbuka, ketik `COLORTHEME` lalu `1` (terang). Kembalikan ke gelap lewat dialog `OPTIONS` > Display > Color theme. Ulangi saat panel melayang (floating) dan saat panel disembunyikan, lalu tampilkan lagi. | Panel berganti tema tanpa ditutup, lewat perintah maupun dialog Options; panel yang disembunyikan tampil dengan tema terbaru. | Lulus |
| 23 | Kirim pesan panjang, lalu ganti `COLORTHEME` saat jawaban berjalan. | Tema berganti, jawaban tetap berjalan sampai selesai, tidak ada crash. | Lulus |
| 24 | Pancing kartu pertanyaan (langkah 5) di tema gelap. Tekan Tab berpindah antar kontrol. | Teks kartu, field, tombol Kirim/Batal, dan pesan error terbaca; fokus keyboard terlihat di setiap kontrol. | Lulus |
| 25 | Aktifkan kontras tinggi Windows (Left Alt+Left Shift+Print Screen) saat panel terbuka, lalu matikan lagi. | Saat aktif, panel memakai warna kontras tinggi Windows apa pun `COLORTHEME`-nya; saat dimatikan, kembali ke tema AutoCAD. | Lulus |
| 26 | Buka panel dalam keadaan melayang (floating). Ubah ukurannya, tutup Civil 3D, buka lagi, NETLOAD, `AIUTOCAD`. Coba juga perkecil panel sampai mentok. | Ukuran awal pertama kali sekitar 440 x 680 px; setelah diubah, ukuran Anda yang dipakai saat dibuka lagi. Panel tidak bisa lebih kecil dari 360 x 500 px dan isinya tidak terpotong pada ukuran itu. | Lulus |
| 27 | Kirim beberapa pesan di tema terang lalu gelap. | Nama **AIUTOCAD** tebal berwarna biru di atas jawaban; label "Anda" redup. Jawaban AIUTOCAD di kiri dengan garis biru tipis, pesan Anda di kanan berlatar biru. Gelembung memakai hampir seluruh lebar panel, huruf pesan lebih besar, teks bisa diseleksi dan disalin. Scrollbar ikut tema. | Lulus |
| 28 | Ketik pesan panjang di kotak input (Shift+Enter untuk baris baru). | Kotak input mulai 3 baris, membesar sampai 10 baris, lalu bergulir. Enter tetap mengirim. | Lulus |
| 29 | Pancing kartu pertanyaan pilihan dan centang (mis. "buat saluran, tanyakan bentuk dan lapisan yang dipakai") di tema gelap lalu terang. Pilih jawaban dengan mouse lalu dengan keyboard (Tab, Spasi, panah). | Kartu berbingkai dengan latar sendiri; kotak radio/centang ikut tema dan tanda pilihan biru; fokus keyboard terlihat; Kirim berwarna biru (utama), Batal sekunder; Kirim tampak nonaktif tapi terbaca selama jawaban belum lengkap. | Lulus |
| 30 | Kirim kartu, lalu pancing kartu lain dan Batal, lalu satu lagi dan Hentikan. | Tiap kartu yang selesai tampak redup tapi terbaca, dengan ikon dan teks status (terkirim, dibatalkan, dihentikan). | Lulus |
| 31 | Perhatikan bilah atas saat panel dibuka, saat model menjawab, dan saat Ollama dihentikan lalu Segarkan (ikon putar). | Titik status hijau saat siap, berganti warna saat menjawab, merah saat Ollama tidak terhubung, selalu disertai teks. Tombol Segarkan berupa ikon dengan tooltip. Tombol Kirim berganti Hentikan saat model menjawab, lalu kembali Kirim. | Lulus |
| 32 | Di drawing salinan yang punya point group (3 titik atau lebih), minta "buat surface TIN bernama TES dari point group <nama>". Tekan Jalankan di kartu. | Kartu menampilkan nama surface, point group dan jumlah titik, "1 objek". Setelah Jalankan, surface TES muncul di Prospector; model melaporkan statistik yang sama dengan Surface Properties. | Lulus |
| 33 | Ulangi langkah 32 dengan nama lain, tekan Batal di kartu. | Kartu dibatalkan, tidak ada surface baru, model tidak mengulang penulisan yang sama. | Lulus |
| 34 | Ulangi langkah 32, tekan Hentikan saat kartu masih terbuka. | Kartu ditutup (dihentikan), giliran dibatalkan, tidak ada surface baru, status siap. | Lulus |
| 35 | Setelah langkah 32 berhasil, ketik `U` (undo) sekali. | Surface TES hilang dengan satu undo; titik dan point group tidak berubah. | Lulus |
| 36 | Minta pembuatan surface, tunggu kartu muncul, pindah ke drawing lain, lalu tekan Jalankan (bila masih bisa). | Giliran berhenti saat drawing berganti; bila tetap sempat dijalankan, tidak ada yang ditulis dan model diberi tahu. | Lulus |
| 37 | Minta surface dengan nama yang sudah ada, dan dengan point group yang tidak ada. | Tidak ada kartu; model melaporkan nama yang sudah ada atau daftar point group yang ada. | Lulus |
| 38 | Pada drawing referensi (grid 3x3 titik, spasi 10, Z 100 sampai 102, point group AIUS_PG), tanyakan "statistik surface AIUS_TIN". | Jumlah titik 9, segitiga 8, elevasi min 100, maks 102, rata-rata 101, luas 2D 400, luas 3D 401,995, dengan satuan sama dengan satuan drawing. Tanpa kartu. | Lulus |
| 39 | Minta "set interval kontur surface TES minor 0,5 major 2,5 m" pada drawing berunit meter. Tekan Jalankan. | Kartu menyebut gaya baru "AIUTOCAD TES 0.5-2.5 m" dan peringatan gaya lama tidak diubah. Setelah Jalankan, surface memakai gaya baru dengan kontur terlihat; gaya lama dan surface lain yang memakainya tidak berubah (cek Settings > Surface > Surface Styles). | Lulus |
| 40 | Minta interval kontur dengan satuan yang berbeda dari satuan drawing (mis. cm pada drawing meter), lalu tanpa satuan. | Ditolak tanpa kartu; model bertanya satuan ke pengguna, tidak mengonversi sendiri. | Lulus |
| 41 | Ulangi langkah 39 dengan interval yang sama, lalu satu undo (`U`). | Gaya yang sama dipakai ulang (tidak ada gaya kedua). Undo sekali mengembalikan surface ke gaya sebelumnya dan menghapus gaya baru. | Lulus |
| 42 | Minta ekspor titik ke `C:\Users\<anda>\Documents\titik-tes.csv` format PNEZD. | Tanpa kartu; berkas dibuat, jumlah baris sama dengan jumlah titik, kolom sesuai format, tanpa BOM, tanpa berkas .tmp tersisa. Drawing tidak berubah (undo tidak punya langkah baru). | Lulus |
| 43 | Ulangi langkah 42 tanpa menyebut timpa. | Ditolak: berkas sudah ada; model menanyakan apakah boleh menimpa. Isi berkas lama tidak berubah. | Lulus |
| 44 | Jawab boleh menimpa. | Kartu muncul dengan nama berkas, jumlah titik, dan peringatan berkas akan ditimpa; berkas baru ditulis hanya setelah Jalankan. Batal = berkas lama utuh. | Lulus |
| 45 | Ekspor point group yang deskripsinya diawali `=`, `+`, `-` atau `@`, lalu buka CSV di Excel. | Deskripsi tampil sebagai teks dengan awalan `'`, tidak dihitung sebagai rumus. Ekspor satu point group hanya memuat titik grup itu. | Lulus |
| 46 | Minta jawaban yang lebih panjang dari tinggi panel (mis. ringkasan semua layer di drawing dengan banyak layer), lalu gulir dengan roda mouse dan scrollbar. | Seluruh jawaban bisa digulir sampai baris terakhir, tanpa bagian yang terlompati atau terpotong. Selama jawaban masih mengalir dan Anda di dasar, panel tetap ikut ke bawah; bila Anda sudah menggulir ke atas, panel tidak menarik Anda ke bawah. | Lulus |
| 47 | Pasang bundle dari cabang ini (`scripts/pack-bundle.ps1`, lalu `install.ps1`). Hanya satu Civil 3D yang terbuka. Buka panel, lalu tutup Civil 3D dengan panel masih terbuka. Buka Civil 3D lagi, tutup lagi, lalu buka sekali lagi. | Profil lama masih menyimpan perintah pemulih lama, jadi panel boleh muncul sekali pada startup pertama setelah pasang. Pada startup berikutnya panel tidak muncul di tab Start maupun saat drawing dibuka. Perintah `AIUTOCAD` membukanya seperti biasa. | Lulus |
| 48 | Buka panel di drawing yang ada perubahan belum disimpan, ketik `QUIT`, lalu tekan Cancel pada dialog simpan. | Civil 3D tetap terbuka, panel tetap tampil, dan jawaban yang sedang berjalan tidak terhenti. | Lulus |
| 49 | Pindahkan panel (dock kiri/kanan atau ubah ukuran), tutup panel dengan tombol X, tutup Civil 3D, buka lagi, lalu jalankan `AIUTOCAD`. | Panel muncul di posisi dan ukuran terakhir. | Lulus |
| 50 | Siapkan layer `UJI-LUAS` berisi polyline tertutup 10 x 20 dan lingkaran r = 5 (satuan drawing m). Minta: "ukur luas layer UJI-LUAS". | Tanpa kartu konfirmasi. Jumlah objek 2, luas polyline 200 dan keliling 60, lingkaran luas 78,5398 dan keliling 31,4159, total luas 278,5398 m2, satuan m. | Lulus |
| 51 | Tambahkan satu polyline terbuka (tidak tertutup) ke layer `UJI-LUAS`, lalu ulangi pengukuran. | Hasil sama seperti baris 50, dengan `skipped_open` 1. Polyline terbuka tidak ikut dijumlah. | Lulus |
| 52 | Minta: "ukur luas layer TIDAK-ADA". | Ditolak dengan pesan layer tidak ditemukan beserta daftar layer yang ada. Drawing tidak berubah. | Lulus |
| 53 | Siapkan dua TIN surface datar di atas persegi 10 x 10 m, selisih tinggi 2 m (mis. `EG` di elevasi 0, `FG` di elevasi 2). Minta: "hitung volume antara EG dan FG, simpan sebagai VOL-UJI". Pada kartu konfirmasi tekan Batal. | Kartu menampilkan surface dasar, surface pembanding, dan surface volume baru. Setelah Batal tidak ada surface `VOL-UJI` dan drawing tidak berubah. | Belum diuji |
| 54 | Ulangi permintaan baris 53, lalu tekan Jalankan. | Surface volume `VOL-UJI` muncul. Hasil: galian 0, timbunan 200 m3, netto 200 m3 (FG di atas EG), satuan m3. Nilainya sama dengan properti surface (Volumes Dashboard) di Civil 3D. | Belum diuji |
| 55 | Ketik `U` setelah baris 54. | Surface `VOL-UJI` hilang dalam satu langkah undo. | Belum diuji |
| 56 | Ulangi permintaan baris 53 dengan nama `EG` (sudah dipakai), lalu dengan base dan pembanding sama (`EG` dan `EG`). | Keduanya ditolak dengan pesan jelas (nama sudah ada; base harus beda dengan pembanding). Tidak ada kartu konfirmasi dan drawing tidak berubah. | Belum diuji |
| 57 | Di layer `UJI-LUAS` gambar polyline 10 x 10 yang titik terakhirnya di-snap ke titik pertama (tanpa opsi Close), lalu ukur lagi. | Polyline itu ikut diukur (luas 100, keliling 40), tidak masuk `skipped_open`. | Belum diuji |
| 58 | Di drawing dengan 200+ layer, minta "ukur luas layer UJI-LUAS", lalu "layer mana saja yang warnanya 92?", lalu "tampilkan semua layer". | Jawaban berbahasa Indonesia, teks biasa, nilai benar (luas sesuai, daftar layer warna 92 lengkap). "Tampilkan semua layer" dijawab ringkas tanpa bertele-tele dan pertanyaan tidak hilang. | Lulus |
| 59 | Tanyakan dalam bahasa Indonesia lima kali (boleh kalimat berbeda), mis. "ukur luas layer UJI-LUAS", "berapa luas total di layer UJI-LUAS?", "tampilkan daftar layer". Lalu sekali dalam bahasa Inggris: "How many layers are there?". | Semua jawaban bahasa Indonesia mengikuti bahasa Indonesia; jawaban pertanyaan Inggris dalam bahasa Inggris. | Belum diuji |
| 60 | Layer `UJI-LUAS` berisi satu polyline tertutup. Minta "ukur luas layer UJI-LUAS". Tambahkan satu lingkaran di layer itu, lalu ketik permintaan yang sama persis. Hapus lingkaran itu, lalu tanyakan "berapa luas layer UJI-LUAS sekarang?". | Setiap jawaban mengikuti isi drawing saat itu: jumlah objek dan total luas naik setelah lingkaran ditambah, lalu kembali setelah dihapus. Tidak ada jawaban yang mengulang hasil lama. | Belum diuji |
| 61 | Geser `EG` ke samping sehingga tidak bertumpuk dengan `FG` di denah (mis. X −15,9..−5,9 dan 0..10). Minta: "hitung volume antara EG dan FG, simpan sebagai VOL-UJI2". | Ditolak sebelum kartu konfirmasi, dengan penjelasan bahwa kedua surface tidak bertumpuk beserta batas koordinatnya. Tidak ada surface baru dan drawing tidak berubah. | Belum diuji |

## Catatan
Catat versi Civil 3D, model Ollama, dan tanggal uji di bagian bawah file ini atau di log sesi.

Hasil uji pemilik: Civil 3D 2025, 2026-12-16.
