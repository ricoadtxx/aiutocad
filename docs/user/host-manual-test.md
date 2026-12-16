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
| 1 | Ketik `AIUTOCAD` di command line. | Panel "Asisten AIUTOCAD" muncul, status memeriksa Ollama lalu siap. | |
| 2 | Lihat daftar model di panel. | Model dari Ollama tampil; hanya model dengan dukungan tool yang bisa dipilih. | |
| 3 | Kirim pesan pendek, mis. "Halo, apa kabar?". | Jawaban muncul bertahap (streaming). Drawing tetap bisa di-pan, zoom, dan dipilih selama menunggu. | |
| 4 | Kirim pesan panjang, lalu tekan Hentikan di tengah jawaban. Jalankan `ollama ps` di terminal. | Jawaban berhenti, muncul info dibatalkan, status kembali siap. Panel bisa dipakai lagi. | |
| 5 | Kirim perintah yang memancing pertanyaan, mis. "Gambarkan dinding dengan tinggi yang belum saya tentukan". | Kartu pertanyaan muncul di chat. | |
| 6 | Pada kartu, isi angka dan pilih satuan, lalu tekan Kirim. | Kartu menjadi read-only, model melanjutkan jawaban memakai nilai tadi. Tanpa satuan, Kirim tidak aktif atau menampilkan error. | |
| 7 | Pancing kartu lagi, lalu tekan Batal di kartu. | Kartu tertutup sebagai dibatalkan dan model tidak melanjutkan giliran. | |
| 8 | Pancing kartu lagi, lalu tekan Hentikan saat kartu masih terbuka. | Kartu tertutup, giliran dibatalkan, status siap. | |
| 9 | Kirim pesan panjang, lalu tutup (sembunyikan) panel saat jawaban berjalan. Buka lagi dengan `AIUTOCAD`. | Giliran berhenti saat panel ditutup. Saat dibuka lagi, status siap dan ada info dibatalkan. | |
| 10 | Kirim pesan panjang, lalu pindah ke drawing salinan kedua saat jawaban berjalan. | Giliran berhenti saat drawing aktif berganti. | |
| 11 | Ketik `AIUTOCAD` lagi saat panel sudah terbuka. | Panel yang sama ditampilkan, tidak ada panel kedua. | |
| 12 | Dock panel ke tepi jendela, tutup Civil 3D, buka lagi, NETLOAD ulang, ketik `AIUTOCAD`. | Posisi dock diingat. | |
| 13 | Ganti bahasa id lalu en (dan sebaliknya). | Seluruh teks panel berganti; pilihan bertahan setelah restart. | |
| 14 | Hentikan Ollama, lalu tekan Segarkan. | Status menunjukkan Ollama tidak terjangkau; tidak ada crash. | |
| 15 | Kirim pesan panjang, lalu pindah ke aplikasi Windows lain (Alt+Tab) dan kembali ke Civil 3D saat jawaban berjalan. | Jawaban tetap berjalan; giliran tidak berhenti karena drawing tidak berganti. | |
| 16 | Aktifkan auto-hide pada panel, kirim pesan panjang, lalu biarkan panel tergulung (roll-up) saat jawaban berjalan. | Catat apakah giliran berhenti. Bila berhenti, laporkan: tergulung tidak sama dengan menutup panel. | |

## Catatan
Catat versi Civil 3D, model Ollama, dan tanggal uji di bagian bawah file ini atau di log sesi.
