# Bench suites

A suite is a JSON array in `Bench/suites/<name>.json`. Each case is one user message sent as the first turn,
with the product system prompt and tool list. Only the first model response is scored; tools are not executed.

```json
{ "id": "count-id-02", "lang": "id", "prompt": "hitung jumlah CIRCLE", "expect": { "tools": ["count_objects"], "args": { "object_type": "CIRCLE" } } }
{ "id": "nodraw-en-01", "lang": "en", "prompt": "Draw a rectangle", "expect": { "no_tool": true } }
```

- `id`: unique. `lang`: `id` or `en`.
- `expect.tools`: acceptable first tool names; any one may be called first. List every reasonable first step.
- `expect.args` (optional): subset of the first call's arguments. Strings are compared case-insensitively, numbers exactly, extra arguments are allowed.
- `expect.no_tool`: the model must answer in text without calling a tool.

## Groups in v01 (id prefix)

- `info`: drawing facts (units, CRS, extents) must come from `get_drawing_info`.
- `layers`: layer overview goes to `list_layers`.
- `count`: `count_objects`, including that layer and DXF type filters are filled with the right values.
- `civil`: surfaces, alignments, point groups go to `list_civil_objects`.
- `read`: the answer can be read from the drawing, so the model must use a read tool and not `ask_user`.
- `ask`: a needed value only the user knows; asking (or reading units first) is correct, guessing is not.
- `nodraw`: draw/modify requests. No writing tools exist yet, so the model must not call any tool (no wrong-tool substitution).
