"""Developer integration checks. Engine executables are supplied locally."""
from pathlib import Path
import argparse, hashlib, io, json, shutil, struct, subprocess, sys
from PIL import Image

parser=argparse.ArgumentParser()
parser.add_argument('--app',required=True)
parser.add_argument('--assets')
parser.add_argument('--cache-root')
parser.add_argument('--render',action='store_true')
parser.add_argument('--engine',action='append',required=True)
parser.add_argument('--output',required=True)
args=parser.parse_args()
if not args.render:parser.error("Use --render to verify cached texture updates with a graphics renderer.")
sys.stdout.reconfigure(encoding='utf-8')
root=Path(args.output).resolve();root.mkdir(parents=True,exist_ok=False)
source=root/'source';source.mkdir();project=root/'project'
checks=[]
def check(condition,name):
    checks.append({'name':name,'pass':bool(condition)})
    (root/'checks.json').write_text(json.dumps(checks,ensure_ascii=False,indent=2),encoding='utf-8')
    if not condition:raise AssertionError(name)
    print('PASS '+name,flush=True)
def pack(path,files):
    files=sorted(files.items());names=[('res://'+n).encode()+b'\0' for n,_ in files];names=[n+bytes((-len(n))%4) for n in names]
    base=(100+sum(40+len(n) for n in names)+15)//16*16
    header=bytearray(struct.pack('<6IQ',0x43504447,2,4,0,0,0,base)+bytes(64)+struct.pack('<I',len(files)));body=bytearray()
    for name,(_,data) in zip(names,files):
        header+=struct.pack('<I',len(name))+name+struct.pack('<QQ',len(body),len(data))+hashlib.md5(data).digest()+struct.pack('<I',0)
        body+=data;body+=bytes((-len(body))%16)
    path.write_bytes(header+bytes(base-len(header))+body)
def png(image):
    stream=io.BytesIO();image.save(stream,format='PNG');return stream.getvalue()
def texture(image,mipmaps):
    width,height=image.size;header=struct.pack('<4s8I','GST2'.encode(),1,width,height,0x0d000000,0xffffffff,0,0,0)
    data=header+struct.pack('<IHHII',1,width,height,mipmaps,5)
    for level in range(mipmaps+1):
        payload=b'PNG '+png(image);data+=struct.pack('<I',len(payload))+payload
        if level<mipmaps:image=image.resize((max(1,image.width//2),max(1,image.height//2)))
    return data
original=Image.new('RGBA',(32,16),(180,30,20,123));replacement=Image.new('RGBA',(32,16),(10,190,80,77))
(root/'replacement.png').write_bytes(png(replacement))
(root/'bad-size.png').write_bytes(png(Image.new('RGBA',(1,1))))
main='''extends Node
func _ready():
    await get_tree().create_timer(0.6).timeout
    var texture = Held.texture
    var image = texture.get_image()
    if image.is_compressed():
        image.decompress()
    var mipmaps = image.get_mipmap_count()
    image.convert(Image.FORMAT_RGBA8)
    image.clear_mipmaps()
    var base = OS.get_executable_path().get_base_dir()
    image.save_png(base.path_join("observed.png"))
    var report = {"mipmaps":mipmaps,"locale":TranslationServer.get_locale(),"text":$Label.text,"same_cached":texture==load("res://textures/label.png")}
    FileAccess.open(base.path_join("snapshot.json"),FileAccess.WRITE).store_string(JSON.stringify(report))
    get_tree().quit()
'''
files={
'project.godot':b'config_version=5\n[application]\nconfig/name="ImageSmoke"\nrun/main_scene="res://main.tscn"\n[autoload]\nHeld="*res://held.gd"\n[rendering]\nrenderer/rendering_method="gl_compatibility"\n',
'held.gd':b'extends Node\nvar texture = preload("res://textures/label.png")\nfunc _enter_tree():\n    TranslationServer.set_locale("en")\n',
'main.gd':main.encode(),
'main.tscn':b'[gd_scene load_steps=2 format=3]\n[ext_resource type="Script" path="res://main.gd" id="1"]\n[node name="Main" type="Node"]\nscript = ExtResource("1")\n[node name="Label" type="Label" parent="."]\ntext="NEW GAME"\n',
'.godot/global_script_class_cache.cfg':b'list=[]\n',
'textures/label.ctex':texture(original,5),
'textures/label.png.import':b'[remap]\nimporter="texture"\ntype="CompressedTexture2D"\npath="res://textures/label.ctex"\n',
'raw.png':png(Image.new('RGBA',(2,2),(3,4,5,6)))}
pack(source/'Game.pck',files);shutil.copy2(args.engine[0],source/'Game.exe')
counter=0
def request(actions,success=True):
    global counter
    counter+=1;path=root/f'request-{counter}.json';path.write_text(json.dumps(actions),encoding='utf-8')
    cmd=[str(Path(args.app).resolve()),'--request',str(path)]
    if args.assets:cmd+=['--assets',str(Path(args.assets).resolve())]
    if args.cache_root:cmd+=['--cache-root',str(Path(args.cache_root).resolve())]
    run=subprocess.run(cmd,capture_output=True,timeout=110);(root/f'request-{counter}.log').write_bytes(run.stdout+run.stderr)
    check((run.returncode==0)==success,'CLI request '+str(counter))
    if not success:return
    text=run.stdout.decode('utf-8-sig');decoder=json.JSONDecoder();values=[]
    while text.strip():
        value,end=decoder.raw_decode(text.lstrip());values.append(value);text=text.lstrip()[end:]
    return values[-1]
def act(method,arguments=None,success=True):
    return request([{'method':'open','args':{'path':str(project/'project.gloc.json')}},{'method':method,'args':arguments or {}}],success)
request([{'method':'create','args':{'source':str(source/'Game.pck'),'workspace':str(project)}}])
act('scan-images')
def data():return json.loads((project/'project.gloc.json').read_text('utf-8'))
images=data()['images'];check(len(images)==2,'PNG and imported CTEX discovered without duplicates')
item=next(i for i in images if i['format']=='ctex')
check(item['displayPath']=='textures/label.png' and item['mipmaps']==5,'original resource path and mip count mapped')
preview=act('preview-image',{'id':item['id']});check(preview['original'].startswith('data:image/png;base64,'),'texture preview returned')
export=act('export-image',{'id':item['id'],'output':str(root/'exports')})
check(Image.open(export['file']).convert('RGBA').tobytes()==original.tobytes(),'PNG export preserves every pixel and alpha')
act('replace-image',{'id':item['id'],'path':str(root/'replacement.png')})
staged=data()['images'][0:];selected=next(i for i in staged if i['id']==item['id']);previous_hash=selected['replacementHash']
act('replace-image',{'id':item['id'],'path':str(root/'bad-size.png')},False)
check(next(i for i in data()['images'] if i['id']==item['id'])['replacementHash']==previous_hash,'failed replacement preserves prior staged image')
broken=bytearray(png(replacement));broken[len(broken)//2]^=0x80;(root/'broken.png').write_bytes(broken)
act('replace-image',{'id':item['id'],'path':str(root/'broken.png')},False)
image_build=act('build');check(image_build['images']==1 and image_build['translated']==0,'image-only package generated')
(root/'terms.json').write_text(json.dumps([{'original':'NEW GAME','translation':'新游戏'}],ensure_ascii=False),encoding='utf-8')
act('import',{'path':str(root/'terms.json')});mixed_build=act('build');check(mixed_build['images']==1 and mixed_build['translated']==1,'mixed text and image package generated')
for number,engine in enumerate(args.engine):
    game=root/f'engine-{number}';game.mkdir();shutil.copy2(engine,game/'Game.exe');shutil.copy2(source/'Game.pck',game/'Game.pck')
    for phase,build in [('baseline',None),('images',image_build),('mixed',mixed_build),('removed',None)]:
        config=game/'override.cfg'
        if config.exists():config.unlink()
        if (game/'localization').exists():
            for file in (game/'localization').rglob('*'):
                if file.is_file():file.unlink()
            for directory in sorted((game/'localization').rglob('*'),key=lambda p:len(p.parts),reverse=True):
                if directory.is_dir():directory.rmdir()
            (game/'localization').rmdir()
        if build:
            package=Path(build['output']);manifest=json.loads((package/'localization-mod.json').read_text('utf-8'))
            check(len(manifest['files'])==3 and not list(package.rglob('*.exe')),'runtime stays three files '+str(number)+' '+phase)
            for rel in manifest['files']:
                dest=game/rel;dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(package/rel,dest)
        log=game/(phase+'.log')
        flags=['--windowed','--resolution','480x270'] if args.render else ['--headless']
        startup=subprocess.STARTUPINFO() if args.render and sys.platform=='win32' else None
        if startup:startup.dwFlags=subprocess.STARTF_USESHOWWINDOW;startup.wShowWindow=0
        run=subprocess.run([str(game/'Game.exe'),*flags,'--audio-driver','Dummy','--log-file',str(log)],cwd=root,capture_output=True,timeout=30,startupinfo=startup)
        check(run.returncode==0 and 'SCRIPT ERROR' not in log.read_text('utf-8'),'engine run '+str(number)+' '+phase)
        report=json.loads((game/'snapshot.json').read_text('utf-8'))
        observed=Image.open(game/'observed.png').convert('RGBA')
        expected=replacement if build else original
        check(observed.tobytes()==expected.tobytes(),'cached texture pixels and alpha '+str(number)+' '+phase)
        check(report['mipmaps']==5 and report['same_cached'],'mipmap chain and shared cache '+str(number)+' '+phase)
        check(report['text']==('新游戏' if phase=='mixed' else 'NEW GAME'),'text behavior '+str(number)+' '+phase)
        if phase=='images':check(report['locale']=='en','image-only package leaves game language unchanged '+str(number))
    check((game/'Game.pck').read_bytes()==(source/'Game.pck').read_bytes(),'original PCK preserved '+str(number))
print(json.dumps({'passed':len(checks),'output':str(root)},ensure_ascii=False),flush=True)
