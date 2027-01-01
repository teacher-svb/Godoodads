---
id: "scb-m4-acceptance-2026-12-29"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2027-01-01T13:00:00.000Z"
completedAt: "2027-01-01T13:00:00.000Z"
labels: ["v1.0.0", "m4", "acceptance", "test"]
order: "e2"
---
# SCB M4: Acceptance pass

Every criterion of brief §8, with its evidence. Includes AC-11: Edugame's `credits.md` and `licences.md` give identical BBCode with the old and the new converter (Edugame is only read). Independent review of the whole addon.

## Result
| Criterion | Evidence |
|---|---|
| AC-1 Formats | Engine test with a format of its own; `Core/` compiles without Godot in the AC-11 program |
| AC-2 Behaviour kept | The 9 Edugame checks in `ScribeMarkdownTests` |
| AC-3 Escapes, AC-4 Addresses | `ScribeMarkdownEscapeTests`; Godot's own reading in `ScribeLabelTests` |
| AC-5 Node | `ScribeLabelTests` |
| AC-6 Preview | Saved scene: engine test. Preview: checked by the board with M2 |
| AC-7 Links | `ScribeLinkPolicyTests`, engine tests, a simulated click on 4.7.2 and 4.8. Browser: checked by the board with M2 |
| AC-8 Look | `elements_check` and its screenshots on 4.7.2 and 4.8 |
| AC-9, AC-10 Export | `export_check.sh` on 4.7.2 and 4.8. Export dialog: checked by the board with M3 |
| AC-11 Replacement | `credits.md` and `licences.md`: 0 differences in 128 conversions (64 option sets each) |

Not covered: an exported game on 4.7.2 (packs only, no templates) and platforms other than Linux.

## Independent review of the whole addon (2027-01-01)
Verdict "block", four findings, all handled:
1. **An image address could run a script:** Godot loads `[img]` as any resource. Only `res://` image files are loaded now (`ImagePolicy`); an engine test loads a real scripted `.tres` to show the danger and that the label doesn't.
2. **Many tables froze the game** (41 KB: 5.9 s, 2.9 GB): the cell limit now counts for the whole text (40 KB: 0.14 s, 39 MB). The slowest text measured since is 40 KB of alternating lists, 1.7 s in Godot itself, so the README says to limit the length of text from others.
3. **Crossing marks** gave crossing tags: they stay as typed, and the random test checks nesting.
4. **A blank line ends a list**, so numbers restart: documented in the README, and the idea card `scb-idea-loose-lists`.

Also fixed: lines of a too large table were scanned again and again.

The reviewer checked the fixes: 2, 3 and 4 resolved, and one gap left in 1. `res://C:/...` could leave an exported game on Windows (inferred, not run there); it is refused now, with double slashes.
