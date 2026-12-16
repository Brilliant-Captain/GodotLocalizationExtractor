extends Node

var _cache_path = ""

func _enter_tree():
    var folder = get_script().resource_path.get_base_dir()
    var file = FileAccess.open_encrypted(folder + "/translation.gmod", FileAccess.READ, "__KEY__".hex_decode())
    if file == null:
        push_error("[GLOC] Protected package failed integrity/decryption checks")
        return
    var bytes = file.get_buffer(file.get_length())
    file.close()
    if bytes.size() < 4 or bytes.decode_u32(0) != 0x43504447:
        push_error("[GLOC] Protected package is not a resource pack")
        return
    var cache_dir = "user://gloc-cache/__MOD_ID__"
    if DirAccess.make_dir_recursive_absolute(cache_dir) != OK:
        push_error("[GLOC] Package cache directory could not be created")
        return
    # Process IDs prevent two game instances from sharing writable cache files.
    _cache_path = cache_dir + "/" + str(OS.get_process_id()) + "-" + str(Time.get_ticks_usec()) + ".pck"
    var cache = FileAccess.open(_cache_path, FileAccess.WRITE)
    if cache == null:
        push_error("[GLOC] Package cache could not be written")
        return
    cache.store_buffer(bytes)
    cache.close()
    bytes = PackedByteArray()
    if not ProjectSettings.load_resource_pack(_cache_path, true):
        push_error("[GLOC] Decrypted translation pack failed to mount")
        _remove_cache()
        return
    if ResourceLoader.exists("res://__MOUNT__/audio_runtime.gd"):
        var audio_runtime = load("res://__MOUNT__/audio_runtime.gd").new()
        audio_runtime.name = "GlocAudio"
        add_child(audio_runtime)
    if ResourceLoader.exists("res://__MOUNT__/images_runtime.gd"):
        var image_runtime = load("res://__MOUNT__/images_runtime.gd").new()
        image_runtime.name = "GlocImages"
        add_child(image_runtime)
    if ResourceLoader.exists("res://__MOUNT__/runtime.gd"):
        var translator = load("res://__MOUNT__/runtime.gd").new()
        translator.name = "GlocTranslator"
        add_child(translator)

func _remove_cache():
    if not _cache_path.is_empty() and FileAccess.file_exists(_cache_path):
        DirAccess.remove_absolute(_cache_path)

func _exit_tree():
    _remove_cache()
