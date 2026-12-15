"""Exercise generated packages in an isolated copy of a supplied Godot 4 game."""
from pathlib import Path
import argparse
import hashlib
import json
import os
import shutil
import subprocess
import uuid

def save(path, value):
    Path(path).write_text(json.dumps(value, ensure_ascii=False, indent=2), encoding="utf-8")

def digest(path):
    with Path(path).open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()

def run(command, **kwargs):
    return subprocess.run([str(x) for x in command], capture_output=True, text=True,
                          encoding="utf-8", errors="replace", creationflags=subprocess.CREATE_NO_WINDOW, **kwargs)

def documents(text):
    decoder = json.JSONDecoder()
    values = []
    while text.strip():
        value, end = decoder.raw_decode(text.lstrip())
        values.append(value)
        text = text.lstrip()[end:]
    return values

def main():
    parser = argparse.ArgumentParser()
    for name in ("game", "assets", "app", "output", "project"):
        parser.add_argument("--"+name, required=True)
    args = parser.parse_args()
    source, assets, app, case = map(lambda p: Path(p).resolve(), (args.game, args.assets, args.app, args.output))
    if case == source or source in case.parents:
        raise ValueError("Use a separate case directory.")
    case.mkdir(parents=True, exist_ok=False)
    game = case/"game"; game.mkdir()
    hashes = {}
    for f in source.iterdir():
        if f.is_dir() or f.is_symlink():
            raise ValueError("This smoke test requires a flat clean source directory.")
        hashes[f.name] = digest(f)
        shutil.copy2(f, game/f.name)
        assert digest(game/f.name) == hashes[f.name]
    save(case/"source-hashes.json", hashes)
    pack = next(game.glob("*.pck")); exe = pack.with_suffix(".exe")
    baseline = json.loads(Path(args.project).read_text("utf-8-sig"))
    labels = {"new game":"新游戏", "continue":"继续", "settings":"设置", "options":"选项", "quit":"退出", "exit":"退出", "play":"开始", "start game":"开始游戏"}
    terms = [{"original": t["original"], "translation": labels[t["original"].strip().lower()]}
             for t in baseline["terms"] if not t.get("obsolete") and t["original"].strip().lower() in labels]
    terms.append({"original":"GLOC_PROBE_ORIGINAL", "translation":"封装加载测试"})
    save(case/"translations.json", terms)
    mod_id = "GlocProtectionQA"
    outputs = {}
    for mode in ("none", "loader-aes"):
        req = [
            {"method":"create","args":{"source":str(source),"workspace":str(case/("workspace-"+mode))}},
            {"method":"import","args":{"path":str(case/"translations.json")}},
            {"method":"configure","args":{"modId":mod_id,"modProtection":mode,"font":"C:/Windows/Fonts/msyh.ttc"}},
            {"method":"build","args":{}}
        ]
        request = case/(mode+"-request.json"); save(request,req)
        result = run([app,"--assets",assets,"--request",request],timeout=90)
        (case/(mode+"-build.log")).write_text(result.stdout+"\n"+result.stderr,encoding="utf-8")
        if result.returncode:
            raise RuntimeError(result.stderr)
        outputs[mode] = Path(documents(result.stdout)[-1]["output"])
    native = case/"native-encrypted.pck"
    result = run(["dotnet",assets/"tools/UpgradeProbe/bin/Release/net9.0/UpgradeProbe.dll","native",native],timeout=30)
    if result.returncode:
        raise RuntimeError(result.stdout+result.stderr)
    reports=[]
    for phase in ("native","plain","protected","tampered"):
        target=case/phase;target.mkdir()
        mod_dir=game/"localization"/mod_id
        if phase!="native":
            build=outputs["none" if phase=="plain" else "loader-aes"]
            shutil.copytree(build/"localization",game/"localization",dirs_exist_ok=True)
            if phase in ("protected","tampered"):
                plain=mod_dir/"translation.pck"
                if plain.exists():plain.unlink()
            if phase=="tampered":
                protected=mod_dir/"translation.gmod"
                data=bytearray(protected.read_bytes());data[44]^=1;protected.write_bytes(data)
        user_id="GlocProtectionQA_"+uuid.uuid4().hex[:12]
        script=game/"qa_probe.gd"
        native_expr="ProjectSettings.load_resource_pack("+json.dumps(native.as_posix())+", true)" if phase=="native" else "false"
        script.write_text('''extends Node
var probe_label: Label
var actual_texts = []
func _ready():
    probe_label = Label.new()
    probe_label.name = "ProtectionProbe"
    probe_label.text = "GLOC_PROBE_ORIGINAL"
    add_child(probe_label)
    await get_tree().create_timer(6.0).timeout
    collect(get_tree().root)
    var result = {"phase": PHASE, "probeText": probe_label.text, "userData": OS.get_user_data_dir(), "nativeLoaded": NATIVE, "mainScene": "", "labels": actual_texts, "fontLoaded": FileAccess.file_exists("res://_gloc/GlocProtectionQA/font.bin")}
    if get_tree().current_scene != null:
        result["mainScene"] = get_tree().current_scene.scene_file_path
    var output = FileAccess.open(RESULT_PATH, FileAccess.WRITE)
    output.store_string(JSON.stringify(result))
    output.close()
    get_tree().quit()
func collect(node):
    if node is Label or node is Button:
        if node != probe_label:
            actual_texts.append(node.text)
    for child in node.get_children():
        collect(child)
'''.replace("PHASE",json.dumps(phase)).replace("NATIVE",native_expr).replace("RESULT_PATH",json.dumps((target/"result.json").as_posix())),encoding="utf-8")
        config='[application]\nconfig/use_custom_user_dir=true\nconfig/custom_user_dir_name="'+user_id+'"\n[autoload]\nQAProbe="*res://qa_probe.gd"\n'
        if phase!="native":config+='Gloc_'+mod_id+'="*res://localization/'+mod_id+'/loader.gd"\n'
        (game/"override.cfg").write_text(config,encoding="utf-8")
        env=os.environ.copy();env["SteamAppId"]=baseline.get("steamAppId") or "3585490";env["SteamGameId"]=env["SteamAppId"]
        try:
            result=run([exe,"--headless","--audio-driver","Dummy","--max-fps","30","--log-file",target/"engine.log"],cwd=game,env=env,timeout=40)
            (target/"process.log").write_text(result.stdout+"\n"+result.stderr,encoding="utf-8")
            report=json.loads((target/"result.json").read_text("utf-8"))
            report["exitCode"]=result.returncode
            report["cacheRemaining"]=list(str(p) for p in (Path(report["userData"])/"gloc-cache"/mod_id).glob("*.pck"))
            report["translatedMenu"]=[t for t in report["labels"] if t in labels.values()]
            report["passed"]=(report["probeText"]=="封装加载测试" and report["fontLoaded"] and not report["cacheRemaining"]) if phase in ("plain","protected") else report["probeText"]=="GLOC_PROBE_ORIGINAL" and not report["nativeLoaded"]
        except Exception as error:
            report={"phase":phase,"passed":False,"error":str(error)}
        reports.append(report)
        save(case/"report.json",reports)
        print(json.dumps({k:v for k,v in report.items() if k!="labels"},ensure_ascii=False),flush=True)
    unchanged={f.name:digest(f) for f in source.iterdir() if f.is_file()}==hashes
    save(case/"verification.json",{"sourceUnchanged":unchanged,"passed":unchanged and all(r["passed"] for r in reports),"reports":reports})
    if not unchanged or not all(r["passed"] for r in reports):
        raise SystemExit(1)

if __name__=="__main__":
    main()
