# 文本交换与筛选 / Text exchange and filters

## 中文

文本页支持 JSON 与 UTF-8 CSV，默认导出全部有效词条；勾选“仅导出筛选结果”可保留当前条件和排序。导入空译文不会覆盖已有译文，同原文的冲突译文会阻止整次导入。

CSV 最少需要 original、translation 两列，也接受“原文、译文”。工具保留空格、逗号、引号和换行。完整列为 key、original、translation、context、confidence、sources、obsolete；sources 使用 JSON 字符串数组。表格软件请按文本列导入，避免改变日期、前导零或公式形字符串。

筛选包括状态、字段范围、大小写、正则、反向匹配、来源格式、候选类型和长度；可排序及保存配置。筛选不删除候选。文本每页 50 条，图片每页 60 张，可输入页码跳转。

按名称选择语言即可填写 Godot 区域代码，也可自定义。源语言 auto 表示未指定。字体预览加载实际文件，缺字检查依据当前译文；系统回退可能补齐预览缺字，因此仍需检查游戏内效果。

## English

JSON and UTF-8 CSV are supported. Export all active terms or enable filtered export to retain the current query and ordering. Empty imported translations preserve existing text; conflicting translations for one source stop the import.

CSV requires original and translation columns; Chinese aliases are accepted. Whitespace, commas, quotes and line breaks are preserved. Full columns are key, original, translation, context, confidence, sources and obsolete. Sources is a JSON string array. Import spreadsheet columns as text to preserve leading zeros, dates and formula-like strings.

Filter by status, field, case, regex, inverse match, source extension, candidate type and length. Sort and save presets without deleting candidates. Text pages contain 50 rows and image pages 60 items; page numbers can be entered directly.

Choose languages by name or enter a custom Godot locale. Source auto means unspecified. Font previews load the selected file; coverage checks use current translations. System fallback may fill preview gaps, so verify in-game rendering.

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
