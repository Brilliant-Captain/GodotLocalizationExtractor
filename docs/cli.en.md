# Command line

[简体中文](cli.zh-CN.md) · [Index](index.en.md)

One EXE provides the GUI and CLI. No arguments open the GUI. Use `--help` for all commands and `--version` for the version.

```powershell
$tool = '.\GodotLocalizationExtractor.exe'
& $tool inspect --source '.\sample\project.godot'
& $tool create --source '.\sample\project.godot' --workspace '.\workspace'
& $tool extract --project '.\workspace'
& $tool export --project '.\workspace' --output '.\translations.csv'
& $tool import-all --project '.\workspace' --input '.\translations.csv'
& $tool configure --project '.\workspace' --target-locale zh_CN --font '.\font.ttf'
& $tool build --project '.\workspace' --output '.\patch'
```

`--project` accepts a workspace directory or project.gloc.json. Quote paths containing spaces. Other commands: `status`, `font`, `scan-images`, `scan-audio`, `validate`. `--full-json` includes the full project. Results use stdout as JSON; progress and errors use stderr. Exit codes: 0 success, 1 operation error, 2 argument error, 130 cancellation. Ctrl+C cancels the active operation.

`import-all` matches exact source text across the entire project, updating existing active translations with an undo backup. Empty cells are skipped unless `--clear-empty` is supplied. Options: `--encoding auto|utf-8|utf-16le|utf-16be|gb18030|windows-1252`, `--delimiter auto|comma|semicolon|tab`. JSON results report counts and the detected format. Legacy `import` still merges and appends dictionary entries.

## AI

Save a model profile in the GUI first. `ai create` uses those global settings; subsequent commands use the project's saved configuration.

```powershell
& $tool ai create --input '.\translations.csv' --workspace '.\ai-project'
& $tool ai run --project '.\ai-project' --limit 8
& $tool ai status --project '.\ai-project'
& $tool ai accept --project '.\ai-project'
& $tool ai export --project '.\ai-project'
```

Use `ai run --resume` for a saved queue, `--scope failed` for failed/review entries, or `ai export --draft` for a draft export. `ai status` reports full-history Tokens / 词元 and cost totals. Provider billing applies to AI requests.

## JSON actions

`request --file actions.json` executes an action or an array in order. Use `--file -` for stdin. An action looks like `{"method":"open","args":{"path":"workspace/project.gloc.json"}}`. Actions share the opened workspace and can call the same text/image/audio operations as the GUI.

Audio actions share the workspace. Resource IDs come from the full inventory (scan-audio --full-json).

| Method | args |
| --- | --- |
| scan-audio | {} |
| preview-audio | id, side: original / replacement |
| replace-audio | id, path |
| match-audio | path |
| import-audio | items: [{id, path}] |
| enable-audio | id, enabled |
| clear-audio | id |
| export-audio | ids: [id], output |

`ai request --file action.json` accepts AI actions such as `{"project":"ai-project","op":"accept"}`. Legacy `--request`, `--ai-request` and `--inspect` remain available. `--assets` selects a component folder; `--cache-root` chooses the extraction cache.
