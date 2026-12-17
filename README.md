# AIUTOCAD

A chat assistant inside AutoCAD and Civil 3D that runs on a local AI model. You describe what you want in plain language; the plugin picks a safe, predefined tool, asks you about anything unclear, shows a preview, and only then changes your drawing.

> **Status: v0.1.1 is in beta (release candidate `v0.1.1-rc.1`, private).** It reads your drawing and answers questions about it; it does not change the drawing yet. See the [roadmap](ROADMAP.md).

## What v0.1 can do

- **Chat panel.** Type `AIUTOCAD` in AutoCAD / Civil 3D to open a dockable chat panel. The interface is in Indonesian or English, and the assistant replies in the language of your last message. Answers stream in as they are written; **Stop** ends an answer at any time. Since v0.1.1 the panel follows AutoCAD's dark or light color theme, and replies appear in bubbles labelled **AIUTOCAD**.
- **Read your drawing (read-only).** The assistant can call four tools, none of which change the drawing:
  - `get_drawing_info`: file name, drawing units, extents, total object count, and whether a Civil 3D coordinate system is set (with its code).
  - `list_layers`: layers with color, on/off, frozen, locked, and object count.
  - `count_objects`: object counts per type or per layer.
  - `list_civil_objects`: Civil 3D surfaces, alignments and point groups.

  Long lists are capped at 200 items; the assistant then says how many there are in total.
- **Questions back to you.** When a request is unclear, the assistant shows a question card instead of guessing: single choice, multiple choice, a number (metric units, comma or dot as the decimal separator), free text, or yes/no. At most 4 questions per card. You can always type your own answer or cancel.
- **Install as a bundle.** A zip with `install.ps1` / `uninstall.ps1` puts the plugin in the `ApplicationPlugins` folder so Civil 3D 2025 / 2026 loads it at startup. See [docs/user/INSTALL.md](docs/user/INSTALL.md).
- **Beta kit.** [docs/user/BETA-TEST.md](docs/user/BETA-TEST.md) lists the test scenarios and a feedback template. `hw-report.ps1` measures your hardware and model speed locally, without reading any drawing.

Example questions: "berapa jumlah objek per layer?", "what units does this drawing use?", "list the surfaces in this drawing".

**Not in v0.1:** drawing or editing objects, surfaces, contours, area and volume calculation, and picking objects in the drawing from a question card. These come in later versions.

**Model results** (31-case benchmark, first response only, 3 runs): `qwen3:30b` 100%, `qwen3:14b` 96.8%. Details in [docs/bench/README.md](docs/bench/README.md).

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
