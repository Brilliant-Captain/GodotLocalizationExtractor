# Authoring helper run with the bundled GDRE engine; never installed into a game.
extends SceneTree
const TextureIo = preload("texture_io.gd")

var result_path = ""

func fail(message):
    if result_path != "":
        var file = FileAccess.open(result_path, FileAccess.WRITE)
        if file:
            file.store_string(JSON.stringify({"ok": false, "error": message}))
    push_error(message)
    quit(1)

func _init():
    var args = OS.get_cmdline_user_args()
    if args.size() != 1:
        fail("Expected one image job")
        return
    var job = JSON.parse_string(FileAccess.get_file_as_string(args[0]))
    if not job is Dictionary:
        fail("Invalid image job")
        return
    result_path = job.result
    if job.operation == "encode-array":
        var problem = TextureIo.encode_array(job.template, job.output, job.replacements)
        if problem != "":
            fail(problem)
        else:
            FileAccess.open(result_path, FileAccess.WRITE).store_string(JSON.stringify({"ok":true}))
            quit()
        return
    var image = null
    if job.operation == "decode" and job.source.get_extension().to_lower() == "ctexarray":
        var layers = TextureIo.layers(job.source)
        var layer = int(job.get("layer",0))
        if layer < 0 or layer >= layers.size():
            fail("Invalid texture array layer")
            return
        image = layers[layer]
    elif job.operation == "decode" and job.source.get_extension().to_lower() == "ctex":
        var texture = load(job.source)
        if not texture is Texture2D:
            fail("Unsupported texture")
            return
        image = texture.get_image()
    else:
        image = Image.new()
        if image.load(job.source) != OK:
            fail("Image decode failed")
            return
    if image == null or image.is_empty():
        fail("Empty image")
        return
    if image.get_width() * image.get_height() > 67108864:
        fail("Image exceeds 64 Mi pixels")
        return
    if image.is_compressed() and image.decompress() != OK:
        fail("Unsupported texture compression")
        return
    if job.has("width") and (image.get_width() != int(job.width) or image.get_height() != int(job.height)):
        fail("Replacement dimensions differ from the source")
        return
    image.convert(int(job.get("format",Image.FORMAT_RGBF)) if job.get("hdr",false) else Image.FORMAT_RGBA8)
    image.clear_mipmaps()
    if job.operation == "encode":
        var header = FileAccess.get_file_as_bytes(job.template)
        if header.size() < 52 or header.slice(0, 4).get_string_from_ascii() != "GST2" or header.decode_u32(4) != 1:
            fail("Unsupported CTEX layout")
            return
        var mipmaps = int(header.decode_u32(44))
        if mipmaps > 16:
            fail("Invalid mipmap count")
            return
        var file = FileAccess.open(job.output, FileAccess.WRITE)
        if file == null:
            fail("Texture output could not be opened")
            return
        # Preserve logical size and texture flags; store lossless PNG payloads.
        file.store_buffer(header.slice(0, 36))
        file.store_32(1) # DATA_FORMAT_PNG
        file.store_16(image.get_width())
        file.store_16(image.get_height())
        file.store_32(mipmaps)
        file.store_32(Image.FORMAT_RGBA8)
        for level in range(mipmaps + 1):
            var png = image.save_png_to_buffer()
            file.store_32(png.size() + 4)
            file.store_buffer("PNG ".to_ascii_buffer())
            file.store_buffer(png)
            if level < mipmaps:
                image.resize(maxi(1, image.get_width() / 2), maxi(1, image.get_height() / 2), Image.INTERPOLATE_LANCZOS)
        file.close()
    else:
        var save_error = image.save_exr(job.output) if job.get("hdr",false) else image.save_png(job.output)
        if save_error != OK:
            fail("PNG output failed")
            return
        if job.has("thumbnail"):
            image.convert(Image.FORMAT_RGBA8)
            var scale = minf(1.0, 640.0 / maxf(image.get_width(), image.get_height()))
            image.resize(maxi(1, roundi(image.get_width() * scale)), maxi(1, roundi(image.get_height() * scale)), Image.INTERPOLATE_LANCZOS)
            if image.save_png(job.thumbnail) != OK:
                fail("Thumbnail output failed")
                return
    var result = FileAccess.open(result_path, FileAccess.WRITE)
    if result == null:
        fail("Image result output failed")
        return
    result.store_string(JSON.stringify({"ok": true}))
    result.close()
    quit()
