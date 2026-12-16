# 第三方组件与来源

本项目代码采用 MIT。下面组件保留各自的版权和许可。

| 组件 | 用途 | 版本／来源 | 许可 |
|---|---|---|---|
| GDRE Tools | GDScript／二进制资源恢复 | 2.7.4，官方 GDRETools/gdsdecomp Release | MIT；包含 Godot 及其第三方库 |
| Godot Engine | GDRE 运行环境与资源格式参考 | GDRE 官方构建内含；运行脚本使用用户游戏自己的运行时 | MIT，第三方清单见版权文件 |
| OggVorbisEncoder | 内置 OGG Vorbis 编码 | NuGet 1.2.2，SteveLillis/.NET-Ogg-Vorbis-Encoder | MIT；licenses/OggVorbisEncoder-LICENSE.txt |
| Microsoft.Web.WebView2 | Windows 本地 WebView2 界面宿主 | NuGet 1.0.4370.26 | Microsoft WebView2 SDK 分发许可 |
| Microsoft .NET 9 / WPF | 自包含 Windows 桌面运行时 | 构建 SDK 对应运行包 | MIT 及对应第三方声明 |

GDRE 固定下载地址、归档 SHA-256 和逐文件 SHA-256 位于 `dependencies.lock.json`。兼容组件保存在忽略目录 `vendor/gdre`，通过 `tools/bootstrap.ps1` 重现获取。包含的 `GodotMonoDecompNativeAOT.dll` 来自同一官方归档，当前未启用托管程序集提取功能。

声明文件：`licenses/GDRE-LICENSE.txt`、`licenses/Godot-LICENSE.txt`、`licenses/Godot-COPYRIGHT.txt`；构建脚本补充 .NET 和 WebView2 的发行许可。发布时应保留这些声明及组件官方版权要求。

格式实现参考 Godot 官方 PCK 和纹理格式定义；工作台和运行脚本独立实现。

不随工具分发字体或游戏素材。制作汉化包时使用的字体再分发权需由制作方确认。

## 图标

界面采用 Godot 4.4 仓库的 `icon.svg`（https://github.com/godotengine/godot/blob/4.4/icon.svg）；Windows 多尺寸 Godot 图标嵌入工具及模组启动器。Godot 标志用于标识适用引擎，其权利归原权利人，本工具不是 Godot 官方产品。

## KeyDot

KeyDot 1.1.0（https://github.com/Titoot/KeyDot），MIT，Copyright (c) 2025 Titoot。固定源码提交 a00df6bd6752982670cbe9e8e3a9a77a2e9b2c3b；官方 Windows 组件地址及 SHA-256 见 dependencies.lock.json。用于静态分析选定游戏 EXE，输出在内存中解析，密钥不写入日志或工程。许可副本：licenses/KeyDot-LICENSE.txt。

加密资源格式参考 Godot Engine 的 core/io/file_access_encrypted.cpp 与 file_access_pack.cpp，读取器独立实现。

## AI 翻译模块

AI 请求、任务、术语、配置界面和版本更新功能复用了毕星索汉化组在 UELocalizationExtractor 中独立开发的模块，并适配 Godot 词表、格式标记和回填。这些团队代码采用本项目的 MIT 许可。发布包不包含用户配置或凭据。

React、React DOM、Radix UI、lucide-react、clsx、class-variance-authority 与 tailwind-merge 用于独立 AI 界面。依赖版本锁定于 tools/ai-ui/package-lock.json，随包声明位于 licenses/AI/。界面使用系统字体。

Microsoft.Data.Sqlite 9.0.0、Microsoft.Data.Sqlite.Core 9.0.0、System.Security.Cryptography.ProtectedData 9.0.0：MIT，.NET Foundation and contributors。SQLitePCLRaw：Apache-2.0；SQLite 引擎：公共领域。

Project code, including the AI and update modules independently developed by Bistarso Localization Team for UELocalizationExtractor and adapted here, is MIT licensed. Third-party dependencies retain their own notices.
