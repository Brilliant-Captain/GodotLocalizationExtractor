extends Node

func _enter_tree():
    var rows = JSON.parse_string(FileAccess.get_file_as_string("res://__MOUNT__/images.json"))
    if not rows is Array:
        push_error("[GLOC] Invalid image manifest")
        return
    var refreshed = {}
    for row in rows:
        var paths = [row.resourcePath]
        paths.append_array(row.sourcePaths)
        for path in paths:
            path = "res://" + path
            if not ResourceLoader.has_cached(path):
                continue
            var texture = load(path)
            if texture == null or refreshed.has(texture.get_instance_id()):
                continue
            refreshed[texture.get_instance_id()] = true
            if texture is CompressedTexture2D or texture is CompressedTexture2DArray:
                if texture.load("res://" + row.reloadPath) != OK:
                    push_error("[GLOC] Cached texture refresh failed: " + path)
            elif texture is ImageTexture and row.resourcePath.ends_with(".png"):
                var image = Image.new()
                if image.load_png_from_buffer(FileAccess.get_file_as_bytes("res://" + row.resourcePath)) == OK:
                    texture.set_image(image)
            else:
                push_warning("[GLOC] Cached texture type requires review: " + path)
    print("[GLOC] Images ready: ", rows.size(), " replacements; ", refreshed.size(), " cached resources refreshed")
