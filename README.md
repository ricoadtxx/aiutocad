# AIUTOCAD

A chat assistant inside AutoCAD and Civil 3D that runs on a local AI model. You describe what you want in plain language; the plugin picks a safe, predefined tool, asks you about anything unclear, shows a preview, and only then changes your drawing.

> **Status: v0.3.0 is in beta (private release candidate).** It reads your drawing, builds TIN surfaces, sets contour intervals, exports points, measures areas and calculates volumes, from the chat or from plain forms, and since v0.3 it draws 2D objects with a graphic preview. Every change to the drawing waits for your confirmation. See the [roadmap](ROADMAP.md).

## What it can do

- **Chat panel.** Type `AIUTOCAD` in AutoCAD / Civil 3D to open a dockable chat panel. The interface is in Indonesian or English, and the assistant replies in the language of your last message. Answers stream in as they are written; **Stop** ends an answer at any time. The panel follows AutoCAD's dark or light color theme, and replies appear in bubbles labelled **AIUTOCAD**.
- **Read your drawing (read-only).** These tools never change the drawing:
  - `get_drawing_info`: file name, drawing units, extents, total object count, and whether a Civil 3D coordinate system is set (with its code).
  - `list_layers`: layers with color, on/off, frozen, locked, and object count.
  - `count_objects`: object counts per type or per layer.
  - `list_civil_objects`: Civil 3D surfaces, alignments and point groups.
  - `get_surface_stats` (v0.2): elevation min/max/mean, 2D and 3D area, point and triangle count of a surface, and whether it is out of date (needs a rebuild in Civil 3D).
  - `measure_area` (v0.2.1): area and perimeter of every closed object on one layer (closed polylines, also ones closed by snapping, circles, ellipses, closed splines, hatches, regions), with totals. Open objects are skipped and counted. Works in plain AutoCAD too.

  Long lists are shortened so the local model can read them: at most 50 layers in detail (most objects first; empty layers grouped by color; the rest only counted), 50 objects per area measurement, and 200 items in other lists. Totals always cover everything, and the assistant says how many items exist.
- **Survey tools (v0.2).** AIUTOCAD works on drawings that already exist; it does not import data.
  - `create_tin_surface`: a new TIN surface from an existing point group (at least 3 points). The surface name must be new.
  - `set_contour_interval`: minor and major contour interval of a surface. The unit is required and must be the drawing's unit; nothing is converted. Major must be a whole multiple of minor. AIUTOCAD creates a new surface style named `AIUTOCAD <surface> <minor>-<major> <unit>` from the current style and assigns it; your existing styles are never edited.
  - `export_points_csv`: COGO points (all, or one point group) to a `.csv` or `.txt` file, in PNEZD or PENZD order. Every line starts with the point number; PENZD gives X, Y, Z order. The drawing is not changed. An existing file is replaced only if you say so.
  - `compute_volume` (v0.2.1): cut, fill and net volume between a base and a comparison surface, through a new TIN volume surface (net = fill - cut, as Civil 3D reports it). It is refused before the confirmation card when the two surfaces do not overlap in plan (the message shows their extents) or when a surface is out of date. AIUTOCAD never rebuilds your surfaces; note that a surface keeps the data it was built from, so moving or redrawing its source objects does not change it until you add them again and rebuild.
- **2D drawing (v0.3).** `draw_polyline`, `draw_circle`, `add_text`, `draw_grid` and `add_dimension`, with coordinates in the drawing's unit (nothing is converted). A missing layer is created; a locked or frozen layer is refused. While the confirmation card is open, the objects to be drawn are shown in the drawing as a preview. When a location is needed, the question card has a **Pick in drawing** button for clicking a point.
- **Confirm before change.** Every action that changes the drawing, or replaces a file, first shows a confirmation card: what will happen, how many objects, and any warnings. Nothing changes until you press **Run**; **Cancel** stops it. A drawing change is one step, so one `U` undoes it.
- **Questions back to you.** When a request is unclear, the assistant shows a question card instead of guessing: single choice, multiple choice, a number (metric units, comma or dot as the decimal separator), free text, or yes/no. At most 4 questions per card. You can always type your own answer or cancel.
- **Install as a bundle.** A zip with `install.ps1` / `uninstall.ps1` puts the plugin in the `ApplicationPlugins` folder so Civil 3D 2025 / 2026 loads it at startup. See [docs/user/INSTALL.md](docs/user/INSTALL.md).
- **Beta kit.** [docs/user/BETA-TEST.md](docs/user/BETA-TEST.md) lists the test scenarios and a feedback template. `hw-report.ps1` measures your hardware and model speed locally, without reading any drawing.

Example requests: "berapa jumlah objek per layer?", "buat surface TIN bernama EG dari point group TOPO", "set the contour interval of surface EG to 1 m minor and 5 m major", "ekspor semua titik ke C:\data\titik.csv dengan urutan x,y,z", "ukur luas layer KAVLING", "hitung volume antara EG dan FG, simpan sebagai VOL-1".

**Not yet:** editing or deleting existing objects, importing data, 3D objects, and picking objects (not points) in the drawing from a question card.

## Model benchmark

How well a local model picks the right tool and fills its parameters on its first answer, per plugin version. Each case runs 3 times, with the same system prompt, tools and `num_ctx` 8192 as the plugin. Machine: Windows 10, NVIDIA RTX 4090, both models fully on the GPU. Latency is the median (p50) after a warm-up. Details and raw reports: [docs/bench/README.md](docs/bench/README.md).

| Plugin version | Model | Score | Indonesian | English | Latency p50 | Date |
|---|---|---|---|---|---|---|
| v0.1 / v0.1.1 | `qwen3:30b` | 100% (93/93) | 100% | 100% | 1.5 s | 2026-12-16 |
| v0.1 / v0.1.1 | `qwen3:14b` | 96.8% (90/93) | 95.5% | 100% | 2.4 s | 2026-12-16 |
| v0.2.0 | `qwen3:30b` | 97.9% (141/144) | 99.0% | 95.2% | 1.8 s | 2026-12-17 |
| v0.2.0 | `qwen3:14b` | 97.2% (140/144) | 99.0% | 92.9% | 2.9 s | 2026-12-17 |
| v0.2.1 | `qwen3:14b` | 97.2% (140/144) | 98.0% | 95.2% | 3.0 s | 2026-12-18 |
| v0.2.2 | `qwen3:30b` | 95.9% (164/171) | 95.1% | 97.9% | 2.7 s | 2026-12-22 |
| v0.2.2 | `qwen3:14b` | 95.3% (163/171) | 95.9% | 93.8% | 3.4 s | 2026-12-22 |

From v0.2.0 the benchmark also covers the survey tools. The v0.2.1 run checks that the changed system prompt does not lower accuracy. From v0.2.2 the benchmark also covers `measure_area` and `compute_volume` (more and harder cases, so the totals are not directly comparable with earlier rows). Results depend on the GPU: a smaller GPU will be slower, and `qwen3:30b` needs about 18 GB of GPU memory versus about 9.3 GB for `qwen3:14b`.

## What it will do

- **Chat panel** docked in AutoCAD / Civil 3D, in Indonesian and English.
- **2D and 3D drawing** from explicit parameters, plus parametric objects (for example a drainage channel or a box culvert).
- **Survey and civil tools**: build TIN surfaces from existing points, set contour intervals, calculate area and volume, export points to CSV. AIUTOCAD works on drawings that already exist; it does not import data.
- **Questions back to you** when a request is ambiguous ("which layer should become 3D, and how tall?") instead of guessing.
- **Preview, confirm, undo**: every change to the drawing is previewed, confirmed by you, and undone in one step.

## How it works

```
You (chat) → local LLM (Ollama) → picks a tool + parameters
                                        ↓
              our code validates units, CRS and ranges, computes geometry
                                        ↓
                       preview → your confirmation → one transaction
```

The model is a translator of intent, not a calculator. It never writes code that gets executed, and it never computes coordinates. Those jobs belong to tested code inside the plugin.

## Requirements

- Windows, with **AutoCAD or Civil 3D 2025 or 2026 with Autodesk's .NET 10 update installed** (older versions are not supported; 2027 and newer need a separate build, planned for later). Survey tools that need COGO points and TIN surfaces will require Civil 3D.
- [Ollama](https://ollama.com) installed on the same computer.
- A local model: **Qwen3 or newer, 14B parameters or larger** (for example `ollama pull qwen3:14b`; exact model tags are confirmed by our benchmark).
- Enough RAM or GPU memory for a 14B model next to Civil 3D. The minimum is not known yet and will be measured, then published in `docs/user/`.

## Privacy

Inference runs on your computer. Drawing data and conversations do not leave it by default. Any non-local provider would be off by default and needs explicit approval.

## Not planned

- AutoCAD / Civil 3D 2024 and older, macOS, Linux.
- Siteplans that exist only as images or PDFs (trace them into the drawing first).
- Running code written by the AI model.

## Repository layout

| Folder | Purpose |
|---|---|
| `Core/` | Pure logic with no Autodesk references: tool registry, validation, units and CRS, tolerances |
| `Llm/` | Ollama client, agent loop, intent router |
| `Ui/` | WPF chat panel, question cards, id/en resources (no Autodesk references) |
| `Tools/` | Tools that call the AutoCAD / Civil 3D API |
| `Host/` | Plugin entry point, chat panel, preview and confirmation UI |
| `Bench/` | Prompt sets and a benchmark runner for local models |
| `bundle/` | `.bundle` packaging for auto-loading |
| `tests/` | Unit tests for `Core` and `Llm`, shared fixtures, integration tests that need AutoCAD |
| `docs/` | ADRs, plans, research, user guide |

## Building

- Targets: `net10.0` for `Core` and `Llm`, `net10.0-windows` for `Ui`, `Tools` and `Host`.
- `Core` and `Llm` build and test without AutoCAD: `dotnet test --filter "Category!=RequiresAutoCAD"`.
- `Tools` and `Host` need the Autodesk assemblies (`AcCoreMgd`, `AcDbMgd`, `AcMgd`, plus Civil 3D ones). Point the `AutodeskRefDir` property at your AutoCAD / Civil 3D install folder. Autodesk DLLs are never committed to this repository.

## Contributing

Rules for people and AI agents are in [AGENTS.md](AGENTS.md): small tasks, tests first, cross review for correctness, and owner approval for new dependencies, new write tools and license changes. Open tasks will be GitHub issues labelled `help wanted`.

## License

AGPL-3.0-or-later (see [LICENSE](LICENSE)), with an additional permission under AGPL section 7 for linking with the Autodesk API (ADR-005). The text of that permission is still being written, and there is no public release until it is done.

## Trademarks and independence

AIUTOCAD is an independent project. It is not affiliated with, endorsed by, or sponsored by Autodesk. Autodesk, AutoCAD and Civil 3D are trademarks of Autodesk, Inc. We do not copy Autodesk code, assets, icons or samples, and we do not redistribute Autodesk assemblies.
