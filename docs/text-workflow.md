# 文本交换与筛选 / Text exchange and filters

[English](text-workflow.en.md) · [文档目录](index.zh-CN.md)

## CSV 编辑与整表回填

1. 在文本页点击“导出 CSV UTF-8”。输出为带 BOM 的 UTF-8、逗号分隔及 CRLF 记录换行；单元格内的原始换行、引号与空格保留。
2. 在 Excel、WPS 等表格软件中将原文列按文本格式读取，填写 translation／译文／翻译列。保留原文，避免日期转换、公式求值或前导零变化；建议另存为“CSV UTF-8”。
3. 点击“导入全部文本”，或把文件拖到该按钮。按完整原文匹配整个工程，即使当前筛选只显示部分词条，也会导入文件中所有匹配的有效词条。
4. 在词条列表上方查看独立的导入结果卡片，展开“查看导入详情”查看计数和文件格式。没有实际更新时会说明空译文或未匹配原因。修改前自动保存备份，卡片中的“撤销”恢复本次修改；结果卡片可随时关闭。

默认跳过空译文，已有译文保留；勾选“空译文清空已有译文”时，文件中的空单元格会清空对应译文。未匹配原文和过期词条跳过。整表回填只修改译文，保留当前工程的 Key、Context、来源等信息；新增原文可使用“旧译文迁移与追加”。同一原文有不同译文时停止整次导入，不写入部分结果。格式提示仍可在“占位符待检查”中查看。

CSV 最少包含 original 和 translation 两列，也接受 source／原文及译文／翻译／翻译列／target／translated。完整列为 key、original、translation、context、confidence、sources、obsolete；sources 是 JSON 字符串数组。JSON 词表同样支持整表回填。

## 编码、分隔符与引号

“整表导入选项”提供编码和分隔符选择。自动识别支持 UTF-8、带 BOM 的 Unicode 文件、常见无 BOM UTF-16，以及中文 ANSI（GB18030／GBK）。自动识别先尝试 UTF-8，失败后尝试 GB18030；编码不确定时请选择原文件的实际编码，西文 ANSI 可选择 Windows-1252。结果会显示实际读取编码。

分隔符支持逗号、分号和制表符，以及表格软件的 sep= 声明。更改分隔符不会改变引号内的文本。编码问题和引号问题是独立的：文件已是 UTF-8，也可能因双引号未正确转义而出现格式错误。错误会显示具体行列；兼容表格软件在未加包围引号的字段中保留的字面双引号，例如 sources 列中的单项 JSON 数组。字段中的逗号仍是分隔符，因此包含逗号或换行的单元格需要完整包围引号；被包围字段中的双引号需要写成两个双引号。真实错列、未闭合引号和无效来源数组仍会报告错误。BOM 无需因引号格式问题而改变。

重新导出始终生成 CSV UTF-8。文件导入采用原文匹配，原文被表格软件改写时会列为未匹配，请检查原文列。

## 筛选与语言

默认导出全部有效词条；“仅导出筛选结果”保留当前条件和排序。筛选包括状态、字段、大小写、正则、反向匹配、来源格式、候选类型和长度；可排序及保存配置。筛选不删除候选。文本每页 50 条，图片每页 60 张，可输入页码跳转。

按名称选择语言或填写 Godot 区域代码。源语言 auto 表示未指定。字体预览加载实际文件；缺字检查依据当前译文。

## 旧译文迁移与追加 / Reuse and append old translations

游戏更新后，以新工程或新词表为主，展开文本页的“旧译文迁移与追加”，选择旧 JSON / CSV，预览后应用。旧 JSON 的数字 Key 与字符串 Key 均支持；CSV 的 source 是 original 的别名。

| 操作 / Operation | 行为 / Behavior |
| --- | --- |
| 仅补空 / Fill | 保留新词表已有译文，仅填空白译文。 / Fill only empty translations. |
| 校验覆盖 / Overwrite | 覆盖匹配条目的译文，保留新条目的 Key、Context、来源与扩展字段。 / Update translations while preserving new metadata. |
| 追加独有 / Append | 仅新增当前词表没有的原文。 / Add sources absent from the current dictionary. |

匹配规则包括原文、Key + 原文、Context + 原文、三字段完全一致。所有匹配都比较完整原文，包含空格与换行；相同 Key 但原文变化会列为冲突。空译文、已过期条目跳过，同一原文存在多个不同旧译文时列为冲突。默认校验占位符、富文本标签、首尾空格及换行数量。当前运行时按原文定位，不支持为同一原文发布多个上下文译文。

应用前保存完整词表备份和差异报告到工程的 text-history。预览最多显示 200 行，完整报告保留所有结果。工程或输入文件在预览后变化，需要重新预览。“撤销最近迁移”仅在词表仍与迁移结果一致时恢复；之后的手动修改请结合备份处理。“导出本次差异 CSV”只导出该次实际变化的条目，不影响当前词表。

For an update, start with the new project or dictionary, choose the old JSON/CSV in the transfer panel and preview before applying. Numeric legacy JSON keys and the CSV source alias are supported. Matching always verifies the complete source, optionally together with key and/or context. Changed sources with the same key and ambiguous duplicate translations are reported as conflicts; blanks and obsolete entries are skipped. Validation checks placeholders, tags, edge spaces and line-break counts. Runtime translations use source text, so conflicting context-specific translations for the same source remain unsupported.

Backups and complete reports are stored under text-history. The preview shows up to 200 rows. Changed projects or input files invalidate the preview. Undo protects edits made after the transfer. Changed-only export exports the last transfer's actual changes without pruning the current dictionary.

## 提取规则 / Extraction rules

提取页提供“平衡”“明确 UI 与本地化表”“广泛候选”三种预设。可按资源相对路径排除（每行一个，* 匹配任意字符，? 匹配一个字符），并按原文正则包含或排除。规则保存到工程，下次提取生效；排除的旧条目标记过期，译文保留。正则有长度与执行时间限制。

本地化 CSV 识别 key/id + 语言列，仅提取选定源语言，自动优先英语，否则使用首个语言列；显式语言缺失会提示回退。支持常见语言代码与 English、Portuguese 等语言名称。普通数据 CSV 继续产生候选。PO/POT 读取单数与复数 msgid、合并续行，跳过 msgstr 和过期条目。Dialogue Manager 风格 .dialogue 提取台词与选项，跳过标题、跳转、控制语句与角色前缀。自定义语法仍需查看来源验证。

Extraction rules offer balanced, UI/localization-table and broad presets, path globs and source regex inclusion/exclusion. Rules are project-scoped and take effect on the next extraction; excluded old terms become obsolete but retain translations. Regex length and execution time are bounded.

Localized CSV selects one source-language column. Auto prefers English, otherwise the first locale; a missing explicitly chosen locale reports its fallback. Common locale codes and language names are recognized. Other CSV data remains candidate-based. PO/POT reads singular/plural msgids and continued lines while excluding translations and obsolete entries. Dialogue Manager-style .dialogue reads speech and choices while omitting headings, jumps, control statements and speaker prefixes. Review custom syntax against its source.
