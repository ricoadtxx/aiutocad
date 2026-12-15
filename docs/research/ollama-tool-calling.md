# Riset Ollama: tool calling, streaming, thinking, capability (Tahap 0)

Tanggal: 2026-12-15. Masukan untuk ADR-003 (abstraksi provider LLM) dan ADR-004 (tool calling, bukan eksekusi kode).
Label: klaim bersumber diberi URL. "diamati lokal" = hasil uji di mesin ini (Ollama 0.40.21). "asumsi" = belum diverifikasi.

## Pertanyaan

1. Bentuk request/response `/api/chat` dengan `tools`, `tool_calls`, hasil tool (role `tool`, `tool_name`), panggilan paralel.
2. Streaming + tools: kapan `tool_calls` muncul di chunk, dan apakah perilaku berubah antar versi.
3. Structured output (`format`): bisa digabung dengan `tools`? Caveat keandalan.
4. Model thinking: parameter `think`, field `thinking`, interaksi dengan tool call dan streaming, cara mematikan.
5. Deteksi kemampuan model: `/api/tags`, `/api/show`, `capabilities`.
6. Pengaturan praktis: `num_ctx`, `keep_alive`, pembatalan request, bentuk error.
7. Keluarga Qwen3 di Ollama (14B ke atas) dan generasi Qwen yang lebih baru.
8. Uji lokal: qwen3:30b pada Ollama 0.40.21.

## Temuan

### 1. Bentuk request/response dengan tools
- `tools` adalah list; tiap entri `{"type":"function","function":{name, description, parameters}}` dengan `parameters` berupa JSON Schema. Pesan berperan `system`, `user`, `assistant`, `tool`; field pesan: `content`, `thinking`, `images`, `tool_calls`, `tool_name`. Sumber: https://github.com/ollama/ollama/blob/main/docs/api.md
- Respons model berisi `message.tool_calls[].function.{name, arguments}`; `arguments` adalah objek JSON (bukan string, berbeda dari OpenAI). Sumber: docs/api.md di atas; terkonfirmasi lokal (bagian Hasil uji).
- Hasil tool dikirim balik sebagai pesan `{"role":"tool","tool_name":"<nama>","content":"..."}`, setelah pesan assistant yang memuat `tool_calls` ditambahkan ke `messages`. Sumber: https://docs.ollama.com/capabilities/tool-calling
- Panggilan paralel: satu respons bisa memuat beberapa `tool_calls`, tiap panggilan punya `index`; semua hasil dikirim bersama di request berikutnya. Dokumen menyebut mengambil hanya panggilan pertama cukup untuk model yang hanya mengeluarkan satu panggilan. Sumber: https://docs.ollama.com/capabilities/tool-calling
- Diamati lokal: tiap `tool_call` juga punya `id` (mis. `call_zpjoejbk`) di samping `function.index`. Field `id` tidak ditemukan di halaman dokumen yang dibaca, jadi jangan bergantung padanya (asumsi: bisa berubah).

### 2. Streaming + tools
- Sejak 2025-05-28 parser streaming membaca template model untuk mengenali prefiks tool call, sehingga konten biasa tetap mengalir dan token tool call ditahan. Sebelumnya Ollama harus menghasilkan seluruh output dulu lalu mem-parse JSON. Sumber: https://ollama.com/blog/streaming-tool (nomor versi tidak disebut di halaman itu; jangan mengarang).
- Chunk berstatus `done:false` dapat membawa `message.tool_calls` utuh (nama + `arguments` objek). Chunk akhir `done:true`, `done_reason:"stop"`, plus statistik. Sumber: docs/api.md dan blog di atas.
- Diamati lokal (0.40.21): tool call datang UTUH dalam satu chunk (bukan argumen bertahap), muncul sebagai chunk terakhir sebelum chunk `done:true`. Detail di bagian Hasil uji.
- Klien harus mengumpulkan `thinking`, `content`, dan `tool_calls` dari semua chunk, menyusunnya jadi satu pesan assistant, lalu menambah hasil tool dan mengulang sampai tidak ada tool call. Sumber: https://docs.ollama.com/capabilities/tool-calling
- Blog menyebut konteks 32k atau lebih dapat memperbaiki hasil tool calling (memori naik). Sumber: https://ollama.com/blog/streaming-tool

### 3. Structured output
- `format` menerima `"json"` atau JSON Schema; `message.content` berisi string JSON sesuai schema. Sumber: https://docs.ollama.com/capabilities/structured-outputs
- Caveat dokumen: sertakan schema juga di prompt, turunkan temperature (mis. 0), dan validasi hasilnya; Ollama cloud belum mendukung structured output. Sumber: sama.
- Halaman structured-outputs TIDAK membahas kombinasi `format` + `tools` maupun `format` + thinking. Apakah keduanya bisa dalam satu request belum terverifikasi (asumsi; perlu uji sebelum diandalkan). Karena tools sudah memberi schema argumen, `format` mungkin tidak diperlukan untuk jalur tool calling; berguna untuk jawaban non-tool bertipe tetap.

### 4. Thinking
- `think` pada `/api/chat` dan `/api/generate`: `true`/`false`, atau string level (mis. `"low"`,`"medium"`,`"high"`; halaman API juga menyebut `"max"`). Unset/null memakai default model. Model yang tidak bisa mati memakai level terendah. Sumber: https://docs.ollama.com/capabilities/thinking dan docs/api.md.
- Jejak penalaran ada di `message.thinking`, jawaban di `message.content`. Saat streaming, token `thinking` datang lebih dulu, lalu `content`. `/api/show` memuat objek `thinking` (`values`, `default`) bila model punya metadata. Sumber: https://docs.ollama.com/capabilities/thinking
- Mematikan: kirim `think:false`. Halaman itu tidak menjelaskan perilaku khusus Qwen3 (default atau interaksi dengan tool call); konfirmasi lewat `/api/show` dan uji (asumsi).
- Diamati lokal: qwen3:30b dengan `think` tidak diset menghasilkan `thinking` panjang (~215 chunk) SEBELUM tool call; `content` kosong. Jadi tanpa `think:false`, tiap panggilan tool membayar biaya token berpikir (288 token eval non-stream).

### 5. Deteksi kemampuan
- `/api/show` (body `{"model":..., "verbose":false}`) mengembalikan `capabilities` (contoh dokumen `["completion","vision"]`), `details`, `model_info`, `template`, `parameters`, `licenses`. Sumber: docs/api.md.
- Diamati lokal: `/api/tags` kini juga memuat `capabilities` dan `details.context_length` per model, jadi satu panggilan cukup untuk daftar + kemampuan. Field ini tidak terlihat di ringkasan docs/api.md yang dibaca; anggap bergantung versi (asumsi), dan siapkan fallback ke `/api/show`.
- Rencana runtime: pilih model hanya jika `capabilities` memuat `tools`; tampilkan peringatan bila tidak.

### 6. Pengaturan praktis
- Default `num_ctx`: halaman FAQ menyebut 4096; halaman context-length menyebut default bergantung VRAM (di bawah 24 GiB: 4k; 24-48 GiB: 32k; 48 GiB atau lebih: 256k) dan menyarankan minimal 64000 untuk agen. Dua halaman ini berbeda; yang terbaru (context-length) tampaknya berlaku untuk versi baru, tetapi belum diverifikasi. Sumber: https://docs.ollama.com/faq , https://docs.ollama.com/context-length
- Cara set: per request `"options":{"num_ctx":N}`, atau env `OLLAMA_CONTEXT_LENGTH` saat server start. Sumber: kedua halaman itu. Diamati lokal: `ollama ps` menampilkan CONTEXT 4096 setelah request dengan `num_ctx:4096`.
- `keep_alive`: default `5m`; nilai string durasi, detik (angka), negatif = selamanya, `0` = unload segera; param request menimpa `OLLAMA_KEEP_ALIVE`. Unload: `keep_alive:0` (dengan `messages` kosong di `/api/chat`). Sumber: https://docs.ollama.com/faq , docs/api.md.
- Pembatalan: menutup koneksi HTTP menghentikan generasi. Ini TIDAK ditemukan di dokumen yang dibaca; berstatus asumsi, uji sebelum dipakai (CancellationToken pada `HttpClient` seharusnya menutup koneksi).
- Paralel/antrian: `OLLAMA_NUM_PARALLEL` default 1 pada kebanyakan backend, `OLLAMA_MAX_QUEUE` 512 (lebih dari itu: 503). Sumber: https://docs.ollama.com/faq
- Error: dokumen tidak mendefinisikan skema error. Diamati lokal (0.40.21): model tidak ada pada `/api/chat` dan `/api/show` mengembalikan HTTP 404 dengan `{"error":"model 'nope:1b' not found"}`. Ollama tidak berjalan: koneksi ditolak di level TCP (tidak diuji, karena Ollama berjalan; asumsi standar HttpClient `HttpRequestException`).
- Pelajaran uji: request pertama setelah model belum dimuat sangat lambat (lihat bawah). Plugin perlu indikator "memuat model" dan timeout panjang di request pertama.

### 7. Keluarga Qwen3 dan penerus
Qwen3 (https://ollama.com/library/qwen3/tags), ukuran 14B ke atas:

| Tag | Ukuran | Konteks | Catatan |
|---|---|---|---|
| qwen3:14b | 9.3GB | 40K | dense |
| qwen3:32b | 20GB | 40K | dense |
| qwen3:30b (= 30b-a3b) | 19GB | 256K | MoE, 3B aktif; ini yang terpasang di mesin ini |
| qwen3:30b-instruct / 30b-thinking | 19GB | 256K | varian 2507 (non-thinking / thinking-only) |
| qwen3:235b (-a22b) | 142GB | 256K | MoE, tidak realistis untuk pengguna biasa |

- Status tool: tag di atas termasuk keluarga yang disebut mendukung tools di blog streaming (Qwen 3) https://ollama.com/blog/streaming-tool; untuk qwen3:30b dikonfirmasi lokal lewat `capabilities`. Status per-tag lain (14b, 32b) belum dicek per halaman library (asumsi).
- Generasi lebih baru (per halaman library, relatif waktu, dibaca 2026-12-15):
  - Qwen3.5 (https://ollama.com/library/qwen3.5): tag 27b (17-20GB), 35b (22GB), 122b (81GB), plus 0.8b-9b; kemampuan vision, tools, thinking; konteks 256K. Pencarian web menemukan issue GitHub Feb 2026 yang menyebut parser/renderer default memakai format Hermes sedangkan Qwen3.5 dilatih dengan format XML Qwen3-Coder, jadi tool calling Qwen3.5 pernah bermasalah: https://github.com/ollama/ollama/issues/14493 (belum diverifikasi apakah sudah diperbaiki di 0.40.x).
  - Qwen3.6 (https://ollama.com/library/qwen3.6): tag 27b (18-19GB), 35b (23GB, latest); vision, tools, thinking; konteks 256K.
  - Qwen3-Next 80B dan Qwen3-Coder (30b, 480b) juga ada dengan tag tools (hasil pencarian, belum dibuka halamannya): https://ollama.com/library/qwen3-coder-next
- Kebijakan proyek (AGENTS.md) "Qwen3 atau lebih baru, minimal 14B" jadi mencakup qwen3:14b/30b/32b, qwen3.5:27b/35b, qwen3.6:27b/35b. Klaim keandalan tool calling harus lewat benchmark (AGENTS.md §9), bukan dari halaman library.

### 8. Uji lokal
Lihat bagian berikut.

## Hasil uji lokal

Lingkungan: Ollama 0.40.21 (`GET /api/version` -> `{"version":"0.40.21"}`), Windows, GPU (`ollama ps`: 100% GPU, runner llamacpp). Tidak ada model yang di-pull atau dihapus.

`GET /api/tags` (diringkas): satu model `qwen3:30b`, family `qwen3moe`, 30.5B, Q4_K_M, ukuran 18.56 GB, `details.context_length` 262144, `capabilities` `["completion","tools","thinking"]`.

`POST /api/show {"model":"qwen3:30b"}`: `capabilities` = completion, tools, thinking; `model_info` `general.architecture=qwen3moe`, `qwen3moe.context_length=262144`; `parameters`: temperature 0.6, top_k 20, top_p 0.95, repeat_penalty 1, stop `<|im_start|>` dan `<|im_end|>`; `template` Go-template yang menyuntik blok `# Tools` bila ada tools.

Tool uji: `get_area(layer: string)`; prompt: "What is the area on layer PARCEL?"; `options.num_ctx` 4096. Parameter lain default (`think` tidak diset).

Non-streaming (request pertama, model belum dimuat): waktu total 227.6 s (load_duration 144 s, prompt_eval 75 s untuk 149 token, eval 8.6 s untuk 288 token). Lambat karena pemuatan model dan prompt eval pertama; bukan representasi kecepatan normal. Bentuk respons:
```json
{"model":"qwen3:30b","message":{"role":"assistant","content":"",
 "thinking":"Okay, let's see. The user is asking for the area on layer PARCEL ... (trim)",
 "tool_calls":[{"id":"call_zpjoejbk","function":{"index":0,"name":"get_area","arguments":{"layer":"PARCEL"}}}]},
 "done":true,"done_reason":"stop","total_duration":227624143800,"load_duration":144005181600,
 "prompt_eval_count":149,"eval_count":288}
```
Hasil: tool call valid, argumen `{"layer":"PARCEL"}` benar.

Streaming (`stream:true`, model hangat): total 1.6 s, 217 chunk NDJSON. Chunk 1-215: `{"message":{"role":"assistant","content":"","thinking":"<token>"},"done":false}` (215 chunk thinking, 0 chunk content). Chunk 216 membawa tool call utuh:
```json
{"message":{"role":"assistant","content":"","tool_calls":[{"id":"call_6wgkso8n","function":{"index":0,"name":"get_area","arguments":{"layer":"PARCEL"}}}]},"done":false}
```
Chunk 217: `{"message":{"role":"assistant","content":""},"done":true,"done_reason":"stop","prompt_eval_count":149,"prompt_eval_cached_count":148,"eval_count":238,"eval_duration":1302013000}` (~183 token/detik).
Hasil: tool call valid pada mode streaming, argumen benar, datang utuh dalam satu chunk, setelah seluruh thinking.

Catatan lokal: `prompt_eval_cached_count` 148 pada request kedua menunjukkan prefix cache bekerja bila prefix prompt (system + tools) stabil.

Error model tidak ada: HTTP 404, `{"error":"model 'nope:1b' not found"}` (tanpa pull).

## Asumsi dan yang belum terverifikasi

- Menggabungkan `format` (schema) dengan `tools` dalam satu request: tidak ada di dokumen, belum diuji.
- Interaksi `think:false` dengan tool calling Qwen3 (akurasi tool/parameter bisa berubah): belum diuji; perlu benchmark.
- Pembatalan dengan menutup koneksi: tidak ada di dokumen yang dibaca; belum diuji.
- Perilaku multi tool call paralel pada Qwen3 14B+: dokumen hanya mengatakan didukung secara umum; belum diuji.
- Bentuk error saat Ollama tidak berjalan; bentuk error saat tool schema tidak valid atau model tanpa dukungan tools: tidak diuji.
- Versi minimum Ollama untuk streaming tool calls dan untuk `capabilities` di `/api/tags`: tidak ditemukan.
- Default `num_ctx` pada 0.40.21 (dokumen FAQ dan context-length bertentangan); `ollama ps` menunjukkan 4096 hanya karena kita menetapkannya.
- Status tools per tag qwen3:14b/32b, qwen3.5, qwen3.6 pada halaman library dan perbaikan issue #14493: tidak diverifikasi di versi ini.
- Hardware minimum model 14B: sengaja tidak ditebak (AGENTS.md §9, tunggu benchmark).

## Implikasi untuk ADR-003 dan ADR-004 (opsi, bukan keputusan)

ADR-003 (abstraksi provider):
- Opsi A: antarmuka sendiri `IChatProvider` dengan model data netral (pesan, tool def, tool call dengan `arguments` sebagai `JsonElement`, event stream: ThinkingDelta, ContentDelta, ToolCall, Done) dan satu implementasi Ollama native `/api/chat`. Kelebihan: field `thinking`, `capabilities`, `keep_alive`, `num_ctx` langsung tersedia. Kekurangan: provider lain harus menulis adaptor.
- Opsi B: pakai endpoint OpenAI-compatible Ollama. Lebih mudah ganti provider, tetapi `think`, `num_ctx`, `keep_alive` kemungkinan tidak tersedia (asumsi, tidak diperiksa).
- Antarmuka perlu: `GetModelsAsync` + `GetCapabilitiesAsync` (tags/show), `CancellationToken` di semua panggilan, event "model loading" karena request dingin bisa menunggu menit (diamati 228 s).
- Aturan runtime: tolak model tanpa `tools` di `capabilities`; selalu set `num_ctx` eksplisit (jangan bergantung default, yang berbeda antar versi/VRAM); set `keep_alive` agar model tidak diunload tengah sesi (mis. 30m, nilai perlu diputuskan).
- Pilihan `think`: (1) default model, (2) `false` untuk latensi dan biaya token, (3) dikonfigurasi per model. Putuskan setelah benchmark membandingkan akurasi tool call dengan/tanpa thinking.

ADR-004 (tool calling, bukan eksekusi kode):
- Fakta pendukung: `arguments` datang sebagai objek JSON terstruktur dan valid di uji lokal; ini cocok dengan record bertipe + validator di `Core` (AGENTS.md §5). Tetap validasi, jangan percaya: model bisa salah satuan atau nama layer.
- Streaming: tool call datang utuh dalam satu chunk, jadi UI dapat menampilkan thinking/konten bertahap dan mengeksekusi tool hanya setelah chunk tool call lengkap (tanpa merakit argumen parsial). Asumsi ini berlaku di 0.40.21; bungkus dalam adaptor supaya perubahan perilaku antar versi tidak bocor ke loop agen.
- Loop agen: kumpulkan thinking/content/tool_calls per giliran, tambahkan pesan assistant utuh, kirim hasil dengan `role:"tool"` + `tool_name`, ulangi sampai tanpa tool call. Dukung banyak tool call per respons (eksekusi berurutan; tool penulis tetap lewat konfirmasi dan DocumentLock sesuai §6).
- `ask_user` sebagai tool biasa cocok dengan alur ini: loop berhenti menunggu pengguna, lalu mengirim jawaban sebagai hasil tool.
- Structured output (`format`) opsional: mungkin tidak perlu pada jalur tool; kandidat untuk router niat atau ringkasan bertipe. Uji kombinasi dengan tools dulu.
- Opsi mitigasi kegagalan tool call: validasi lalu kirim pesan error terstruktur ke model untuk satu kali retry (batas retry perlu diputuskan); tolak argumen yang tidak lolos schema.
- Benchmark (Bench/) sebaiknya mengukur: akurasi nama tool dan argumen, dengan/tanpa `think`, qwen3:14b vs 30b vs 32b vs qwen3.5/3.6, latensi dingin vs hangat, dan efek `num_ctx`.

## Sumber

- https://github.com/ollama/ollama/blob/main/docs/api.md (via ringkasan WebFetch)
- https://docs.ollama.com/capabilities/tool-calling
- https://docs.ollama.com/capabilities/thinking
- https://docs.ollama.com/capabilities/structured-outputs
- https://docs.ollama.com/context-length
- https://docs.ollama.com/faq
- https://ollama.com/blog/streaming-tool
- https://ollama.com/library/qwen3/tags
- https://ollama.com/library/qwen3.5
- https://ollama.com/library/qwen3.6
- https://ollama.com/library/qwen3-coder-next
- https://github.com/ollama/ollama/issues/14493
- Uji lokal: Ollama 0.40.21, 2026-12-15, `/api/version`, `/api/tags`, `/api/show`, `/api/chat` (non-stream dan stream).
