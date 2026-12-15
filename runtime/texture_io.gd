extends RefCounted
# CPU-side layered texture I/O, independent of renderer readback.
const MAX_PIXELS = 67108864
const MAX_BYTES = 536870912

static func byte_size(width, height, mipmaps, format):
    var pixels = [1,2,1,2,3,4,2,2,4,8,12,16,2,4,6,8,4]
    var size = 0
    for level in range(mipmaps + 1):
        if format < pixels.size():
            size += width * height * pixels[format]
        elif format >= 17 and format <= 24:
            size += int((width + 3) / 4) * int((height + 3) / 4) * (8 if format == 17 or format == 20 else 16)
        else:
            return -1
        width = maxi(1, int(width / 2))
        height = maxi(1, int(height / 2))
    return size

static func read_image(file):
    if file.get_position() + 16 > file.get_length():
        return null
    var storage = file.get_32()
    var width = file.get_16()
    var height = file.get_16()
    var mipmaps = file.get_32()
    var format = file.get_32()
    if width == 0 or height == 0 or width * height > MAX_PIXELS or mipmaps > 16 or format > 24:
        return null
    var size = byte_size(width, height, mipmaps, format)
    if size < 0 or size > MAX_BYTES:
        return null
    var data = PackedByteArray()
    if storage == 0:
        if file.get_position() + size > file.get_length():
            return null
        data = file.get_buffer(size)
    elif storage == 1 or storage == 2:
        if format >= 17:
            return null
        for level in range(mipmaps + 1):
            if file.get_position() + 4 > file.get_length():
                return null
            var length = file.get_32()
            if length > MAX_BYTES or file.get_position() + length > file.get_length():
                return null
            var packed = file.get_buffer(length)
            if packed.size() > 4 and (packed.slice(0,4).get_string_from_ascii() == "PNG " or packed.slice(0,4).get_string_from_ascii() == "WEBP"):
                packed = packed.slice(4)
            var image = Image.new()
            var err = image.load_png_from_buffer(packed) if storage == 1 else image.load_webp_from_buffer(packed)
            if err != OK or image.get_width() != maxi(1, width >> level) or image.get_height() != maxi(1, height >> level):
                return null
            image.convert(format)
            data.append_array(image.get_data())
        if data.size() != size:
            return null
    else:
        return null
    return Image.create_from_data(width, height, mipmaps > 0, format, data)

static func layers(path):
    var file = FileAccess.open(path, FileAccess.READ)
    if file == null or file.get_length() < 52 or file.get_length() > MAX_BYTES:
        return []
    if file.get_buffer(4).get_string_from_ascii() != "GSTL" or file.get_32() != 1:
        return []
    var count = file.get_32()
    if count < 1 or count > 256 or file.get_32() != 0:
        return []
    file.seek(36)
    var images = []
    for index in range(count):
        var image = read_image(file)
        if image == null:
            return []
        if index > 0 and (image.get_size() != images[0].get_size() or image.get_format() != images[0].get_format() or image.get_mipmap_count() != images[0].get_mipmap_count()):
            return []
        images.append(image)
    return images

static func hdr(format):
    return (format >= 8 and format <= 16) or format == 23 or format == 24

static func output_format(format):
    if format == 8 or format == 12:
        return Image.FORMAT_RF
    if format == 9 or format == 13:
        return Image.FORMAT_RGF
    if format == 11 or format == 15:
        return Image.FORMAT_RGBAF
    return Image.FORMAT_RGBF if hdr(format) else Image.FORMAT_RGBA8

static func decoded(image):
    if image == null or image.is_empty():
        return null
    if image.is_compressed() and image.decompress() != OK:
        return null
    return image

static func encode_array(template, output, replacements):
    var images = layers(template)
    if images.is_empty():
        return "Unsupported texture array layout"
    var first = images[0]
    var width = first.get_width()
    var height = first.get_height()
    var mips = first.get_mipmap_count()
    var format = output_format(first.get_format())
    if byte_size(width, height, mips, format) * images.size() > MAX_BYTES:
        return "Texture array output exceeds memory budget"
    var replace = {}
    for row in replacements:
        var layer = int(row.layer)
        if layer < 0 or layer >= images.size() or replace.has(layer):
            return "Invalid texture array layer"
        var image = Image.new()
        if image.load(row.path) != OK or image.get_size() != first.get_size():
            return "Replacement dimensions differ from the source"
        image.convert(format)
        image.clear_mipmaps()
        if mips > 0:
            if image.generate_mipmaps() != OK or image.get_mipmap_count() != mips:
                return "Invalid replacement mipmaps"
        replace[layer] = image
    var file = FileAccess.open(output, FileAccess.WRITE)
    if file == null:
        return "Texture output could not be opened"
    file.store_buffer(FileAccess.get_file_as_bytes(template).slice(0,36))
    for layer in range(images.size()):
        var image = replace.get(layer, images[layer])
        if decoded(image) == null:
            return "Unsupported texture compression"
        image.convert(format)
        file.store_32(0)
        file.store_16(width)
        file.store_16(height)
        file.store_32(mips)
        file.store_32(format)
        file.store_buffer(image.get_data())
        images[layer] = null
    file.close()
    return ""
