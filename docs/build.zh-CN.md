# 从源码构建

[English](build.en.md)

环境：Windows x64、PowerShell 7、.NET 9 SDK、Node.js 24 和 npm。

```powershell
./tools/bootstrap.ps1
./tools/build-ai-ui.ps1
./tools/build.ps1 -SkipBootstrap
```

输出： `release/v0.4.0/GodotLocalizationExtractor.exe`.

依赖版本与哈希固定在 dependencies.lock.json 和 tools/ai-ui/package-lock.json。发行版内置运行时、界面、脚本和许可声明，使用系统安装的 WebView2。
