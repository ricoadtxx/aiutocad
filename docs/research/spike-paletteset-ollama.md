# Spike: PaletteSet + Ollama di Civil 3D 2025

Tanggal: 2026-12-15. Branch: `spike/paletteset-ollama` (tidak di-merge; hanya laporan ini yang masuk `main`).
Tujuan: menjawab pertanyaan terbuka ADR-002 (thread, lock, undo, preview) dan ADR-009 (lokasi `AecBaseMgd`) dengan bukti dari Civil 3D 2025, bukan dari forum.

## Persiapan
1. Build: `dotnet build spike/Spike.csproj -c Release`. DLL hasil: `spike/bin/Release/net10.0-windows/AiutocadSpike.dll`.
2. Pastikan Ollama berjalan dan model `qwen3:30b` ada (`ollama list`).
3. Buka Civil 3D 2025 dengan **salinan** drawing uji (jangan drawing kerja). Satuan drawing tidak penting untuk spike ini.
4. `NETLOAD`, pilih `AiutocadSpike.dll`. Bila muncul peringatan keamanan, pilih muat sekali.
5. Jalankan perintah `AIUSPIKE`. Panel "AIUTOCAD Spike" muncul.

Setiap uji menulis baris ke kotak log panel. Salin isi kotak log ke bagian Hasil di bawah (atau kirim ke Claude).

## Checklist uji
| # | Langkah | Yang dicatat | Pertanyaan yang dijawab |
|---|---|---|---|
| 1 | Tekan **Diagnosa** | Semua baris log | Apakah setelah `await` kode kembali ke main thread? Konteks sinkronisasi apa? Di mana `AecBaseMgd` dan `AeccDbMgd` dimuat? |
| 2 | Ketik "halo, jawab singkat", tekan **Kirim**. Selama jawaban mengalir, geser/zoom drawing dan ketik di command line | Apakah jawaban muncul bertahap? Apakah AutoCAD tetap responsif? Waktu total di log | UI tidak membeku saat streaming |
| 3 | Tekan **Kirim** dengan pertanyaan panjang, lalu **Stop** di tengah | Log "dibatalkan"? Apakah Ollama berhenti (lihat `ollama ps` / beban GPU)? | Pembatalan lewat `CancellationToken` |
| 4 | Tekan **Tulis (command context)**, lalu ketik `U` sekali di command line | Log; berapa lingkaran hilang setelah satu `U` (0, 1, atau 3)? | Mekanisme b dan satu langkah undo |
| 5 | Tekan **Tulis (lock langsung)**, lalu `U` sekali | Sama seperti #4 | Mekanisme c dan satu langkah undo |
| 6 | Tekan **Tulis tanpa lock** | Log: error apa (`eLockViolation`?) atau berhasil? | Apakah lock wajib dari palette |
| 7 | Jalankan perintah `LINE` dan biarkan menunggu titik pertama, lalu tekan **Tulis (command context)** dan **Tulis (lock langsung)** | Log masing-masing; apa yang terjadi pada `LINE` | Perilaku saat command lain aktif |
| 8 | Buka drawing kedua (salinan), aktifkan, tekan **Tulis (lock langsung)** | Nama dokumen di log; di drawing mana lingkaran muncul | Dokumen aktif berganti |
| 9 | Tekan **Preview 3 dtk**, tunggu | Lingkaran sementara muncul lalu hilang? Ada sisa setelah `REGEN`? Ikut ter-undo? | Transient graphics bersih |
| 10 | Tutup panel, jalankan `AIUSPIKE` lagi; dock panel ke sisi lain, tutup dan buka Civil 3D, `NETLOAD` + `AIUSPIKE` | Posisi dock dipulihkan? | GUID tetap menyimpan status dock |

## Hasil
Diisi setelah uji.

| # | Hasil | Catatan |
|---|---|---|
| 1 | Lulus | Setelah `await Task.Delay` dan `await Task.Run`, kode kembali ke main thread (T2, `main=True`). Konteks: `DispatcherSynchronizationContext`. `AecBaseMgd` dimuat dari `AutoCAD 2025\ACA\` (8.7.86.0), `AeccDbMgd` dari `AutoCAD 2025\C3D\` (13.7.0.1542). Plugin `net10.0-windows` termuat normal. |
| 2 | Sebagian | Streaming jalan: jawaban 1 = 163 chunk, 17,3 dtk (16,3 dtk menunggu HTTP 200, kemungkinan model dimuat); jawaban 2 = 3923 chunk, 50,6 dtk. Pemilik: Civil 3D "membeku sebentar, setelah itu aman" pada uji pertama; pada uji ulang "sudah tidak membeku". Dugaan (asumsi): setiap chunk menambah teks ke `TextBox` di main thread (3923 kali + `ScrollToEnd`), sehingga UI tersendat pada jawaban panjang. |
| 3 | Belum terbukti | Uji kedua: "Stop ditekan" tercatat (18:20:13), tetapi tidak ada `POST /api/chat` sebelumnya di log yang sama, jadi Stop ditekan saat tidak ada jawaban berjalan. Pembatalan di tengah streaming belum teruji. |
| 4 | Lulus | 3 lingkaran ditulis lewat `ExecuteInCommandContextAsync` + lock + satu transaksi; callback berjalan di main thread ~35 ms setelah diminta. Pemilik: undo aman. |
| 5 | Lulus | 3 lingkaran ditulis langsung dari handler tombol dengan `LockDocument` + satu transaksi. Pemilik: undo aman. |
| 6 | Lulus (sesuai dugaan) | Tanpa lock: `eLockViolation` (ErrorStatus `LockViolation`), tertangkap, tidak ada objek tertulis, Civil 3D tidak crash. Lock wajib dari palette. |
| 7 | Lulus menurut pemilik | Penulisan 18:17:28 (command context) dan 18:17:31 (lock langsung) sukses. Log tidak mencatat apakah `LINE` sedang aktif; pemilik melaporkan "aman semua". |
| 8 | Belum terbukti | Semua baris log menyebut `Drawing1.dwg`; tidak ada penulisan di drawing kedua. |
| 9 | Belum terbukti | Tidak ada baris "preview" di log. |
| 10 | Lulus menurut pemilik | Log baru dimulai dengan `AIUSPIKE` setelah Civil 3D dibuka ulang; posisi dock tidak tercatat di log. |

## Kesimpulan untuk ADR
- ADR-009: `AecBaseMgd` dirujuk dari `$(AutodeskRefDir)\ACA`, `AeccDbMgd` dari `$(AutodeskRefDir)\C3D`.
- ADR-002: `await` di handler palette kembali ke main thread, jadi tidak perlu `SynchronizationContext.Post` manual. Lock wajib (`eLockViolation` tanpa lock). Mekanisme b (`ExecuteInCommandContextAsync` + lock) dan c (lock langsung dari handler) sama-sama berhasil dan undo aman menurut pemilik. Usulan: c sebagai mekanisme utama karena paling sederhana; b dipakai bila kelak butuh `Editor.CommandAsync`.
- Pemilik menerima ADR-002 setelah spike (2026-12-15). Uji 3 (Stop di tengah streaming), 8 (drawing kedua), dan 9 (preview) belum terbukti di log dan dipindahkan ke test `RequiresAutoCAD` saat `Host` dibuat.
