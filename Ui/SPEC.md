# Ui

## Tujuan
Panel obrolan WPF: tampilan, view model, dan teks (resource id/en) untuk percakapan dengan LLM lokal. Tidak menyentuh API AutoCAD supaya bisa diuji di CI. `Host` (langkah 5c) yang merakit: PaletteSet, perintah, executor, `OllamaProvider`.

## API publik
Namespace `Aiutocad.Ui`.
- `Chat.ChatViewModel(ILlmProvider, ToolRegistry, IToolExecutor, SettingsStore, TimeProvider)`: `Status` (`ChatStatus`: Checking, OllamaUnreachable, NoToolModel, Ready, Busy) dan `StatusText`; `Models` (`ModelItem(Name, SupportsTools)`), `SelectedModel` (hanya model beralat bisa dipilih); `Messages` (`ChatItem`: `MessageKind` User/Assistant/Error/Info/Ask, `Text`, `Card`); `Input`; `Language` ("id"/"en"); `LanguageOptions`; `Texts`; `RefreshModelsAsync()`, `SendAsync()`; `SendCommand`, `StopCommand`, `RefreshCommand`.
- Kartu `ask_user` (ADR-008). `ChatViewModel` membungkus `IToolExecutor` yang disuntikkan: panggilan `ask_user` ditangani sendiri, alat lain diteruskan. Registry dari pemanggil harus memuat `AskUserTool.Definition` (VM tidak menambahkannya).
  - `Chat.AskUserCardViewModel(AskUserParams, Texts)`: `Questions` (field), `SubmitCommand`, `CancelCommand`, `State` (`AskCardState`: Open, Submitted, Cancelled, Stopped), `IsOpen`, `StateText`, `ErrorText`, `Completion` (`Task<ToolOutcome>`), `Stop()`. Kirim aktif hanya bila semua field valid dan `AskUserAnswers.Validate` kosong. Kirim memberi `Completed(AskUserAnswers.ToResult(...))`, Batal memberi `UserCancelled`.
  - Field (`AskFieldViewModel`): `Prompt`, `ErrorText`, `IsValid`, `IsReadOnly`, `TryGetAnswer(out Answer)`. Jenis: `ChoiceFieldViewModel` (opsi radio + "Lainnya", input terakhir menang: mengetik "Lainnya" melepas pilihan radio, memilih radio mengosongkan "Lainnya", jadi yang tampil selalu yang dikirim), `MultiChoiceFieldViewModel` (opsi centang + "Lainnya" sebagai satu nilai tambahan), `NumberFieldViewModel` (teks angka via `NumberText`, `Units` per kuantitas, `SelectedUnit`), `TextFieldViewModel`, `ConfirmFieldViewModel` (Ya/Tidak).
- `Chat.ChatView`: UserControl, `DataContext` = `ChatViewModel`. Enter kirim, Shift+Enter baris baru.
  - `ChatView.Theme` (dependency property, `Chat.UiTheme` Light/Dark, awal Light): mengganti kamus warna saat berjalan, tanpa membuka ulang panel. `Host` yang membaca tema AutoCAD dan mengisi properti ini; `Ui` hanya tahu terang atau gelap. Bila `SystemParameters.HighContrast` aktif, panel memakai `HighContrast.xaml` apa pun nilai `Theme`, dan dievaluasi ulang saat pengaturan itu berubah (langganan dipasang saat Loaded dan dilepas saat Unloaded).
  - Kamus: `Themes/Light.xaml`, `Dark.xaml`, `HighContrast.xaml` (kunci `Aiu.*`), dan `Themes/Controls.xaml` (gaya implisit TextBox, Button, ComboBox, ComboBoxItem, ListBox, ListBoxItem, ScrollBar, RadioButton, CheckBox; ComboBox, TextBox, Button, ComboBoxItem, ListBoxItem punya template kecil sendiri; ComboBox hanya untuk `IsEditable` false).
  - Tata letak pesan (v0.1.1): label peran 13 px. "AIUTOCAD" (resource `RoleAssistant`, id dan en sama) tebal berwarna `Aiu.AssistantLabel`; "Anda"/"You" biasa berwarna `Aiu.MutedForeground`; Error, Info, dan kartu Ask tanpa label. Jawaban AIUTOCAD rata kiri di gelembung `Aiu.AssistantBubble` dengan garis aksen 3 px (`Aiu.Accent`) di kiri; pesan pengguna rata kanan di `Aiu.UserBubble`. Lebar gelembung maksimal sekitar 90% lebar daftar (grid 3 kolom 0.1*/0.8*/0.1*), padding 8,6, sudut 6, jarak antar pesan 6. Error dan Info tanpa gelembung, selebar penuh, dengan garis kiri 3 px (warna error / `Aiu.Border`) selain warna teks; kartu Ask tanpa gelembung. Teks pesan tetap `TextBox` read-only 14 px. Kotak input 3 sampai 10 baris lalu bergulir. `ChatView.MinWidth` 340.
  - Kunci warna tambahan: `Aiu.AssistantBubble`, `Aiu.UserBubble`, `Aiu.AssistantLabel` (di tiga kamus). Scrollbar bertema lewat gaya implisit `ScrollBar` di `Controls.xaml` (tanpa panah; jalur memakai `Aiu.PanelBackground`, thumb `Aiu.Border`, hover `Aiu.MutedForeground`).
- `Resources.Texts(CultureInfo)`: indeks `Texts["Kunci"]` dan `Format(kunci, args)`; budaya dipegang objek ini, bukan budaya thread AutoCAD. XAML mengikat `Texts[Kunci]`.
- `Settings.AppSettings(Language, Model)`, `Settings.SettingsStore(path)` (`Load`, `Save`, `DefaultPath`, `DefaultLanguage`), `Settings.OllamaDefaults` (`NumCtx` 8192, `KeepAlive` "30m"; sementara sampai benchmark, ADR-003).

## Invariant
- Tidak ada referensi assembly Autodesk (dijaga architecture test). Hanya bergantung pada `Core` dan `Llm`.
- Semua teks yang terlihat pengguna dari `Resources/Strings.resx` (id, sumber set kunci) dan `Strings.en.resx`; tidak ada literal di kode atau XAML. Test menolak kunci yang tidak sama, kosong, tidak terpakai, atau dirujuk tapi tidak ada.
- Tanpa `ConfigureAwait(false)` dan tanpa `.Result`/`.Wait()`: view model jalan di main thread dan executor harus dipanggil di sana (ADR-002).
- Pesan error untuk pengguna dari resource menurut `LlmErrorKind` atau `AgentStopReason`, tidak pernah teks mentah exception (teks mentah disimpan untuk log nanti).
- Update streaming dibatch: delta teks ditahan dan ditulis ke item asisten bila sudah >= 75 ms sejak penulisan terakhir, dan selalu di akhir (ADR-002). Tanpa timer.
- Teks thinking model tidak ditampilkan di 5a.
- Pengaturan (bahasa, model terakhir) di `%APPDATA%\aiutocad\settings.json`; berkas hilang atau rusak memberi nilai awal (bahasa dari bahasa Windows), `Save` atomik (berkas sementara lalu pindah) dan tidak melempar saat IO gagal.
- Kartu `ask_user`: satuan tidak pernah dipilih atau ditebak otomatis (kotak satuan kosong; satuan kosong = error "pilih satuan"); daftar satuan per kuantitas hanya satuan metrik yang diterima `Core.Units` (pemilik aturan; test menjaga kesamaan). Jawaban bisa diubah sampai Kirim; sesudahnya kartu read-only. Batal = `UserCancelled`, tanpa giliran model berikutnya. Hentikan saat menunggu = kartu ditutup (`Stopped`) dan giliran dibatalkan. Teks error Core (Inggris, untuk model) tidak pernah ditampilkan; error field dari resource. Tidak ada batas waktu. Menunggu hanya `await` pada `Task`, tidak memblokir UI dan tidak memegang `DocumentLock`. Bila validasi akhir gagal tak terduga, kartu menampilkan error umum dan tetap terbuka (tidak melempar). Semua kontrol input punya `AutomationProperties.Name`; error tampil sebagai teks, bukan hanya warna.
- Warna: semua warna di XAML `Ui` berasal dari kamus tema lewat `DynamicResource Aiu.*`; tidak ada nama atau kode warna tertulis langsung (selain `Transparent`) dan tidak ada `Brushes.` di kode. Test memeriksanya.
- Tiga kamus tema punya set kunci yang sama (test). Pasangan teks/latar yang dipakai di Light dan Dark punya kontras WCAG >= 4,5:1 (test menghitungnya). Kontras tinggi Windows memakai warna sistem (`SystemColors`), bukan warna kita; ganti tema mengganti satu kamus di `ChatView.Resources`, tidak menumpuk.
- Gaya implisit dan kamus tema hanya hidup di `ChatView.Resources`; `Application.Current.Resources` tidak pernah disentuh, supaya tidak bocor ke AutoCAD.
- Riwayat percakapan diawali tepat satu pesan `System` berisi `SystemPrompt.Text`, sehingga tiap request mengirimnya lebih dulu. Tidak ada reset riwayat.
- Selalu kembali ke status non-sibuk setelah `SendAsync`, juga saat error atau Hentikan.

## Non-goals
- Batas yang diketahui: glyph RadioButton/CheckBox belum bertema (tetap terang di tema gelap); dibereskan di langkah tampilan berikutnya.
- API AutoCAD/Civil 3D, PaletteSet, perintah, executor (Host, 5c).
- Pencatatan log, tampilan thinking.
