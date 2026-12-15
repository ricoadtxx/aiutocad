# Llm

## Tujuan
Klien Ollama (`/api/chat` streaming dan `/api/tags`) di balik satu antarmuka provider, loop agen yang menunggu jawaban pengguna tanpa memblokir, router niat, prompt sistem, serta state percakapan dan rencana.

## API publik
Belum ada.

## Invariant
- Tidak ada referensi ke assembly Autodesk (dijaga oleh architecture test). Hanya bergantung pada `Core`.
- Model hanya memilih tool dan mengisi parameter. Model tidak pernah menghasilkan kode untuk dieksekusi.
- Semua inferensi lokal. Tidak ada data keluar dari komputer pengguna.
- Loop agen tidak memegang `DocumentLock` dan tidak memblokir UI saat menunggu jawaban `ask_user`.

## Non-goals
- Provider LLM non-lokal.
- Menyentuh drawing atau UI.
