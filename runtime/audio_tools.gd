# Authoring helper; runs with the bundled engine outside the source project.
extends SceneTree

var result_path = ""

func finish(value, code = 0):
    FileAccess.open(result_path, FileAccess.WRITE).store_string(JSON.stringify(value))
    quit(code)

func read_stream(path):
    match path.get_extension().to_lower():
        "wav": return AudioStreamWAV.load_from_file(path)
        "ogg": return AudioStreamOggVorbis.load_from_file(path)
        "mp3": return AudioStreamMP3.load_from_file(path)
        _: return ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE)

func supported(stream):
    return stream is AudioStreamWAV or stream is AudioStreamOggVorbis or stream is AudioStreamMP3

func info(stream):
    var rate = 0
    var channels = 0
    var looping = false
    if stream is AudioStreamWAV:
        rate = stream.mix_rate
        channels = 2 if stream.stereo else 1
        looping = stream.loop_mode != AudioStreamWAV.LOOP_DISABLED
    elif stream is AudioStreamOggVorbis:
        rate = int(stream.packet_sequence.sampling_rate)
        var packets = stream.packet_sequence.packet_data
        if packets.size() > 0 and packets[0].size() > 0:
            var header = packets[0][0]
            if header.size() >= 16 and header.slice(1, 7).get_string_from_ascii() == "vorbis":
                channels = header[11]
        looping = stream.loop
    elif stream is AudioStreamMP3:
        looping = stream.loop
    return {"seconds": stream.get_length(), "sampleRate": rate, "channels": channels, "loop": looping, "codec": stream.get_class().trim_prefix("AudioStream")}

func disable_loop(stream):
    if stream is AudioStreamWAV:
        stream.loop_mode = AudioStreamWAV.LOOP_DISABLED
    else:
        stream.loop = false

func decode(stream, seconds, rate = 48000, channels = 2):
    disable_loop(stream)
    var frames = int(ceil(seconds * rate))
    if rate < 8000 or rate > 192000 or frames * channels * 2 > 134217728:
        return null
    var data = PackedByteArray()
    data.resize(frames * channels * 2)
    var playback = stream.instantiate_playback()
    playback.start()
    var position = 0
    while position < frames:
        var count = mini(4096, frames - position)
        var samples = playback.mix_audio(float(AudioServer.get_mix_rate()) / rate, count)
        if samples.is_empty() and position == 0:
            return null
        for i in mini(count, samples.size()):
            var pair = samples[i]
            var offset = (position + i) * channels * 2
            if channels == 1:
                data.encode_s16(offset, clampi(roundi((pair.x + pair.y) * 16383.5), -32768, 32767))
            else:
                data.encode_s16(offset, clampi(roundi(pair.x * 32767.0), -32768, 32767))
                data.encode_s16(offset + 2, clampi(roundi(pair.y * 32767.0), -32768, 32767))
        position += count
    playback.stop()
    var wav = AudioStreamWAV.new()
    wav.format = AudioStreamWAV.FORMAT_16_BITS
    wav.mix_rate = rate
    wav.stereo = channels == 2
    wav.data = data
    return wav

func _init():
    var args = OS.get_cmdline_user_args()
    if args.size() != 1:
        quit(1)
        return
    var job = JSON.parse_string(FileAccess.get_file_as_string(args[0]))
    if not job is Dictionary:
        quit(1)
        return
    result_path = job.result
    if job.operation == "inspect":
        var items = []
        for row in job.items:
            var stream = read_stream(row.source)
            var item = {"id": row.id, "issue": ""}
            if not supported(stream):
                item.issue = "Unsupported audio stream."
            elif not is_finite(stream.get_length()) or stream.get_length() <= 0:
                item.issue = "Invalid audio duration."
            elif stream.get_length() > 600:
                item.issue = "Audio exceeds 10 minutes."
            else:
                item.merge(info(stream), true)
            items.append(item)
        finish({"ok": true, "items": items})
        return
    var source = read_stream(job.source)
    if not supported(source):
        finish({"ok": false, "error": "Unsupported audio stream."}, 1)
        return
    if job.operation == "decode":
        if not job.has("limit") and source.get_length() > 600:
            finish({"ok": false, "error": "Audio exceeds 10 minutes."}, 1)
            return
        var seconds = minf(source.get_length(), float(job.get("limit", 600)))
        if not is_finite(seconds) or seconds <= 0 or seconds > 600:
            finish({"ok": false, "error": "Invalid audio duration."}, 1)
            return
        var wav = decode(source, seconds)
        if wav == null or wav.save_to_wav(job.output) != OK:
            finish({"ok": false, "error": "Audio decoding failed."}, 1)
            return
        finish({"ok": true, "seconds": seconds, "clipped": source.get_length() > seconds + 0.001})
        return
    if job.operation != "replace":
        finish({"ok": false, "error": "Unknown audio operation."}, 1)
        return
    var incoming = read_stream(job.input)
    if not supported(incoming) or incoming.get_length() <= 0 or incoming.get_length() > 600:
        finish({"ok": false, "error": "Choose valid audio up to 10 minutes."}, 1)
        return
    var replacement = null
    if source is AudioStreamWAV:
        var original_loop = source.loop_mode
        replacement = decode(incoming, incoming.get_length(), source.mix_rate, 2 if source.stereo else 1)
        if replacement == null:
            finish({"ok": false, "error": "Audio decoding failed."}, 1)
            return
        if replacement:
            var frames = replacement.data.size() / (4 if replacement.stereo else 2)
            replacement.loop_mode = original_loop
            replacement.loop_begin = mini(source.loop_begin, maxi(0, frames - 1))
            replacement.loop_end = mini(source.loop_end, frames) if source.loop_end > 0 else frames
            if replacement.loop_end <= replacement.loop_begin:
                replacement.loop_begin = 0
                replacement.loop_end = frames
    elif source is AudioStreamOggVorbis and incoming is AudioStreamOggVorbis:
        replacement = incoming
    elif source is AudioStreamMP3 and incoming is AudioStreamMP3:
        replacement = incoming
    if replacement == null:
        finish({"ok": false, "error": "Replacement codec does not match the original stream."}, 1)
        return
    if not source is AudioStreamWAV:
        replacement.loop = source.loop
        replacement.loop_offset = minf(source.loop_offset, maxf(0, replacement.get_length() - 0.001))
        replacement.bpm = source.bpm
        replacement.beat_count = source.beat_count
        replacement.bar_beats = source.bar_beats
    var error = OK
    match job.output.get_extension().to_lower():
        "wav": error = replacement.save_to_wav(job.output)
        "ogg", "mp3":
            error = DirAccess.copy_absolute(job.input, job.output)
        _: error = ResourceSaver.save(replacement, job.output)
    if error != OK:
        finish({"ok": false, "error": "Audio resource save failed."}, 1)
        return
    var saved = read_stream(job.output)
    if not supported(saved) or saved.get_class() != source.get_class():
        finish({"ok": false, "error": "Audio resource readback failed."}, 1)
        return
    var details = info(saved)
    details["ok"] = true
    finish(details)
