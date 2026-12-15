# Text and translation reuse

[简体中文](text-workflow.md) · [Index](index.en.md)

Create a workspace outside the source directory, then extract. Filter by text, translation state, source path and category. Filters select candidates without deleting them. The AI entry receives the current selection. Editing saves when switching entries; re-extraction preserves translations and marks obsolete source strings.

Exchange UTF-8 JSON or CSV with original and translation columns. Keep source text, whitespace, quotes, newlines and format markers intact. CSV follows quoted-field rules for commas and multiline text. Export either the full current dictionary or the filtered view.

Translation reuse accepts a previous dictionary. Choose fill-only, checked overwrite or append, preview differences, then apply. Review conflicts, undo from the backup when needed, and export only entries changed by the transfer. Dropping a dictionary on the reuse button selects it for preview.

Extraction rules offer candidate presets, excluded paths and regular expressions. Source-language selection handles localized CSV; PO plurals and common dialogue forms are supported. Static candidates can include identifiers and technical strings. Review context before translating them.
