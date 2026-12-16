using GodotLocalization;
using System.Text;
using System.Text.Json;

var root=Path.Combine(Path.GetTempPath(),"gloc-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);int count=0;
void Check(bool condition,string name){if(!condition)throw new Exception("FAIL: "+name);Console.WriteLine("PASS "+name);count++;}
void Reject(Action action,string name){bool failed=false;try{action();}catch(Exception e) when(e is InvalidDataException or IOException or NotSupportedException){failed=true;}Check(failed,name);}
try
{
    string source=Path.Combine(root,"source");Directory.CreateDirectory(source);Files.Write(Path.Combine(source,"hello.txt"),"  Hello\n中文\n");
    foreach(int major in new[]{3,4})
    {
        string pack=Path.Combine(root,$"v{major}.pck");Pck.Write(pack,[("文本/hello.txt",Path.Combine(source,"hello.txt"))],major);
        var p=Pck.Open(pack);Check(p.Entries.Count==1&&p.Major==major,"PCK metadata "+major);string dest=Path.Combine(root,"out"+major);p.Extract(dest,p.Entries,CancellationToken.None);Check(File.ReadAllText(Path.Combine(dest,"文本/hello.txt"))=="  Hello\n中文\n","PCK Unicode roundtrip "+major);
        var embedded=Path.Combine(root,$"embedded{major}.exe");using(var f=File.Create(embedded)){f.Write(new byte[64]);f.Write(File.ReadAllBytes(pack));using var w=new BinaryWriter(f);w.Write((ulong)new FileInfo(pack).Length);w.Write(0x43504447u);}
        // v1 offsets are absolute; v2 with relative file-base follows the embedded header.
        if(major==4){using(var f=new FileStream(embedded,FileMode.Open,FileAccess.ReadWrite)){f.Position=64+20;new BinaryWriter(f).Write(2u);}var e=Pck.Open(embedded);e.Extract(Path.Combine(root,"embedded-out"),e.Entries,CancellationToken.None);Check(File.ReadAllText(Path.Combine(root,"embedded-out/文本/hello.txt"))=="  Hello\n中文\n","embedded PCK relative file base");}
    }
    var bytes=File.ReadAllBytes(Path.Combine(root,"v4.pck"));var originalPack=Pck.Open(Path.Combine(root,"v4.pck"));
    foreach(uint version in new uint[]{3,4})
    {
        string path=Path.Combine(root,"new"+version+".pck");using(var w=new BinaryWriter(File.Create(path))){w.Write(0x43504447u);w.Write(version);w.Write(4);w.Write(8);w.Write(0);w.Write(2);w.Write(112UL);w.Write(128UL);w.Write(new byte[72]);w.Write(new byte[16]);w.Write(1);byte[] name=Encoding.UTF8.GetBytes("sample.txt\0\0");w.Write(name.Length);w.Write(name);w.Write(0UL);w.Write(0UL);w.Write(System.Security.Cryptography.MD5.HashData([]));w.Write(0);}
        var p=Pck.Open(path);Check(p.Format==version&&p.Entries[0].Offset==112,"PCK directory-at-end v"+version);
    }
    bytes[originalPack.Entries[0].Offset]^=0x20;File.WriteAllBytes(Path.Combine(root,"corrupt.pck"),bytes);var corrupt=Pck.Open(Path.Combine(root,"corrupt.pck"));Reject(()=>corrupt.Extract(Path.Combine(root,"bad-out"),corrupt.Entries,CancellationToken.None),"MD5 mismatch rejected");
    foreach(var bad in new[]{"../outside.txt","/absolute.txt","C:/escape.txt","res://../escape.txt","a/CON.txt","a/b.","a//b","a/file:stream"})Reject(()=>Files.Under(root,bad),"path rejected "+bad);
    Check(TextExtractor.Key("Hello")=="223289465","Godot String.hash parity");Check(TextExtractor.Decode(@"A\nB\\nC")=="A\nB\\nC","single-pass escape decoding");
    var streamSource="[node name=\"Menu\"]\ntext = \"  A\\nB  \"\ncode = \""+new string('A',40000)+"\"\ntext = \"AFTER HUGE STRING\"\n";
    var streamed=TextExtractor.StreamLiterals(new StringReader(streamSource)).ToList();Check(streamed.Count==3&&streamed[0].Metadata&&streamed[1].Value=="  A\nB  "&&streamed[2].Value=="AFTER HUGE STRING","streaming scanner bounds large literals and resumes");
    var literals=TextExtractor.Literals("# \"Not text\"\nvar s = \"\"\" Hello\nworld \"\"\"\nvar x='It\\'s good'").ToList();Check(literals.Count==2&&literals[0].Value==" Hello\nworld "&&literals[1].Value=="It's good","multiline strings and comments");
    Files.Write(Path.Combine(source,"ui.tscn"),"[node name=\"Menu\" type=\"Control\"]\ntext = \"NEW GAME\"\ntooltip_text = \"  Hello\\nworld  \"\n");
    Files.Write(Path.Combine(source,"data.json"),"{\"technical_identifier\":\"Welcome, {name}!\",\"path\":\"res://icon.png\"}");
    Files.Write(Path.Combine(source,"table.csv"),"key,en\nstart,\"Open the door\nPlease\"\n");
    Files.Write(Path.Combine(source,"locale.po"),"msgid \"Line \"\n\"continued\"\nmsgstr \"\"\n");
    var previous=new List<Term>{new(){Original="NEW GAME",Translation="新游戏",Key="old-key"},new(){Original="Removed text",Translation="旧译文"}};
    var terms=TextExtractor.Scan(source,previous,[],CancellationToken.None,_=>{},out var scanned);
    Check(scanned==5,"all supported text files scanned");Check(terms.Single(t=>t.Original=="NEW GAME").Translation=="新游戏","translation preserved on re-extract");Check(terms.Single(t=>t.Original=="Removed text").Obsolete,"old term marked obsolete");Check(terms.Any(t=>t.Original=="  Hello\nworld  "),"UI whitespace and newline preserved");Check(!terms.Any(t=>t.Original=="technical_identifier"||t.Original=="Control"),"metadata and JSON keys excluded");Check(terms.Any(t=>t.Original=="Open the door\nPlease"),"CSV quoted multiline");Check(terms.Any(t=>t.Original=="Line continued"),"PO multiline source");
    Check(TextExtractor.Issues(new(){Original="Hello {name} %s",Translation="你好 {name} %s"}).Count==0,"placeholder preservation");Check(TextExtractor.Issues(new(){Original="[b]Hello %s[/b]",Translation="你好"}).Count>0,"placeholder mismatch found");
    foreach(string locale in new[]{"en","zh_CN","ja","pt_BR","zh_Hant_TW","es_419"})Check(Workbench.ValidLocale(locale),"locale accepted "+locale);
    foreach(string locale in new[]{"auto","zh_CN\"","../en","en;quit()"})Check(!Workbench.ValidLocale(locale),"invalid locale rejected "+locale);
    string dropRoot=Path.Combine(root,"drop");Directory.CreateDirectory(dropRoot);
    string font=Path.Combine(dropRoot,"sample.ttf");Files.Write(font,"fixture");
    string dictionary=Path.Combine(dropRoot,"terms.json");Files.Save(dictionary,new[]{new Term{Original="Source",Translation="Target"}});
    string project=Path.Combine(dropRoot,"project.gloc.json");Files.Save(project,new Project{Workspace=dropRoot});
    Check(PathDrops.Resolve(font).Target=="font","automatic font drop");
    Check(PathDrops.Resolve(dropRoot,"font").Path==font,"font folder drop");
    Check(PathDrops.Resolve(dictionary).Target=="dictionary","automatic dictionary drop");
    Check(PathDrops.Resolve(dropRoot,"dictionary").Path==dictionary,"dictionary folder ignores project file");
    Check(PathDrops.Resolve(project).Target=="project","automatic project file drop");
    Check(PathDrops.Resolve(dropRoot).Path==project,"automatic project folder drop");
    Check(PathDrops.Resolve(dictionary,"workspace").Path==dropRoot,"workspace drop uses containing folder");
    Check(PathDrops.Resolve(dropRoot,"output").Path==dropRoot,"output folder drop");
    Check(PathDrops.Resolve(dictionary,"output").Path==dropRoot,"output file drop uses containing folder");
    Reject(()=>PathDrops.Resolve(dictionary,"font"),"wrong font extension rejected");
    Reject(()=>PathDrops.Resolve(font,"dictionary"),"wrong dictionary extension rejected");
    Reject(()=>PathDrops.Resolve(project,"dictionary"),"project is not imported as dictionary");
    Reject(()=>PathDrops.Resolve(dictionary,"source"),"dictionary rejected in game input");
    Reject(()=>PathDrops.Resolve(Path.Combine(dropRoot,"missing.ttf")),"missing drop path rejected");
    Files.Write(Path.Combine(dropRoot,"second.ttf"),"fixture");Reject(()=>PathDrops.Resolve(dropRoot,"font"),"ambiguous font folder rejected");
    string exe=Path.Combine(dropRoot,"game.exe");Files.Write(exe,"fixture");File.Copy(Path.Combine(root,"v4.pck"),Path.ChangeExtension(exe,".pck"));
    var inspected=JsonSerializer.SerializeToElement(Workbench.Inspect(exe),Files.Json);Check(inspected.GetProperty("source").GetString()==Path.ChangeExtension(exe,".pck"),"game EXE detects sidecar PCK");
    Check(PathDrops.Resolve(dropRoot,"gameExe").Path==exe,"game executable folder drop");
    string steamapps=Path.Combine(root,"steamapps"),steamGame=Path.Combine(steamapps,"common","Sample Game");Directory.CreateDirectory(steamGame);
    Files.Write(Path.Combine(steamapps,"appmanifest_12345.acf"),"\"AppState\"\n{\n\"appid\" \"12345\"\n\"installdir\" \"Sample Game\"\n}\n");
    string steamExe=Path.Combine(steamGame,"Sample.exe");Files.Write(steamExe,"fixture");
    Check(SteamSupport.Detect(steamExe)=="12345","Steam App ID detected from matching install manifest");
    string nested=Path.Combine(steamGame,"bin","win64");Directory.CreateDirectory(nested);Check(SteamSupport.Detect(nested)=="12345","nested Steam executable directory detected");
    Files.Write(Path.Combine(steamGame,"steam_appid.txt"),"67890\n");Check(SteamSupport.Detect(steamExe)=="67890","explicit Steam App ID sidecar takes precedence");
    var start=SteamSupport.StartInfo(steamExe,"12345",["--windowed","value with spaces"]);
    Check(start.Environment["SteamAppId"]=="12345"&&start.Environment["SteamGameId"]=="12345","launcher forwards Steam context");
    Check(start.ArgumentList.SequenceEqual(new[]{"--windowed","value with spaces"})&&!start.UseShellExecute,"launcher preserves argument boundaries");
    foreach(string invalid in new[]{"0","-1","123;cmd","4294967296"})Check(!SteamSupport.Valid(invalid),"invalid Steam App ID rejected "+invalid);
    EncryptedPackTests.Run(root,Check);
    FontPreviewTests.Run(Check);
    TextWorkflowTests.Run(root,Check);
    CsvImportTests.Run(root,Check);
    UpgradeTests.Run(root,Check);
    AiTests.Run(root,Check);
    CommandLineTests.Run(root,Check);
    UpdateTests.Run(root,Check);
    DropInTests.Run(root,Check);
    ImageTests.Run(root,Check);
    AudioTests.Run(root,Check);
    LayeredImageTests.Run(root,Check);
    PreviewDiagnosticsTests.Run(Check);
    Console.WriteLine($"RESULT: {count} tests passed");
}
finally{Directory.Delete(root,true);}
