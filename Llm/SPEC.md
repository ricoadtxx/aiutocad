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

## Invariant
- Tidak ada referensi ke assembly Autodesk (dijaga oleh architecture test). Hanya bergantung pada `Core`.
- Model hanya memilih tool dan mengisi parameter. Model tidak pernah menghasilkan kode untuk dieksekusi.
- Semua inferensi lokal. Tidak ada data keluar dari komputer pengguna.
- Base URL Ollama wajib loopback; selain itu `OllamaOptions` melempar `ArgumentException`.
- `num_ctx` dan `keep_alive` selalu dikirim di tiap request chat.
- Pembatalan oleh pemanggil keluar sebagai `OperationCanceledException`, tidak dibungkus `LlmException`; respons ditutup.
- Tidak ada teks UI di `Llm`: error hanya membawa `LlmErrorKind` dan detail mentah untuk log.
- Loop agen tidak memegang `DocumentLock` dan tidak memblokir UI saat menunggu jawaban `ask_user`.

## Non-goals
- Provider LLM non-lokal.
- Menyentuh drawing atau UI.
