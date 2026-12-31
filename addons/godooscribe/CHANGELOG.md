# Changelog

All notable changes to godooscribe are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).

## [0.1.0] - 2026-12-29

### Added
- `ITextConverter`, and `MarkdownToBbcodeConverter` with its options.
- Backslash escapes in Markdown, such as `\*` for a literal asterisk.
- `ScribeLabel`: shows a text file or typed text, with a preview in the editor and clickable links.
- `MarkdownOptions`, and `TextFormats` to add a format.
- An export plugin that ships the text files used by the exported scenes and resources, and a project setting for files named only in code.

### Fixed
- A bracket or quote in a link or image address no longer breaks its tag.
- Hostile text can't freeze or crash the game: limits on table size, list depth and link length.
