<h1 align="center">GodotLocalizationExtractor</h1>

<p align="center"><a href="README.md">简体中文</a> · <a href="docs/index.en.md">User guide</a> · <a href="https://github.com/Brilliant-Captain/GodotLocalizationExtractor/releases/latest">Download Windows EXE</a> · <a href="https://discord.gg/2cWbAahVsn">Discord</a></p>

<p align="center">A Windows x64 workbench for Godot text extraction, AI translation, terminology, image and audio replacement, fonts and localization patches.<br />Maintained by Bistarso Localization Team.</p>

<p align="center"><a href="https://github.com/Brilliant-Captain/GodotLocalizationExtractor/releases"><img alt="Downloads" src="https://img.shields.io/github/downloads/Brilliant-Captain/GodotLocalizationExtractor/total?style=plastic" /></a> <a href="https://github.com/Brilliant-Captain/GodotLocalizationExtractor/releases/latest"><img alt="Release" src="https://img.shields.io/github/v/release/Brilliant-Captain/GodotLocalizationExtractor?style=plastic&amp;color=orange" /></a> <a href="https://github.com/Brilliant-Captain/GodotLocalizationExtractor/stargazers"><img alt="Stars" src="https://img.shields.io/github/stars/Brilliant-Captain/GodotLocalizationExtractor?style=plastic" /></a> <img alt="Windows x64" src="https://img.shields.io/badge/platform-Windows_x64-0078D4?style=plastic" /></p>

## Download and run

1. Download **GodotLocalizationExtractor.exe** from [Releases](https://github.com/Brilliant-Captain/GodotLocalizationExtractor/releases/latest).
2. Double-click to open the GUI, or use the same EXE from a terminal.
3. The GUI needs [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).

The EXE includes .NET, GDRE, KeyDot and the UI. Components are extracted to a local cache when needed. Normal use needs no SDK, Node.js or Godot Editor. Resource processing works offline; optional AI uses your configured service. The About window links to the source repository, checks releases and downloads updates with SHA-256 verification.

## Features

- Text extraction, CSV / JSON editing and exchange, AI translation and terminology.
- Image and layer replacement, font coverage, audio browsing and voice replacement.
- Persistent workspaces, batch audio matching and unified patches with optional encryption.

## Choose a task

| Task | Guide |
| --- | --- |
| Inspect resources, extract and edit text, build patches | [Workflow](docs/guide.en.md) |
| Models, translation, review, terminology and usage | [AI](docs/ai-translation.en.md) |
| CSV UTF-8, full translation import and reuse | [Text](docs/text-workflow.en.md) |
| Images and layers | [Images](docs/images.en.md) |
| Audio previews, voice replacement and batch matching | [Audio](docs/audio.en.md) |
| Resource keys and package protection | [Resources](docs/encrypted-resources.en.md) |
| Scripts and batch processing | [CLI](docs/cli.en.md) |

Start with a separate workspace. Export CSV UTF-8, edit the translation column in a spreadsheet, then use Import all text to apply translations across the entire project with undo. For AI, select entries on the text page, send them to AI, configure a model, run a small batch, accept candidates and apply them back. File and folder fields support drag and drop. BBCode, placeholders, newlines and surrounding spaces are preserved.

Static extraction produces candidates. Runtime-generated strings, custom drawing and native extensions can require additional work. Review candidates and preview the finished patch.

## Documentation and building

- [Documentation index](docs/index.en.md) · [CLI](docs/cli.en.md)
- [Build from source](docs/build.en.md) · [Contributing](CONTRIBUTING.md)
- [Third-party components](THIRD_PARTY.md)

## License and contact

Project code is licensed under [MIT](LICENSE). Third-party components retain their own copyrights and licenses; see [Third-party notices](THIRD_PARTY.md).

Bistarso Localization Team · [Discord](https://discord.gg/2cWbAahVsn) · QQ: 1080203709 · [Bilibili](https://space.bilibili.com/261836236)
