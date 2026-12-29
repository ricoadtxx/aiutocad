# Roadmap

AIUTOCAD is built in milestones. A milestone is done when its exit criteria are met, not when a date arrives. Thresholds marked `TODO` are set after the first benchmark baseline exists; they are not guessed. Detailed planning documents (in Indonesian) are in `docs/plan/`.

## Where we are

- **Stage 0 (research and ADRs): done (2026-12-15).** Decisions: AutoCAD / Civil 3D 2025 and 2026 with Autodesk's .NET 10 update, `net10.0` / `net10.0-windows`, WPF inside a `PaletteSet`, local LLM through Ollama (Qwen3 or newer, 14B or larger), tool calling instead of generated code, AGPL-3.0-or-later with a section 7 permission for the Autodesk API (ADR-005). Rules for agents: [AGENTS.md](AGENTS.md).
- **v0.1 and v0.1.1: built and released as private release candidates.** Still open: the beta tester run and the measured hardware minimum.
- **v0.2.0: built, private release candidate `v0.2.0-rc.2` (2026-12-17).**
- **v0.2.1: built, private release candidate `v0.2.1-rc.1` (2026-12-18).**
- **v0.2.2: plain forms (Form tab) and the Civil 3D unit check, tested in Civil 3D 2025 (2026-12-29).**
- **v0.3.0: 2D drawing with preview and point picking, built (2026-12-29); manual test in Civil 3D pending.** Next: v0.4.
- The LLM is a translator of intent, not a calculator. It picks a tool and fills its parameters. Our code validates, computes geometry, asks for confirmation, and writes inside one undoable transaction.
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
Chat panel, Ollama detection (`/api/tags`) with a model list and a setup hint when Ollama is missing, streaming answers, tool registry with typed parameters and validation, the `ask_user` dialog, read-only tools, UI in Indonesian and English, and a `.bundle` for AutoCAD / Civil 3D 2025 and 2026 (`SeriesMin` R25.0, `SeriesMax` R25.1).

Delivered:
- [x] Dockable chat panel (`AIUTOCAD` command) with streaming answers and Stop
- [x] Ollama detection with model list.
- [x] `ask_user` card: choice, multi_choice, number (metric units, comma or dot), text, confirm; at most 4 questions; cancel and Stop.
- [x] Read-only tools: `get_drawing_info` (units, extents, object count, CRS code), `list_layers`, `count_objects`, `list_civil_objects`.
- [x] UI texts in Indonesian and English through resources.

Exit criteria:
- [x] `Core` and `Llm` tests pass in CI without AutoCAD installed.
- [x] The benchmark runner exists and a first baseline for Qwen3 14B is recorded (`docs/bench/README.md`: qwen3:14b 96.8%, qwen3:30b 100% on suite v01).
- [ ] A beta tester (a civil engineer) runs a reference set of read-only questions on a sample drawing without errors or UI freezes.
- [ ] Minimum hardware for a 14B model is measured and written to `docs/user/HARDWARE.md`.

### v0.2 — Survey tools
Tools for drawings that already exist: TIN surface from an existing point group, surface statistics, contour interval, area and volume, and export of points to CSV. AIUTOCAD does not import data into the drawing. The first write tools arrive here, with a confirmation card and single-step undo. Plain forms for routine tasks follow in v0.2.x. Plan (Indonesian): `docs/plan/v0.2-survei.md`.

Delivered in v0.2.0:
- [x] `create_tin_surface`: TIN surface from an existing point group.
- [x] `get_surface_stats`: elevation, 2D/3D area, point and triangle count.
- [x] `set_contour_interval`: minor and major contour interval through a new surface style.
- [x] `export_points_csv`: points to CSV in PNEZD or PENZD order.
- [x] Confirmation card before every change, undone with one `U`.
- [x] Central tolerance module in `Core` (length 1e-6 m, relative 1e-6).

Delivered in v0.2.1:
- [x] `measure_area`: area and perimeter of every closed object on one layer, with totals.
- [x] `compute_volume`: cut, fill and net between two surfaces through a new TIN volume surface.

Delivered in v0.2.2:
- [x] Form tab for points export, volume, area per layer and TIN surface, without the LLM.
- [x] Survey results report the unit as unknown when INSUNITS and the Civil 3D drawing unit differ.

Exit criteria:
- [ ] Area, volume and surface statistics match reference datasets with known values, within the tolerance defined in the central tolerance module. Checked by hand against Civil 3D so far (surface statistics; area 200 and 78.5398 m2; volume cut 0, fill 200, net 200 m3); an automated reference set is still to do.
- [x] Unit or CRS mistakes are rejected by validation, not passed on silently (tested: contour units must equal the drawing unit, nothing is converted).
- [x] Property-based tests cover the geometry and validation logic in `Core`.

### v0.3 — 2D drawing with preview and confirmation
Polyline, circle, text, grid and dimension tools. Every write tool shows a preview (transient graphics), asks for confirmation, runs on the main thread under a `DocumentLock`, and undoes in one step. `pick_in_drawing` lets the user choose points or objects instead of typing coordinates.

Delivered in v0.3.0:
- [x] Drawing tools: polyline, circle, text, grid, dimension (coordinates in the drawing unit, nothing converted).
- [x] Graphic preview in the drawing while the confirmation card is open.
- [x] `pick_in_drawing`: pick a point in the drawing from the question card. Picking objects is moved to a later version.
- [x] Benchmark v04: no regression on the earlier cases, so the router stays in v0.4.

Exit criteria:
- Every write tool has tests for parameter validation, preview, cancel and single-step undo.
- No drawing corruption reported by the beta tester.
- Waiting for an answer never holds a `DocumentLock` and never blocks the UI (tested).

### v0.4 — 3D and parametric objects
3D polyline, extrude, box and set-elevation tools, plus parametric templates where the LLM fills parameters and our code builds the geometry: drainage channel, box culvert, survey marker. Router that loads only 5–8 tools per category so small local models stay accurate.

To do:
- [ ] 3D tools: 3D polyline, extrude, box, set elevation.
- [ ] Parametric templates: drainage channel, box culvert, survey marker.
- [ ] Router: the model sees only the 5–8 tools of one category.
- [ ] Questions for ambiguous 3D requests, such as "make this siteplan 3D".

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
| Panel UI | `Ui`, `Host` | Chat view, dialog components, preview and confirmation card, main-thread marshaling |
| Benchmark | `Bench` | Prompt sets with expected tool calls, runner, per-model reports |
| Packaging | `bundle` | `PackageContents.xml`, bundle layout, CI release workflow |
| Docs | `docs` | User guide in Indonesian and English, glossary, hardware guidance |

Work that touches units, CRS, tolerances or write tools is reviewed with extra care; the rules are in [AGENTS.md](AGENTS.md).
