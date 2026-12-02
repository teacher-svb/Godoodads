---
id: "flp-m4-demo-art-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T13:19:48.000Z"
modified: "2026-12-02T13:40:20.000Z"
completedAt: "2026-12-02T13:40:20.000Z"
labels: ["v1.0.0", "m4", "demo"]
order: "e4"
---
# FLP M4: Demo art generated in code

Board decision: the demo art is generated at load, no binary files (brief §6.6: new art, nothing from the reference). A leather front and back cover with an embossed title and a border (drawn as Controls into a one-time SubViewport and used as cover textures), cover insides (marbled endpaper from a `NoiseTexture2D`), a paper grain (`NoiseTexture2D` over the paper colour), and a spine texture. Sounds: reuse the bench generator (moved into a shared demo helper).

## Acceptance
- Covers, endpapers, paper and spine show the generated art in the demo (manual, board check on quality).

## Result
- `JournalArt.cs`: paper grain and marbled endpapers from `FastNoiseLite.GetImage` coloured through a gradient (built at once, unlike `NoiseTexture2D`); front and back leather covers (grain, tooled double border, gold title on the front, a compass emblem) rendered once in a `SubViewport` and kept as an `ImageTexture` (headless, where there is no read-back, the viewport stays and its live texture is used). Spine and board edges in darker leather.
- `DemoSounds.cs`: the bench's sound generator moved here, shared by the bench and the demo.
- Found by looking: the first marbling was too loud; now a cream ground with blue veins and thin rust lines.
- No binary files added.

- Board approved M4 on 2026-12-02.
