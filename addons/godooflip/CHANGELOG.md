# Changelog

All notable changes to godooflip are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).

## [1.0.2] - 2026-12-02

### Fixed
- No see-through split at the spine while a cover opens or closes. A cover turns on its own edge of the spine, which crosses the spine strip, but the strip only showed while both halves had a board. It now runs from the lying board to the turning cover's edge.

## [1.0.1] - 2026-12-02

### Fixed
- A page whose minimum size shrinks after its first layout (autowrapping text laid out before it had a width) now returns to the page size. Before, Godot grew the page to its first, inflated minimum and the slot never fitted it back, so pages could render far taller than the book.

## [1.0.0] - 2026-12-02

First release. godooflip is a **runtime** addon: its `FlipBook` node ships in your game.

### Added
- `FlipBook`, a Control that turns curled pages with one grid mesh and a vertex shader (no bones, no baked animations). The page bends around the spine and curls from its top or bottom corner; text on the turning page stays readable and shows mirrored on its back.
- Pages are the book's **child Controls**, in tree order. In the editor only the selected page shows, at its place on the open book. A Control added while the game runs becomes the last page; `RemovePage`, `PageCount` and `GetPage` manage them. Pages keep their state, owner and unique names.
- Four page slots (`SubViewport`s) that render only when their content changes, for 3 frames, then stop; `RefreshPage` and a live-page group for pages that change.
- `Next`, `Previous`, `GoToPage`, `GoToSpread`, `Open` and `Close`, queued during a turn: fast clicks never skip a page, queued turns hurry, and the last one lands at normal speed. Signals `TurnStarted`, `TurnFinished`, `Opened`, `Closed` and `CloseRequested`.
- Rigid covers drawn from the style (texture or colour), slightly larger than the pages, with a board thickness. A closed book is centred on its cover; opening and closing slide the book in the same move. A spine strip joins the boards.
- Thickness: the sheets stack on each half and their edges show; a turning sheet lifts off one stack and lands on the other.
- Shading: a spine shadow on the turning page, curl shading from the bend, and a soft shadow cast on the pages below.
- Optional sounds for page turns, opening and closing, on their own polyphonic player.
- Optional input actions for next, previous and close; with none set, the book reads no input.
- Works while the tree is paused (process mode Always by default; a process mode you pick is kept).
- A stepped turn framerate and the mesh resolution for pixel-art games.
- `FlipBookStyle`, one resource with every look setting, shareable between books.
- Demo: a journal over a spinning cube (`demo/godooflip/journal_demo.tscn`), with pages, art and sounds made in code.
