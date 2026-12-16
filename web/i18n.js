'use strict';
// UI-only catalog. Source text, translations, paths and project names are excluded.
const I18n = (() => {
 let language=localStorage.getItem('gloc.ui-language')==='en'?'en':'zh-CN';
 const catalog={
"全部图片以缩略图浏览，按页按需加载，重复查看使用缓存。":"Browse all images as thumbnails, loaded on demand by page and cached for later visits.",
"刷新当前页预览":"Refresh page previews",
"预览不可用":"Preview unavailable",
"等待预览":"Pending preview",
"当前页预览":"Page previews",
"正在生成缩略图":"Generating thumbnails",
"正在加载预览":"Loading preview",
"游戏纹理显存估算":"Estimated game texture memory",
"补丁":"Patch",
"未知":"Unknown",
"按像素格式和缩略层估算，不含驱动开销；PNG 文件大小不等于显存占用。":"Estimated from pixel format and mipmaps, excluding driver overhead. PNG file size is not VRAM usage.",
"图片汉化":"Image localization",
"扫描、预览与替换游戏内的图片文字。":"Scan, preview and replace images containing in-game text.",
"图片资源":"Image resources",
"尺寸":"Dimensions",
"状态":"Status",
"需适配":"Unsupported",
"已替换":"Replaced",
"原图":"Original",
"扫描游戏纹理，导出 PNG 编辑，再导入同尺寸图片。":"Scan game textures, export PNGs for editing, then import replacements with matching dimensions.",
"扫描全部图片":"Scan all images",
"名称与路径搜索":"Search names and paths",
"图片筛选":"Image filter",
"全部图片":"All images",
"疑似含字图片":"Likely text images",
"已替换图片":"Replaced images",
"疑似含字图片按名称筛选，不执行文字识别。":"Likely text images are filtered by name; no OCR is performed.",
"图片替换":"Image replacement",
"原图预览":"Original preview",
"替换图预览":"Replacement preview",
"导出原 PNG":"Export original PNG",
"导入替换 PNG":"Import replacement PNG",
"清除替换":"Clear replacement",
"在图片编辑器中修改导出的 PNG，保持尺寸和透明通道，再导入替换图片。":"Edit the exported PNG in an image editor, preserving dimensions and transparency, then import it.",
"支持 Godot 4 标准 CTEX 和 PNG。纹理将以无损 PNG 数据重建，保留缩略层数；文件体积与显存占用可能变化。":"Supports standard Godot 4 CTEX and PNG. Textures use lossless PNG data with preserved mipmap count; file size and VRAM usage may change.",
"选择左侧图片查看预览。":"Select an image on the left to preview it.",
"PNG 已导出":"PNG exported",
"打开 PNG 目录":"Open PNG folder",
"已导入的替换图片会随本地化包发布，也可以只发布图片。":"Imported replacements are included in the package. Image-only packages are supported.",
"前往补丁发布":"Go to package build",
"补丁发布":"Build patch",
"补丁内容":"Package contents",
"译文":"Translations",
"替换图片":"Image replacements",
"文字和图片可独立发布，也可与后备字体合包。":"Text and images can be packaged independently or together with a fallback font.",
"若已有其他 override.cfg，请保留原配置并合并挂载项。退出游戏后移除本补丁新增文件即可恢复。":"Preserve other existing override.cfg settings and merge the autoload entry. Close the game and remove this patch\u2019s added files to restore.",
"文字、图片和字体一起打包，复制即用":"Package text, images and fonts; copy and play",
"复制补丁到游戏目录后正常启动；已有其他覆盖配置时保留设置并合并挂载项。":"Copy the patch into the game folder and launch normally. Preserve other override settings and merge the autoload entry.",
"发布方式":"Deployment mode",
"免启动器 · 复制即用":"Drop-in \u00b7 copy and play",
"启动器兼容模式":"Launcher compatibility mode",
"复制配置和本地化目录到游戏旁，正常启动即可；无需向 AppData 部署文件。":"Copy the configuration and localization folder beside the game, then launch normally. No AppData deployment is needed.",
"退出游戏后删除新增补丁恢复":"Close the game and remove the added patch to restore",
"已有 override.cfg 时选择启动器兼容模式；分发前提醒玩家检查同名文件。":"Use launcher compatibility mode when override.cfg already exists. Ask players to check for conflicts before copying.",
"翻译、字体和所选发布方式一起打包":"Package translations, fonts and the chosen deployment mode",
"免启动器包复制到游戏目录后正常启动；已有覆盖配置时选择启动器兼容模式。":"Copy a drop-in package into the game folder and launch normally. Use launcher compatibility mode for an existing override configuration.",
"游戏目录已有 override.cfg，请选择启动器兼容模式以合并并保留原配置。":"The game folder already has override.cfg. Select launcher compatibility mode to merge and preserve its settings.",
"游戏目录已有同名本地化补丁，请先移走旧补丁或选择新的模组 ID。":"A localization folder with the same ID already exists. Move the old patch aside or choose a new mod ID.",
"发布方式无效。":"Invalid deployment mode.",
"模组 ID 无效。":"Invalid mod ID.",
 "工作区":"Workspace",
 "应用":"Application",
 "使用说明":"User guide",
 "查看操作步骤和格式支持范围。":"Workflow instructions and supported formats.",
 "关于与许可":"About & licenses",
 "操作步骤":"Workflow",
 "拖放文件":"Drag and drop",
 "拖入游戏文件夹、PCK 或 EXE，自动识别游戏资源；拖入工程文件或工程文件夹，直接打开工程。":"Drop a game folder, PCK or EXE to detect resources. Drop a localization project file or folder to open it.",
 "字体、JSON 词表可直接拖入窗口。也可以拖到对应路径框，自动填写输入、工程、字体或输出路径。":"Drop fonts or JSON dictionaries into the window, or drop files and folders onto the corresponding path fields.",
 "每次拖入一个文件或文件夹；文件夹中有多个同类文件时，请选择具体文件。":"Drop one file or folder at a time. If a folder contains multiple matching files, select a specific file.",
 "版本":"Version",
 "维护开发：":"Maintained by:",
 "QQ 群：":"QQ group:",
 "B站：":"Bilibili:",
 "Discord：":"Discord:",
 "关闭":"Close",
 "组件信息":"Components",
 "查看全部第三方许可":"View all third-party licenses",
 "用于 Godot 游戏的文本提取、翻译和本地化模组制作。Godot 图标用于标识适用引擎，本工具不是 Godot 官方产品。":"Text extraction, translation and localization mods for Godot games. The Godot icon identifies the supported engine; this is not an official Godot product.",
 "请每次拖入一个文件或文件夹。":"Drop one file or folder at a time.",
 "拖入的路径无效。":"The dropped path is invalid.",
 "拖入的文件或文件夹不存在。":"The dropped file or folder does not exist.",
 "文件夹中没有匹配的文件，请拖入具体文件。":"No matching file was found in the folder. Drop a specific file.",
 "文件夹中有多个匹配文件，请拖入要使用的具体文件。":"Multiple matching files were found. Drop the file you want to use.",
 "请拖入 TTF、OTF、TTC 字体或包含单个字体的文件夹。":"Drop a TTF, OTF, TTC font or a folder containing one font.",
 "请拖入游戏 EXE 文件。":"Drop a game EXE file.",
 "请拖入 JSON 翻译词表。":"Drop a JSON translation dictionary.",
 "请拖入本地化工程文件或工程文件夹。":"Drop a localization project file or project folder.",
 "请拖入游戏文件夹、PCK、EXE 或 project.godot。":"Drop a game folder, PCK, EXE or project.godot.",
 "请把此文件夹拖到对应的工程或输出路径框。":"Drop this folder onto the workspace or output path field.",
 "此输入框不接受路径拖放。":"This field does not accept file paths.",
 "请先为新资源创建工程。":"Create a project for the new resources first.",
 "请等待当前任务完成后再拖入文件。":"Wait for the current task before dropping a file.",
 "请关闭关于窗口后再拖入文件。":"Close the About dialog before dropping a file.",
 "松开鼠标，自动填写或打开文件":"Release to fill the path or open the file",
 "松开鼠标，自动识别文件或文件夹":"Release to detect the file or folder",
 "请更新 WebView2 Runtime 以启用文件拖放。":"Update WebView2 Runtime to enable native file and folder drops.",
 'Godot 本地化提取器':'Godot Localization Extractor','本地化提取器':'Localization Extractor','项目概览':'Project overview','导入与提取':'Import & extraction','文本工作台':'Text workbench','字体配置':'Font settings','模组发布':'Mod packaging','组件与帮助':'Components & help','毕星索汉化组':'Bistarso Localization Team','本地工作台 · v0.1.0':'Local workbench · v0.1.0','内置流程 / 离线处理':'Built-in workflow / Offline','尚未打开工程':'No project open','打开工程':'Open project','本地运行':'Local processing','导入游戏':'Import game','提取文本':'Extract text','编辑译文':'Edit translations','配置字体':'Configure fonts','发布模组':'Build mod',
 '从游戏资源到本地化模组，在一个工作台完成。':'From game resources to a localization mod in one workbench.','导入与文本提取':'Import & text extraction','识别游戏版本，读取资源，提取可翻译文本。':'Detect the engine version, read resources and extract text.','保留原文空格、换行和占位符，兼容现有 JSON 词表。':'Preserve whitespace, line breaks and placeholders. Existing JSON dictionaries are supported.','使用后备字体，并检查当前译文的字形覆盖。':'Configure a fallback font and check glyph coverage for your translations.','生成独立本地化包，通过游戏自身运行时加载。':'Create a standalone localization mod loaded by the game’s own runtime.','了解内置组件、兼容范围和完整本地化流程。':'Explore built-in components, compatibility and the localization workflow.',
 '先创建一个本地化工程':'Create a localization project first','选择游戏目录、PCK 或已解包的 project.godot。':'Select a game folder, PCK or extracted project.godot.','工程会保存提取结果、译文和发布配置。':'Your project stores extracted terms, translations and build settings.','创建工程':'Create project','开始一个新工程':'Start a new project','把原来的解包、引擎提取、字体配置和打包流程，整合为一次连贯的本地化工作。':'Bring unpacking, text extraction, font configuration and packaging into a continuous localization workflow.','直接读取游戏资源':'Read game resources directly','PCK v1–v4 与带内嵌资源的 EXE':'PCK v1–v4 and EXEs with embedded resources','延续现有翻译格式':'Keep your existing translation format','导入、编辑和导出 original / translation JSON':'Import, edit and export original / translation JSON','生成可回滚的本地化模组':'Build a reversible localization mod','翻译、字体、启动器和卸载入口一起打包':'Package translations, optional fonts, launcher and uninstaller together','新建本地化工程':'New localization project','让工具处理繁琐步骤':'Let the workbench handle the details','常规提取和打包不需要启动 Godot 编辑器。复杂场景和脚本由随包兼容组件处理。':'Regular extraction and packaging do not require the Godot editor. Bundled compatibility tools handle compiled scripts and resources.','当前状态':'Current status','等待创建工程':'Waiting for a project','支持范围会随每次提取一同报告。遇到自定义资源或新字节码版本时，可保留已提取结果并检查覆盖提示。':'Every extraction includes a coverage report. Review any warnings for custom resources or newer bytecode versions.',
 '文本候选':'Text candidates','去重后的有效原文':'Unique active source strings','已翻译':'Translated','资源文件':'Resources','等待识别游戏':'Waiting for game detection','游戏版本':'Engine version','资源容器':'Container','已解包项目':'Extracted project','输入资源':'Input resource','工程目录':'Workspace','最近提取':'Last extraction','尚未提取':'Not extracted yet','继续翻译':'Continue translating','开始提取':'Start extraction','打开目录':'Open folder','本地化进度':'Translation progress','工程修改自动保存；重新提取会复用已有译文，旧词条会标记为过期并保留。':'Project changes are saved automatically. Re-extraction reuses translations and retains removed terms as obsolete.',
 '游戏资源':'Game resource','游戏目录 / .pck / .exe / project.godot':'Game folder / .pck / .exe / project.godot','选择游戏文件夹':'Choose game folder','支持独立包、内嵌包和解包项目。':'Standalone packs, embedded packs and extracted projects are supported.','工程保存目录':'Workspace folder','选择游戏目录之外的空文件夹':'Choose an empty folder outside the game directory','工程名称':'Project name','留空使用游戏名称':'Leave blank to use the game name','输入资源以只读方式处理。提取缓存、译文和构建结果保存在工程目录中。':'Input resources are read-only. Extraction caches, translations and builds are stored in the workspace.','识别资源':'Inspect resource','文本提取':'Text extraction','识别结果':'Detection result','容器':'Container','项目目录':'Project folder','资源数量':'Resource count','创建工程后即可提取，已有译文会按原文精确匹配保留。':'Extract after creating a project. Existing translations are preserved by exact source-text matching.','场景、资源、脚本和数据表中的文本':'Text in scenes, resources, scripts and data files','逐条保存来源与候选类型':'Keep the source location and candidate type for each term','跳过纹理和音频的大型数据文件':'Skip large texture and audio data','静态提取覆盖不等于游戏所有显示文字均可替换。':'Static extraction does not guarantee coverage of every text element in the game.',
 '导入译文':'Import translations','导出 JSON':'Export JSON','搜索原文、译文或来源…':'Search source text, translations or locations…','搜索词条':'Search terms','词条状态':'Term status','全部候选词条':'All candidates','明确 UI 属性':'Explicit UI properties','未翻译':'Untranslated','占位符待检查':'Placeholder issues','过期词条':'Obsolete terms','原文':'Source text','译文':'Translation','状态':'Status','等待翻译':'Awaiting translation','待检查':'Review','已过期':'Obsolete','当前筛选没有词条。':'No terms match the current filter.','上一页':'Previous','下一页':'Next','词条详情':'Term details','选择左侧词条，查看来源并填写译文。':'Select a term to view its source and enter a translation.','目标语言译文':'Target translation','Ctrl + Enter 保存并跳到下一条':'Ctrl + Enter to save and move to the next term','保存译文':'Save translation','下一条':'Next term','占位符或富文本标签不一致':'Placeholders or rich-text tags do not match','已保存到工程':'Saved to project','有未保存修改 · 切换词条时自动保存':'Unsaved changes · Saved when switching terms',
 '源语言':'Source language','目标语言':'Target language','保存语言':'Save languages','源语言可填 auto；目标语言使用 Godot 区域代码，可选列表或自行输入。':'Use auto for the source language. Select or enter a Godot locale code for the target.','界面语言':'Interface language',
 '后备字体（可选）':'Fallback font (optional)','字体文件':'Font file','选择 TTF / OTF / TTC':'Choose TTF / OTF / TTC','字体以原始字节装入模组，无需用编辑器生成字体导入缓存。':'Fonts are packaged as raw data without editor-generated import caches.','字号覆盖':'Font size override','0 表示保留游戏字号；自定义字号会应用于常见控件。':'Use 0 to keep game sizes. Overrides apply to common controls.','未指定字体时沿用游戏字体。后备字体需允许随本地化包再分发。':'Leave empty to keep the game’s fonts. Any bundled fallback font must permit redistribution.','保存配置':'Save settings','检查译文字形':'Check glyph coverage','译文字形检查':'Translation glyph coverage','待检查字符':'Characters','字体已覆盖':'Covered','缺失字形':'Missing','当前译文的全部字符均有对应字形。':'The selected font covers all characters in the current translations.','按当前非过期译文检查。':'Checked against active translations.','TTC 按首个字体面检查，与运行时默认字体面一致。':'TTC coverage uses the first face, matching the runtime default.','基于当前译文逐字检查 Unicode cmap。检查通过后再生成模组，避免出现方框或空白文字。':'Check the font’s Unicode cmap against each translated character to identify missing glyphs before packaging.','尚未检查。选择字体后点击“检查译文字形”。':'Not checked yet. Select a font and click “Check glyph coverage”.','让每一段故事，都有自己的语言。':'Every story deserves to speak your language.','此处为系统字体示意；实际字形以游戏运行效果为准。':'This sample uses a system font. Verify the selected font inside the game.',
 '发布配置':'Build settings','游戏启动程序':'Game executable','选择游戏 EXE':'Choose game EXE','模组 ID':'Mod ID','例如 Bistarso_CN':'For example, Bistarso_FR','发布输出目录':'Build output folder','留空使用工程下的 builds':'Leave blank to use the project’s builds folder','生成独立发布目录，包含翻译 PCK、挂载脚本、本地化启动器和卸载入口。':'Create a standalone distribution folder containing a translation PCK, loader, launcher and uninstaller.','检查发布条件':'Validate build','生成本地化包':'Build localization mod','发布前检查':'Build readiness','已配置后备字体':'Fallback font configured','沿用游戏字体':'Using game fonts','生成时检查占位符；所选字体将自动检查字形。':'Placeholders are checked during build. Selected fonts are checked for missing glyphs.','备份配置，支持卸载':'Configuration backup and uninstall','挂载时合并 override.cfg；卸载保留后来修改的文件。':'Merge override.cfg during installation and preserve later changes during uninstall.','本地化包已生成':'Localization mod created','打开发布目录':'Open build folder','发布后先在副本中验证菜单、对白、动态更新和字体布局。':'Test menus, dialogue, dynamic text and font layout in a copy of the game before release.',
 '本地处理组件':'Local components','工作台版本':'Workbench version','PCK 读取器':'PCK reader','内置 · v1 / v2 / v3 / v4':'Built-in · v1 / v2 / v3 / v4','PCK 打包器':'PCK writer','内置 · Godot 3 / 4 模组':'Built-in · Godot 3 / 4 mods','资源恢复':'Resource recovery','GDRE 已就绪':'GDRE is ready','未发现 GDRE 组件':'GDRE component not found','桌面界面':'Desktop interface','网络访问':'Network access','日常本地化流程可离线使用':'Regular localization works offline','随包兼容组件提供脚本和资源恢复能力。源码构建时运行 tools/bootstrap.ps1 安装固定版本；发行版随包携带。':'Bundled compatibility components recover scripts and resources. Source builds use tools/bootstrap.ps1 to obtain the pinned version.','覆盖范围':'Coverage','明文场景、GDScript、JSON、CSV、PO 和纯文本可直接提取。二进制场景及字节码通过兼容组件恢复。':'Extract text scenes, GDScript, JSON, CSV, PO and plain text directly. Compatibility components recover binary scenes and bytecode.','加密或稀疏资源包、定制引擎格式、C#／原生扩展、图片文字、自绘文字与动态拼接需要额外适配。每次提取都会保存覆盖报告。':'Encrypted or sparse packs, custom formats, managed/native extensions, image text, custom rendering and dynamic strings require additional support. Each extraction saves a coverage report.','运行脚本支持常见 Control 文本、菜单和 TranslationServer。Godot 3 与 Godot 4 分别使用独立脚本。':'The runtime handles common Control text, menus and TranslationServer. Godot 3 and 4 use separate scripts.','五步完成本地化':'Localize in five steps','01　导入游戏':'01  Import a game','02　提取文本':'02  Extract text','03　翻译词表':'03  Translate terms','04　配置字体':'04  Configure fonts','05　发布模组':'05  Build a mod','选择游戏目录或资源包，在游戏之外建立工程。':'Choose a game folder or pack and create a workspace outside the game.','自动读取容器和恢复文本，查看日志与覆盖提示。':'Read resources and recover text, then review the logs and coverage warnings.','在文本工作台编辑，或导出 JSON 交给翻译工具后导入。':'Edit locally, or export JSON for external translation and import it back.','按目标语言选择后备字体，或沿用游戏字体。':'Choose a fallback font for your target language, or keep game fonts.','生成本地化包，复制到游戏目录，通过本地化启动器挂载。':'Build a mod, copy it into the game folder and run the localization launcher.','为开源维护而设计':'Built for open-source maintenance','核心、桌面界面、运行脚本和启动器源码分开维护。第三方组件固定版本并记录校验值。':'Core logic, desktop UI, runtime scripts and launcher are maintained separately. Dependencies are version-pinned and checksummed.','游戏资源、词表、字体、构建缓存与个人路径均放在仓库之外或忽略目录。许可和构建说明位于项目根目录。':'Game assets, dictionaries, fonts, caches and personal paths stay outside version control. Licenses and build instructions are included.',
 '运行日志':'Activity log','取消任务':'Cancel task','清空':'Clear','关闭提示':'Dismiss','工作台已就绪。选择游戏资源，开始你的本地化工程。':'Ready. Choose game resources to start your localization project.','Godot Localization Extractor · 让本地化流程更简单':'Godot Localization Extractor · A simpler localization workflow','源文件只读 · 工程自动保存 · 模组可回滚':'Read-only inputs · Saved projects · Reversible mods','请先创建或打开工程。':'Create or open a project first.','请填写游戏资源和工程保存目录。':'Enter a game resource and workspace folder.','请通过桌面程序启动工作台。':'Open this workbench through the desktop application.','当前任务进行中，请等待完成或取消。':'A task is running. Wait for it to finish or cancel it.','任务已取消，原有词表保持完整。':'Task cancelled. Your previous dictionary is preserved.','字体缺少译文中的字形，请先更换字体或修正译文。':'The selected font is missing translated characters. Choose another font or revise the text.','所选字体文件不存在。':'The selected font file does not exist.','目标语言代码无效。':'Invalid target locale code.','请输入有效语言代码，例如 zh_CN、en、ja、pt_BR。':'Enter a valid locale code, such as zh_CN, en, ja or pt_BR.','字号应在 0–128 之间。':'Font size must be between 0 and 128.','请选择 TTF、OTF 或 TTC 字体。':'Select a TTF, OTF or TTC font.','请先填写或导入至少一条译文。':'Enter or import at least one translation first.','存在占位符或富文本标签不一致的译文，请先在文本工作台修正。':'Fix placeholder or rich-text tag mismatches in the text workbench first.','请选择空目录创建工程，已有工程请使用打开。':'Choose an empty directory for a new project, or open the existing project.','工程目录请放在游戏或原始项目目录之外。':'Place the workspace outside the game or original project directory.','输入路径不存在。':'The input path does not exist.','目录中存在多个 PCK，请选择主游戏 PCK 文件。':'Multiple PCK files were found. Select the main game PCK.','未找到 PCK 数据。请选择游戏目录、独立 PCK 或带内嵌资源的 EXE。':'No PCK data found. Select a game folder, a PCK or an EXE with embedded resources.','兼容组件报告部分恢复错误；详见本次 recovery.log。已保留成功恢复的文本。':'The recovery component reported partial errors. Recovered text is preserved; see recovery.log.','扫描文本、去重并复用已有译文…':'Scanning text, deduplicating and reusing translations…','正在使用随包 GDRE 恢复文本资源；无需启动游戏编辑器。':'Recovering text resources with bundled GDRE; no game editor is required.','目录不存在。':'The directory does not exist.'
 };
 const patterns=[
 [/^(\d+)% 完成$/,(_,n)=>`${n}% complete`],[/^(\d+) \/ (\d+) 条译文$/,(_,a,b)=>`${a} / ${b} translated`],[/^(\d+) \/ (\d+) 已翻译$/,(_,a,b)=>`${a} / ${b} translated`],[/^(\d+) 条 · 每页 50 条$/,(_,n)=>`${n} terms · 50 per page`],[/^词条 (\d+)$/,(_,n)=>`Term ${n}`],[/^文本来源 · (.+)$/,(_,s)=>`Source · ${s}`],[/^Key: (.+) · 原文 (\d+) 字符$/,(_,k,n)=>`Key: ${k} · ${n} source characters`],[/^(\d+) 条译文可发布$/,(_,n)=>`${n} translations ready`],[/^(\d+) 条未翻译词条保持游戏原文。$/,(_,n)=>`${n} untranslated terms will keep their original text.`],[/^缺字：(.+)$/s,(_,s)=>`Missing glyphs: ${s}`],[/^ · 正在处理…$/,()=> ' · Working…'],
 [/^已打开工程：(.+)$/s,(_,s)=>`Project opened: ${s}`],[/^工程已创建：(.+)$/s,(_,s)=>`Project created: ${s}`],[/^模组发布包已生成：(.+)$/s,(_,s)=>`Mod package created: ${s}`],[/^词表已导出：(.+)$/s,(_,s)=>`Dictionary exported: ${s}`],[/^已读取 (\d+) 个资源$/,(_,n)=>`Read ${n} resources`],[/^已扫描 (\d+) 个文本文件，候选 (\d+) 条$/,(_,n,c)=>`Scanned ${n} text files; ${c} candidates`],[/^已流式扫描大型资源：(.+)$/,(_,s)=>`Streamed large resource: ${s}`],[/^提取完成：(\d+) 个文本文件，(\d+) 条有效词条，(\d+) 条覆盖提示。$/,(_,a,b,c)=>`Extraction complete: ${a} text files, ${b} active terms, ${c} coverage warnings.`],[/^译文导入：更新 (\d+) 条，新增 (\d+) 条。$/,(_,a,b)=>`Imported translations: ${a} updated, ${b} added.`],[/^选择(.+)$/,(_,s)=>`Choose ${text(s)}`]
 ];
 let reverseCatalog=null,prefixesEn=null,prefixesZh=null;
 function text(value,target=language){
  if(typeof value!=='string'||!value)return value;
  const diagnostic=value.match(/^(CSV .+?|所选编码[^\r\n]*?) \/ ([A-Z][\s\S]*)$/);if(diagnostic&&/[一-鿿]/.test(diagnostic[1]))return target==='en'?diagnostic[2]:diagnostic[1];
  const trim=value.trim();
  if(!reverseCatalog){reverseCatalog=Object.fromEntries(Object.entries(catalog).map(([zh,en])=>[en.trim(),zh]));prefixesEn=Object.keys(catalog).filter(k=>/[:：]\s*$/.test(k)).sort((a,b)=>b.length-a.length);prefixesZh=Object.keys(reverseCatalog).filter(k=>/[:：]\s*$/.test(k)).sort((a,b)=>b.length-a.length);}
  const dictionary=target==='en'?catalog:reverseCatalog;let translated=dictionary[trim];
  if(translated===undefined&&target==='en')for(const [pattern,replacement] of patterns)if(pattern.test(trim)){translated=trim.replace(pattern,replacement);break;}
  if(translated===undefined){const keys=target==='en'?prefixesEn:prefixesZh;const key=keys.find(k=>trim.startsWith(k.trim()));if(key){const prefix=dictionary[key]??dictionary[key.trim()];const tail=trim.slice(key.trim().length).trimStart();translated=prefix+text(tail,target);}}
  if(translated===undefined&&target!=='en'&&/^Expected \.\w+ image\.$/.test(trim))translated='请选择 '+trim.split(' ')[1]+' 格式图片。';
  if(translated===undefined&&trim.includes('\n'))translated=trim.split('\n').map(line=>text(line,target)).join('\n');
  return translated===undefined?value:value.replace(trim,translated);
 }
 function apply(root=document.body){document.documentElement.lang=language;document.title=language==='en'?'Godot Localization Extractor':'Godot 本地化提取器';const walker=document.createTreeWalker(root,NodeFilter.SHOW_TEXT);let node;const nodes=[];while((node=walker.nextNode()))nodes.push(node);for(const n of nodes){if(n.parentElement?.closest('[data-ui-text]')||!n.parentElement?.closest('[data-user-content],script,style,textarea,option[data-locale],.source-text,.source-list,.project-name'))n.nodeValue=text(n.nodeValue);}for(const el of root.querySelectorAll('[placeholder],[aria-label],[title]'))for(const attr of ['placeholder','aria-label','title'])if(el.hasAttribute(attr))el.setAttribute(attr,text(el.getAttribute(attr)));}
 function set(value){language=value==='en'?'en':'zh-CN';localStorage.setItem('gloc.ui-language',language);}
 function log(value){const m=value.match(/^(\[[^\]]+\]\s*)(.*)$/s);const raw=m?m[2]:value;let message=text(raw);if(raw.startsWith('ERROR:'))message=language==='en'?'Component error; see recovery.log for the original diagnostic.':'组件报告错误，原始详情见 recovery.log。';else if(language!=='en'&&raw.startsWith('Decompiled scripts:'))message=raw.replace('Decompiled scripts:','已恢复脚本：');else if(language!=='en'&&raw.startsWith('Scripts not decompiled:'))message=raw.replace('Scripts not decompiled:','未恢复脚本：');return (m?m[1]:'')+message;}
 function extend(entries,extraPatterns=[]){Object.assign(catalog,entries);patterns.unshift(...extraPatterns);reverseCatalog=null;prefixesEn=null;prefixesZh=null;}
 return {extend,get language(){return language;},set,text,to:text,apply,log};
})();
