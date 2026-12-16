extends Node

func _enter_tree():
    var folder = get_script().resource_path.get_base_dir()
    if not ProjectSettings.load_resource_pack(folder + "/translation.pck", true):
        push_error("[GLOC] Translation pack failed to load")
        return
    if ResourceLoader.exists("res://__MOUNT__/audio_runtime.gd"):
        var audio_runtime = load("res://__MOUNT__/audio_runtime.gd").new()
        audio_runtime.name = "GlocAudio"
        add_child(audio_runtime)
    if ResourceLoader.exists("res://__MOUNT__/images_runtime.gd"):
        var image_runtime = load("res://__MOUNT__/images_runtime.gd").new()
        image_runtime.name = "GlocImages"
        add_child(image_runtime)
    if not ResourceLoader.exists("res://__MOUNT__/runtime.gd"):
        return
    var script = load("res://__MOUNT__/runtime.gd")
    if script == null:
        push_error("[GLOC] Translation runtime failed to load")
        return
    var translator = script.new()
    translator.name = "GlocTranslator"
    add_child(translator)
