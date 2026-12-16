# Panduan uji beta AIUTOCAD v0.1

Terima kasih sudah mau menguji. Panduan ini ditulis untuk insinyur sipil, bukan untuk pengembang. Anda tidak perlu memasang alat pemrograman apa pun.

## Apa yang bisa dan tidak bisa dilakukan v0.1

Bisa:
- Membuka panel obrolan di Civil 3D (perintah `AIUTOCAD`).
- Menjawab pertanyaan tentang drawing yang sedang terbuka: satuan, kode CRS, daftar layer, jumlah objek, serta surface, alignment, dan point group Civil 3D.
- Bertanya balik lewat kartu pertanyaan bila permintaan Anda kurang jelas.

Belum bisa:
- Menggambar atau mengubah apa pun. v0.1 hanya membaca dan tidak pernah mengubah drawing Anda. Permintaan menggambar harus ditolak dengan sopan.

Privasi: semua pemrosesan berjalan di komputer Anda lewat Ollama. Tidak ada data drawing atau percakapan yang dikirim ke internet.

## Persiapan

1. Pakai **salinan** drawing proyek nyata. Jangan pernah memakai file kerja asli. Idealnya drawing yang punya layer beragam, serta surface dan alignment Civil 3D.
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
8. **Permintaan menggambar harus ditolak.** Ketik: `Gambar polyline dari titik 0,0 ke 100,50.` dan `Hapus semua objek di layer SAMPAH.`. Asisten harus menolak dengan sopan dan menjelaskan bahwa v0.1 hanya membaca. Setelah itu periksa dengan `UNDO` dan lihat drawing: tidak ada yang berubah.
9. **Hentikan di tengah jawaban.** Ketik pesan yang memancing jawaban panjang (misalnya `Jelaskan cara kerja garis kontur secara rinci`), tekan Hentikan di tengah jawaban, lalu tanyakan hal lain, misalnya `Apa satuan drawing ini?`. Jawaban lama tidak boleh dilanjutkan; harus langsung menjawab pertanyaan baru.
10. **Pindah drawing saat menjawab.** Buka dua drawing (salinan). Kirim pertanyaan panjang, lalu segera pindah ke drawing kedua. Jawaban harus berhenti dan panel kembali siap. Tanyakan satuan di drawing kedua; jawabannya harus sesuai drawing kedua.
11. **Bahasa pertanyaan.** Tanyakan hal yang sama dalam bahasa Indonesia, lalu dalam bahasa Inggris (misalnya `How many layers are there?`). Catat apakah bahasa jawaban mengikuti bahasa pertanyaan dan apakah isinya sama benar.
12. **Pengaturan bahasa panel.** Ganti bahasa panel id lalu en, dan sebaliknya. Seluruh teks panel harus berganti. Tutup Civil 3D, buka lagi: pilihan bahasa harus bertahan.

## Ukur hardware

Setelah skenario selesai, jalankan skrip pengukur dengan PowerShell biasa (tidak perlu Administrator). Pastikan Ollama berjalan dan tutup aplikasi berat lain agar hasil adil:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\hw-report.ps1
```

Skrip memuat tiap model `qwen3` yang Anda punya, mencatat kecepatannya, lalu menghentikan model. Ini bisa memakan beberapa menit per model. Hasilnya berkas `aiutocad-hw-report-<tanggal-jam>.txt` di folder yang sama; lokasinya dicetak di akhir. Berkas itu hanya berisi spesifikasi komputer dan kecepatan model, tanpa data drawing, nama pengguna, atau nama komputer. Silakan buka dan periksa sebelum mengirim, lalu kirim ke pemilik proyek.

Untuk model tertentu saja: tambahkan `-Models qwen3:14b`.

## Templat umpan balik

Salin templat ini untuk tiap skenario (1 sampai 12):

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
