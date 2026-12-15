"""Developer-only runtime integration test; engines and test font are supplied locally.
No game data is included. Outputs are kept under the ignored local directory.
"""
from pathlib import Path
import argparse, json, shutil, subprocess

parser=argparse.ArgumentParser()
parser.add_argument('--engine',required=True)
parser.add_argument('--major',type=int,choices=[3,4],required=True)
parser.add_argument('--package',required=True)
parser.add_argument('--output',required=True)
parser.add_argument('--translated',default='新游戏')
parser.add_argument('--locale',default='zh_CN')
parser.add_argument('--stress',action='store_true')
args=parser.parse_args()
root=Path(args.output).resolve()
root.mkdir(parents=True,exist_ok=False)
package=Path(args.package).resolve()
manifest=json.loads((package/'localization-mod.json').read_text('utf-8-sig'))
for relative in manifest['files']:
    target=root/relative
    target.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(package/relative,target)
loader=(root/manifest['loader']).as_posix()
(root/'project.godot').write_text(f'''config_version={4 if args.major==3 else 5}
[application]
config/name="GLOC runtime fixture"
run/main_scene="res://main.tscn"
[rendering]
renderer/rendering_method="gl_compatibility"
''',encoding='utf-8')
(root/'override.cfg').write_text('[autoload]\nGloc="*'+loader+'"\n',encoding='utf-8')
(root/'main.tscn').write_text('''[gd_scene load_steps=2 format=2]
[ext_resource path="res://test.gd" type="Script" id=1]
[node name="Main" type="Control"]
script = ExtResource(1)
[node name="TestLabel" type="Label" parent="."]
text = "NEW GAME"
''',encoding='utf-8')
wait='await get_tree().create_timer(0.6).timeout' if args.major==4 else 'yield(get_tree().create_timer(0.6), "timeout")'
font='$TestLabel.get_theme_font("font")' if args.major==4 else '$TestLabel.get_font("font")'
target_literal=json.dumps(args.translated,ensure_ascii=False)
glyph_code=ord(args.translated[0])
stress=''
if args.stress:
    mode='process_mode = Node.PROCESS_MODE_ALWAYS' if args.major==4 else 'pause_mode = Node.PAUSE_MODE_PROCESS'
    stress=f'''
    {mode}
    TranslationServer.set_locale("ja" if {json.dumps(args.locale)} == "en" else "en")
    {wait}
    var restored_locale = _locale_name(TranslationServer.get_locale()) == _locale_name({json.dumps(args.locale)})
    get_tree().paused = true
    label.text = "NEW GAME"
    {wait}
    var paused_translation = label.text == {target_literal}
    get_tree().paused = false
    print("GLOC_STRESS locale_restored=", restored_locale, " paused_translation=", paused_translation)
    if not restored_locale or not paused_translation:
        status = 3
'''
code=f'''extends Control
func _locale_name(value):
    if TranslationServer.has_method("standardize_locale"):
        return str(TranslationServer.call("standardize_locale", value))
    return str(value)

func _ready():
    {wait}
    var label = $TestLabel
    var translated = label.text == {target_literal}
    var selected_font = {font}
    var glyph = {('selected_font.has_char('+str(glyph_code)+')' if args.major==4 else 'selected_font.get_char_size('+str(glyph_code)+').x > 0')}
    var via_server = tr("NEW GAME") == {target_literal}
    var locale_ok = _locale_name(TranslationServer.get_locale()) == _locale_name({json.dumps(args.locale)})
    print("GLOC_RUNTIME translated=", translated, " glyph=", glyph, " translation_server=", via_server)
    var dynamic = Label.new()
    dynamic.text = "NEW GAME"
    add_child(dynamic)
    {wait}
    var dynamic_ok = dynamic.text == {target_literal}
    print("GLOC_DYNAMIC translated=", dynamic_ok)
    print("GLOC_LOCALE ", TranslationServer.get_locale(), " valid=", locale_ok)
    var status = 0 if translated and glyph and via_server and dynamic_ok and locale_ok else 2
{stress}
    get_tree().quit(status)
'''
(root/'test.gd').write_text(code,encoding='utf-8')
flags=['--headless'] if args.major==4 else ['--no-window','--audio-driver','Dummy']
command=[args.engine,*flags,'--path',str(root)]
try:
    result=subprocess.run(command,capture_output=True,timeout=35)
except subprocess.TimeoutExpired as error:
    log=(error.stdout or b'').decode('utf-8',errors='replace')+'\n'+(error.stderr or b'').decode('utf-8',errors='replace')
    (root/'runtime.log').write_text(log,encoding='utf-8')
    print(log)
    raise SystemExit('Runtime timed out; see runtime.log')
log=result.stdout.decode('utf-8',errors='replace')+'\n'+result.stderr.decode('utf-8',errors='replace')
(root/'runtime.log').write_text(log,encoding='utf-8')
print(log)
if result.returncode or 'GLOC_RUNTIME' not in log or 'SCRIPT ERROR' in log or 'GLOC_DYNAMIC' not in log:
    raise SystemExit(result.returncode or 1)
