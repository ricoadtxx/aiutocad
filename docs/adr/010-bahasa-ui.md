# ADR-010: Bahasa UI — Indonesia dan Inggris

- Status: Diterima (pemilik, 2026-12-15)
- Tanggal: 2026-12-15
- Pemutus: pemilik proyek
- Riset terkait: belum ada

## Konteks
Pengguna utama adalah insinyur sipil dan surveyor di Indonesia. Kontributor dan pengguna lain kemungkinan memakai bahasa Inggris. AGENTS.md §3–§4 menetapkan: teks UI hanya lewat resource `.resx`, bahasa id dan en, file id menjadi sumber set kunci, dan terjemahan en mengikuti `docs/user/GLOSSARY.md`.

Ada dua hal yang belum diatur: bagaimana bahasa UI dipilih, dan dalam bahasa apa LLM menjawab.

## Pilihan
Pemilihan bahasa UI:
1. Mengikuti bahasa tampilan Windows (`CultureInfo.CurrentUICulture`): `id` menjadi Indonesia, selain itu Inggris.
2. Mengikuti bahasa produk AutoCAD yang terpasang.
3. Setelan di panel, dengan nilai awal dari pilihan 1.

Bahasa jawaban LLM:
- a. Selalu sama dengan bahasa UI.
- b. Mengikuti bahasa pesan pengguna.

## Keputusan
Keputusan pemilik yang sudah ada: hanya id dan en; bahasa lain tidak didukung sampai ada keputusan baru (AGENTS.md §3).

Diterima pemilik 2026-12-15: usulan di bawah menjadi keputusan.

- **Pilihan 3**: setelan bahasa di panel, nilai awal dari bahasa Windows. Banyak insinyur di Indonesia memakai Windows berbahasa Inggris tetapi lebih suka bahasa Indonesia.
- **Jawaban LLM pilihan b**: mengikuti bahasa pesan pengguna, dengan bahasa UI sebagai cadangan bila tidak jelas. Ini diatur di prompt sistem dan diukur di benchmark.
- Pesan error untuk pengguna selalu dari resource, bukan teks bebas dari LLM.
- Struktur resource: `Strings.resx` netral berisi bahasa Indonesia (sumber set kunci, juga cadangan bila budaya lain diminta) dan satelit `Strings.en.resx`. Dengan begitu `ResourceManager` selalu punya cadangan dan tidak melempar `MissingManifestResourceException`. Atribut `NeutralResourcesLanguage("id")` dipasang.
- Test memastikan kedua berkas resource punya set kunci yang sama dan tidak ada kunci yang tidak terpakai.
- `docs/user/GLOSSARY.md` dibuat bersama resource pertama.

Pertanyaan terbuka: tidak ada.

## Konsekuensi
- Setiap teks baru butuh dua terjemahan; review PR memeriksa glosarium.
- Benchmark perlu set prompt dalam dua bahasa.
