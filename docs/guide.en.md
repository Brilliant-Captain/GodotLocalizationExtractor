# Workflow

[简体中文](guide.zh-CN.md) · [Index](index.en.md)

1. Choose a source folder, PCK, EXE or project.godot. Inspect it and create a workspace outside the source folder.
2. Extract strings. Review their sources, filter by state and edit translations, or export CSV UTF-8. Fill the translation column in a spreadsheet, then use Import all text to update the entire project by source text, independently of filters and page. Empty cells keep existing translations by default; imports can be undone. Re-extraction keeps existing translations and marks removed strings obsolete.
3. For AI, select the desired entries, open AI Translation, configure your endpoint and model, translate a small batch, accept candidates and apply them to the source workbench. Application settings are separate from workspaces.
4. Choose a target language. Add a font if needed and check glyph coverage. Scan, preview and replace images where supported.
5. Scan originals on the Audio localization page, listen and assign voice files or match a folder. Enable the replacements to package with text and images, or build an audio-only patch. See [Audio](audio.en.md).
6. Choose an output directory and build the patch. Follow its bilingual README.txt to install and remove it. Preserve existing override.cfg settings when merging loaders.

## Drag and drop

Drop one file or folder on a path field or its browse button. Supported fields include sources, workspaces, projects, fonts, executables, output folders, dictionaries, translation reuse, replacement images, replacement audio, voice folders, AI project folders, glossaries and text prompts. A folder containing exactly one eligible file resolves automatically; choose the specific file when several match. Dropping onto export actions selects a folder and opens Save As. Prompt/context textareas import TXT or Markdown content.

## About and updates

About provides the repository, license notices and release page. Update checks run asynchronously at startup and every six hours, with a manual check button. Skip a version or download the offered EXE; size and SHA-256 are checked before it is saved. Use another download location, close the old program and run the new EXE. Projects and saved model settings remain available. Offline operation does not require a successful update check.
