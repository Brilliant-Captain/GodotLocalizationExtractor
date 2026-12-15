# Developer-only scene snapshot probe, loaded into a disposable game copy.
extends Node

var output_dir = ""
var snapshots = 0

func _enter_tree():
    process_mode = Node.PROCESS_MODE_ALWAYS
    output_dir = get_script().resource_path.get_base_dir() + "/qa"
    DirAccess.make_dir_recursive_absolute(output_dir)
    print("[GLOC_QA] user_data=", OS.get_user_data_dir())

func _ready():
    await get_tree().create_timer(3.0, true, false, true).timeout
    _snapshot("early")
    await get_tree().create_timer(15.0, true, false, true).timeout
    _snapshot("settled")
    await _settings_check()
    await _pause_check()
    get_tree().quit()

func _settings_check():
    var rows = []
    _walk(get_tree().root, rows)
    for row in rows:
        if not row.visible or row.text not in ["SETTINGS", "OPTIONS", "设置", "选项"]:
            continue
        var node = get_node_or_null(NodePath(row.path))
        while node != null and not node is BaseButton:
            node = node.get_parent()
        if node == null or node.disabled:
            continue
        node.emit_signal("pressed")
        await get_tree().create_timer(2.0, true, false, true).timeout
        _snapshot("settings")
        return

func _pause_check():
    var case_path = get_script().resource_path.get_base_dir().get_base_dir() + "/case.json"
    var metadata = JSON.parse_string(FileAccess.get_file_as_string(case_path))
    if not metadata is Dictionary:
        return
    var expected = metadata.get("expected", {})
    var rows = []
    _walk(get_tree().root, rows)
    for row in rows:
        if row.property != "text" or not row.visible:
            continue
        for source in expected:
            if row.text != expected[source] and row.text != source:
                continue
            var node = get_node_or_null(NodePath(row.path))
            if node == null:
                continue
            var old_text = node.get("text")
            var was_paused = get_tree().paused
            get_tree().paused = true
            node.set("text", source)
            await get_tree().create_timer(3.0, true, false, true).timeout
            _snapshot("paused")
            print("[GLOC_QA] paused_translation=", node.get("text") == expected[source])
            node.set("text", old_text)
            get_tree().paused = was_paused
            return

func _snapshot(phase):
    if not is_inside_tree():
        return
    var rows = []
    _walk(get_tree().root, rows)
    var current = get_tree().current_scene
    var report = {
        "phase": phase,
        "locale": TranslationServer.get_locale(),
        "user_data": OS.get_user_data_dir(),
        "scene": current.scene_file_path if current else "",
        "paused": get_tree().paused,
        "time_scale": Engine.time_scale,
        "rows": rows
    }
    var translator = get_tree().root.find_child("GlocTranslator", true, false)
    if translator:
        report["translator"] = {"tracked": translator.get("tracked").size(), "cursor": translator.get("cursor"), "processing": translator.can_process(), "mode": translator.process_mode, "elapsed": translator.get("elapsed")}
    var file = FileAccess.open(output_dir + "/" + phase + ".json", FileAccess.WRITE)
    if file:
        file.store_string(JSON.stringify(report, "  "))
        file.close()
    snapshots += 1
    if DisplayServer.get_name() != "headless" and phase in ["settled", "paused"]:
        var picture = get_viewport().get_texture().get_image()
        if picture and not picture.is_empty():
            picture.save_png(output_dir + "/" + phase + ".png")
    print("[GLOC_QA] snapshot=", phase, " text_fields=", rows.size(), " locale=", report.locale)

func _walk(node, rows):
    if not is_instance_valid(node):
        return
    if node is Control or node is Window or node is Label3D:
        for property in node.get_property_list():
            if property.name in ["text", "tooltip_text", "placeholder_text", "title", "dialog_text"] and property.type == TYPE_STRING:
                var value = str(node.get(property.name))
                if value == "" or value.length() > 1000:
                    continue
                var visible = node.is_visible_in_tree() if node is CanvasItem or node is Node3D else node.visible
                var row = {"path": str(node.get_path()), "class": node.get_class(), "property": property.name, "text": value, "visible": visible}
                if node is Control:
                    var font_name = "normal_font" if node is RichTextLabel else "font"
                    var chosen_font = node.get_theme_font(font_name)
                    var missing = []
                    if chosen_font:
                        for i in range(value.length()):
                            var code = value.unicode_at(i)
                            if code > 127 and not chosen_font.has_char(code):
                                missing.append(code)
                    row["missing_glyphs"] = missing
                rows.append(row)
    for child in node.get_children():
        _walk(child, rows)

func _exit_tree():
    if snapshots == 0:
        _snapshot("exit")
