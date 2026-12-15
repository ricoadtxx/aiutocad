# Riset: PaletteSet + WPF, threading, eksekusi tulis terkunci (AutoCAD/Civil 3D 2025+)

Tanggal: 2026-12-15. Masukan untuk ADR-002 (UI) dan desain Host. Riset ini berbasis pencarian web. Banyak sumber adalah forum Autodesk (ditandai [forum]) dan blog Autodesk (ditandai [blog]). Beberapa halaman forum tidak bisa dibuka (HTTP 403), jadi isinya hanya dari ringkasan hasil pencarian. Tidak ada kode sampel Autodesk yang disalin. Belum ada yang diuji di AutoCAD 2025 sungguhan.

## Pertanyaan

1. Hosting WPF di PaletteSet: `AddVisual` vs `ElementHost`, GUID untuk persist dock, Style/DockEnabled/KeepFocus, persist ukuran/visibilitas, tema gelap/terang.
2. Model thread: palette WPF jalan di thread mana, apakah continuation `async/await` kembali ke main thread AutoCAD, apa yang aman dipanggil.
3. Eksekusi kerja drawing dari palette modeless: `ExecuteInCommandContextAsync`, `LockDocument`, `SendStringToExecute`, `Application.Idle`. Mana yang direkomendasikan, dan jebakannya.
4. Satu langkah undo: apakah satu `Transaction` di dalam lock cukup, atau perlu undo group eksplisit.
5. Preview (TransientManager), cleanup, dan "pick in drawing" dari palette (fokus ke jendela drawing).
6. Pemuatan plugin .NET 8: NETLOAD/bundle, AssemblyLoadContext, konflik versi dependensi.
7. Pembatalan (ESC) dan menghindari AutoCAD freeze saat streaming HTTP.

## Temuan

### 1. Hosting WPF di PaletteSet

- Forum: pada AutoCAD modern ElementHost tidak perlu, UserControl WPF bisa ditambahkan langsung dengan `PaletteSet.AddVisual()`. Contoh asalnya berumur AU2015. [forum] https://forums.autodesk.com/t5/net-forum/paletteset-is-not-triggered-by-vs22/m-p/12460425/highlight/true
- Pola `ElementHost` + `PaletteSet.Add` masih banyak dipakai dalam praktik (contoh VB.NET). [forum] https://forums.autodesk.com/t5/net/wpf-palette-inside-auto-cad-close-button-auto-hide-button-does/td-p/6232211
- Kean Walmsley menulis posting 2009 yang membandingkan UserControl via `AddVisual` dengan via ElementHost. Teksnya tidak berhasil dibuka; hanya dirujuk dari forum. [forum] (rujukan di thread yang sama dengan sumber pertama)
- Persist dock: satu jawaban forum menyatakan AutoCAD menyimpan dan memulihkan status dock PaletteSet sendiri bila konstruktor diberi GUID tetap. Pemilik thread juga memakai perintah yang dijalankan ulang saat startup untuk membuka kembali palette. [forum] https://forums.autodesk.com/t5/net-forum/how-to-load-save-visible-paletteset/m-p/13630705
- Palette dockable dan resizable. Lebar tetap tidak didukung; saran forum adalah membuat jendela WPF sendiri. [forum] https://forums.autodesk.com/t5/net/palletset-in-wpf/m-p/12882590
- Referensi kelas resmi: https://help.autodesk.com/cloudhelp/2022/ENU/OARX-ManagedRefGuide/files/OARX-ManagedRefGuide-Autodesk_AutoCAD_Windows_PaletteSet.html (versi 2022; menyebut metode ikon bertema untuk WinForms/WPF). Rincian `Style` (`PaletteSetStyles`), `DockEnabled`, `KeepFocus`, `Size`, `Visible` tidak berhasil diverifikasi dari sumber di sesi ini. Anggota ini ada di API PaletteSet setahu saya, tapi detail perilaku di 2025 **asumsi**.
- Tema: variabel sistem `COLORTHEME` (0 gelap, 1 terang) mengatur tema ribbon/palette. Doc 2018, periksa ulang untuk 2025. https://help.autodesk.com/cloudhelp/2018/ENU/AutoCAD-LT/files/GUID-64D9B2CD-E6C6-423B-8AA9-A876CF9502C0.htm . Untuk kontrol palette kustom, jawaban forum hanya menyarankan kontrol WPF sendiri yang mengganti skema warna agar cocok. [forum] https://forums.autodesk.com/t5/net-forum/how-to-adopt-autocad-theme-for-the-a-custom-palette-control/m-p/12636703 . Tidak ditemukan API resmi event perubahan tema; belum terverifikasi.

### 2. Model thread

- API .NET AutoCAD tidak thread-safe; tidak boleh dipanggil dari thread latar. [blog] https://blog.autodesk.io/running-network-io-in-autocad-net-commands/
- Blog yang sama menyarankan: ambil `Autodesk.AutoCAD.Runtime.SynchronizationContext.Current` di main thread, kerjakan I/O jaringan dan parsing di latar, lalu `Post` hasilnya ke konteks itu untuk kerja drawing (di dalamnya `LockDocument` + transaksi).
- Komentar pembaca di blog itu mempertanyakan perlunya `Post`, karena `await` dengan `ConfigureAwait(true)` seharusnya sudah kembali ke konteks asal. Penulis tidak menjawab. Apakah handler event palette WPF punya `SynchronizationContext` yang memulihkan ke thread utama: dari sumber ini **belum terverifikasi**. Secara teori WPF di dalam PaletteSet berjalan di UI thread utama proses (satu-satunya UI thread AutoCAD), jadi `DispatcherSynchronizationContext` WPF akan memulihkan ke thread itu. Ini **asumsi** dan perlu dibuktikan lewat test di AutoCAD (cek `Environment.CurrentManagedThreadId` di handler dan setelah `await`).
- Handler palette berjalan di application context, bukan document context. Di sana `Editor.Command()` tidak tersedia dan dokumen harus dikunci sebelum diubah. [forum] https://forums.autodesk.com/t5/net/api-failing-when-launched-from-a-button-behind-wpf-control/m-p/12649278 (dikutip dari hasil pencarian, halaman 403).
- Aman dipanggil dari handler palette tanpa command context: pekerjaan read-only ringan dan pembacaan sysvar tertentu (asumsi, tidak diverifikasi). Yang tidak aman: modifikasi database tanpa lock, `Editor.Command`.

### 3. Eksekusi kerja drawing dari palette modeless

- Panduan resmi: Anda wajib mengunci dokumen sebelum mengubahnya bila aplikasi berinteraksi dari dialog modeless, mendaftarkan command dengan flag Session, atau mengakses dokumen non-aktif. Dalam command biasa (tanpa Session) lock tidak perlu. https://help.autodesk.com/cloudhelp/2026/CSY/OARX-DevGuide-Managed/files/GUID-A2CD7540-69C5-4085-BCE8-2A8ACE16BFDD.htm
- Saran komunitas (gile, mengutip aturan praktis Kean Walmsley): lebih aman mendefinisikan command (yang mengunci dokumen secara implisit) dan memanggilnya dari UI modeless, daripada mengunci manual. [forum] https://forums.autodesk.com/t5/net/api-failing-when-launched-from-a-button-behind-wpf-control/m-p/12649278
- `DocumentCollection.ExecuteInCommandContextAsync` menjalankan delegate di document context; di dalamnya `Editor.CommandAsync` tersedia. Dilaporkan "volatile": pengecualian di delegate atau pernyataan setelah `await` yang tidak ditangkap dapat membuat AutoCAD crash. [forum] https://forums.autodesk.com/t5/net-forum/executeincommandcontextasync-use-in-vb-net/m-p/6992426 dan https://forums.autodesk.com/t5/net/api-failing-when-launched-from-a-button-behind-wpf-control/m-p/12649278 . Halaman referensi resmi untuk method ini tidak berhasil ditemukan; keberadaannya di 2025 tampak dari thread forum 2024-2025 yang memakainya (thread 13335435, 13836683), tetapi tanda tangan persis perlu dicek di assembly.
- Sejak AutoCAD 2015 mengganti `MdiActiveDocument` saat command berjalan membatalkan command itu (FIBER dihapus). Jadi pengguna berpindah dokumen saat await dapat membatalkan operasi. [forum, staf Autodesk] https://forums.autodesk.com/t5/net-forum/executeincommandcontextasync-use-in-vb-net/m-p/6994965
- Lock di setiap event mouse dari dialog modeless dilaporkan menghasilkan banyak undo marker; lock hanya untuk operasi tulis. [forum] hasil pencarian "Switching Contexts" https://forums.autodesk.com/t5/net-forum/switching-contexts/m-p/7707440
- `Application.Idle`: dipakai komunitas untuk menunda aksi sampai AutoCAD idle (mis. menutup dokumen), tetapi deskripsi resmi di dev guide samar (https://help.autodesk.com/cloudhelp/2026/CSY/OARX-DevGuide-Managed/files/GUID-4BD5D384-5448-4D19-9023-DA12A55FAEF0.htm). Handler Idle yang menyentuh ribbon pernah crash. [forum] Bukan jalur utama.
- `SendStringToExecute` dengan command terdaftar: bekerja asinkron lewat antrean command AutoCAD, tidak bisa mengembalikan hasil langsung. Tidak ditemukan sumber resmi yang membahas perbandingannya dengan opsi lain; sisanya **asumsi**.
- Rekomendasi resmi Autodesk khusus 2025+ untuk modeless UI: tidak ditemukan pernyataan resmi terpisah. Yang ada hanya panduan lock di atas dan saran forum. **Belum terverifikasi.**
- Jebakan: lock tidak diambil -> `eLockViolation`; command lain sedang aktif (pengguna di tengah LINE) -> eksekusi tertunda atau gagal (perilaku persis asumsi); re-entrancy bila pengguna menekan tombol dua kali saat await; dokumen aktif berubah di tengah.

### 4. Satu langkah undo

- Forum: satu transaksi terbuka dengan satu document lock membuat semua objek yang digambar di dalamnya satu grup undo; tiap objek di transaksi terpisah menjadi entri undo terpisah. [forum] https://forums.autodesk.com/t5/net/ctrl-z-behavior/m-p/12495827 (dari ringkasan pencarian)
- Untuk palette, ada laporan memakai `Autodesk.AutoCAD.Internal.Utils.SetUndoMark` untuk menandai grup, dan ada saran `_UNDO _Control _None` / `_UNDO _All`. [forum] https://forums.autodesk.com/t5/net/editor-command-from-palette/td-p/10151983 . `Utils` internal itu tidak terdokumentasi resmi; jangan diandalkan tanpa uji.
- Perintah yang melintasi beberapa transaksi dengan input pengguna di tengah dilaporkan butuh beberapa Ctrl+Z. [forum] https://forums.autodesk.com/t5/net-forum/implementing-custom-parent-command-repeat-with-space-enter-and/td-p/13394093
- Dev guide resmi hanya membahas transaksi dan nested transaction, bukan undo grouping: https://help.autodesk.com/cloudhelp/2026/CSY/OARX-DevGuide-Managed/files/GUID-50FD6118-B2D1-4313-A7D6-830794DFDEFA.htm
- Kesimpulan sementara: satu `Transaction` + satu lock biasanya cukup untuk satu undo; konfirmasi ini wajib lewat test integrasi `RequiresAutoCAD` (hitung langkah via `UNDO` / cek entitas setelah satu `U`), terutama bila dijalankan dari palette tanpa command context. Status: **belum terverifikasi dari sumber resmi**.

### 5. Preview dan pick-in-drawing

- `TransientManager.CurrentTransientManager.AddTransient(drawable, TransientDrawingMode, subMode, IntegerCollection viewports)` dan `EraseTransient(...)` dengan argumen serupa. Referensi: https://help.autodesk.com/cloudhelp/2020/ENU/OARX-ManagedRefGuide/files/OARX-ManagedRefGuide-Autodesk_AutoCAD_GraphicsInterface_TransientManager.html (halaman hanya stub; signature dari cermin Bricsys https://developer.bricsys.com/bricscad/help/en_US/V22/DevRef/source/html/6606ce65-650d-d3fe-8dd6-4535750e7e2c.htm, jadi cek di assembly 2025).
- Pola resmi blog: simpan marker di koleksi, `EraseTransient` setiap marker dengan koleksi viewport yang sama saat menambah, lalu `Dispose`. Contoh .NET memakai `IntegerCollection` kosong; artinya (semua viewport) tidak dijelaskan blog. Mode `Highlight` dengan submode 128 dipakai di contoh. [blog] https://blog.autodesk.io/using-transient-graphics/
- Blog tidak membahas perilaku saat regen, dan komentar melaporkan urutan gambar transient vs entitas database tidak pasti. Transient bukan bagian database, jadi tidak ikut undo dan tidak tersimpan; wajib dibersihkan sendiri (sebelum konfirmasi/batal, saat dokumen ditutup, saat plugin berhenti).
- Forum melaporkan fatal error sporadis pada `EraseTransients` yang diulang sangat banyak. [forum] https://forums.autodesk.com/t5/net-forum/transientmanager-fatal-error/td-p/3729510
- Pick dari palette: forum menyarankan memindahkan fokus ke jendela drawing sebelum `GetPoint` (`Application.MainWindow.Focus()` atau `doc.Window.Focus()`; `Utils.SetFocusToDwgView()` disebut forum). [forum] https://forums.autodesk.com/t5/net/how-to-set-a-focus-to-autocad-main-window-from-my-form-of-c-net/m-p/4680459 , https://forums.autodesk.com/t5/net/unable-to-pan-and-orbit-while-run-from-modal-dialog/m-p/9561303 . Kean dilaporkan menyarankan P/Invoke `SetFocus`. [forum] https://forums.autodesk.com/t5/net-forum/getting-focus-to-switch-to-editor-from-palette/m-p/6551180
- `Editor.StartUserInteraction` untuk dialog modal (menyembunyikan form): https://help.autodesk.com/cloudhelp/2019/ENU/OARX-ManagedRefGuide/files/OREFNET-Autodesk_AutoCAD_EditorInput_EditorUserInteraction.html . Untuk palette modeless tidak relevan langsung.
- Laporan masalah: pan/orbit tidak berfungsi saat `GetPoint` dari palette modeless, tanpa solusi pasti. [forum] https://forums.autodesk.com/t5/net/cannot-pan-rotate-when-calling-getpoint-or-getstring-in-modeless/m-p/12644561/highlight/true
- Jig untuk preview interaktif: tidak ditemukan sumber di sesi ini. **Asumsi**: jig cocok untuk preview yang mengikuti kursor; untuk preview statis dengan konfirmasi, transient cukup.

### 6. Pemuatan plugin .NET 8

- .NET 8 tidak punya AppDomain; semua plugin dan referensinya dimuat dalam satu ruang. Dua komponen dengan versi berbeda dari assembly yang sama dapat crash. Saran: `AssemblyLoadContext` untuk isolasi. [forum, komunitas ADN Jepang] https://forums.autodesk.com/t5/autodesk-community-tips-adnopun/autocad-2025noaccoreconsole-exe-desystem-data/ta-p/13418763
- Autodesk tidak mendukung ALC internal per plugin; ada permintaan fitur untuk itu karena konflik `System.Text.Json`. [forum, ideas] https://forums.autodesk.com/t5/civil-3d-ideas/support-different-assemblyloadcontext-internally-within-autocad/idc-p/14008228/highlight/true
- AutoCAD memuat dependensi dari folder eksekusinya, jadi versi bawaan AutoCAD yang menang atas versi NuGet Anda. [forum] https://forums.autodesk.com/t5/net/unable-to-load-documentformat-openxml-dll-into-autocad-2025/m-p/13053839
- Pada .NET 8 paket NuGet seperti `System.Text.Json` perlu seluruh DLL dependensinya disalin ke folder output (`.csproj`) agar tidak error fatal. [forum] https://forums.autodesk.com/t5/net-forum/deserialization-of-a-json-response-causes-fatal-error/m-p/12887068
- Tidak ditemukan dokumen resmi yang menyatakan apakah NETLOAD memakai satu ALC bersama atau ALC per assembly. **Belum terverifikasi.** Praktik aman: hindari paket NuGet yang sudah dibawa AutoCAD (pakai framework `System.Text.Json` bawaan .NET 8, jangan versi paket lebih baru), minimalkan dependensi, dan uji bundle di Civil 3D bersama plugin lain.

### 7. Pembatalan dan tidak membekukan AutoCAD

- Dasar: I/O jaringan dilakukan async/di latar, hasil dikembalikan ke main thread. [blog] https://blog.autodesk.io/running-network-io-in-autocad-net-commands/ (contoh blog itu tidak membahas cancellation dan timeout).
- Streaming Ollama via `HttpClient` + `await foreach` / `ReadLineAsync` tidak memblokir bila continuation tidak memakai `.Result`/`.Wait()` di main thread. Prinsip umum .NET, bukan khusus AutoCAD.
- ESC: tidak ditemukan sumber yang menjelaskan bagaimana ESC dari canvas AutoCAD dapat dihubungkan ke `CancellationToken` saat palette punya fokus. **Asumsi**: tombol Stop di palette memanggil `CancellationTokenSource.Cancel()`; ESC diperlakukan sebagai pembatalan hanya saat prompt `Editor` aktif (`PromptStatus.Cancel`).
- Pengecualian setelah `await` dari `ExecuteInCommandContextAsync` harus ditangkap, bila tidak AutoCAD bisa crash (lihat butir 3).

## Asumsi dan yang belum terverifikasi

- Thread palette WPF dan perilaku `await` di handler (butir 2): perlu test di AutoCAD.
- Anggota `PaletteSetStyles`, `DockEnabled`, `KeepFocus`, `Size` di 2025; event tema.
- Rekomendasi resmi Autodesk modeless 2025+; tanda tangan `ExecuteInCommandContextAsync` di 2025.
- Cakupan satu undo step dari palette; `Utils.SetUndoMark` tidak terdokumentasi.
- Arti `IntegerCollection` kosong pada transient, perilaku saat regen.
- Struktur ALC saat NETLOAD/bundle di 2025.
- Perilaku persis saat command lain aktif dan saat ESC.
- Civil 3D: tidak ada sumber khusus; semua temuan dianggap berlaku sama untuk Civil 3D (asumsi).
- Karena banyak halaman forum hanya terbaca lewat ringkasan, kutipan dari forum harus dibaca ulang sebelum dijadikan dasar ADR.

## Implikasi untuk ADR-002 dan desain Host (opsi, bukan keputusan)

Hosting UI:
- Opsi A: `PaletteSet` dengan GUID tetap + `AddVisual(UserControl WPF)`. Paling sederhana (ponytail). Risiko: perilaku fokus/keyboard WPF di dalam palette perlu uji.
- Opsi B: ElementHost + `Add`. Lebih lama dipakai di contoh, ada lapisan tambahan. Cadangan bila A bermasalah (input teks/IME untuk chat).
- Tema: mulai dengan membaca `COLORTHEME` saat startup dan dua `ResourceDictionary` (gelap/terang); event perubahan tema perlu diteliti.

Eksekusi tulis (pola yang muncul dari sumber):
- Opsi 1: command terdaftar (mis. `AIUTOCAD_RUN`) dipanggil dari palette (`SendStringToExecute` atau `ExecuteInCommandContextAsync`). Lock implisit, kompatibel dengan satu undo. Kekurangan: hasil tidak langsung kembali ke loop agen (perlu antrean dan `TaskCompletionSource`).
- Opsi 2: `ExecuteInCommandContextAsync` + `LockDocument` eksplisit + satu `Transaction`. Hasil bisa di-`await`. Kekurangan: dilaporkan volatile, wajib `try/catch` di semua jalur.
- Opsi 3: `SynchronizationContext.Post` ke konteks AutoCAD lalu `LockDocument` + transaksi (pola blog Autodesk). Sederhana; undo grouping dan command-aktif perlu uji.
- Apa pun opsinya: lock hanya dipegang saat tool penulis dieksekusi, tidak selama menunggu LLM atau `ask_user`; satu "write executor" serial dengan satu antrean untuk mencegah re-entrancy; simpan `Document` pada awal tugas dan periksa masih aktif sebelum menulis; tolak/tunda bila `doc.Editor.IsQuiescent` salah (anggota ada di API setahu saya, perlu diverifikasi).
- Test integrasi `RequiresAutoCAD` yang harus ada sebelum ADR final: thread ID setelah `await`; eLockViolation bila tanpa lock; satu `U` mengembalikan seluruh hasil tool; dokumen berpindah saat menunggu; command aktif; transient bersih setelah batal.

Preview dan pick:
- Preview via transient (`TransientManager`), disimpan dalam satu objek yang menghapus semuanya di `Dispose`/batal. Jig hanya bila perlu preview mengikuti kursor.
- Pick: fokus ke jendela drawing, `GetPoint`/`GetEntity` dengan prompt jelas, lalu fokus kembali ke palette. Uji pan/zoom selama pick.

Dependensi:
- Pakai `System.Text.Json` bawaan framework, jangan paket versi lain; `Core`/`Llm` tanpa dependensi pihak ketiga yang mungkin bentrok dengan AutoCAD. Pertimbangkan ALC khusus plugin hanya bila konflik nyata terjadi (biaya: kompleksitas, tipe Autodesk harus tetap dari konteks default).

Cancellation:
- Satu `CancellationTokenSource` per giliran agen, dipicu tombol Stop, penutupan palette, dan penggantian dokumen. ESC diperlakukan terpisah (hanya untuk prompt Editor).

## Sumber

Resmi Autodesk:
- Lock dokumen: https://help.autodesk.com/cloudhelp/2026/CSY/OARX-DevGuide-Managed/files/GUID-A2CD7540-69C5-4085-BCE8-2A8ACE16BFDD.htm
- Transaksi: https://help.autodesk.com/cloudhelp/2026/CSY/OARX-DevGuide-Managed/files/GUID-50FD6118-B2D1-4313-A7D6-830794DFDEFA.htm
- Event aplikasi: https://help.autodesk.com/cloudhelp/2026/CSY/OARX-DevGuide-Managed/files/GUID-4BD5D384-5448-4D19-9023-DA12A55FAEF0.htm
- PaletteSet (2022): https://help.autodesk.com/cloudhelp/2022/ENU/OARX-ManagedRefGuide/files/OARX-ManagedRefGuide-Autodesk_AutoCAD_Windows_PaletteSet.html
- TransientManager (2020): https://help.autodesk.com/cloudhelp/2020/ENU/OARX-ManagedRefGuide/files/OARX-ManagedRefGuide-Autodesk_AutoCAD_GraphicsInterface_TransientManager.html
- EditorUserInteraction (2019): https://help.autodesk.com/cloudhelp/2019/ENU/OARX-ManagedRefGuide/files/OREFNET-Autodesk_AutoCAD_EditorInput_EditorUserInteraction.html
- COLORTHEME (2018): https://help.autodesk.com/cloudhelp/2018/ENU/AutoCAD-LT/files/GUID-64D9B2CD-E6C6-423B-8AA9-A876CF9502C0.htm

Blog Autodesk:
- https://blog.autodesk.io/running-network-io-in-autocad-net-commands/
- https://blog.autodesk.io/using-transient-graphics/

Forum Autodesk (komunitas; sebagian hanya via ringkasan pencarian):
- https://forums.autodesk.com/t5/net/api-failing-when-launched-from-a-button-behind-wpf-control/m-p/12649278
- https://forums.autodesk.com/t5/net-forum/executeincommandcontextasync-use-in-vb-net/m-p/6992426 dan /m-p/6994965
- https://forums.autodesk.com/t5/net-forum/switching-contexts/m-p/7707440
- https://forums.autodesk.com/t5/net-forum/paletteset-is-not-triggered-by-vs22/m-p/12460425/highlight/true
- https://forums.autodesk.com/t5/net/wpf-palette-inside-auto-cad-close-button-auto-hide-button-does/td-p/6232211
- https://forums.autodesk.com/t5/net-forum/how-to-load-save-visible-paletteset/m-p/13630705
- https://forums.autodesk.com/t5/net/palletset-in-wpf/m-p/12882590
- https://forums.autodesk.com/t5/net-forum/how-to-adopt-autocad-theme-for-the-a-custom-palette-control/m-p/12636703
- https://forums.autodesk.com/t5/net/ctrl-z-behavior/m-p/12495827
- https://forums.autodesk.com/t5/net/editor-command-from-palette/td-p/10151983
- https://forums.autodesk.com/t5/net-forum/implementing-custom-parent-command-repeat-with-space-enter-and/td-p/13394093
- https://forums.autodesk.com/t5/net-forum/transientmanager-fatal-error/td-p/3729510
- https://forums.autodesk.com/t5/net/how-to-set-a-focus-to-autocad-main-window-from-my-form-of-c-net/m-p/4680459
- https://forums.autodesk.com/t5/net/unable-to-pan-and-orbit-while-run-from-modal-dialog/m-p/9561303
- https://forums.autodesk.com/t5/net-forum/getting-focus-to-switch-to-editor-from-palette/m-p/6551180
- https://forums.autodesk.com/t5/net/cannot-pan-rotate-when-calling-getpoint-or-getstring-in-modeless/m-p/12644561/highlight/true
- https://forums.autodesk.com/t5/autodesk-community-tips-adnopun/autocad-2025noaccoreconsole-exe-desystem-data/ta-p/13418763
- https://forums.autodesk.com/t5/civil-3d-ideas/support-different-assemblyloadcontext-internally-within-autocad/idc-p/14008228/highlight/true
- https://forums.autodesk.com/t5/net/unable-to-load-documentformat-openxml-dll-into-autocad-2025/m-p/13053839
- https://forums.autodesk.com/t5/net-forum/deserialization-of-a-json-response-causes-fatal-error/m-p/12887068

Lain:
- Cermin API Bricsys untuk signature AddTransient: https://developer.bricsys.com/bricscad/help/en_US/V22/DevRef/source/html/6606ce65-650d-d3fe-8dd6-4535750e7e2c.htm
