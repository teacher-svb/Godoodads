# godooflip

A book for your game's UI that turns curled pages. Its child Controls are the pages, so you lay out text, pictures and anything else as ordinary UI. The covers open and close, the paper has thickness, the turning page is shaded and casts a shadow, and the book keeps working while the game is paused.

![A page curling over in the journal demo, with its shadow on the page below](docs/turning.png)

godooflip is a **runtime** addon: its `FlipBook` node ships in your game. The editor plugin only registers the node.

**Requirements:** Godot 4.7 or later, the **.NET** edition, and the [.NET SDK](https://dotnet.microsoft.com/download) 8.0 or later.

## Install

1. **Download** `godooflip-<version>.zip` from the [Releases page](https://github.com/teacher-svb/Godoodads/releases) and **extract it into your project's root folder**, next to `project.godot`. It contains `addons/godooflip/` and `addons/editor_tools_common/`. If you already have `editor_tools_common` from another Godoodads addon, let the newer copy replace it.
2. **Create a C# solution** if your project has none: *Project → Tools → C# → Create C# solution*.
3. **Build** the project (the hammer icon, or `dotnet build`).
4. **Enable** **godooflip** in *Project → Project Settings → Plugins*.
5. **Check it works:** *Add Child Node* lists **FlipBook**.

## Usage

1. Add a **FlipBook** to your UI and give it a size, for example a custom minimum size of 980 × 640 inside a `CenterContainer`. It is a `Control`, so it works in containers. The open book fills its rect: two pages side by side, framed by the covers.
2. **Add pages as child nodes.** Each child Control is a page, in tree order: page 1 is the first right-hand page. A page can be any Control: a `MarginContainer` with a `RichTextLabel`, a `TextureRect`, a scene of your own. Other child nodes (a `Timer`, say) are not pages. In the editor, select a page in the Scene tree to see it on its half of the book; the other pages are hidden.
3. Assign a **FlipBookStyle** to *Style* to set the look (below). Several books can share one style.
4. Turn pages from code:

```csharp
var book = GetNode<FlipBook>("%Journal");
book.Next();                 // turn to the next spread; opens a closed front cover
book.Previous();             // turn back; opens a closed back cover
book.GoToPage(7);            // page by page, faster while more turns wait
book.GoToPage(7, animated: false);
book.Open();
book.Close(toFront: true);   // turns back page by page and shuts the cover
```

Calls made during a turn wait their turn: fast clicking never skips a page, waiting turns run faster, and the last one lands at normal speed. `Next` and `Previous` never close the book; only `Close` does.

### Pages from game data

Build pages in code and add them as children. A Control added while the game runs becomes the last page, and the book stays on its spread:

```csharp
var page = new MarginContainer();
page.AddChild(new RichTextLabel { BbcodeEnabled = true, Text = "[b]Day 12.[/b] Fog until noon." });
book.AddChild(page);
```

`PageCount`, `GetPage(n)` and `RemovePage(control)` (which detaches a page without freeing it) manage them. While the game runs, the book moves its pages into its page renderers, so a page's node path changes; keep references to pages instead of paths. Their scene owner and unique names (`%Name`) keep working.

Pages are rendered only when they change: for 3 frames after they appear, then not at all. If you change a page's content while it shows, call `book.RefreshPage(n)`. For a page that animates, add it to the group `godooflip_live` (`PageSlot.LiveGroup`): it is redrawn every frame while it shows.

### Signals

| Signal | When |
|---|---|
| `TurnStarted(fromSpread, toSpread)` | A turn starts. |
| `TurnFinished(spread)` | A turn lands. |
| `Opened` | A turn lands on an open spread from a closed cover. |
| `Closed(toFront)` | A turn lands on the closed front (true) or back (false) cover. |
| `CloseRequested` | The close input action was pressed. The book then closes itself; it never frees itself or changes scene. |

Spreads count from 0: spread 0 is the closed front cover, 1 the inside front cover with page 1, and the last one is the closed back cover. `CurrentSpread`, `IsTurning`, `IsOpen` and `Spreads` tell where the book is.

### Input and pausing

The book reads **no input** unless you name input actions in its *Input* group: *Next Action*, *Previous Action* and *Close Action* (for example `ui_right`, `ui_left`, `ui_cancel`). It then only reacts while it is visible, and marks those presses handled. Buttons with keyboard focus take the arrow keys first, so give your book's buttons *Focus Mode* None.

The book's *Process Mode* defaults to **Always**, so it turns, slides and plays its sounds while the tree is paused, for a reading panel over a paused game. A process mode you pick is kept.

![The front cover opening, the book sliding from the cover to the open spread](docs/opening.png)

### Style

All look settings are in the `FlipBookStyle` resource:

| Group | Settings |
|---|---|
| Turning | *Turn Duration*, *Hurry Speed* (how much faster waiting turns run), *Turn Frames Per Second* (0 = smooth; above 0 the page moves in steps), *Peak Bend*, *Row Delay* and *Curl* (Top First, Bottom First or Straight: which corner leads), *Lift* (how far height shows on screen), *Grid Columns* and *Grid Rows* (the turning page's mesh). |
| Shading | *Spine Shadow* (a gradient from the spine) and *Spine Shadow Width*, *Curl Shading* and *Light Angle*, *Cast Shadow Colour* (its alpha is the strength) and *Cast Shadow Offset*. |
| Paper | *Paper Texture* over *Paper Colour*, behind every page. |
| Thickness | *Sheet Thickness* (pixels per sheet; 0 is a flat book), the colours of the sheet edges. |
| Covers | A texture for each cover side (front outside and inside, back inside and outside) or the *Cover Colour*; *Cover Overhang* past the pages; *Cover Thickness* and its edge colour; *Spine Width*, *Spine Colour* and *Spine Texture*. |
| Sounds | *Page Turn Sound*, *Cover Open Sound*, *Cover Close Sound* and the *Sound Bus*. The addon ships no sounds; empty plays nothing. |

**Pixel-art games:** set *Turn Frames Per Second* to around 12 and *Grid Columns* / *Grid Rows* low (6 × 3) for a stepped, faceted turn.

## Demo

`demo/godooflip/journal_demo.tscn` (in the repository, not in the release zip) is a journal over a spinning cube. Press **J** or **Journal**: the game pauses, the cover opens and you can read with the buttons or the arrow keys; **Add entry** adds a page from code while you read; **Close** or Escape shuts the book and the game goes on. Its pages, cover art, paper and sounds are all made in code.

![The journal open on its map page](docs/journal.png)

## Good to know

- Text on a page is rendered at the page's size on screen, so it stays sharp when the book is scaled. Pages sit on whole pixels.
- Pages do not take input (buttons on a page do not click), and pages cannot be dragged by the corner. Both are noted for a later version.
- The book is drawn in 2D with a fake 3D lift; it is not a 3D mesh.
- Design notes and the full specification: [docs/briefs/godooflip.md](../../docs/briefs/godooflip.md) in the repository.
