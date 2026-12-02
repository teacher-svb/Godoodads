---
id: "flp-m4-review-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T13:19:48.000Z"
modified: "2026-12-02T13:40:20.000Z"
completedAt: "2026-12-02T13:40:20.000Z"
labels: ["v1.0.0", "m4", "review"]
order: "e5"
---
# FLP M4: Milestone review

Demo for the board, with the **board check on result quality** (brief §7 M4). The board moves this card to *Done* when approved. Do not start M5 before that.

## Review checklist for the board
Focus Godot first so it loads the new build. Open `demo/godooflip/journal_demo.tscn` and press F6.
1. The cube spins. Press **J** or **Journal**: the panel dims the game, the cube stops, the leather cover opens and the book slides to the open spread.
2. Read through with **Next / Back** or the arrow keys: text entries, the map page (page 4), the sheet stacks shifting, the cast shadow and curl.
3. **Add entry** while reading: a new last page appears; go to the end to see it.
4. **Close** or **Escape**: the book closes to the front, then the panel hides and the cube spins again.
5. Sounds on turns and on the covers, also while the game is paused.
6. **Result quality** (brief §7 M4): does it look and feel like a journal you would ship in a game? Note anything to change before M5.

## Summary
- Cards: Opened/Closed signals (done), demo scene, journal content, demo art (review).
- All art and sounds made in code; no binary files.
- Tests: Core 645, engine 201 (demo smoke test included); headless loads clean.

- Board approved M4 on 2026-12-02.
