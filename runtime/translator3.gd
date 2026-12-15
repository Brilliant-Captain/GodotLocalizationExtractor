extends Node

const ROOT = "res://__MOUNT__/"
const FONT_SIZE = __FONT_SIZE__
const TARGET_LOCALE = "__TARGET_LOCALE__"
var dictionary = {}
var targets = {}
var tracked = []
var cursor = 0
var elapsed = 0.0
var font_data = null
var translation = null
var target_locale = ""

func _locale_name(value):
    if TranslationServer.has_method("standardize_locale"):
        return str(TranslationServer.call("standardize_locale", value))
    return str(value)

func _enter_tree():
    pause_mode = Node.PAUSE_MODE_PROCESS
    var file = File.new()
    if file.open(ROOT + "translations.json", File.READ) != OK:
        push_error("[GLOC] Translation JSON missing")
        return
    var parsed = JSON.parse(file.get_as_text())
    file.close()
    if parsed.error != OK or not parsed.result is Array:
        push_error("[GLOC] Invalid translation JSON")
        return
    translation = Translation.new()
    target_locale = _locale_name(TARGET_LOCALE)
    translation.locale = target_locale
    for row in parsed.result:
        var source = str(row.get("original", ""))
        var target = str(row.get("translation", ""))
        if source != "" and target != "":
            dictionary[source] = target
            targets[target] = true
            translation.add_message(source, target)
    TranslationServer.add_translation(translation)
    TranslationServer.set_locale(target_locale)
    var font_probe = File.new()
    if font_probe.file_exists(ROOT + "font.bin"):
        font_data = DynamicFontData.new()
        font_data.font_path = ROOT + "font.bin"
    get_tree().connect("node_added", self, "_track")
    print("[GLOC] Ready: ", dictionary.size(), " translations")

func _ready():
    _walk(get_tree().root)

func _walk(node):
    _track(node)
    for child in node.get_children():
        _walk(child)

func _track(node):
    if not node is Control or node.has_meta("gloc_tracked"):
        return
    node.set_meta("gloc_tracked", true)
    var properties = []
    for property in node.get_property_list():
        if property.name in ["text", "hint_tooltip", "placeholder_text", "window_title", "dialog_text"] and property.type == TYPE_STRING:
            properties.append(property.name)
    tracked.append({"node": weakref(node), "properties": properties})
    var names = ["font"]
    if node is RichTextLabel:
        names = ["normal_font", "bold_font", "italics_font", "bold_italics_font", "mono_font"]
    for font_name in names:
        if font_data == null:
            break
        var existing = node.get_font(font_name)
        var fallback = DynamicFont.new()
        if existing is DynamicFont:
            fallback = existing.duplicate()
            fallback.add_fallback(font_data)
        else:
            fallback.font_data = font_data
        if FONT_SIZE > 0:
            fallback.size = FONT_SIZE
        node.add_font_override(font_name, fallback)
    _translate_node(tracked.back())

func _text(source):
    if dictionary.has(source) and not targets.has(source):
        return dictionary[source]
    return source

func _translate_node(item):
    var node = item.node.get_ref()
    if node == null:
        return
    for property in item.properties:
        var value = node.get(property)
        if value is String:
            var target = _text(value)
            if target != value:
                node.set(property, target)
    if node is PopupMenu:
        for i in range(node.get_item_count()):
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
    if tracked.empty():
        return
    var budget = min(tracked.size(), 256)
    for _i in range(budget):
        if tracked.empty():
            break
        cursor %= tracked.size()
        if tracked[cursor].node.get_ref() == null:
            tracked.remove(cursor)
        else:
            _translate_node(tracked[cursor])
            cursor += 1

func _exit_tree():
    var tree = get_tree()
    if tree != null and tree.is_connected("node_added", self, "_track"):
        tree.disconnect("node_added", self, "_track")
    if translation != null:
        TranslationServer.remove_translation(translation)
    tracked.clear()
    dictionary.clear()
    targets.clear()
    translation = null
    font_data = null
