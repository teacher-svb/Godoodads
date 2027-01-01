# godooscribe

Shows text files in a `RichTextLabel`. Write your credits, licences or help pages in Markdown, in any text editor; godooscribe converts them to BBCode, previews them in the editor and ships them with your game.

![The demo: a Markdown file on the left, and text that is converted while you type on the right](docs/demo.png)

godooscribe is a **runtime** addon: the `ScribeLabel` node and the converter ship in your game. Markdown is the only format for now, and you can add your own.

**Requirements:** Godot 4.7 or later, the **.NET** edition, and the [.NET SDK](https://dotnet.microsoft.com/download) 8.0 or later (10.0 or later for Godot 4.8). Nothing else.

## Install

1. **Download** `godooscribe-<version>.zip` from the [Releases page](https://github.com/teacher-svb/Godoodads/releases) and **extract it into your project's root folder**, next to `project.godot`.
2. **Create a C# solution** if your project has none: *Project → Tools → C# → Create C# solution*.
3. **Build** the project (the hammer icon, or `dotnet build`).
4. **Enable** **godooscribe** in *Project → Project Settings → Plugins*. The label works without this, but your exported game would miss its text files.

## Usage

1. Add a **ScribeLabel** through *Add Child Node* and give it a size.
2. Set **Text File** to a `.md` file, or type Markdown in **Source Text**. The label shows the result right away.

| Property | What it does |
|---|---|
| Text File | The file to show. Its extension decides the format. It wins over Source Text. |
| Source Text | Typed text, shown when there is no Text File. |
| Format | The format of Source Text. |
| Options | How the text is converted, for example a new `MarkdownOptions`. Empty: the defaults. |
| Open Web Links | A click on a web link opens the browser. On by default. |

- All other properties are those of `RichTextLabel`. Don't set `Text` yourself: the label replaces it. The converted text is not saved in the scene.
- When you edit the file in another program, the preview follows as soon as Godot gets the focus. In a running game, call `Refresh()`.

### From code

```csharp
label.TextFile = "res://texts/help.md";
label.SourceText = "**Well done!**";   // shown when TextFile is empty

// Only the converter, for a RichTextLabel of your own:
using Godoodads.Scribe.Core;
var converter = new MarkdownToBbcodeConverter(new MarkdownToBbcodeOptions { KeepLineBreaks = true });
richTextLabel.Text = converter.Convert(markdown);
```

`MarkdownToBbcodeConverter.Escape(text)` makes any text safe to put between your own BBCode.

### Markdown options

| Option | Default | |
|---|---|---|
| Escape Literal Brackets | on | Brackets in the text show as typed. Off: BBCode in the Markdown works too. |
| Keep Line Breaks | off | Every line break stays. Off: the lines of a paragraph are joined, as in standard Markdown. |
| Base Font Size | 0 | Your label's font size, for larger headings. 0: headings are only bold. |
| Lines Above Heading, Lines Below Heading | 1 | Blank lines around a heading. |
| Rule As Space | off | `---` leaves space instead of a line. |

### Supported Markdown

Headings (`#`), bold, italic, strikethrough, inline code, code blocks, nested lists, quotes, tables, rules, links, `<https://...>` links and images. A backslash gives the character itself: `\*` shows a star.

Keep the items of a list on lines right below each other: a blank line starts a new list, so a numbered list starts again at 1.

## Links

- Every click emits the signal `LinkClicked(address)`. Use it for links of your own, such as `[Shop](shop://open)`.
- Only `http` and `https` addresses open in the browser. Addresses with invisible characters, or with a user name before the site, never open.
- The tooltip shows the address that opens, because the text of a link can say anything.
- To ask the player first, override `OpenInBrowser` in a class of your own.

**Text you didn't write**, such as messages from players: turn **Open Web Links** off, and leave **Escape Literal Brackets** on. Also limit its length, to a few thousand characters for example: the larger the text, the longer Godot needs to lay it out. An image in the text can only show an image file of your game, or one in a folder next to the exported game, such as a mods folder.

## Export

Godot leaves `.md` files out of a build. While the plugin is enabled, it looks through every scene and resource in the export and adds the text files they name. That includes file paths in your own resources. Other `.md` files, such as design notes, stay out.

- **Paths that are only in code** are not found. Add those files to *Project Settings → Godooscribe → Export → Extra Files*.
- **A missing file** is reported as an error with the scene or resource that uses it. Godot still finishes the export.
- **Build before you export from the command line**, for example in CI: `dotnet build`, then `godot --headless --export-release ...`. Without the build, Godot doesn't load C# plugins on a clean checkout, and the text files are left out **without an error**.
- **Images** in a text file are not added by the plugin. Godot ships them with the *all resources* export mode; with *selected scenes*, select them in the preset.

## Replacing your own converter

If your project has its own copy of `MarkdownToBbcodeConverter`:

1. Delete the copy and change its `using` to `using Godoodads.Scribe.Core;`. The class, its options and `Escape` keep their names.
2. Enable the plugin and remove `*.md` from the *include filter* of your export presets.

The output is the same, except that:

- a backslash before punctuation gives the character itself;
- brackets and quotes in addresses no longer break the text;
- marks that cross, as in `**a *b** c*`, stay partly as typed instead of showing a stray tag;
- only image files of the game are loaded, and there are limits on very large input (see *Good to know*).

## Adding a format

1. Write a converter: a class that implements `ITextConverter`.
2. Write its options: a `[Tool]` `[GlobalClass]` resource that extends `TextFormatOptions` and creates the converter. Call `EmitChanged()` in the setters, so the preview follows.
3. Register it, in the game **and** in the editor. A module initializer does both:

```csharp
[System.Runtime.CompilerServices.ModuleInitializer]
internal static void RegisterFormats() => Godoodads.Scribe.TextFormats.Register("txt", () => new PlainTextOptions());
```

## Demo

`demo/godooscribe/scribe_demo.tscn` in the Godoodads repository shows a file, and text that is converted while you type.

## Good to know

- **Code in a monospace font:** Godot's default theme has none. Set `mono_font` of `RichTextLabel` in your theme.
- **Image paths** must be full `res://` paths to an image file (`png`, `jpg`, `webp`, `svg`, `bmp`, `tga`, `exr`, `hdr`, `dds` or `ktx`). For any other address the label shows the alt text. That includes textures saved as `.tres`, because such a file can contain a script. A missing image shows nothing and logs an error.
- **Limits**, so that a short text can't use up all memory: the tables of a text have at most 10,000 cells together (a table that doesn't fit shows as plain text), lists go 32 levels deep, and the text and the address of a link have at most 2000 characters each.
