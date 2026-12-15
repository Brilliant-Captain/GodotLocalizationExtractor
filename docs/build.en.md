# Build from source

[简体中文](build.zh-CN.md)

Requirements: Windows x64, PowerShell 7, .NET 9 SDK, Node.js 24 and npm.

```powershell
./tools/bootstrap.ps1
./tools/build-ai-ui.ps1
./tools/build.ps1 -SkipBootstrap
```

Output: `release/v0.4.1/GodotLocalizationExtractor.exe`.

Dependency versions and hashes are pinned in dependencies.lock.json and tools/ai-ui/package-lock.json. The release embeds the runtime, web assets, scripts and license notices. It uses WebView2 installed on the machine.
