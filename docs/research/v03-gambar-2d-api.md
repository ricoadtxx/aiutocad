# Riset v0.3: API gambar 2D, preview transient, dan pick di drawing

Spike langkah 0 rencana `docs/plan/v0.3-gambar-2d.md`. Dijalankan Claude pada 2026-12-29 di Civil 3D 2025 (profil Metric), pada salinan drawing uji di scratchpad, lewat DLL spike yang di-`NETLOAD` (tidak masuk repo), COM `AutoCAD.Application.25`, dan UI Automation. Kode spike memakai pola yang sama dengan `WriteExecutor`: aksi dijalankan sekali dari event `Application.Idle` (konteks aplikasi, seperti tombol palette).

## Hasil

### Preview transient
- `TransientManager.CurrentTransientManager.AddTransient(entity, TransientDrawingMode.DirectShortTerm, 128, new IntegerCollection())` menampilkan entity yang belum masuk database (polyline dan lingkaran) di viewport model. Terbukti lewat tangkapan layar.
- `EraseTransient(entity, sama IntegerCollection)` menghapusnya bila dipanggil saat dokumen pemilik masih aktif.
- **Temuan penting:** bila dokumen lain sudah aktif, `EraseTransient` mengembalikan sukses tetapi gambar tetap tampil di dokumen pemilik. Setelah entity itu di-`Dispose`, `REGEN` di dokumen pemilik membuat Civil 3D macet (CPU terus tinggi, COM ditolak); proses uji harus dihentikan paksa. Jadi:
  - transient wajib dihapus saat dokumen pemiliknya masih aktif;
  - event `DocumentCollection.DocumentToBeDeactivated` berjalan saat dokumen lama masih aktif, dan menghapus di sana berhasil (terbukti: gambar hilang, `REGEN` aman);
  - entity preview tidak boleh di-`Dispose` sebelum terhapus dari dokumen pemiliknya.

### Pick titik
- `DocumentCollection.ExecuteInCommandContextAsync` dari konteks aplikasi, lalu `Editor.GetPoint` di dalamnya: titik ketikan `15,25` kembali sebagai `(15,25,0)` dengan status `OK`; Esc memberi status `Cancel`. Kode setelah `await` berjalan normal.
- Selama `GetPoint`, `Document.LockMode()` = `Write`. Itu kunci command bawaan AutoCAD (sama dengan perintah bawaan apa pun yang meminta titik), bukan `DocumentLock` yang diambil kode kita. Kode kita tidak mengambil kunci selama menunggu.
- Selama `GetPoint` menunggu, panggilan COM ditolak (`RPC_E_CALL_REJECTED`); input keyboard ke jendela AutoCAD diterima.
- Catatan uji: pada spike, event Idle berjalan saat perintah spike (`CommandFlags.Session`) masih tercatat aktif. Di palette tidak ada perintah aktif; perilaku itu diuji ulang di langkah 4 lewat uji manual Host.

### Entity dan undo
- Dalam satu `DocumentLock` + satu transaksi: layer baru (`LayerTableRecord`), `AlignedDimension(p1, p2, titikGarisDimensi, "", db.Dimstyle)` (terukur 10 untuk dua titik berjarak 10), `DBText` (`TextStyleId = db.Textstyle`), dan `Line`. Commit berhasil.
- Satu `U` menghapus ketiga entity dan layer barunya.

### Lain-lain
- DLL tanpa tanda tangan dari folder yang tidak dipercaya memunculkan dialog keamanan AutoCAD (`SECURELOAD`) saat `NETLOAD`. Bundle yang dipasang lewat `install.ps1` tidak terkena (berjalan di uji v0.2). DLL spike dimuat dengan "Load Once".

## Kesimpulan untuk implementasi
- Preview: tambahkan transient saat kartu terbuka; hapus di `finally` (selesai, batal, Stop) dan di handler `DocumentToBeDeactivated`; `Dispose` hanya setelah terhapus di dokumen pemilik.
- `pick_in_drawing`: `ExecuteInCommandContextAsync` + `GetPoint`, semua jalur dibungkus try/catch; Esc = jawaban dibatalkan, kartu tetap terbuka.
- Pembuatan entity: API di atas cukup, tanpa dependensi baru.
