# AI 翻译 / AI translation

## 中文

在文本工作台筛选需要的有效词条，点击“AI 翻译”建立独立任务。侧栏 AI 页面提供翻译任务、模型与接口、项目规则、术语和翻译记忆等分区。已有译文默认锁定，过期词条不进入任务。

1. 在“模型与接口设置”填写 OpenAI Chat Completions 兼容地址及模型，按服务要求填写 API Key。支持 HTTPS 服务和 localhost / 127.0.0.1 的 HTTP 服务，例如 LM Studio 的 http://127.0.0.1:1234/v1。
2. 获取模型列表、测试连接，选择自动参数或手动设置批次、输入输出预算、速率、重试、价格和费用上限。默认以 JSON 格式收集模型结果，可自动探测服务支持的输出形式。
3. 设置翻译／审校提示词、游戏背景、规则和术语。可先运行小批试译，再翻译剩余条目。可选 AI 二次审校。
4. 结果先进入候选或待复核。采用通过校验的译文，再点击“回填原工作台”；之后沿用字体检查和补丁发布流程。

Godot 花括号占位符、百分号格式标记、BBCode 与换行在请求中替换为保护标记，返回后逐字恢复。校验检查数字、标记与标签顺序，可独立开关术语校验。自动校验不等同于语义质量保证，保留人工复核入口。

术语库支持手工编辑、JSON／CSV／Markdown／source=target 文本导入、AI 提取草稿、批量状态设置、共享术语和撤销。首选及允许的术语用于翻译；AI 草稿需审核后采用。模型请求保留对应的 Godot 来源上下文。

暂停会保存任务和剩余队列；关闭窗口时先暂停并保存。重新打开工程后可进入已关联的 AI 任务。模型、提示词或规则变化后可新建任务，避免混用不同设置的续跑结果。配置和凭据独立于 Godot 工程；API Key 使用 Windows 当前用户保护保存，不写入词表、任务数据库、请求记录或模组。

回填只处理已采用的非空译文，保留 Godot Key、Context、来源和扩展字段，并生成词表备份。工作台在创建快照后变化时会阻止直接回填，可导出 JSON／CSV 通过旧译文迁移重新校验。AI 与 Godot 工程目标语言需一致。Godot 的空译文表示沿用原文，并不删除游戏里的文字。

任务保存在工程的 ai/tasks 子目录，包含 project.db、源文快照、请求及结果记录。备份任务时保留整个目录。JSON 导出保留 Godot 自定义元数据；CSV 使用工具的标准词表列。草稿导出另附 ai-review.json 保存未采用候选。最终导出需完成采用或明确处理全部条目。

点击测试、术语提取或翻译时，会向所选服务发送对应文本、上下文、提示词和相关术语；自动参数设置可能查询服务元数据。请求记录保存在本地。费用显示依赖填写的价格及服务返回的用量；缺少真实用量时显示估算。

## English

Filter active entries in the text workbench and choose AI Translation to create a separate task. Existing translations are locked by default, and obsolete entries are excluded.

Configure an OpenAI Chat Completions-compatible endpoint and model, including localhost services such as LM Studio. Provider profiles, model listing, connection checks, automatic/manual request sizing, rate limits, retries, output formats, reasoning options, token accounting and cost limits are available. Use a small trial before a full run.

Translation and optional AI review produce candidates. Review and accept results before applying them to the linked Godot workbench. Placeholders, printf-style formats, BBCode and line breaks are protected and restored. Validation checks numbers, tokens, tag order and optional terminology; human review remains available.

Glossaries support editing, file import/export, AI draft extraction, bulk statuses, shared terms and undo. Pausing and closing save progress. Keep the entire AI task directory, including its database and source snapshot, when backing it up.

Applying accepted, nonempty translations preserves Godot keys, contexts, sources and JSON extension metadata, and creates a dictionary backup. Source or translation changes after the snapshot prevent direct application. Export JSON/CSV and use the transfer workflow when needed. Match the AI target locale to the Godot project. Empty translations retain game source text rather than removing it.

JSON exports preserve custom metadata; CSV uses standard dictionary columns. Draft exports include ai-review.json. API keys use Windows current-user protection and are excluded from dictionaries, task databases, request records and mods.

AI requests send selected text and relevant context, prompts and terminology to the configured service. Automatic configuration may query model metadata. Usage and cost figures depend on provider reports and configured prices.

## 游戏更新与局部重试 / Updates and targeted retries

关联的 AI 任务可点击“同步工作台筛选”，按当前 Godot 工作台筛选结果更新源文。未变化原文保留 AI 结果，工作台已有人工译文优先，新条目进入待译；旧任务状态保存在 versions。外部修改工程后需先重新打开工程再同步。目标语言改变时宜创建独立任务。

标记或响应 ID 缺失时，仅重试该条，保留已完成结果。重试受模型配置中的次数限制，格式重试最多两次；超过上限仍留在待复核或失败状态。每次调用都计入用量及预算。模型首轮输出仍可能存在格式或语义错误。

Linked tasks can sync the current workbench selection. Unchanged sources retain AI progress, current workbench translations take precedence, and new sources become pending. Prior task versions are retained. Reopen externally modified workbench files before syncing.

Missing protected markers or response IDs trigger a retry of that entry alone, respecting the configured retry count and a maximum of two format retries. Completed entries are preserved; unresolved entries remain for review. Every request is included in usage and budget accounting.

## 用量与页面状态

用量页累计当前工程全部历史请求的总 Token（词元）、输入、输出和金额，下方保留最近 100 条明细。缓存与推理词元不重复累加。金额按请求发生时的单价计算；0 单价按 0 计费，未填写价格不代表服务商免费。请统一货币单位，实际费用以服务商账单为准。缺少接口用量时会标记估算。

切换页面保留 AI 界面与未保存配置；打开模型页不触发网络探测，需要时点击“重新识别能力”。简介、规则、提示词、术语和工程路径均支持相应文件拖放。

[English](ai-translation.en.md) · [文档目录](index.zh-CN.md)
