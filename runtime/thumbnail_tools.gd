# Offline authoring only. Each decoded full image is released before the next.
extends SceneTree
const TextureIo = preload("texture_io.gd")

func convert_one(job):
    var image = null
    if job.source.get_extension().to_lower() == "ctexarray":
        var layers = TextureIo.layers(job.source)
        var layer = int(job.get("layer",0))
        if layer < 0 or layer >= layers.size():
            return {"id":job.id,"ok":false,"error":"Invalid texture array layer"}
        image = layers[layer]
    elif job.source.get_extension().to_lower() == "ctex":
        var texture = load(job.source)
        if not texture is Texture2D:
            return {"id":job.id,"ok":false,"error":"Unsupported texture"}
        image = texture.get_image()
    else:
        image = Image.new()
        if image.load(job.source) != OK:
            return {"id":job.id,"ok":false,"error":"Image decode failed"}
    if image == null or image.is_empty():
        return {"id":job.id,"ok":false,"error":"Empty image"}
    if image.get_width() * image.get_height() > 67108864:
        return {"id":job.id,"ok":false,"error":"Image exceeds 64 Mi pixels"}
    if job.validate_size and (image.get_width() != int(job.width) or image.get_height() != int(job.height)):
        return {"id":job.id,"ok":false,"error":"Source dimensions changed"}
    if image.is_compressed() and image.decompress() != OK:
        return {"id":job.id,"ok":false,"error":"Unsupported texture compression"}
    image.convert(Image.FORMAT_RGBA8)
    image.clear_mipmaps()
    var scale = minf(1.0, 640.0 / maxf(image.get_width(),image.get_height()))
    image.resize(maxi(1,roundi(image.get_width()*scale)),maxi(1,roundi(image.get_height()*scale)),Image.INTERPOLATE_LANCZOS)
    if image.save_png(job.preview) != OK:
        return {"id":job.id,"ok":false,"error":"Preview output failed"}
    scale = minf(1.0,256.0/maxf(image.get_width(),image.get_height()))
    image.resize(maxi(1,roundi(image.get_width()*scale)),maxi(1,roundi(image.get_height()*scale)),Image.INTERPOLATE_LANCZOS)
    if image.save_png(job.output) != OK:
        return {"id":job.id,"ok":false,"error":"Thumbnail output failed"}
    return {"id":job.id,"ok":true}

func _init():
    var args=OS.get_cmdline_user_args()
    if args.size()!=1:
        quit(1)
        return
    var job=JSON.parse_string(FileAccess.get_file_as_string(args[0]))
    if not job is Dictionary:
        quit(1)
        return
    var rows=[]
    for item in job.images:
        rows.append(convert_one(item))
    var file=FileAccess.open(job.result,FileAccess.WRITE)
    if not file:
        quit(1)
        return
    file.store_string(JSON.stringify({"ok":true,"items":rows,"renderer":DisplayServer.get_name()}))
    file.close()
    quit()
