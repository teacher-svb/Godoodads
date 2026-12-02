---
id: "flp-m4-demo-art-2026-12-02"
status: "todo"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T13:19:48.000Z"
modified: "2026-12-02T13:19:48.000Z"
completedAt: null
labels: ["v1.0.0", "m4", "demo"]
order: "e4"
---
# FLP M4: Demo art generated in code

Board decision: the demo art is generated at load, no binary files (brief §6.6: new art, nothing from the reference). A leather front and back cover with an embossed title and a border (drawn as Controls into a one-time SubViewport and used as cover textures), cover insides (marbled endpaper from a `NoiseTexture2D`), a paper grain (`NoiseTexture2D` over the paper colour), and a spine texture. Sounds: reuse the bench generator (moved into a shared demo helper).

## Acceptance
- Covers, endpapers, paper and spine show the generated art in the demo (manual, board check on quality).
