# Contributing

Thanks for helping with AIUTOCAD. The full project rules are in [AGENTS.md](AGENTS.md) (Indonesian). This page is the English summary for human contributors. Where the two disagree, AGENTS.md wins.

> **Status: Stage 0 (research and ADRs) is done; v0.1 is starting.** There is no product code yet, so the commands below describe the planned setup. See the [roadmap](ROADMAP.md).

## Getting started

You need:
- Windows with **AutoCAD or Civil 3D 2025 or 2026, with Autodesk's .NET 10 update installed** (needed for the `Tools` and `Host` projects and for integration tests; `Core` and `Llm` do not need it).
- The .NET 10 SDK or newer (`Core` and `Llm` target `net10.0`, `Tools` and `Host` target `net10.0-windows`).
- [Ollama](https://ollama.com) with a local model (Qwen3 or newer, 14B or larger) if you work on the chat flow.

```bash
git clone <repo-url>
cd aiutocad
dotnet build -c Release
dotnet test --filter "Category!=RequiresAutoCAD"
```

`Tools` and `Host` need the Autodesk assemblies (`AcCoreMgd`, `AcDbMgd`, `AcMgd`, plus Civil 3D ones). Set the `AutodeskRefDir` property to your AutoCAD / Civil 3D install folder. Set Copy Local to No. Never commit Autodesk DLLs.

Read the `SPEC.md` of the project you work in before changing it. Each one states the project's purpose, public API, invariants and non-goals.

| Project | What it does |
|---|---|
| `Core` | Pure logic, no Autodesk references: tool registry, parameter validation, units and CRS, tolerances, geometry |
| `Llm` | Ollama client, agent loop (waits for user answers without blocking), intent router, prompts, conversation state |
| `Tools` | Tools that call the AutoCAD / Civil 3D API: query, 2D, 3D, survey, utilities, `ask_user` |
| `Host` | Plugin entry point, `PaletteSet`, WPF chat view, dialog components, preview, main-thread marshaling, `DocumentLock`, transactions |
| `Bench` | Prompt sets with expected tool calls and a benchmark runner for local models |
| `bundle` | `PackageContents.xml` and `.bundle` layout |

`Core` and `Llm` must never reference Autodesk assemblies. That is what lets CI test them without AutoCAD.

## Picking a task

Take an issue labelled `help wanted` or `good first issue`, and comment on it before you start so two people do not work on the same thing. For anything not in an issue, open one first. [ROADMAP.md](ROADMAP.md) shows where the project is going.

## Rules that matter most

1. **Never damage the user's drawing, and be correct before fast.** A wrong unit, CRS or coordinate ruins survey work.
2. **Every behavior has an automated test.** A feature without a test does not exist. New geometry logic in `Core` also needs a property-based test (random input, invariants hold). Never delete or weaken a test to make CI green.
3. **Reuse before writing.** Drawing, COGO points, surfaces, alignments and profiles come from the AutoCAD / Civil 3D .NET API. Do not rewrite them. The LLM never writes code that gets executed.
4. **The LLM translates intent; code does the work.** Coordinates, transforms and entity creation are computed by our code, never by the model. Units and CRS come from the drawing and are validated in code. Do not compare floats with `==` or ad hoc epsilons: tolerances live in one place and are documented. Every tool validates its parameters against a schema and sane ranges. A tool that writes to the drawing runs on the main thread under a `DocumentLock`, previews first, asks for confirmation, and uses one transaction so a single undo reverts it. Answers to `ask_user` questions are validated like any other parameter, and waiting for an answer never holds a `DocumentLock` or blocks the UI.
5. **Ask the owner first** before you add a dependency (it needs a short ADR in `docs/adr/`: license, size, activity, alternatives), change the target framework or the minimum AutoCAD / Civil 3D version, add a tool that writes to the drawing, change a tool's name or schema, change a unit/CRS rule or a geometry tolerance, enable a non-local LLM provider, delete a test, change the license, create or push a release tag, or delete a branch. Nothing from the user's drawing or conversation may leave their computer by default.
6. **UI text goes through resources.** Use `.resx` resources, never a string literal. Add a new key to both files (Indonesian and English). The Indonesian file defines the key set. English follows `docs/user/GLOSSARY.md`. Other languages are not supported.
7. **Clean-room.** Use the official Autodesk API, never copy Autodesk sample code, assets, icons, names or trademarks, and never commit or redistribute Autodesk assemblies. No proprietary or paid dependencies (the Autodesk API is the one exception, because the platform requires it).
8. **Licensing.** The project is AGPL-3.0-or-later with an additional permission under section 7 for linking with the Autodesk API (see [LICENSE](LICENSE) and ADR-005). By contributing you agree your contribution is licensed under it, including that permission. The project is not released publicly until the permission text is written and the Civil 3D EULA is checked.

## Before you open a pull request

Run the same gate as CI:

```bash
dotnet format --verify-no-changes
dotnet build -c Release
dotnet test --filter "Category!=RequiresAutoCAD"
```

CI builds and tests `Core` and `Llm` only, because `Tools` and `Host` need the Autodesk assemblies. If you have AutoCAD or Civil 3D, also run the integration tests locally and say so in the PR:

```bash
dotnet test --filter "Category=RequiresAutoCAD"
```

If you changed prompts, tool descriptions, tool schemas or the router, run the benchmark and put the results in the PR (the command is in AGENTS.md once `Bench` exists).

Then:
- Branch from `main` as `feat/<project>-<topic>`, `fix/...`, `refactor/...` or `docs/...`. Nobody pushes to `main` directly.
- Small commits in [Conventional Commits](https://www.conventionalcommits.org) form, for example `feat(tools): add list_layers`.
- If you changed a public API, update that project's `SPEC.md` in the same PR.
- Note user-visible changes in `CHANGELOG.md` under the next version.
- The PR description has 3–5 lines of summary, the risks, the tests you added and, where relevant, benchmark results. CI must be green.

## Review

Every PR gets a correctness review: units and CRS, threading, transactions, edge cases and precision, not only style. The author is never the only reviewer. Some reviews and some code in this project come from AI agents; their output gets the same gate and the same human sign-off as anyone's. The owner merges.

## Language

Code, comments, identifiers, commit messages and PRs are in English. Planning documents, ADRs and user documentation are mostly in Indonesian; ask in the issue if something is unclear. The plugin UI is available in Indonesian and English.
