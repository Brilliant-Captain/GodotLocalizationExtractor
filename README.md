<h1 align="center">Godot本地化提取器</h1>

<p align="center"><a href="README.en.md">English</a> · <a href="docs/index.zh-CN.md">操作说明</a> · <a href="https://github.com/Brilliant-Captain/GodotLocalizationExtractor/releases/latest">下载 Windows 单 EXE</a> · <a href="https://discord.gg/2cWbAahVsn">Discord</a></p>

<p align="center">适用于 Windows x64 的 Godot 本地化工具，支持文本提取、AI 翻译、术语管理、图片、音频与字体处理，以及本地化补丁打包。<br />维护：毕星索汉化组 / Bistarso Localization Team。</p>

<p align="center"><a href="https://github.com/Brilliant-Captain/GodotLocalizationExtractor/releases"><img alt="Downloads" src="https://img.shields.io/github/downloads/Brilliant-Captain/GodotLocalizationExtractor/total?style=plastic" /></a> <a href="https://github.com/Brilliant-Captain/GodotLocalizationExtractor/releases/latest"><img alt="Release" src="https://img.shields.io/github/v/release/Brilliant-Captain/GodotLocalizationExtractor?style=plastic&amp;color=orange" /></a> <a href="https://github.com/Brilliant-Captain/GodotLocalizationExtractor/stargazers"><img alt="Stars" src="https://img.shields.io/github/stars/Brilliant-Captain/GodotLocalizationExtractor?style=plastic" /></a> <img alt="Windows x64" src="https://img.shields.io/badge/platform-Windows_x64-0078D4?style=plastic" /></p>

## 下载与启动

1. 从 [Releases](https://github.com/Brilliant-Captain/GodotLocalizationExtractor/releases/latest) 下载 **GodotLocalizationExtractor.exe**。
2. 双击打开图形界面；同一个 EXE 也支持命令行。
3. 图形界面需要 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。

程序内置 .NET、GDRE、KeyDot 和界面，运行时按需释放组件到本机缓存。日常使用无需安装 SDK、Node.js 或 Godot 编辑器。资源处理可离线进行；AI 功能使用自行配置的模型服务。关于窗口提供开源地址、版本检查和通过 SHA-256 校验的更新下载。

## 功能概览

- 文本提取、CSV / JSON 编辑与交换、AI 翻译和术语管理。
- 图片与图层替换、字体覆盖检查、音频浏览试听与配音替换。
- 工程保存、批量音频匹配、统一补丁打包与可选加密封装。

## 按任务使用

| 任务 | 说明 |
| --- | --- |
| 识别资源、提取编辑、生成补丁 | [操作指南](docs/guide.zh-CN.md) |
| 模型配置、翻译审校、术语与用量 | [AI](docs/ai-translation.md) |
| CSV UTF-8、整表译文导入与旧译文复用 | [文本](docs/text-workflow.md) |
| 图片与图层 | [图片](docs/images.md) |
| 原声试听、配音替换与批量匹配 | [音频](docs/audio.md) |
| 资源密钥与补丁保护 | [资源](docs/encrypted-resources.md) |
| 脚本与批处理 | [CLI](docs/cli.zh-CN.md) |

先在源目录之外创建工程。可导出 CSV UTF-8，在表格软件填写 translation／翻译列后，通过“导入全部文本”回填整个工程并按需撤销。也可在文本页筛选词条后送入 AI，配置模型、少量试译、采用候选，再回填工作台。文件与文件夹路径框支持拖放。翻译流程保护 BBCode、占位符、换行和首尾空格。

静态提取产生候选词条；运行时拼接、自绘界面和原生扩展中的文本可能需要额外处理。请检查词条用途及补丁最终显示效果。

## 文档与构建

- [文档目录](docs/index.zh-CN.md) · [CLI](docs/cli.zh-CN.md)
- [从源码构建](docs/build.zh-CN.md) · [Contributing](CONTRIBUTING.md)
- [第三方组件](THIRD_PARTY.md)

## 许可与联系

本项目代码采用 [MIT](LICENSE)。第三方组件保留各自的版权和许可，详见 [第三方声明](THIRD_PARTY.md)。

Bistarso Localization Team · [Discord](https://discord.gg/2cWbAahVsn) · QQ: 1080203709 · [Bilibili](https://space.bilibili.com/261836236)
