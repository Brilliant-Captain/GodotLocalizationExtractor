# 图片与图层 / Images and layers

## 中文

1. 扫描图片，按名称、路径或处理状态筛选。
2. 选择资源预览；CTEXARRAY 可切换图层。
3. 导出后在图片编辑器中修改，保持尺寸。普通图像使用 PNG，HDR 数组图层使用 EXR。
4. 导入替换，检查预览，再生成补丁。清除当前层替换只影响该层。

支持标准 Godot 4 二维 CTEX、PNG 和二维 CTEXARRAY。单层上限 67,108,864 像素，输入文件上限 128 MiB，数组最多 256 层，数组回填数据预算 512 MiB。立方体、三维纹理、BasisU 数组及其他未支持布局会明确提示。

二维纹理回填采用 RGBA8 PNG 数据并保留完整 mip 层。数组回填采用统一的未压缩像素格式；HDR 使用浮点格式，保留未替换图层解码后的像素与原有 mip 层。替换层按需要重新生成 mip。压缩方式和显存占用可能变化，请查看估算。

HDR 预览仅用于普通显示范围，EXR 导出保留亮度。PNG 文件大小不等于纹理显存；数组的显存估算包含全部图层。材质可能读取透明度、改变颜色或变换 UV，应检查最终渲染效果。

“需适配”表示格式、尺寸或资源布局超出当前范围。更新格式支持后，重新扫描图片以刷新状态。

## English

1. Scan and filter by name, path or support status.
2. Select a resource; choose a layer for CTEXARRAY textures.
3. Export and edit without changing dimensions. Use PNG for ordinary images and EXR for HDR array layers.
4. Import replacements, review the preview and build a patch. Clearing a layer replacement affects only that layer.

Supported formats are standard Godot 4 2D CTEX, PNG and 2D CTEXARRAY. Limits: 67,108,864 pixels per layer, 128 MiB per input file, 256 array layers, and a 512 MiB rebuilt-array data budget. Cubemaps, 3D textures, BasisU arrays and unsupported layouts report a specific limitation.

2D textures use RGBA8 PNG payloads with a complete mip chain. Arrays use a uniform uncompressed pixel format; HDR arrays use floating point. Unchanged layers preserve decoded pixels and existing mipmaps. Replacement layers regenerate mipmaps when needed. Compression and texture memory may change; review the estimate.

HDR previews use the display range; EXR exports retain brightness values. PNG file size is not texture memory, and array estimates include every layer. Verify materials, alpha sampling and UV transforms in the final render.

Unsupported status indicates a format, size or layout limit. Rescan images after updating format support.
