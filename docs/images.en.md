# Images and layers

[简体中文](images.md) · [Index](index.en.md)

Scan the workspace image list, filter resources and inspect previews. Export a supported image, edit its text in an image editor and import the replacement. Preserve dimensions and format requirements. Drop a PNG on the import action, or an EXR for a supported HDR layer. Dropping a folder on export selects the output location.

Standard 2D CTEX and PNG resources are supported. CTEXARRAY resources expose individual layers; HDR array layers use EXR. Choose the correct layer before exporting, importing or clearing a replacement. Unsupported formats display a specific reason.

Image replacements are stored in the workspace and included when building a patch. Source assets remain unchanged. Preview thumbnails are cached; refresh them after changing resources. Final appearance also depends on materials, shaders and layout in the target application.
