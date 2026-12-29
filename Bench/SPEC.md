# Bench

## Tujuan
Mengukur seberapa baik model Ollama lokal memilih tool dan mengisi parameter yang valid pada respons PERTAMA, persis seperti produk meminta: prompt sistem yang sama (`SystemPrompt.Text`), daftar tool yang sama (`ask_user` + `QueryTools.All` + `SurveyTools.All` + `DrawTools.All`, sama dengan registry Host), `num_ctx` dan `keep_alive` yang sama, `think` default model. Tool tidak dieksekusi, tanpa AutoCAD.

## CLI
`dotnet run -c Release --project Bench -- --model <nama> --suite <nama> [--runs N]` (runs default 1). Argumen kurang atau salah: cetak usage, exit 2, tanpa menghubungi Ollama. Suite dibaca dari `suites/<nama>.json` (disalin ke folder output). Laporan: `docs/bench/results/<yyyy-MM-dd>-<model>-<suite>-r<runs>.md` (karakter selain huruf, angka, `.`, `_`, `-` diganti `-`); laporan lama tidak pernah ditimpa (akhiran `-2`, `-3`, ...), karena bisa jadi baseline regresi.
`NumCtx` dan `KeepAlive` disalin sebagai konstanta dari `Ui/Settings/AppSettings.cs` (Bench tidak merujuk `Ui`); ubah keduanya bersama.

## Format suite
Lihat `suites/README.md`. Kasus: `id`, `lang` (`id`/`en`), `prompt`, `expect` (`tools` + `args` opsional, `no_tool`, atau keduanya: menjawab tanpa tool atau memanggil salah satu `tools` sama-sama lulus). `Suite.Load` menolak id ganda, lang lain, dan expect yang tidak valid.

## Penilaian (`Scoring`)
Per kasus dan run, hanya panggilan tool pertama: `tool_ok` (nama termasuk `tools`, atau tanpa panggilan bila `no_tool`), `args_valid` (`ToolRegistry.Parse` berhasil; n/a untuk `no_tool`), `args_ok` (hanya bila panggilan pertama adalah tool target `tools[0]`, tool baca lain di `tools` lulus tanpa cek args; subset: string tanpa beda huruf besar/kecil, angka persis, argumen tambahan boleh; n/a bila `args` tidak ada), `pass` = semua yang berlaku benar, plus latensi respons penuh. Exception per kasus dicatat sebagai kasus gagal dengan jenis error, lalu lanjut (pembatalan Ctrl+C menghentikan run tanpa laporan). Sebelum kasus pertama ada satu permintaan pemanasan yang tidak dinilai: memuat model dingin tidak masuk latensi, dan Ollama yang tidak terjangkau atau model yang tidak ada menghentikan run lebih awal. Latensi tidak memasukkan kasus error.

## Non-goals
Multi-turn, eksekusi tool, penilaian jawaban teks, model non-Ollama.
