extends Node

func read_stream(path):
    match path.get_extension().to_lower():
        "wav": return AudioStreamWAV.load_from_file(path)
        "ogg": return AudioStreamOggVorbis.load_from_file(path)
        "mp3": return AudioStreamMP3.load_from_file(path)
        _: return load(path)

func _enter_tree():
    var rows = JSON.parse_string(FileAccess.get_file_as_string("res://__MOUNT__/audio.json"))
    if not rows is Array:
        push_error("[GLOC] Invalid audio manifest")
        return
    var refreshed = {}
    for row in rows:
        var replacement = read_stream("res://" + row.reloadPath)
        if not replacement is AudioStream:
            push_error("[GLOC] Audio replacement failed to load")
            continue
        var paths = [row.resourcePath]
        paths.append_array(row.sourcePaths)
        for path in paths:
            path = "res://" + path
            if not ResourceLoader.has_cached(path):
                continue
            var stream = load(path)
            if not stream is AudioStream or refreshed.has(stream.get_instance_id()):
                continue
            if stream.get_class() != replacement.get_class():
                push_error("[GLOC] Cached audio type differs: " + path)
                continue
            refreshed[stream.get_instance_id()] = true
            var properties = []
            if stream is AudioStreamWAV:
                properties = ["format", "mix_rate", "stereo", "data", "loop_mode", "loop_begin", "loop_end"]
            elif stream is AudioStreamOggVorbis:
                properties = ["packet_sequence", "loop", "loop_offset", "bpm", "beat_count", "bar_beats"]
            elif stream is AudioStreamMP3:
                properties = ["data", "loop", "loop_offset", "bpm", "beat_count", "bar_beats"]
            for property in properties:
                stream.set(property, replacement.get(property))
    print("[GLOC] Audio ready: ", rows.size(), " replacements; ", refreshed.size(), " cached resources refreshed")
    if not refreshed.is_empty():
        call_deferred("refresh_players", get_tree().root, refreshed)

func uses_replacement(stream, changed, seen, depth = 0):
    if not stream is AudioStream or depth > 8:
        return false
    var id = stream.get_instance_id()
    if changed.has(id):
        return true
    if seen.has(id):
        return false
    seen[id] = true
    for property in stream.get_property_list():
        if property.type == TYPE_OBJECT and property.usage & PROPERTY_USAGE_STORAGE:
            if uses_replacement(stream.get(property.name), changed, seen, depth + 1):
                return true
    return false

func refresh_players(node, changed):
    if node is AudioStreamPlayer or node is AudioStreamPlayer2D or node is AudioStreamPlayer3D:
        if node.playing and uses_replacement(node.stream, changed, {}):
            var position = node.get_playback_position()
            var paused = node.stream_paused
            var playback = node.get_stream_playback()
            var clip = playback.call("get_current_clip_index") if playback and playback.has_method("get_current_clip_index") else -1
            var length = node.stream.get_length()
            if length > 0:
                position = fmod(position, length)
            node.stop()
            node.play(position)
            playback = node.get_stream_playback()
            if clip >= 0 and playback and playback.has_method("switch_to_clip"):
                playback.call("switch_to_clip", clip)
            node.stream_paused = paused
    for child in node.get_children():
        refresh_players(child, changed)
