using GodotLocalization;
using System.Security.Cryptography;
using System.Text.Json;

internal static class UpgradeTests
{
    public static void Run(string root,Action<bool,string> check)
    {
        void Reject(Action action,string label){bool failed=false;try{action();}catch(Exception e)when(e is IOException or InvalidDataException){failed=true;}check(failed,label);}
        string dir=Path.Combine(root,"upgrade");Directory.CreateDirectory(dir);
        var p=new Project{Workspace=dir,Terms=[new(){Original="Hello",Key="a",Translation="Current",Context="new-context"},new(){Original="Coins %d",Key="b"},new(){Original="Conflict",Key="c"},new(){Original="Changed source",Key="d"}]};
        p.Save();string before=File.ReadAllText(p.ProjectFile),path=Path.Combine(dir,"old.json");
        Files.Save(path,new List<Term>{new(){Original="Hello",Key="a",Translation="你好",Context="old-context"},new(){Original="Coins %d",Translation="金币"},new(){Original="Conflict",Translation="A"},new(){Original="Conflict",Translation="B"},new(){Original="Old source",Key="d",Translation="旧文本"},new(){Original="Extra",Translation="额外"}});
        var engine=new TextMaintenance();
        JsonElement Preview(TransferOptions options)=>JsonSerializer.SerializeToElement(engine.Preview(p,path,options),Files.Json);
        var preview=Preview(new("overwrite"));
        check(preview.GetProperty("updated").GetInt32()==1&&preview.GetProperty("conflicts").GetInt32()==3&&preview.GetProperty("skipped").GetInt32()==1,"transfer exact sources, changed sources, conflicting duplicates and placeholders checked");
        check(File.ReadAllText(p.ProjectFile)==before&&p.Terms[0].Translation=="Current","transfer preview preserves file and memory");
        engine.Apply(p,preview.GetProperty("token").GetString()!);
        check(p.Terms[0].Translation=="你好"&&p.Terms[0].Context=="new-context"&&p.Terms[0].Key=="a"&&p.Terms[3].Translation=="","transfer retains new keys and contexts and skips changed sources");
        string changes=Path.Combine(dir,"changes.csv");TextMaintenance.ExportChanges(p,changes);
        check(TextExchange.Read(changes).Count==1&&File.Exists(Files.Under(dir,p.LastTextOperation!.Backup)),"transfer backups and changed-only export");
        TextMaintenance.Undo(p);check(p.Terms[0].Translation=="Current"&&p.LastTextOperation==null,"transfer undo restores previous dictionary");
        check(Preview(new("fill")).GetProperty("updated").GetInt32()==0,"fill preserves existing translations");
        check(Preview(new("overwrite","context-original")).GetProperty("updated").GetInt32()==0,"context match prevents cross-context transfer");
        check(Preview(new("overwrite","key-original")).GetProperty("updated").GetInt32()==1,"key match always also verifies source text");
        preview=Preview(new("append"));check(preview.GetProperty("added").GetInt32()==2,"append includes only unique old sources");
        engine.Apply(p,preview.GetProperty("token").GetString()!);p.Terms[0].Translation="Edited";
        Reject(()=>TextMaintenance.Undo(p),"undo protects edits made after transfer");p.Terms[0].Translation="Current";TextMaintenance.Undo(p);
        preview=Preview(new("overwrite"));p.Terms[0].Translation="New edit";
        Reject(()=>engine.Apply(p,preview.GetProperty("token").GetString()!),"apply rejects stale project preview");p.Terms[0].Translation="Current";
        preview=Preview(new("overwrite"));File.AppendAllText(path," ");
        Reject(()=>engine.Apply(p,preview.GetProperty("token").GetString()!),"apply rejects changed input dictionary");
        preview=Preview(new("overwrite"));File.AppendAllText(p.ProjectFile," ");
        Reject(()=>engine.Apply(p,preview.GetProperty("token").GetString()!),"apply rejects externally changed project file");
        Files.Save(path,new List<Term>{new(){Original="Hello",Translation="  "}});
        check(Preview(new("overwrite")).GetProperty("updated").GetInt32()==0,"whitespace-only incoming translations do not erase text");
        var warnings=new List<string>();
        var csv=StructuredText.Csv("key,en,zh_CN\nHELLO,hello,你好\nEXIT,exit,退出\n","en",warnings,"table.csv").ToList();
        check(csv.Select(t=>t.Value).SequenceEqual(new[]{"hello","exit"})&&csv.All(t=>t.Confidence=="ui"),"localization CSV extracts one source locale including lowercase UI");
        check(StructuredText.Csv("key,en,zh_CN\nHELLO,hello,你好\n","zh_CN",warnings,"x").Single().Value=="你好","CSV source locale can be selected");
        StructuredText.Csv("key,fr\nX,Bonjour\n","de",warnings,"x").ToList();check(warnings.Count==1,"missing source locale reports fallback");
        check(StructuredText.Po("msgid \"One \"\n\"apple\"\nmsgid_plural \"Many apples\"\nmsgstr[0] \"一个\"\nmsgstr[1] \"多个\"\n#~ msgid \"Obsolete\"").Select(t=>t.Value).SequenceEqual(new[]{"One apple","Many apples"}),"PO plural and multiline sources omit translations and obsolete entries");
        check(StructuredText.Dialogue("~ start\nif ready:\n\tGuide: Welcome!\n\t- Take it [if ready]\n=> END\ndo jump()\n").Select(t=>t.Value).SequenceEqual(new[]{"Welcome!","Take it"}),"dialogue excludes control flow and speaker prefixes");
        string source=Path.Combine(dir,"source");Directory.CreateDirectory(source);Files.Write(Path.Combine(source,"ui.gd"),"var a = tr(\"lowercase\")\nvar b = \"internal_name\"\nvar c = \"Hello there\"\n");
        var terms=TextExtractor.Scan(source,[],[],default,_=>{},out _,new(){Preset="ui"});check(terms.Count==1&&terms[0].Original=="lowercase","UI extraction preset");
        terms=TextExtractor.Scan(source,[],[],default,_=>{},out _,new(){Preset="broad"});check(terms.Any(t=>t.Original=="internal_name"),"broad extraction preserves identifier candidates");
        terms=TextExtractor.Scan(source,[],[],default,_=>{},out _,new(){ExcludePaths="*.gd"});check(terms.Count==0,"extraction path glob");
        terms=TextExtractor.Scan(source,[],[],default,_=>{},out _,new(){IncludePattern="^Hello",ExcludePattern="there$"});check(terms.Count==0,"extraction include and exclude regex combine");
        Reject(()=>new ExtractionRules{IncludePattern="["}.Validate(),"invalid extraction regex rejected");
        check(TextExtractor.Issues(new(){Original="Position %v",Translation="坐标"}).Count>0,"Godot vector formatting validated");
        check(TextExtractor.Issues(new(){Original="Line 1\nLine 2",Translation="一行"}).Count>0,"translation line break counts validated");
        string plain=Path.Combine(dir,"plain.pck"),encrypted=Path.Combine(dir,"protected.gmod");byte[] data=RandomNumberGenerator.GetBytes(100003);File.WriteAllBytes(plain,data);
        byte[] key=ModProtection.Encrypt(plain,encrypted);using var reader=new BinaryReader(File.OpenRead(encrypted));
        check(reader.ReadUInt32()==0x43454447u,"protected package uses Godot encrypted file magic");
        byte[] digest=reader.ReadBytes(16);ulong length=reader.ReadUInt64();byte[] iv=reader.ReadBytes(16),cipher=reader.ReadBytes((int)(reader.BaseStream.Length-reader.BaseStream.Position));
        using var aes=Aes.Create();aes.Key=key;byte[] decoded=aes.DecryptCfb(cipher,iv,PaddingMode.None,128);
        check(length==(ulong)data.Length&&decoded.Take(data.Length).SequenceEqual(data)&&digest.SequenceEqual(MD5.HashData(data)),"protected package exact AES CFB128 roundtrip and integrity");
        reader.Dispose();byte[] first=File.ReadAllBytes(encrypted);ModProtection.Encrypt(plain,encrypted);check(!first.SequenceEqual(File.ReadAllBytes(encrypted)),"protected builds randomize key and IV");
        check(StructuredText.Csv("key,English,Portuguese,Russian,Spanish\nA,hello,ola,privet,hola\n","en",[], "table.csv").Single().Value=="hello","CSV language names map to locale codes");
        Files.Write(path,"[{\"key\":4294967295,\"original\":\"Legacy\",\"translation\":\"旧格式\"}]");
        check(TextExchange.Read(path).Single().Key=="4294967295","legacy numeric JSON keys import without losing precision");
        string externalCsv=Path.Combine(dir,"external.csv");Files.Write(externalCsv,"key,source,translation\n42,Welcome,欢迎\n");
        check(TextExchange.Read(externalCsv).Single().Original=="Welcome","external CSV source column alias");
    }
}
