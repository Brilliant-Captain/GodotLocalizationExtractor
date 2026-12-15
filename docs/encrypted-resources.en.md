# Resource keys and patch protection

[简体中文](encrypted-resources.md) · [Index](index.en.md)

The source inspector can read supported encrypted Godot PCK resources using a supplied AES key or an associated executable. Select the executable field explicitly when the container and program use different names. KeyDot performs static key discovery for supported files. Keys are not printed in logs or saved into the workspace configuration. Unsupported layouts report an error rather than producing partial output.

Godot 4 patch building offers optional AES-256 wrapping. Its loader necessarily carries the key and creates a temporary decrypted cache at runtime. This raises the effort of ordinary unpacking; runtime extraction remains possible. Godot 3 uses standard PCK output.

Temporary runtime files are isolated by process under the application user-data gloc-cache directory. Normal exit removes its own cache; after an abnormal exit, close all instances before removing leftover cache files. Large packages can increase startup memory and disk use. Follow the generated patch README when merging existing loader settings.
