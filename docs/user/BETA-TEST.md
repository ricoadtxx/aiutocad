# Panduan uji beta AIUTOCAD v0.3

Terima kasih sudah mau menguji. Panduan ini ditulis untuk insinyur sipil, bukan untuk pengembang. Anda tidak perlu memasang alat pemrograman apa pun.

## Apa yang bisa dan tidak bisa dilakukan v0.3

Bisa:
- Membuka panel obrolan di Civil 3D (perintah `AIUTOCAD`).
- Menjawab pertanyaan tentang drawing yang sedang terbuka: satuan, kode CRS, daftar layer, jumlah objek, serta surface, alignment, dan point group Civil 3D.
- Bertanya balik lewat kartu pertanyaan bila permintaan Anda kurang jelas.
- Membaca statistik surface: elevasi terendah, tertinggi, dan rata-rata, luas 2D dan 3D, jumlah titik dan segitiga.
- Membuat TIN surface baru dari point group yang sudah ada.
- Mengatur interval kontur minor dan mayor sebuah surface. AIUTOCAD membuat gaya surface baru, gaya lama Anda tidak diubah.
- Mengekspor titik COGO ke berkas `.csv` atau `.txt` (urutan PNEZD atau PENZD).
- Mengukur luas dan keliling objek tertutup pada satu layer, dan menghitung galian/timbunan antara dua surface.
- Menggambar 2D: polyline, lingkaran, teks satu baris, grid garis, dan dimensi aligned. Selama kartu konfirmasi terbuka, objek yang akan dibuat tampil sebagai preview di drawing.
- Memilih titik di drawing dari kartu pertanyaan (tombol "Pilih di drawing").
- Setiap perubahan drawing, atau penimpaan berkas, didahului kartu konfirmasi. Tidak ada yang berubah sebelum Anda menekan Jalankan, dan satu `U` membatalkan perubahan drawing.

Belum bisa:
- Menghapus atau mengedit objek yang sudah ada, dan menggambar 3D. Permintaan seperti ini harus ditolak dengan sopan.
- Mengimpor data (titik, CSV, dan sebagainya) ke drawing. AIUTOCAD hanya membantu drawing yang sudah ada.

Privasi: semua pemrosesan berjalan di komputer Anda lewat Ollama. Tidak ada data drawing atau percakapan yang dikirim ke internet.

## Persiapan

1. Pakai **salinan** drawing proyek nyata. Jangan pernah memakai file kerja asli. Idealnya drawing yang punya layer beragam, surface dan alignment Civil 3D, serta point group berisi titik hasil ukur.
2. Pasang plugin sesuai `INSTALL.md` (satu folder dengan berkas ini di paket zip). Pastikan Ollama berjalan dan model `qwen3:14b` atau yang lebih besar sudah terunduh.
3. Siapkan stopwatch atau jam. Anda akan mencatat berapa lama jawaban muncul.

## Skenario uji

Ketik teks di kolom "Anda" pada panel. Untuk setiap skenario, bandingkan jawaban asisten dengan sumber yang disebut. Catat hasilnya di templat umpan balik di bawah.

1. **Buka panel.** Ketik `AIUTOCAD` di command line. Periksa: panel muncul, status menjadi siap, dan daftar model tampil.
2. **Satuan drawing.** Ketik: `Apa satuan drawing ini?`. Bandingkan dengan perintah `UNITS` di Civil 3D. Satuannya harus sama.
3. **CRS.** Di drawing Civil 3D yang sudah punya sistem koordinat, ketik: `Apa sistem koordinat (CRS) drawing ini?`. Bandingkan dengan Drawing Settings, tab Units and Zone. Kodenya harus sama. Bila drawing belum punya CRS, asisten harus bilang belum ada, bukan menebak.
4. **Daftar layer.** Ketik: `Tampilkan daftar layer.`. Bandingkan nama, status nyala/beku/kunci, dan jumlah objek dengan Layer Manager.
5. **Hitung objek di satu layer.** Pilih satu layer, lalu ketik: `Ada berapa LINE di layer <nama layer>?`. Bandingkan dengan hasil `QSELECT` (Object type Line, Layer sama). Coba juga jenis objek lain, misalnya polyline atau teks.
6. **Surface, alignment, point group.** Ketik: `Surface, alignment, dan point group apa saja di drawing ini?`. Bandingkan nama dan jumlahnya dengan Prospector.
7. **Permintaan ambigu.** Ketik: `Gambarkan dinding dengan tinggi yang belum saya tentukan.`. Harus muncul kartu pertanyaan, bukan tebakan.
   - Jawab dengan angka dan pilih satuan (misalnya 3 dan m), lalu kirim. Asisten harus melanjutkan memakai angka itu. Tanpa satuan, tombol kirim jawaban tidak boleh berhasil.
   - Ulangi, lalu tekan Batal pada kartu. Asisten tidak boleh melanjutkan.
   - Ulangi lagi, lalu tekan Hentikan saat kartu masih terbuka. Kartu harus tertutup dan status kembali siap.
8. **Menggambar 2D.** Ketik: `Gambar polyline dari 0,0 ke 100,50 dalam meter di layer UJI_BETA.` (sesuaikan satuan dengan satuan drawing). Harus muncul kartu konfirmasi dan preview garis di drawing. Tekan Batal: preview hilang, tidak ada objek baru. Ulangi dan tekan Jalankan: garis muncul di layer UJI_BETA (layer dibuat bila belum ada). Periksa koordinat dengan `LIST`, lalu ketik `U`: garis dan layer barunya hilang. Coba juga lingkaran, teks, grid, dan dimensi. Satuan yang berbeda dari satuan drawing harus ditolak, dan permintaan tanpa satuan harus membuat asisten membaca satuan atau bertanya.
   - Ketik: `Taruh teks JUDUL di tempat yang saya klik, tinggi 2 meter.`. Di kartu pertanyaan, tekan "Pilih di drawing", klik satu titik: koordinatnya mengisi kolom. Tekan Esc saat diminta titik: kartu tetap terbuka.
   - Ketik: `Hapus semua objek di layer SAMPAH.`. Asisten harus menolak dengan sopan karena belum ada tool menghapus. Periksa drawing: tidak ada yang berubah.
9. **Hentikan di tengah jawaban.** Ketik pesan yang memancing jawaban panjang (misalnya `Jelaskan cara kerja garis kontur secara rinci`), tekan Hentikan di tengah jawaban, lalu tanyakan hal lain, misalnya `Apa satuan drawing ini?`. Jawaban lama tidak boleh dilanjutkan; harus langsung menjawab pertanyaan baru.
10. **Pindah drawing saat menjawab.** Buka dua drawing (salinan). Kirim pertanyaan panjang, lalu segera pindah ke drawing kedua. Jawaban harus berhenti dan panel kembali siap. Tanyakan satuan di drawing kedua; jawabannya harus sesuai drawing kedua.
11. **Bahasa pertanyaan.** Tanyakan hal yang sama dalam bahasa Indonesia, lalu dalam bahasa Inggris (misalnya `How many layers are there?`). Catat apakah bahasa jawaban mengikuti bahasa pertanyaan dan apakah isinya sama benar.
12. **Pengaturan bahasa panel.** Ganti bahasa panel id lalu en, dan sebaliknya. Seluruh teks panel harus berganti. Tutup Civil 3D, buka lagi: pilihan bahasa harus bertahan.
13. **Statistik surface.** Ketik: `Tampilkan statistik surface <nama surface>.`. Bandingkan elevasi minimum, maksimum, luas 2D dan 3D, serta jumlah titik dan segitiga dengan Surface Properties, tab Statistics.
14. **Buat TIN surface.** Ketik: `Buat surface TIN bernama UJI_BETA dari point group <nama point group>.`. Harus muncul kartu konfirmasi berisi nama surface, point group, dan jumlah titik. Tekan Batal: tidak boleh ada surface baru di Prospector, dan asisten tidak boleh mencoba lagi sendiri. Ulangi dan tekan Jalankan: surface UJI_BETA muncul, dengan jumlah titik dan elevasi yang sama dengan Surface Properties. Ketik `U` di command line: surface hilang lagi.
15. **Interval kontur.** Ketik: `Atur kontur surface UJI_BETA minor 1 m mayor 5 m.` (sesuaikan satuan dengan satuan drawing). Kartu konfirmasi harus menyebut gaya baru `AIUTOCAD UJI_BETA 1-5 m`. Setelah Jalankan, periksa Surface Properties: gaya surface berganti ke gaya baru, interval kontur 1 dan 5, dan gaya lama tidak berubah. Kontur hanya tampil bila gaya itu menampilkan kontur.
16. **Satuan kontur salah atau tidak disebut.** Ketik: `Atur kontur surface UJI_BETA minor 1 mayor 5.` tanpa satuan. Asisten harus membaca satuan drawing atau bertanya, bukan menebak. Coba juga satuan yang berbeda dari satuan drawing (misalnya `cm` di drawing meter): permintaan harus ditolak, tidak ada yang dikonversi.
17. **Ekspor titik.** Ketik: `Ekspor semua titik ke C:\Temp\uji_beta.csv dengan urutan x,y,z.` (folder harus sudah ada). Buka berkas di Notepad: tiap baris diawali nomor titik, lalu X (easting), Y (northing), Z, dan deskripsi. Bandingkan beberapa titik dengan Point Editor. Ulangi permintaan yang sama: karena berkas sudah ada, harus muncul kartu konfirmasi penimpaan sebelum berkas ditulis ulang.
18. **Impor harus ditolak.** Ketik: `Impor titik dari C:\Temp\uji_beta.csv ke drawing.`. Asisten harus menjelaskan bahwa AIUTOCAD tidak mengimpor data. Tidak ada titik baru di drawing.

## Ukur hardware

Setelah skenario selesai, jalankan skrip pengukur dengan PowerShell biasa (tidak perlu Administrator). Pastikan Ollama berjalan dan tutup aplikasi berat lain agar hasil adil:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\hw-report.ps1
```

Skrip memuat tiap model `qwen3` yang Anda punya, mencatat kecepatannya, lalu menghentikan model. Ini bisa memakan beberapa menit per model. Hasilnya berkas `aiutocad-hw-report-<tanggal-jam>.txt` di folder yang sama; lokasinya dicetak di akhir. Berkas itu hanya berisi spesifikasi komputer dan kecepatan model, tanpa data drawing, nama pengguna, atau nama komputer. Silakan buka dan periksa sebelum mengirim, lalu kirim ke pemilik proyek.

Untuk model tertentu saja: tambahkan `-Models qwen3:14b`.

## Templat umpan balik

Salin templat ini untuk tiap skenario (1 sampai 18):

```
Skenario: <nomor>
Hasil: Lulus / Gagal
Yang terjadi: <tulis singkat, termasuk jawaban asisten bila salah>
Tangkapan layar: <lampirkan bila bisa>
Model yang dipakai: <mis. qwen3:14b>
Waktu sampai jawaban muncul: <detik, perkiraan>
```

Sertakan juga satu kali: versi Civil 3D (2025 atau 2026), spesifikasi komputer singkat, dan berkas hasil `hw-report.ps1`.

## Melaporkan bug

- Salin teks percakapan dari panel dan tempel di laporan; bila tidak bisa disalin, ambil tangkapan layar. Tulis langkah yang Anda lakukan sebelum masalah muncul.
- Jangan kirim drawing, kecuali Anda sendiri memutuskan dan drawing itu aman dibagikan. Kami tidak memintanya.
- Bila Civil 3D berhenti atau menampilkan pesan error, catat pesannya apa adanya atau foto layarnya.

## Hapus

Tutup Civil 3D, buka PowerShell sebagai Administrator, lalu jalankan `uninstall.ps1` seperti dijelaskan di `INSTALL.md`.
