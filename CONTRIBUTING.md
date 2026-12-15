# Contributing / 参与维护

Use Windows, PowerShell 7, .NET 9 SDK and Node.js. See [building](docs/build.en.md) / [构建说明](docs/build.zh-CN.md).

Keep resource handling in src/Core, desktop integration in src/App, the workbench in web, and the AI frontend in tools/ai-ui. Long operations must support cancellation and preserve source files. Keep Chinese and English user documentation aligned.

Submit focused changes with reproducible synthetic inputs. Exclude proprietary assets, personal data, credentials, generated workspaces and machine-specific paths. Dependency changes must include version pins, source URLs, SHA-256 hashes and notices.

Original contributions use the root MIT license. Adaptations of the AI and update components retain their upstream MIT NON-AI terms; see THIRD_PARTY.md.
