# Ui

## Tujuan
Panel obrolan WPF: tampilan, view model, dan teks (resource id/en) untuk percakapan dengan LLM lokal. Tidak menyentuh API AutoCAD supaya bisa diuji di CI. `Host` (langkah 5c) yang merakit: PaletteSet, perintah, executor, `OllamaProvider`.

## API publik
Namespace `Aiutocad.Ui`.
- `Chat.ChatViewModel(ILlmProvider, ToolRegistry, IToolExecutor, SettingsStore, TimeProvider)`: `Status` (`ChatStatus`: Checking, OllamaUnreachable, NoToolModel, Ready, Busy) dan `StatusText`; `Models` (`ModelItem(Name, SupportsTools)`), `SelectedModel` (hanya model beralat bisa dipilih); `Messages` (`ChatItem`: `MessageKind` User/Assistant/Error/Info, `Text`); `Input`; `Language` ("id"/"en"); `LanguageOptions`; `Texts`; `RefreshModelsAsync()`, `SendAsync()`; `SendCommand`, `StopCommand`, `RefreshCommand`.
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
- Selalu kembali ke status non-sibuk setelah `SendAsync`, juga saat error atau Hentikan.

## Non-goals
- API AutoCAD/Civil 3D, PaletteSet, perintah, executor (Host, 5c).
- Kartu `ask_user` (5b).
- Prompt sistem, pencatatan log, tampilan thinking.
