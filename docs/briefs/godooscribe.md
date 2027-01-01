# Project Godoodads: Godot Editor Tools

## Sub-project 7: godooscribe

**Decisions by:** the board (Syndias)
**Status:** 1.0.0, accepted by the board on 2027-01-01. Plan approved by the board on 2026-12-29. Milestones M0–M4 in §7, tracked in the epic `godooscribe` with the labels `v1.0.0` and `m0` to `m4`.
**Source:** the Edugame card `addon-markdown-bbcode-2026-12-29` and Edugame's `scripts/Lib/MDtoBB.cs`, the board's own code without third-party parts. Edugame is only read, never changed from here.

---

### 1. Context

Godot's `RichTextLabel` reads BBCode. Longer texts such as credits, licences and help pages are easier to write as Markdown, in any text editor. Edugame has a working converter for that, but every project that wants it has to copy the file, load the text itself, and add an `include_filter` to every export preset, because Godot leaves `.md` files out of a build.

---

### 2. Goal

A runtime addon that shows a text file in a `RichTextLabel`: converters from text formats to BBCode, a node that uses them with a preview in the editor, and an export plugin that ships the text files a project uses. Markdown is the first and only format in 1.0.0. It must be able to replace Edugame's own converter with identical output for its texts.

---

### 3. Technical baseline

| Item | Decision |
|---|---|
| Engine | Godot 4.7 or later, .NET build. The repo builds with 4.8 (`net10.0`); the code also has to compile for 4.7 (`net8.0`, §10.6) |
| Language | C#, no NuGet or other third-party dependencies |
| Addon | `addons/godooscribe/`, namespace `Godoodads.Scribe`, release tag `godooscribe-v<version>` |
| Usage | **Runtime**, with an export plugin in the editor |
| Converters | Plain C# in `Core/`, without any Godot type, so they are tested without the engine |
| Testing | Core unit tests, gdUnit4 for the node, a scripted real export, screenshots of a real `RichTextLabel` |

#### Layout

```
addons/godooscribe/
  plugin.cfg, README.md, CHANGELOG.md
  Core/        ITextConverter, the Markdown converter, link policy, scan for text files
  Resources/   Options resources per format, the extension list
  Runtime/     The node
  Editor/      Plugin: export plugin and project setting
demo/godooscribe/
tests/godooscribe/
```

---

### 4. Functional requirements

#### 4.1 Converters

- `ITextConverter` has one method: text in, BBCode out. A converter gets its own options in its constructor.
- A new format is a converter class, an options resource and one line in the extension list. Existing formats are not touched.

#### 4.2 Markdown

- `MarkdownToBbcodeConverter`, `MarkdownToBbcodeOptions` and the static `Escape` keep their names, defaults and output. Options: Escape Literal Brackets, Keep Line Breaks, Base Font Size, Lines Above Heading, Lines Below Heading, Rule As Space.
- Supported: headings, bold, italic, strikethrough, inline code, code blocks, nested lists, quotes, tables, rules, links, autolinks, images.
- **Backslash escapes** (new, the one intended change in output): a backslash before Markdown punctuation gives that character, also `\|` in a table cell. Inside code, and before any other character, the backslash stays; the exception is `\|` in a table, which is a pipe inside code too (M1).
- **Addresses** (fix): `[` and `]` in a link or image address are written as `%5B` and `%5D`, and a space as `%20`; in a link address also `"` and `'` as `%22` and `%27`. Without that, a `]` ends the tag early, and an address can add BBCode of its own even with Escape Literal Brackets on (§10.7).

- **Images** (M4 review): only a `res://` path of an image file is loaded; any other address shows the alt text. Godot loads what is in `[img]` as any resource, and a `.tres` can contain a script that runs when it loads: from `user://` on 4.7.2 and 4.8, and from anywhere on the disk on 4.7.2. An exported game looks for a `res://` path that is not in the pack on the disk, without the `res://`, so a drive (`res://C:/`) or a double slash in it is refused. A folder next to the game stays reachable; who can write there can also replace the game.
- **Crossing marks** (M4 review), as in `**a *b** c*`, stay partly as typed, because Godot can't read crossing tags.
- **Limits** (M1 and M4 review), so that a short text can't use up all memory: a text has at most 10,000 table cells, and a table that doesn't fit is shown as plain text, list items below level 32 stay on that level, and a link's text and address have at most 2000 characters each.

#### 4.3 Formats

- One list maps a file extension (`md`) to a format. A format has an options resource, which the inspector edits, and makes its converter.
- An unknown extension gives an error that names the file and the known extensions.

#### 4.4 The node

- `ScribeLabel` extends `RichTextLabel`. Properties: a text file, typed text, the format of the typed text, and the options. With a file set, the file wins and its extension decides the format.
- It converts again when one of these changes, also in the editor. The converted text is **not saved** in the scene: `text` and `bbcode_enabled` are hidden from storage (§10.4).
- A file that can't be read gives an error naming it; in an exported game the error points at the export plugin.

#### 4.5 Links

- A click always emits a signal with the address.
- By default (board, 2026-12-29) an absolute `http` or `https` address also opens in the browser. Everything else (`file:`, `res://`, `mailto:`, relative addresses, `#anchors`, addresses with a user name before the host) only emits the signal. The link text can say anything, so the tooltip shows the real address. For a web address that is exactly what opens, with a host in other letters in its `xn--` form. An address with invisible characters never opens, and the tooltip shows them as `\u202E` (M2 review).
- A signal-only mode exists for text the project did not write itself, such as text from players or a server.
- Nothing opens inside the editor.

#### 4.6 Export

- The export plugin scans every scene and resource **that the preset exports** for quoted `res://` paths with a known extension, and adds those files, each once. This finds our node's files and also paths in a game's own resources, such as Edugame's `CreditsText.TextFile`.
- Text scenes and resources are read as text. Binary `.scn` and `.res` files are loaded, saved as text in a temporary file and scanned the same way (§10.2).
- A quoted text counts only when it is a path as a whole; a path inside a longer text is not a use.
- The project setting `godooscribe/export/extra_files` lists extra files, for paths that only exist in code.
- A used file that doesn't exist gives an export error naming the file and the scene. Godot still finishes the export, with exit code 0 on the command line (§10.3); a plugin can't stop it.
- The project has to be **built before the export**: on a clean checkout, as in CI, a command-line export without `dotnet build` first doesn't load C# plugins, reports nothing and ships no text files. The addon can't detect that (M3 review).
- A format that a game registers itself must also be registered in the editor, or its files listed in the setting (M3 review).
- Rejected: shipping every `.md` file, or importing them as resources (both would ship `CLAUDE.md` and design documents); looking only at our own node (misses other resources); a hand-kept list as the main way (the same chore as `include_filter`).

---

### 5. UI requirements

- The node appears in *Add Child Node* with an icon. Everything else is in the inspector and Project Settings.

---

### 6. Known pitfalls

1. Brackets inside `[code]` are still read as tags: write them as `[lb]` and `[rb]`.
2. `[ul]` and `[ol]` put a mark before every line between the tags: no line breaks right next to the tags.
3. `[size]`, `[list]`, `[quote]`, `[tr]` and `[td]` don't exist and show as plain text.
4. A line with only `- ` or `## ` once caused an endless loop. Its test stays, with a timeout.
5. `meta_clicked` does nothing by itself, so a `[url]` is only underlined until something handles it.
6. A missing image shows nothing and logs an error. Godot only ships an image that the preset selects; "selected scenes" presets don't see images named in a text file.
7. Godot's default theme has no monospace font, so code shows in the normal font until the project's theme sets `mono_font`.

---

### 7. Milestones

Each milestone ends with a board review.

| # | Milestone | Content |
|---|---|---|
| M0 | Foundations | This brief, the engine facts in §10, the addon skeleton |
| M1 | Converter | Interface, Markdown moved with its 9 checks, backslash escapes, safe addresses |
| M2 | Node | Formats and options, file and typed text, editor preview, links, every element checked on screen |
| M3 | Export | The scan, the export plugin and its setting, a real export that is run |
| M4 | Release | Demo, README, CHANGELOG, acceptance pass, version 1.0.0 |

---

### 8. Acceptance criteria

Automated unless noted:

- **AC-1 Formats:** a test adds a format without changing the Markdown classes. Core uses no Godot type.
- **AC-2 Behaviour kept:** the 9 checks from Edugame pass with their expected output unchanged, including the endless-loop one.
- **AC-3 Escapes:** `\*` gives a literal `*`, and every case of §4.2 is tested.
- **AC-4 Addresses:** no address can end its tag or add BBCode, and no image address loads anything but an image file under `res://`.
- **AC-5 Node:** file, typed text, precedence, changed options and a missing file behave as in §4.4.
- **AC-6 Preview:** the editor shows the converted text, and the saved scene doesn't contain it. (The preview itself: manual check.)
- **AC-7 Links:** only absolute http/https addresses open, once per click, and every click emits the signal. (Opening the browser: manual check.)
- **AC-8 Look:** every supported element is looked at in a real `RichTextLabel` on Godot 4.7.2 and 4.8. (Screenshots.)
- **AC-9 Export:** an exported project has the files it uses and no other `.md` files, with "all resources" and "selected scenes" presets.
- **AC-10 Export extras:** a file in the setting ships, a missing file is reported, and an existing `include_filter` does no harm.
- **AC-11 Replacement:** Edugame's `credits.md` and `licences.md` give identical BBCode with its converter and this one.

---

### 9. Out of scope for v1

- Other formats: added when a project needs one.
- Data files (CSV, JSON to resources).
- Relative image paths, and choosing links by keyboard or gamepad (idea cards).

---

### 10. Engine facts verified in M0

Checked on 2026-12-29 in scratch projects outside the repo, headless, on Godot 4.7.2 and 4.8 with the same results unless noted. The exports were packs; on 4.8 also a full Linux build that was run.

1. **`_ExportFile` runs for every exported scene and resource**, and `AddFile` from there ships a `.md` file, from a GDScript and a C# plugin. A second export gives the same result, "selected scenes" presets work, and files nothing refers to stay out. With a leftover `include_filter`, the file is packed by both and still reads normally.
2. **Binary scenes:** a `.scn` loaded and saved again as `.tscn` contains the path as text. M3 exported a `.scn`, a `.res` and a compressed `.res` this way.
3. **Missing file:** `EditorExportPlatform.AddMessage` with type Error prints `ERROR: ...` on the command line, but the pack is still written and the exit code is 0. How the export dialog shows it is a manual check in M3.
4. **Preview text:** a C# `RichTextLabel` subclass that takes `Storage` off `text` and `bbcode_enabled` in `_ValidateProperty` saves a scene without the text.
5. **Code blocks:** `[code]` keeps line breaks, indentation and `[lb]`/`[rb]`. This is the parsed text; the look is checked in M2.
6. **4.8 needs `net10.0`:** `GodotSharp` 4.8.0 refuses a `net8.0` project. Code written for `net8.0` compiles there too.
7. **Addresses:** `[url=https://a]b]x[/url]` shows `b]x`, and `[url=https://a][b]evil[/b]]x[/url]` shows `evil]x`. With `%5D` in the address only `x` shows. A `]` between quotes doesn't end a tag: with `'` or `"` in an address the tag runs on into the text after it.
