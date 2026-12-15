extends Node

const ROOT = "res://__MOUNT__/"
const FONT_SIZE = __FONT_SIZE__
const TARGET_LOCALE = "__TARGET_LOCALE__"
var dictionary = {}
var translated_values = {}
var tracked = []
var cursor = 0
var elapsed = 0.0
var font = null
var translation = null
var target_locale = ""

func _locale_name(value):
    if TranslationServer.has_method("standardize_locale"):
        return str(TranslationServer.call("standardize_locale", value))
    return str(value)

func _enter_tree():
    process_mode = Node.PROCESS_MODE_ALWAYS
    var json_file = FileAccess.open(ROOT + "translations.json", FileAccess.READ)
    if json_file == null:
        push_error("[GLOC] Translation JSON missing")
        return
    var rows = JSON.parse_string(json_file.get_as_text())
    if not rows is Array:
        push_error("[GLOC] Invalid translation JSON")
        return
    translation = Translation.new()
    target_locale = _locale_name(TARGET_LOCALE)
    translation.locale = target_locale
    for row in rows:
        var source = str(row.get("original", ""))
        var target = str(row.get("translation", ""))
        if source != "" and target != "":
            dictionary[source] = target
            translated_values[target] = true
            translation.add_message(source, target)
    TranslationServer.add_translation(translation)
    TranslationServer.set_locale(target_locale)
    if FileAccess.file_exists(ROOT + "font.bin"):
        var font_file = FileAccess.open(ROOT + "font.bin", FileAccess.READ)
        if font_file != null:
            font = FontFile.new()
            font.data = font_file.get_buffer(font_file.get_length())
    get_tree().node_added.connect(_track)
    print("[GLOC] Ready: ", dictionary.size(), " translations")

func _ready():
    _walk(get_tree().root)

func _walk(node):
    _track(node)
    for child in node.get_children():
        _walk(child)

func _track(node):
    if node == self or node.has_meta("gloc_tracked"):
        return
    if not (node is Control or node is Window):
        return
    node.set_meta("gloc_tracked", true)
    var properties = []
    for property in node.get_property_list():
        if property.name in ["text", "tooltip_text", "placeholder_text", "title", "dialog_text"] and property.type == TYPE_STRING:
            properties.append(property.name)
    tracked.append({"node": weakref(node), "properties": properties})
    if node is Control and font != null:
        var names = ["font"]
        if node is RichTextLabel:
            names = ["normal_font", "bold_font", "italics_font", "bold_italics_font", "mono_font"]
        for font_name in names:
            var existing = node.get_theme_font(font_name)
            if existing != null:
                var with_fallback = existing.duplicate()
                var fallbacks = with_fallback.fallbacks.duplicate()
                fallbacks.push_front(font)
                with_fallback.fallbacks = fallbacks
                node.add_theme_font_override(font_name, with_fallback)
            else:
                node.add_theme_font_override(font_name, font)
        if FONT_SIZE > 0:
            node.add_theme_font_size_override("font_size", FONT_SIZE)
    _translate_node(tracked.back())

func _text(source):
    if dictionary.has(source) and not translated_values.has(source):
        return dictionary[source]
    return source

func _translate_node(item):
    var node = item.node.get_ref()
    if node == null:
        return
    for property in item.properties:
        var value = node.get(property)
        if value is String:
            var result = _text(value)
            if result != value:
                node.set(property, result)
    if node is PopupMenu:
        for i in range(node.item_count):
            var source = node.get_item_text(i)
            var target = _text(source)
            if target != source:
                node.set_item_text(i, target)
    if node is TabContainer:
        for i in range(node.get_tab_count()):
            var source = node.get_tab_title(i)
            var target = _text(source)
            if target != source:
                node.set_tab_title(i, target)

func _process(delta):
    elapsed += delta
    if elapsed < 0.20 or translation == null:
        return
    elapsed = 0.0
    if _locale_name(TranslationServer.get_locale()) != target_locale:
        TranslationServer.set_locale(target_locale)
    if tracked.is_empty():
        return
    var budget = mini(tracked.size(), 256)
    for _i in range(budget):
        if tracked.is_empty():
            break
        cursor %= tracked.size()
        if tracked[cursor].node.get_ref() == null:
            tracked.remove_at(cursor)
        else:
            _translate_node(tracked[cursor])
            cursor += 1

func _exit_tree():
    var tree = get_tree()
    if tree != null and tree.node_added.is_connected(_track):
        tree.node_added.disconnect(_track)
    if translation != null:
        TranslationServer.remove_translation(translation)
    tracked.clear()
    dictionary.clear()
    translated_values.clear()
    translation = null
    font = null
