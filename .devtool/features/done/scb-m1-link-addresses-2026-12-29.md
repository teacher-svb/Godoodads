---
id: "scb-m1-link-addresses-2026-12-29"
status: "done"
priority: "medium"
assignee: "claude"
epic: "godooscribe"
dueDate: null
created: "2026-12-29T10:02:17.000Z"
modified: "2026-12-29T12:24:19.000Z"
completedAt: "2026-12-29T12:24:19.000Z"
labels: ["v1.0.0", "m1", "core", "bug"]
order: "b2"
---
# SCB M1: Brackets in link and image addresses

Spec: `docs/briefs/godooscribe.md` §4.2 (AC-4). Found while planning, checked on 4.7.2 and 4.8: `[x](https://a][b]evil)` ends the `[url]` tag early, so an address can add its own BBCode even with Escape Literal Brackets on.

Write `[` and `]` in addresses as `%5B` and `%5D`, for links, autolinks and images. Also check that the private characters used as placeholders can't be typed into the text to repeat or lose a part.

**Acceptance:** tests with brackets in all three kinds of address and with the placeholder characters in the text.

## Result (2026-12-29)
Brackets become `%5B` / `%5D` and spaces `%20` in links, autolinks and images. Found on the way and fixed: code marks inside an address (``[x](a`b`c)``) put a `[code]` tag into the `[url]` tag. The placeholder characters U+E000 and U+E001 now stay as typed.

- **Consequence:** an image file with brackets in its name can't be shown.
- 10,000 random texts: only whole, balanced tags of our own come out.
- Three mutations (no `%5D`, no protection of the placeholder characters, no escaped pipe at the end of a row) each make tests fail.
