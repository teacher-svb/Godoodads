# Changelog

All notable changes to godooscribe are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).

## [1.0.0] - 2027-01-01

First release.

### Added
- `ITextConverter`, and `MarkdownToBbcodeConverter` with its options.
- Backslash escapes in Markdown, such as `\*` for a literal asterisk.
- `ScribeLabel`: shows a text file or typed text, with a preview in the editor and clickable links.
- `MarkdownOptions`, and `TextFormats` to add a format.
- An export plugin that ships the text files used by the exported scenes and resources, and a project setting for files named only in code.

### Fixed
- A bracket or quote in a link or image address no longer breaks its tag.
- Marks that cross, as in `**a *b** c*`, no longer show a stray tag.

### Security
- An image address only loads an image file under `res://`. Godot loads any resource there, and a resource can contain a script that runs.
- Limits on table cells, list depth and link length, so that a short text can't use up all memory.
