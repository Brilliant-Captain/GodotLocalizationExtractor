# Text, CSV and translation reuse

[简体中文](text-workflow.md) · [Index](index.en.md)

## Spreadsheet workflow

1. Choose **Export CSV UTF-8**. Output uses UTF-8 with a BOM, comma separators and CRLF record endings. Original whitespace, quotes and multiline cell contents are retained.
2. Read source columns as text in Excel, WPS or another spreadsheet editor. Fill the translation column and save as CSV UTF-8. Preserve the source text and avoid date conversion, formula evaluation or changes to leading zeros.
3. Choose **Import all text**, or drop the file on that button. Every matching active entry in the project is processed, regardless of the current filter or page.
4. Review the dedicated result card above the entry list. Expand Import details for counts and file format. Empty or unmatched imports explain why no translations changed. Imports save a backup; Undo restores the last change. Dismiss the card when finished.

Empty translations preserve existing text by default. The explicit clear-empty option clears corresponding translations. Unmatched and obsolete entries are skipped. Only translations change; keys, contexts and source metadata remain intact. Conflicting duplicate translations abort the whole import. Use the placeholder-issues filter to inspect imported formatting warnings. To add new source entries, use the reuse/append workflow.

CSV requires original and translation columns; source, Chinese source/translation names, target and translated aliases are accepted. Full columns are key, original, translation, context, confidence, sources and obsolete; sources is a JSON array of strings. JSON dictionaries also support full-project import.

## Encodings and CSV syntax

Full import options include automatic or explicit encoding and delimiter selection. Automatic decoding recognizes UTF-8, BOM-marked Unicode, common BOM-less UTF-16, and Chinese ANSI using GB18030/GBK. It tries UTF-8 first, then GB18030. Choose the actual encoding when uncertain; Western ANSI uses Windows-1252. The import result displays the selected encoding.

Comma, semicolon and tab separators and spreadsheet sep= declarations are supported. Delimiters inside quoted cells remain text. Encoding and quoting errors are separate problems: even UTF-8 files may contain broken quoting. Diagnostics identify the physical line and column. Literal quotes in unquoted fields are supported, including single-item JSON arrays in sources. Delimiters still separate unquoted fields, so cells containing delimiters or newlines need enclosing quotes, and quotes inside an enclosed field must be doubled. Shifted columns, unclosed wrappers and invalid source arrays remain errors. Changing the BOM does not fix these structural problems. Exports always use CSV UTF-8.

## Filters and reuse

Create a workspace outside the source directory, then extract. Filter by text, state, source and category without deleting entries. Export the entire active dictionary or the filtered view. Re-extraction keeps existing translations and marks obsolete strings.

For translation reuse, select a previous dictionary and choose fill-only, checked overwrite or append. Preview differences and conflicts before applying. Backups and complete change reports live under text-history; undo is available while the dictionary has not been edited again. Changed-only export includes the last operation's changes.

Extraction rules provide candidate presets, path exclusions and regular expressions. Source-language selection handles localized CSV; PO plurals and common dialogue forms are supported. Review technical identifiers before translating them.
