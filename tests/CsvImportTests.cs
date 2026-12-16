using GodotLocalization;
using System.Text;
using System.Text.Json;

static class CsvImportTests
{
    public static void Run(string root,Action<bool,string> check)
    {
        var dir=Path.Combine(root,"csv-import");Directory.CreateDirectory(dir);var path=Path.Combine(dir,"edited.csv");
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        void Reject(Action action,string name){try{action();check(false,name);}catch(InvalidDataException){check(true,name);}}
        string source="  Start, \"now\"\r\n{name} [b]Title[/b]  ",target="  开始，\"现在\"\r\n{name} [b]标题[/b]  ";
        TextExchange.Write(path,[new(){Original=source,Translation=target,Key="001"}]);
        var raw=File.ReadAllBytes(path);check(raw.AsSpan().StartsWith(new byte[]{0xEF,0xBB,0xBF})&&raw.Count(b=>b==0xEF)>=1,"export explicitly writes UTF-8 BOM");
        var exported=TextExchange.ReadDocument(path);check(exported.Terms.Single().Original==source&&exported.Terms.Single().Translation==target,"export preserves quoted multiline source and translation");
        string text="原文;翻译\r\n\""+source.Replace("\"","\"\"")+"\";\""+target.Replace("\"","\"\"")+"\"\r\n";
        foreach(var encoding in new Encoding[]{new UTF8Encoding(false,true),new UTF8Encoding(true,true),new UnicodeEncoding(false,true,true),new UnicodeEncoding(true,true,true),new UnicodeEncoding(false,false,true),Encoding.GetEncoding(54936)}){
            File.WriteAllText(path,text,encoding);var parsed=TextExchange.ReadDocument(path);
            check(parsed.Terms.Single().Original==source&&parsed.Terms.Single().Translation==target&&parsed.Delimiter=="semicolon","spreadsheet semicolon import "+encoding.WebName+" BOM "+encoding.GetPreamble().Length);
        }
        File.WriteAllText(path,"original\ttranslation\r\nHello\t你好\r\n",Encoding.Unicode);check(TextExchange.Read(path).Single().Translation=="你好","UTF-16 tab-delimited spreadsheet CSV");
        File.WriteAllText(path,"sep=;\r\nsource;target\r\nHello;你好\r\n",new UTF8Encoding(true));check(TextExchange.Read(path).Single().Translation=="你好","spreadsheet separator preamble");
        File.WriteAllText(path,"original,translation\r\n \"Hello\" , \"你好\" \r\n",new UTF8Encoding(false));check(TextExchange.Read(path).Single().Original=="Hello","padding outside quoted fields is accepted");
        File.WriteAllText(path,"original,translation\r\nHello,Café\r\n",Encoding.GetEncoding(1252));check(TextExchange.Read(path,encoding:"windows-1252").Single().Translation=="Café","explicit Western ANSI decoding");
        File.WriteAllText(path,"original,translation\nHello,你好\n",new UTF8Encoding(true));Reject(()=>TextExchange.Read(path,encoding:"gb18030"),"BOM mismatch does not silently corrupt source");
        File.WriteAllText(path,"original,translation\n\"A\nB\",ok\nHello,\"broken\"quote\n");
        try{TextExchange.Read(path);check(false,"malformed CSV reports physical location");}catch(InvalidDataException e){check(e.Message.Contains("line 4, column 15"),"malformed CSV reports physical location");}
        foreach(string invalid in new[]{"original,translation\n\"unclosed,b","original,translation\n\"a\"bad,b","original,translation\na,b,c"}){Files.Write(path,invalid);Reject(()=>TextExchange.Read(path),"malformed CSV stays rejected");}
        Files.Write(path,"key,original,translation,context,confidence,sources,obsolete\r\n1,Simple,Translated,ui.csv:2,data,[\"ui.csv:2\"],FALSE\r\n");
        var rawJson=TextExchange.Read(path).Single();check(rawJson.Sources.SequenceEqual(new[]{"ui.csv:2"})&&rawJson.Translation=="Translated","spreadsheet unquoted JSON metadata retains internal quotes");
        Files.Write(path,"original,translation\nHe said \"hello\",他说\"你好\"\n");var literal=TextExchange.Read(path).Single();check(literal.Original=="He said \"hello\""&&literal.Translation=="他说\"你好\"","literal quotes in unquoted source and translation are preserved");
        Files.Write(path,"original,translation,sources\nHello,World,[\"a\",\"b\"]\n");Reject(()=>TextExchange.Read(path),"unquoted JSON commas cannot silently shift columns");
        Files.Write(path,"original,translation,sources\nHello,World,[\"missing bracket\"\n");Reject(()=>TextExchange.Read(path),"malformed sources JSON remains rejected");
        Files.Write(path,"original,translation\n\"Hello, friend\",\"你好，朋友\"\n");check(TextExchange.Read(path).Single().Original=="Hello, friend","wrapped fields retain delimiters after quote compatibility change");
        var project=new Project{Workspace=Path.Combine(dir,"project"),Terms=Enumerable.Range(0,140).Select(i=>new Term{Key=i.ToString(),Original="Line "+i,Translation="Old "+i,Context="menu:"+i,Sources=["scene"]}).ToList()};project.Terms[139].Obsolete=true;project.Save();
        string before=Files.Hash(project.ProjectFile);var input=new List<Term>{new(){Original="Line 0",Translation="新译文"},new(){Original="Line 120",Translation="跨页译文",Context="ignored"},new(){Original="Line 1",Translation=""},new(){Original="New source",Translation="新增"},new(){Original="Line 139",Translation="过期"}};
        TextExchange.Write(path,input);
        var result=JsonSerializer.SerializeToElement(TranslationImport.Apply(project,path),Files.Json);var report=result.GetProperty("report");
        check(report.GetProperty("updated").GetInt32()==2&&report.GetProperty("emptySkipped").GetInt32()==1&&report.GetProperty("unmatched").GetInt32()==1&&report.GetProperty("obsoleteSkipped").GetInt32()==1,"whole import reports changes and skips");
        check(project.Terms.Count==140&&project.Terms[120].Translation=="跨页译文"&&project.Terms[120].Context=="menu:120"&&project.Terms[120].Sources.SequenceEqual(new[]{"scene"})&&project.Terms[1].Translation=="Old 1","whole import spans all pages while preserving metadata and empty cells");
        check(File.Exists(Files.Under(project.Workspace,project.LastTextOperation!.Backup)),"whole import saves undo backup");
        TextMaintenance.Undo(project);check(Files.Hash(project.ProjectFile)==before,"whole import can be undone exactly");
        TranslationImport.Apply(project,path,true);check(project.Terms[1].Translation=="","explicit clear-empty clears translated text");TextMaintenance.Undo(project);before=Files.Hash(project.ProjectFile);
        input.Add(new(){Original="Line 0",Translation="冲突"});TextExchange.Write(path,input);Reject(()=>TranslationImport.Apply(project,path),"conflicting duplicate import is atomic");check(Files.Hash(project.ProjectFile)==before&&project.Terms[0].Translation=="Old 0","failed import leaves disk and memory intact");
        TextExchange.Write(path,[new(){Original="Line 0",Translation=""},new(){Original="Line 0",Translation="new"}]);Reject(()=>TranslationImport.Apply(project,path,true),"clear-empty rejects conflicting blank and nonblank duplicates");
        var engine=new Workbench("");JsonElement Args(object o)=>JsonSerializer.SerializeToElement(o,Files.Json);engine.Dispatch("open",Args(new{path=project.ProjectFile})).GetAwaiter().GetResult();
        File.WriteAllText(path,"original;translation\nLine 130;整表导入\n",Encoding.GetEncoding(54936));
        var rpc=JsonSerializer.SerializeToElement(engine.Dispatch("import-all",Args(new{path})).GetAwaiter().GetResult(),Files.Json);
        check(rpc.GetProperty("report").GetProperty("encoding").GetString()=="gb18030"&&engine.Required().Terms[130].Translation=="整表导入","RPC imports Chinese ANSI across whole project");
        var stdout=new StringWriter();var stderr=new StringWriter();
        int exit=CommandLine.Run(["import-all","--project",project.Workspace,"--input",path,"--encoding","gb18030","--delimiter","semicolon"],_=>"",stdout,stderr).GetAwaiter().GetResult();check(exit==0&&JsonDocument.Parse(stdout.ToString()).RootElement.GetProperty("report").GetProperty("unchanged").GetInt32()==1,"CLI full import shares codec and reports no-op");
    }
}
