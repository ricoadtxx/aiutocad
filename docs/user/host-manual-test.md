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

## Catatan
Catat versi Civil 3D, model Ollama, dan tanggal uji di bagian bawah file ini atau di log sesi.

Hasil uji pemilik: Civil 3D 2025, 2026-12-16.
