# Llm

## Tujuan
Klien Ollama (`/api/chat` streaming dan `/api/tags`) di balik satu antarmuka provider, loop agen yang menunggu jawaban pengguna tanpa memblokir, router niat, prompt sistem, serta state percakapan dan rencana.

## API publik
Namespace `Aiutocad.Llm`.
- `ILlmProvider`: satu-satunya antarmuka provider (ADR-003): `ListModelsAsync`, `GetModelInfoAsync`, `ChatStreamAsync`; semua menerima `CancellationToken`.
- `OllamaProvider(HttpClient, OllamaOptions)`: implementasi Ollama native (`/api/tags`, `/api/show`, `/api/chat` streaming NDJSON). Pemanggil memegang `HttpClient` dan timeout-nya; request pertama bisa menunggu menit saat model dimuat, jangan beri timeout pendek.
- `OllamaOptions(numCtx, keepAlive, baseUrl?)`: `NumCtx` dan `KeepAlive` wajib, tanpa default (nilai dari benchmark). `BaseUrl` default `http://localhost:11434/` dan harus loopback.
- `ChatRequest(Model, Messages, Tools, Think?)`: satu giliran; `Tools` berisi `ToolDefinition` dari `Core`.
- `ChatMessage(Role, Content, ToolCalls?, ToolName?)` dan `ChatRole` (System, User, Assistant, Tool): `ToolName` hanya untuk hasil tool.
- `LlmToolCall(Name, Arguments)`: argumen berupa `JsonElement` objek.
- `ModelInfo(Name, Capabilities)`: `SupportsTools` benar bila `capabilities` memuat `tools`.
- `ChatEvent` (tertutup): `ThinkingDelta`, `ContentDelta`, `ToolCallsReceived`, `ChatDone` (alasan selesai, jumlah token, durasi muat dan total).
- `LlmException(Kind, Message)` dengan `LlmErrorKind`: `Unreachable`, `ModelNotFound`, `ServerError` (pesan Ollama dipertahankan), `BadResponse`, `Timeout`. `Host` memetakan `Kind` ke teks resource.
- `AgentLoop(ILlmProvider, ToolRegistry, IToolExecutor, AgentOptions)`: satu giliran pengguna lewat `RunAsync(history, userText, ct)` yang mengalirkan `AgentEvent`. `history` diubah di tempat (pemanggil memegangnya antar giliran).
- `IToolExecutor.ExecuteAsync(tool, parameters, ct)`: diimplementasi `Host`. Preview, konfirmasi, `DocumentLock`, dan main thread jadi tugas executor, bukan loop. `ask_user` kelak hanya tool yang executor-nya menunggu kartu UI.
- `IUserConfirmation.ConfirmAsync(ActionPlan, ct)` (`Task<bool>`): meminta pengguna mengonfirmasi rencana tool penulis. true = Jalankan, false = Batal, Hentikan = `OperationCanceledException`. Diimplementasi Ui (`ChatViewModel`), dipakai executor di Host; loop agen tidak berubah dan tidak memanggilnya.
- `ToolOutcome` (tertutup): `Completed(ToolResult)` atau `UserCancelled` (pengguna menekan batal di dialog atau kartu konfirmasi).
- `AgentOptions(Model, Think?, MaxInvalidRetries=2, MaxRounds=10)`: divalidasi (Model terisi, retry >= 0, rounds >= 1). Nilai `MaxRounds` masih tebakan, tinjau setelah benchmark.
- `SystemPrompt.Text`: prompt sistem (Inggris, untuk model); pemanggil menaruhnya sebagai pesan `System` pertama riwayat. Memuat aturan tool baca dulu, tool penulis menampilkan kartu konfirmasi dan pengguna yang memutuskan, batal = jangan ulangi penulisan yang sama, satuan dari pengguna atau drawing (tidak ditebak, tidak dikonversi sendiri), dan nilai yang dibutuhkan tugas ditanyakan lewat `ask_user`, bukan pertanyaan teks biasa.
- `AgentEvent` (tertutup): `AgentThinking`, `AgentContent`, `ToolRejected(Name, Errors)`, `ToolStarted(Tool, Parameters)`, `ToolFinished(Tool, Result)`, `AgentFinished(AgentStopReason)`.
- `AgentStopReason`: `Completed`, `UserCancelled`, `RetryLimitReached`, `RoundLimitReached`.

## Invariant
- Tidak ada referensi ke assembly Autodesk (dijaga oleh architecture test). Hanya bergantung pada `Core`.
- Model hanya memilih tool dan mengisi parameter. Model tidak pernah menghasilkan kode untuk dieksekusi.
- Semua inferensi lokal. Tidak ada data keluar dari komputer pengguna.
- Base URL Ollama wajib loopback; selain itu `OllamaOptions` melempar `ArgumentException`.
- `num_ctx` dan `keep_alive` selalu dikirim di tiap request chat.
- Pembatalan oleh pemanggil keluar sebagai `OperationCanceledException`, tidak dibungkus `LlmException`; respons ditutup.
- Tidak ada teks UI di `Llm`: error hanya membawa `LlmErrorKind` dan detail mentah untuk log.
- Loop agen tidak memegang `DocumentLock` dan tidak memblokir UI saat menunggu jawaban `ask_user`.
- Riwayat selalu utuh setelah `RunAsync` berhenti (normal, batas, `LlmException`, exception executor, pembatalan): tiap tool call punya tepat satu pesan hasil. Bila terputus saat streaming (Hentikan, error, atau dihentikan pemanggil), giliran ditutup dengan pesan asisten berisi teks parsial ditambah `AgentLoop.InterruptedNote`, tanpa tool call yang belum dijalankan, supaya pesan pengguna berikutnya tidak dijawab sebagai lanjutan.
- Pengaman konteks: hasil tool yang JSON-nya lebih dari `AgentLoop.MaxToolResultChars` (7000 karakter, sekitar 3.900 token; diukur dengan qwen3:14b, JSON sekitar 1,8 karakter per token; dipilih untuk `num_ctx` 8192 agar muat prompt sistem + schema tool sekitar 2.600 token dan jawaban) tidak diberikan ke model. Riwayat memuat hasil gagal berisi pesan "too large to read" supaya model meminta pengguna mempersempit permintaan. Berlaku untuk semua tool. Event `ToolFinished` tetap membawa hasil asli.
- Pengingat bahasa: bila pesan terakhir riwayat adalah hasil tool, permintaan berikutnya ditambah satu pesan sistem di akhir yang mengutip akhir teks pengguna (maks `ReminderQuoteChars` = 200 karakter terakhir, di-encode JSON; bila pesan terakhir lebih pendek dari 40 karakter, pesan pengguna sebelumnya ikut dikutip) dan meminta jawaban serta teks kartu `ask_user` dalam bahasa itu (hasil tool berbahasa Inggris diterjemahkan). Hanya dikirim, tidak disimpan di riwayat. Alasan: setelah hasil tool (JSON berbahasa Inggris) qwen3:14b kadang menjawab dalam bahasa Inggris (uji: 2/15 tanpa, 0/15 dengan pengingat). Pesan error tool berbentuk perintah Inggris ("Explain this to the user...") masih ditiru 1/6 dengan kalimat lama; kalimat sekarang menyebut `ask_user` dan terjemahan secara eksplisit (uji: 0/6).
- Hasil baca yang kedaluwarsa: saat pesan pengguna baru masuk, hasil tool read-only dari giliran sebelumnya (kecuali `ask_user`) diganti `StaleJson` di riwayat, dan permintaan pertama giliran itu ditambah `StaleReminder` (hanya dikirim, tidak disimpan) bila ada yang diganti. Hasil tool penulis dan jawaban `ask_user` tetap, karena mencatat apa yang sudah dilakukan dan dijawab. Prompt sistem juga meminta tool dipanggil ulang untuk setiap pertanyaan tentang drawing. Alasan: pengguna bisa mengubah drawing di antara pesan, dan qwen3:14b menjawab pertanyaan yang sama dari hasil lama (uji: 4/9 tanpa; 0/15 hanya bila ketiganya dipakai).
- Pemadatan riwayat: sebelum tiap request ke provider, bila isi semua pesan non-sistem lebih dari `AgentLoop.MaxHistoryChars` (8000 karakter, sekitar 4.400 token; 2.700 prompt sistem + schema, 4.400 riwayat, dan 1.000 jawaban masih di bawah `num_ctx` 8192), pesan tool terlama diganti `{"ok":true,"omitted":"older tool result removed to fit the model context"}` sampai muat. Pesan tool terbaru, teks pengguna, dan teks asisten tidak pernah diganti. Hanya salinan model (`history`) yang dipadatkan; daftar pesan UI terpisah. Anggaran `list_layers` (`QueryShaping.MaxResultChars` = 6000) harus di bawah `MaxToolResultChars`.
- Batal oleh pengguna (`UserCancelled`) mencatat hasil `cancelled` dan tidak memicu giliran LLM baru.
- Setelah satu call dalam respons ditolak, gagal, atau dibatalkan, sisa call respons itu dilewati (hasil `skipped`) karena bisa bergantung pada yang sebelumnya.
- Batas retry: model boleh mengulang maksimal 2 kali setelah call ditolak (ronde beruntun yang memuat call ditolak); lebih dari itu `RetryLimitReached` tanpa ronde LLM lagi.
- Loop tidak memakai `ConfigureAwait(false)` dan tidak memblokir, supaya executor jalan di thread pemanggil (main thread, ADR-002). `OperationCanceledException`, `LlmException`, dan exception executor keluar tanpa dibungkus.

## Non-goals
- Provider LLM non-lokal.
- Menyentuh drawing atau UI.
