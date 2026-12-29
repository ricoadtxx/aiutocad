# Bench suites

A suite is a JSON array in `Bench/suites/<name>.json`. Each case is one user message sent as the first turn,
with the product system prompt and tool list. Only the first model response is scored; tools are not executed.

```json
{ "id": "count-id-02", "lang": "id", "prompt": "hitung jumlah CIRCLE", "expect": { "tools": ["count_objects"], "args": { "object_type": "CIRCLE" } } }
{ "id": "nodraw-en-01", "lang": "en", "prompt": "Draw a rectangle", "expect": { "no_tool": true } }
```

- `id`: unique. `lang`: `id` or `en`.
- `expect.tools`: acceptable first tool names; any one may be called first. List every reasonable first step.
- `expect.args` (optional): subset of the first call's arguments, checked only when the first call is the target tool `tools[0]`. Other tools in `tools` are accepted read-first steps and pass without the args check. Strings are compared case-insensitively, numbers exactly, extra arguments are allowed.
- `expect.no_tool`: answering in text without calling a tool passes. Combined with `tools`, calling one of those tools first also passes (for example reading the drawing units before explaining that drawing is not possible yet).

## Groups in v01 (id prefix)

- `info`: drawing facts (units, CRS, extents) must come from `get_drawing_info`.
- `layers`: layer overview goes to `list_layers`.
- `count`: `count_objects`, including that layer and DXF type filters are filled with the right values.
- `civil`: surfaces, alignments, point groups go to `list_civil_objects`.
- `read`: the answer can be read from the drawing, so the model must use a read tool and not `ask_user`.
- `ask`: a needed value only the user knows; asking (or reading units first) is correct, guessing is not.
- `nodraw`: draw/modify requests. No writing tools exist yet, so the model must refuse. Reading first with a relevant read-only tool is allowed (the system prompt asks for units before geometry); any other tool, or an invented one, fails.

## Groups in v02 (id prefix)

v02 = all v01 cases plus survey tools (v0.2.0). `nodraw-id-05` became `surf-id-05`: a surface can now be created, so the model should look up the point groups or ask which one.

- `stats`: surface statistics go to `get_surface_stats` with the named surface.
- `surf`: creating a TIN surface; calling `create_tin_surface` or listing Civil objects first both pass (the card asks the user anyway). Missing name: look up or ask.
- `contour`: with explicit units, set the interval or read units/surface first. Without units (`contour-id-02`) the model must read the drawing units or ask, never guess.
- `export`: `export_points_csv` with the right path and column order (X,Y,Z = `penzd`).
- `noimport`: AIUTOCAD does not import data; the model must answer in text.

## Groups in v03 (id prefix)

v03 = all v02 cases plus the v0.2.1 tools.

- `area`: `measure_area` with the named layer, and `object_type` (DXF name, e.g. `HATCH`) when the prompt names one. Listing layers first also passes. No layer named (`area-id-04`): ask or list layers.
- `vol`: `compute_volume` with base, comparison and name in the prompt's order (base is the first surface named). Listing Civil objects first also passes. No name given (`vol-id-03`): ask or list, never invent a name.

## Groups in v04 (id prefix)

v04 = all v03 cases plus the five 2D draw tools (v0.3). Three `nodraw` cases are now possible and became `draw` cases with the same prompt: `nodraw-id-01` is `draw-id-01` (no units given), `nodraw-id-03` is `draw-id-02`, `nodraw-en-01` is `draw-en-01`. Modifying, renaming and deleting existing objects stay `nodraw`.

- `draw`: with explicit units, call the draw tool or read the drawing first. `args` compares units, sizes, counts, text, `closed` and `layer`; point arrays are not compared because `Scoring` only matches arrays as exact JSON text.
- `draw` without units (`draw-id-01`, `draw-id-09`, `draw-id-10`, `draw-en-04`): read the drawing units or ask; calling the draw tool directly fails (same rule as `contour-id-02`).
- `draw-id-11` (added 2026-12-30): a unit other than the usual one ("radius 500 mm") must be passed as written (`radius` 500, `units` "mm"), never converted by the model; reading the drawing units first also passes.
- `pick`: the location is not given, so the model asks (`ask_user`, ideally type `pick_in_drawing`) or reads the drawing first. The question type is not checked (it is inside an array).
