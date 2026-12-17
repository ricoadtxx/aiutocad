# Roadmap

AIUTOCAD is built in milestones. A milestone is done when its exit criteria are met, not when a date arrives. Thresholds marked `TODO` are set after the first benchmark baseline exists; they are not guessed. Detailed planning documents (in Indonesian) will live in `docs/plan/`; they are not written yet.

## Where we are

- **Stage 0 (research and ADRs): done (2026-12-15).** All ADRs are accepted and a spike ran in Civil 3D 2025 (`docs/research/spike-paletteset-ollama.md`). Next: v0.1, starting with the solution scaffold. Decisions: AutoCAD / Civil 3D 2025 and 2026 with Autodesk's .NET 10 update (2027 has a new, incompatible API version and needs a separate build later), `net10.0` / `net10.0-windows`, WPF inside a `PaletteSet`, local LLM through Ollama (Qwen3 or newer, 14B or larger), tool calling instead of generated code, AGPL-3.0-or-later with a section 7 permission for the Autodesk API (ADR-005). Rules for agents: [AGENTS.md](AGENTS.md).
- The LLM is a translator of intent, not a calculator. It picks a tool and fills its parameters. Our code validates, computes geometry, previews, and writes inside one undoable transaction.
- Open before any public release: write the AGPL section 7 permission text and check the Civil 3D EULA (ADR-005).

## Milestones

### Stage 0 — Research and ADRs (done 2026-12-15)
ADRs for the strategy (ADR-000), language and framework (ADR-001), UI (ADR-002), LLM provider abstraction (ADR-003), tool-calling instead of code execution (ADR-004), license (ADR-005), distribution as `.bundle` (ADR-006), MCP as an optional later step (ADR-007), the clarification dialog `ask_user` (ADR-008), how Autodesk assemblies are referenced in builds and CI (ADR-009), and UI languages (ADR-010).

Exit criteria:
- [x] Each ADR above is accepted or explicitly deferred by the owner.
- [x] A spike runs on Civil 3D 2025: a `PaletteSet` with a chat box that gets one streamed answer from a local Ollama model.
- [x] The location of the Civil 3D-specific assemblies is verified (ADR-009).
- [ ] Carried over, required before the first public release: the AGPL section 7 permission text and a check of the Civil 3D EULA (ADR-005).

### v0.1 — Chat and read-only tools (MVP)
Chat panel, Ollama detection (`/api/tags`) with a model list and a setup hint when Ollama is missing, streaming answers, tool registry with typed parameters and validation, drawing context (units, CRS, layer names, selection summary), the `ask_user` dialog (choice, multi_choice, number, text, confirm), and 4–5 read-only tools such as `list_layers`, `get_selection_info`, `get_surface_stats` and `list_alignments`. UI in Indonesian and English. Packaged as a `.bundle` with `PackageContents.xml` for AutoCAD / Civil 3D 2025 and 2026 (`SeriesMin` R25.0, `SeriesMax` R25.1).

Exit criteria:
- `Core` and `Llm` tests pass in CI without AutoCAD installed.
- The benchmark runner exists and a first baseline for Qwen3 14B is recorded (tool selection and parameter accuracy).
- A beta tester (a civil engineer) runs a reference set of read-only questions on a sample drawing without errors or UI freezes.
- Minimum hardware for a 14B model is measured and written to `docs/user/`.

### v0.2 — Survey tools
Tools for drawings that already exist: TIN surface from an existing point group, surface statistics, contour interval, area and volume, and export of points to CSV. AIUTOCAD does not import data into the drawing. The first write tools arrive here, with a confirmation card and single-step undo. Plain forms for routine tasks follow in v0.2.x. Plan (Indonesian): `docs/plan/v0.2-survei.md`.

Exit criteria:
- Area, volume and surface statistics match reference datasets with known values, within the tolerance defined in the central tolerance module.
- Unit or CRS mistakes are rejected by validation, not passed on silently (tested).
- Property-based tests cover the geometry logic in `Core`.

### v0.3 — 2D drawing with preview and confirmation
Polyline, circle, text, grid and dimension tools. Every write tool shows a preview (transient graphics), asks for confirmation, runs on the main thread under a `DocumentLock`, and undoes in one step. `pick_in_drawing` lets the user choose points or objects instead of typing coordinates.

Exit criteria:
- Every write tool has tests for parameter validation, preview, cancel and single-step undo.
- No drawing corruption reported by the beta tester.
- Waiting for an answer never holds a `DocumentLock` and never blocks the UI (tested).

### v0.4 — 3D and parametric objects
3D polyline, extrude, box and set-elevation tools, plus parametric templates where the LLM fills parameters and our code builds the geometry: drainage channel, box culvert, survey marker. Router that loads only 5–8 tools per category so small local models stay accurate.

Exit criteria:
- Benchmark accuracy does not regress by more than 3 percentage points against the recorded baseline (review this number when the baseline exists).
- Templates produce valid, correctly oriented solids on the reference parameter set.

### v0.5+ — Wider coverage and optional integrations
A separate build for AutoCAD / Civil 3D 2027 and newer (needs an ADR and owner approval), multi-step workflows, quantity and report export, Excel export (each library through an ADR), RAG over our own documentation, benchmark across more Ollama models with a recommended list, and an MCP adapter so the same tools can serve other MCP clients (optional, ADR-007). Other LLM providers stay off by default and need the owner's approval, because privacy ("nothing leaves the computer") is part of the product.

## Not planned
- AutoCAD / Civil 3D 2024 and older, other operating systems.
- Siteplans that exist only as images or PDFs (needs a vision model and scale calibration). Trace them into the drawing first.
- Executing code (C#, LISP, scripts) written by the LLM.

## Where a .NET / AutoCAD developer can help

Open tasks will be GitHub issues labelled `help wanted`; the smaller ones will also be labelled `good first issue`. By area:

| Area | Project | Examples |
|---|---|---|
| Core logic | `Core` | Unit and CRS validation, tolerance module, parameter validators, property-based tests |
| LLM client | `Llm` | Ollama streaming client, agent loop, intent router, prompt tuning |
| Tools | `Tools` | Survey tools, 2D/3D drawing tools, parametric templates |
| Panel UI | `Host` | Chat view, dialog components, preview and confirmation card, main-thread marshaling |
| Benchmark | `Bench` | Prompt sets with expected tool calls, runner, per-model reports |
| Packaging | `bundle` | `PackageContents.xml`, bundle layout, CI release workflow |
| Docs | `docs` | User guide in Indonesian and English, glossary, hardware guidance |

Work that touches units, CRS, tolerances or write tools is reviewed with extra care; the rules are in [AGENTS.md](AGENTS.md).
