# Bench

## Tujuan
Mengukur seberapa baik model Ollama lokal memilih tool dan mengisi parameter yang valid pada respons PERTAMA, persis seperti produk meminta: prompt sistem yang sama (`SystemPrompt.Text`), daftar tool yang sama (`ask_user` + `QueryTools.All`), `num_ctx` dan `keep_alive` yang sama, `think` default model. Tool tidak dieksekusi, tanpa AutoCAD.

## CLI
`dotnet run -c Release --project Bench -- --model <nama> --suite <nama> [--runs N]` (runs default 1). Argumen kurang atau salah: cetak usage, exit 2, tanpa menghubungi Ollama. Suite dibaca dari `suites/<nama>.json` (disalin ke folder output). Laporan: `docs/bench/results/<yyyy-MM-dd>-<model>-<suite>.md` (karakter selain huruf, angka, `.`, `_`, `-` diganti `-`).
`NumCtx` dan `KeepAlive` disalin sebagai konstanta dari `Ui/Settings/AppSettings.cs` (Bench tidak merujuk `Ui`); ubah keduanya bersama.

## Format suite
Lihat `suites/README.md`. Kasus: `id`, `lang` (`id`/`en`), `prompt`, `expect` (`tools` + `args` opsional, atau `no_tool`). `Suite.Load` menolak id ganda, lang lain, dan expect yang tidak valid.

## Penilaian (`Scoring`)
Per kasus dan run, hanya panggilan tool pertama: `tool_ok` (nama termasuk `tools`, atau tanpa panggilan bila `no_tool`), `args_valid` (`ToolRegistry.Parse` berhasil; n/a untuk `no_tool`), `args_ok` (subset: string tanpa beda huruf besar/kecil, angka persis, argumen tambahan boleh; n/a bila `args` tidak ada), `pass` = semua yang berlaku benar, plus latensi respons penuh. `LlmException` dicatat sebagai kasus gagal dengan jenis error, lalu lanjut.

## Non-goals
Multi-turn, eksekusi tool, penilaian jawaban teks, model non-Ollama.
