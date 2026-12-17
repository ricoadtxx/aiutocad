# Roadmap

AIUTOCAD is built in milestones. A milestone is done when its exit criteria are met, not when a date arrives. Thresholds marked `TODO` are set after the first benchmark baseline exists; they are not guessed. Detailed planning documents (in Indonesian) are in `docs/plan/`.

## Where we are

- **Stage 0 (research and ADRs): done (2026-12-15).** Decisions: AutoCAD / Civil 3D 2025 and 2026 with Autodesk's .NET 10 update, `net10.0` / `net10.0-windows`, WPF inside a `PaletteSet`, local LLM through Ollama (Qwen3 or newer, 14B or larger), tool calling instead of generated code, AGPL-3.0-or-later with a section 7 permission for the Autodesk API (ADR-005). Rules for agents: [AGENTS.md](AGENTS.md).
- **v0.1 and v0.1.1: built and released as private release candidates.** Still open: the beta tester run and the measured hardware minimum.
- **v0.2.0: built, private release candidate `v0.2.0-rc.2` (2026-12-17).** Next: v0.2.1 (area and volume; tool names and schemas wait for owner approval).
- The LLM is a translator of intent, not a calculator. It picks a tool and fills its parameters. Our code validates, computes geometry, asks for confirmation, and writes inside one undoable transaction.
- Open before any public release: write the AGPL section 7 permission text and check the Civil 3D EULA (ADR-005).
## Milestones

### Stage 0 — Research and ADRs (done 2026-12-15)
ADRs for the strategy (ADR-000), language and framework (ADR-001), UI (ADR-002), LLM provider abstraction (ADR-003), tool-calling instead of code execution (ADR-004), license (ADR-005), distribution as `.bundle` (ADR-006), MCP as an optional later step (ADR-007), the clarification dialog `ask_user` (ADR-008), how Autodesk assemblies are referenced in builds and CI (ADR-009), and UI languages (ADR-010).

Work done (pull request in brackets):
- [x] Research notes and ADR skeleton (#1), then drafts of ADR-000 to ADR-010 accepted by the owner (#2).
- [x] Target framework moved to .NET 10 for AutoCAD / Civil 3D 2025 and 2026 (#3).
- [x] Spike in Civil 3D 2025: a `PaletteSet` chat box streaming an answer from Ollama; results recorded and ADR-002 accepted (#4).
- [x] Stage 0 marked done (#5).
Exit criteria:
- [x] Each ADR above is accepted or explicitly deferred by the owner.
- [x] A spike runs on Civil 3D 2025: a `PaletteSet` with a chat box that gets one streamed answer from a local Ollama model.
- [x] The location of the Civil 3D-specific assemblies is verified (ADR-009).
- [ ] Carried over, required before the first public release: the AGPL section 7 permission text and a check of the Civil 3D EULA (ADR-005).

### v0.1 — Chat and read-only tools (MVP)
Chat panel, Ollama detection (`/api/tags`) with a model list and a setup hint when Ollama is missing, streaming answers, tool registry with typed parameters and validation, the `ask_user` dialog, read-only tools, UI in Indonesian and English, and a `.bundle` for AutoCAD / Civil 3D 2025 and 2026 (`SeriesMin` R25.0, `SeriesMax` R25.1).

Work done for v0.1.0 (pull request in brackets):
- [x] Solution scaffold: projects `Core`, `Llm`, `Tools`, `Host`, tests and CI (#6).
- [x] Tool contract in `Core`: registry, JSON schema, parameter parsing and validation with errors the model can read (#7).
- [x] Ollama client: model list, capability check, streaming chat (#8).
- [x] Agent loop: tool calls one after another, retry limit for invalid calls, cancel (#9).
- [x] `ask_user` in `Core`: question types, answer validation, metric units with comma or dot, at most 4 questions (#10).
- [x] Chat panel in a new `Ui` project (no Autodesk references, tested in CI): view model, view, Indonesian and English resources, settings (#11), and the question card (#12).
- [x] `Host`: `AIUTOCAD` command, dockable palette, stop on drawing switch or hidden panel (#13).
- [x] Four read-only tools: `get_drawing_info`, `list_layers`, `count_objects`, `list_civil_objects` (#14).
- [x] Model benchmark and first baselines: qwen3:14b 96.8%, qwen3:30b 100% on suite v01 (#15).
- [x] Installable `.bundle` and local draft-release script (#16), beta test guide and `hw-report.ps1` (#17), README describing v0.1.0 (#18). Private release candidate `v0.1.0-rc.1`.
- [x] Every pull request with new code was cross-reviewed by a second agent; owner manual tests in Civil 3D 2025 passed (one known bug, stop then new question, was found and fixed).

Work done for v0.1.1 (look and feel):
- [x] Light and dark theme dictionaries for the panel (#19); the panel follows AutoCAD's `COLORTHEME` and switches live (#20).
- [x] Replies labelled AIUTOCAD in message bubbles, larger panel and text, panel content no longer cut off (#21).
- [x] Themed question card, status dot, Send button that turns into Stop (#23).
- [x] Version 0.1.1 and changelog (#22, #24). Private release candidates `v0.1.1-rc.1` and `v0.1.1-rc.2`.

Not done in v0.1:
- [ ] `pick_in_drawing` (moved to v0.3) and a selection summary tool (not started).
Exit criteria:
- [x] `Core` and `Llm` tests pass in CI without AutoCAD installed.
- [x] The benchmark runner exists and a first baseline for Qwen3 14B is recorded (`docs/bench/README.md`: qwen3:14b 96.8%, qwen3:30b 100% on suite v01).
- [ ] A beta tester (a civil engineer) runs a reference set of read-only questions on a sample drawing without errors or UI freezes.
- [ ] Minimum hardware for a 14B model is measured and written to `docs/user/HARDWARE.md`.

### v0.2 — Survey tools
Tools for drawings that already exist: TIN surface from an existing point group, surface statistics, contour interval, area and volume, and export of points to CSV. AIUTOCAD does not import data into the drawing. The first write tools arrive here, with a confirmation card and single-step undo. Plain forms for routine tasks follow in v0.2.x. Plan (Indonesian): `docs/plan/v0.2-survei.md`.

Work done for v0.2.0 (2026-12-17, pull request in brackets):
- [x] Plan written and approved by the owner: tool list, no data import, summary card as preview (graphic preview moves to v0.3), forms deferred to v0.2.x (#25).
- [x] Spike in Civil 3D 2025 to prove the survey API: COGO points, point groups, TIN surface, statistics, contour style, volume surface, rollback on abort. Results in `docs/research/civil3d-survei-api.md` (#26, #27); spike code removed from main afterwards (#29).
- [x] Core foundation: central tolerance module (length 1e-6 m, relative 1e-6, approved by the owner), drawing unit check from `INSUNITS`, CSV writer for points (#28).
- [x] Write flow for all write tools: action plan, confirmation card with Run and Cancel, one transaction per write with single-step undo, refusal when the active drawing changed (#30).
- [x] Scope change: CSV import parser removed after the owner decided AIUTOCAD only works on existing drawings; CSV export kept (#31).
- [x] Four survey tools: `create_tin_surface`, `get_surface_stats`, `set_contour_interval`, `export_points_csv`, with validation, re-checks inside the transaction, and protection against spreadsheet formulas in exported descriptions. Owner manual tests 32 to 45 passed (#32).
- [x] Benchmark suite v02 with the survey tools, a fairer scoring rule for read-first steps, and a system prompt rule so values are asked through the question card. Results: qwen3:30b 97.9%, qwen3:14b 97.2%, both within 3 points of the v01 baseline (#33).
- [x] User documents for v0.2 (README, install guide, beta scenarios 13 to 18), changelog, version 0.2.0 (#34), and private release candidate `v0.2.0-rc.1`.
- [x] Fixes from the owner's test of rc.1: long answers now scroll to the end; the panel no longer reopens by itself at startup. Manual tests 46 to 49 passed (#35). Private release candidate `v0.2.0-rc.2`.
- [x] Roadmap updated (#36).
- [x] Every pull request with new code was cross-reviewed by a second agent before merge; findings were fixed or answered in the pull request.
Planned:
- [ ] v0.2.1: `measure_area` and `compute_volume` (names and schemas wait for owner approval).
- [ ] v0.2.x: plain forms for routine tasks.

Exit criteria:
- [ ] Area, volume and surface statistics match reference datasets with known values, within the tolerance defined in the central tolerance module. Surface statistics are checked by hand against Civil 3D so far; area and volume come with v0.2.1.
- [x] Unit or CRS mistakes are rejected by validation, not passed on silently (tested: contour units must equal the drawing unit, nothing is converted).
- [x] Property-based tests cover the geometry and validation logic in `Core`.
### v0.3 — 2D drawing with preview and confirmation
Polyline, circle, text, grid and dimension tools. Every write tool shows a preview (transient graphics), asks for confirmation, runs on the main thread under a `DocumentLock`, and undoes in one step. `pick_in_drawing` lets the user choose points or objects instead of typing coordinates.

To do (tool names and schemas are proposals until the owner approves them, AGENTS.md §14):
- [ ] Plan document `docs/plan/v0.3-gambar-2d.md` with the tool list, parameters and limits, approved by the owner.
- [ ] Graphic preview with transient graphics before the confirmation card, cleared on Run, Cancel, Stop and drawing switch.
- [ ] `pick_in_drawing` in the `ask_user` card: pick a point or objects in the drawing; the lock is taken only while picking, never while waiting for the model.
- [ ] Write tools for polyline, circle, text, grid and dimension, each validated (units explicit, layer exists, sane ranges) before preview.
- [ ] Geometry built by code in `Core` with property-based tests (no invalid geometry, no silent unit change).
- [ ] System prompt and benchmark suite v03 with drawing requests, ambiguous requests and requests that must still be refused.
- [ ] User guide, beta scenarios and manual test steps for the drawing tools.
Exit criteria:
- Every write tool has tests for parameter validation, preview, cancel and single-step undo.
- No drawing corruption reported by the beta tester.
- Waiting for an answer never holds a `DocumentLock` and never blocks the UI (tested).

### v0.4 — 3D and parametric objects
3D polyline, extrude, box and set-elevation tools, plus parametric templates where the LLM fills parameters and our code builds the geometry: drainage channel, box culvert, survey marker. Router that loads only 5–8 tools per category so small local models stay accurate.

To do (tool names and schemas are proposals until the owner approves them):
- [ ] Plan document `docs/plan/v0.4-3d-parametrik.md`, approved by the owner.
- [ ] Router: an intent step picks a category, and the model sees only 5–8 tools of that category; measured with the benchmark before and after.
- [ ] 3D tools: 3D polyline, extrude, box, set elevation, with preview, confirmation and single-step undo.
- [ ] Parametric templates: drainage channel, box culvert, survey marker. The model fills parameters, code builds the solids, and a reference parameter set checks size and orientation.
- [ ] Clarifying questions for ambiguous 3D requests such as "make this siteplan 3D" (which layers, which heights), within the 4-question limit.
- [ ] Benchmark suite v04 and a regression check against the earlier suites (limit 3 percentage points).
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
