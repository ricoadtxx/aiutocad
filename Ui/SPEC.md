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
- Riwayat percakapan diawali tepat satu pesan `System` berisi `SystemPrompt.Text`, sehingga tiap request mengirimnya lebih dulu. Tidak ada reset riwayat.
- Selalu kembali ke status non-sibuk setelah `SendAsync`, juga saat error atau Hentikan.

## Non-goals
- API AutoCAD/Civil 3D, PaletteSet, perintah, executor (Host, 5c).
- Pencatatan log, tampilan thinking.
