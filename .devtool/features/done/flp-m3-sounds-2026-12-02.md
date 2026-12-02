---
id: "flp-m3-sounds-2026-12-02"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooflip"
dueDate: null
created: "2026-12-02T11:33:59.000Z"
modified: "2026-12-02T12:35:10.000Z"
completedAt: "2026-12-02T12:26:08.088Z"
labels: ["v1.0.0", "m3", "runtime", "resources"]
order: "Zw"
---
# FLP M3: Sounds

Brief §4.5: optional `AudioStream`s in `FlipBookStyle`: `PageTurnSound`, `CoverOpenSound`, `CoverCloseSound`, and `SoundBus` (default Master). The book plays them on its own internal `AudioStreamPlayer` (process mode Always, a few voices so hurried turns overlap) when a turn starts: cover open when the front or back cover sheet leaves a closed spread, cover close when it lands on one, the page sound otherwise. Instant turns play nothing. The addon ships no sound files.

Files: `Resources/FlipBookStyle.cs`, `Runtime/FlipBook.cs`, tests, test bench (generated short sounds or none).

## Acceptance
- The right stream is chosen for page, open and close turns, and none for instant turns (engine test).
- §8 Pause: a turn with the tree paused plays its sound (manual check).

## Result
- Core `TurnSound` / `TurnSounds.For(turn, spreads)`: none for an instant jump, cover open when the turn leaves a closed spread, cover close when it lands on one, page otherwise. 4 unit tests (`FlipTurnSoundTests`, including N = 0).
- `FlipBookStyle` group *Sounds*: `PageTurnSound`, `CoverOpenSound`, `CoverCloseSound`, `SoundBus` (Master), and `Stream(TurnSound)`.
- `FlipBook`: internal `AudioStreamPlayer` "Sound" (process mode Always, max polyphony 4), played when a turn starts, on the style's bus. A missing stream plays nothing.
- Test bench: generates its sounds in code (low-passed noise rustle for pages, a 90 Hz thump for covers), so the repo holds no sound files. A style set on the book keeps its own sounds.
- `FlipBookSoundTests` (2 engine tests): open, page and close turns pick the right stream on Master; an instant jump is silent; no sounds set plays nothing. Core and godooflip engine tests pass (31/31).
- **Manual check:** listen in the test bench, also with *Pause tree* on (§8 Pause).

## Review (stern-reviewer) and fixes
- **Major, fixed:** setting the player's `Stream` before each `Play()` stops every voice in Godot 4.7, so `MaxPolyphony` never applied and each turn cut off the last turn's sound. The player now holds an `AudioStreamPolyphonic` (4 voices), started once, and each sound starts on its playback with `PlayStream(stream, bus:)`.
- Tests now check voices, not the `Stream` field: `LastSound` / `LastSoundVoice` / `SoundPlayback` (internal), the voice is playing, and a new test shows that three hurried turns leave the first turn's 2 s sound playing. Engine tests 188 pass.
- Board checked it in the test bench and approved it on 2026-12-02.
