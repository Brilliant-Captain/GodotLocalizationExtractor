# 加密资源 / Encrypted resources

## 中文

选择 PCK、EXE 或目录后，点击“检测容器与 AES”。KeyDot 静态读取对应程序，候选密钥需通过容器校验；也可展开设置指定 EXE 或手动填写密钥。

支持标准 Godot 4 PCK v2/v3/v4 的加密目录与文件。密钥为 64 位十六进制字符，可带 0x 前缀。面板显示加密范围和校验状态，默认隐藏密钥，支持明确点击显示、隐藏和复制。

输入资源的密钥仅在会话内存中保留，不写入工程、词表、日志或补丁。重新启动后自动重新分析；手工密钥需要重新输入。输入保持只读，恢复数据保存在工程目录。

完整目录读取上限 128 MiB，单项加密文件完整读取上限 512 MiB。稀疏、差分、定制密码或魔数等特殊格式仍需额外支持。

## English

Choose a PCK, EXE or folder and select Detect container and AES. KeyDot statically reads the corresponding executable and validates candidate keys against the container. Advanced settings accept another EXE or a manual key.

Standard Godot 4 PCK v2/v3/v4 encrypted directories and files are supported. Keys use 64 hexadecimal characters with an optional 0x prefix. The panel shows scope and verification status; keys are hidden by default with explicit show, hide and copy actions.

Input resource keys stay in session memory and are excluded from projects, dictionaries, logs and patches. Restarting repeats automatic analysis; manually supplied keys must be entered again. Inputs remain read-only and recovered data stays in the workspace.

Limits are 128 MiB for a complete directory and 512 MiB for a complete encrypted file. Sparse, differential and custom cipher or magic variants require additional support.

## 模组输出保护 / Protected mod output

Godot 4 发布页可选择“标准 PCK”或“AES-256 加密封装”。封装使用每次构建随机生成的密钥和 IV，输出 translation.gmod 与配套 loader.gd。译文、字体、图片和运行脚本作为同一个 PCK 整体封装。游戏仍通过 override.cfg 加载，不需要替换游戏程序。

这与引擎原生加密 PCK 不同：原生加载所需密钥由游戏导出模板决定，任意自定密钥的 PCK 不具备通用加载兼容性。封装加载器使用随包密钥显式解密，再挂载临时 PCK，因此密钥在加载器中可见，运行期间也存在明文资源。它用于提高普通直接解包门槛，不构成绝对防复制或运行时提取保证。

临时文件位于游戏用户数据目录 gloc-cache/<模组 ID>，按进程分离；正常退出清理本进程文件。崩溃或强制终止可能残留缓存，退出所有游戏实例后可删除该模组缓存目录。Godot 解密会读取完整包，加载时可能增加内存和磁盘占用，大型图片包应在目标游戏中验证。Godot 3 当前使用标准 PCK。

Godot 4 builds offer Standard PCK or AES-256 wrapping. Every wrapped build generates a random key and IV and outputs translation.gmod with its loader.gd. Translations, fonts, images and runtime scripts are wrapped together. Installation still uses override.cfg and leaves the game executable unchanged.

Native PCK encryption depends on the key compiled into the game's export template; arbitrary keys are not generally compatible. The wrapper explicitly decrypts with its bundled key and mounts a temporary PCK. The key is visible in the loader and plaintext exists at runtime. This deters ordinary direct unpacking; it does not guarantee protection against copying or runtime extraction.

The temporary cache is under gloc-cache/<mod ID> in game user data, separated by process. Normal exit removes the process's file. After a crash or forced termination, close all game instances and remove that mod's cache directory if needed. Godot reads the entire encrypted package, so startup memory and disk use can increase; validate large image packages in the target game. Godot 3 currently uses standard PCK.
