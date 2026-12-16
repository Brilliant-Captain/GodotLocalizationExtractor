# 命令行

[English](cli.en.md) · [目录](index.zh-CN.md)

GUI 和 CLI 共用 GodotLocalizationExtractor.exe。无参数启动界面；`--help` 查看完整命令，`--version` 输出版本。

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

`--project` 接受工程目录或 project.gloc.json。含空格路径加引号。`status` 查看状态，`font` 检查字体，`scan-images` 扫描图片，`scan-audio` 扫描音频，`validate` 检查工程。`--full-json` 输出完整工程；标准输出为 JSON，进度与错误写入标准错误。退出码：0 成功、1 操作错误、2 参数错误、130 取消。Ctrl+C 取消当前任务。

`import-all` 按原文匹配整个工程，只回填已有有效词条的译文，自动备份。默认跳过空译文；`--clear-empty` 可清空相应旧译文。可指定 `--encoding auto|utf-8|utf-16le|utf-16be|gb18030|windows-1252` 和 `--delimiter auto|comma|semicolon|tab`。结果包含更新及跳过数量、实际编码和分隔符。原有 `import` 仍用于导入并追加词表。

## AI

先在界面保存模型配置。创建 AI 工程使用保存的全局配置，后续命令使用工程内配置。

```powershell
& $tool ai create --input '.\translations.csv' --workspace '.\ai-project'
& $tool ai run --project '.\ai-project' --limit 8
& $tool ai status --project '.\ai-project'
& $tool ai accept --project '.\ai-project'
& $tool ai export --project '.\ai-project'
```

`ai run --resume` 继续已保存队列；`--scope failed` 处理失败和待复核词条；`ai export --draft` 导出草稿。`ai status` 包含项目全部历史 Token（词元）和金额汇总。AI 请求按所选服务计费。

## JSON 操作

`request --file actions.json` 顺序执行一个动作或动作数组；`--file -` 从标准输入读取。动作格式为 `{"method":"open","args":{"path":"workspace/project.gloc.json"}}`。后续动作共享已打开工程，可调用与界面相同的图片、音频和文本业务方法。

音频操作使用同一工程，资源 ID 来自完整音频清单（scan-audio --full-json）。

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

`ai request --file action.json` 接受 `{"project":"ai-project","op":"accept"}` 等 AI 操作。兼容入口 `--request`、`--ai-request` 和 `--inspect` 仍可使用。`--assets`、`--cache-root` 用于选择资源目录或组件缓存位置。
