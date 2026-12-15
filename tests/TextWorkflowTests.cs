using GodotLocalization;
using System.Text;
using System.Text.Json;

internal static class TextWorkflowTests
{
    public static void Run(string root,Action<bool,string> check)
    {
        void Reject(Action action,string name){bool rejected=false;try{action();}catch(InvalidDataException){rejected=true;}check(rejected,name);}
        string dir=Path.Combine(root,"text-workflow");Directory.CreateDirectory(dir);string csv=Path.Combine(dir,"terms.csv");
        var terms=new List<Term>{new(){Original="  First, \"quoted\"\r\nSecond\r  ",Translation="  第一行,\"引号\"\r\n第二行\r  ",Key="00123",Context="ui.tscn:3",Confidence="ui",Sources=["ui.tscn:3","script.gd:2"]},new(){Original="=literal + formula",Translation="@literal",Key="02",Obsolete=true},new(){Key="3",Original="Last\r",Translation=""}};
        TextExchange.Write(csv,terms);var decoded=TextExchange.Read(csv);
        check(File.ReadAllBytes(csv).Take(3).SequenceEqual(new byte[]{239,187,191}),"CSV UTF-8 BOM for spreadsheet interoperability");
        check(JsonSerializer.Serialize(terms,Files.Json)==JsonSerializer.Serialize(decoded,Files.Json),"CSV exact multiline/quotes/CR/whitespace/metadata roundtrip");
        check(decoded[1].Original=="=literal + formula"&&decoded[1].Translation=="@literal","CSV preserves literal formula-like source text");
        check(PathDrops.Resolve(csv).Target=="dictionary","CSV automatic drop");
        Files.Write(csv,"译文,原文,键\n你好,Hello,0001\n");check(TextExchange.Read(csv).Single().Key=="0001","CSV reordered Chinese column aliases and leading zero keys");
        Files.Write(csv,"original,translation\nHello,\nHello,你好\n");check(TextExchange.Read(csv).Single().Translation=="你好","CSV duplicate blank and filled translation merge");
        Files.Write(csv,"original,translation\nHello,你好\nHello,您好\n");Reject(()=>TextExchange.Read(csv),"CSV conflicting duplicates rejected");
        foreach(var bad in new[]{"original,translation\n\"unterminated,x","original,translation\na,b,c","original,original,translation\na,b,c","key,value\na,b","original,translation\na\"b,c","original,translation\n\"a\"b,c"}){Files.Write(csv,bad);Reject(()=>TextExchange.Read(csv),"CSV malformed input rejected");}
        Files.Write(csv,"original,translation\n,Translation");Reject(()=>TextExchange.Read(csv),"CSV nonempty translation without source rejected");
        File.WriteAllBytes(csv,[0xFF,0xFE,0xFD]);Reject(()=>TextExchange.Read(csv),"CSV invalid UTF-8 rejected with a useful message");
        string legacy=Path.Combine(dir,"legacy.json");Files.Write(legacy,"[{\"original\":\"Legacy\",\"translation\":\"Text\",\"key\":null,\"context\":null,\"sources\":[null]}]");var normalized=TextExchange.Read(legacy);check(normalized[0].Context==""&&normalized[0].Sources.Count==0&&normalized[0].Key.Length>0,"legacy JSON null metadata normalized");
        var project=new Project{Workspace=dir,Terms=[new(){Original="Existing",Translation="Keep"}]};project.Save();byte[] before=File.ReadAllBytes(project.ProjectFile);var workbench=new Workbench(root);
        workbench.Dispatch("open",JsonSerializer.SerializeToElement(new{path=project.ProjectFile})).GetAwaiter().GetResult();
        Files.Write(csv,"original,translation\nExisting,New\nConflict,A\nConflict,B");
        Reject(()=>workbench.Dispatch("import",JsonSerializer.SerializeToElement(new{path=csv})).GetAwaiter().GetResult(),"CSV import validates every row before mutation");
        check(before.SequenceEqual(File.ReadAllBytes(project.ProjectFile))&&workbench.Required().Terms[0].Translation=="Keep","failed CSV import preserves disk and memory");
        Files.Write(csv,"original,translation\nExisting,Updated\nAdded,New");workbench.Dispatch("import",JsonSerializer.SerializeToElement(new{path=csv})).GetAwaiter().GetResult();
        check(workbench.Required().Terms.Count==2&&workbench.Required().Terms[0].Translation=="Updated","CSV import updates existing and adds new source");
        var list=new List<Term>{new(){Key="B",Original="Hello {name}",Translation="你好",Confidence="ui",Sources=["ui.tscn:3"]},new(){Key="A",Original="hello world",Context="data.json:2",Confidence="data"},new(){Original="Old",Translation="旧",Obsolete=true}};
        check(TextQueries.Apply(list,new()).SequenceEqual(new[]{0,1}),"default query preserves active extraction order");
        check(TextQueries.Apply(list,new(){Status="obsolete"}).SequenceEqual(new[]{2}),"query obsolete terms");
        check(TextQueries.Apply(list,new(){Search="Hello",CaseSensitive=true}).SequenceEqual(new[]{0}),"case-sensitive search");
        check(TextQueries.Apply(list,new(){Search="你好",Field="translation"}).SequenceEqual(new[]{0}),"translation field search");
        check(TextQueries.Apply(list,new(){Search="^hello",Regex=true,Invert=true,CaseSensitive=true}).SequenceEqual(new[]{0}),"regex and inverse matching");
        check(TextQueries.Apply(list,new(){Extension=".json",Confidence="data"}).SequenceEqual(new[]{1}),"source extension and confidence filter");
        check(TextQueries.Apply(list,new(){Status="issues"}).SequenceEqual(new[]{0}),"translation issues filter");
        check(TextQueries.Apply(list,new(){Sort="key"}).SequenceEqual(new[]{1,0}),"stable key ordering");
        check(TextQueries.Apply(list,new(){MinLength=13}).SequenceEqual(Array.Empty<int>()),"source length filter");
        Reject(()=>TextQueries.Apply(list,new(){Regex=true,Search="["}),"invalid regex rejected");
        Reject(()=>TextQueries.Apply([new(){Original=new string('a',20000)+"!"}],new(){Regex=true,Search="^(a+)+$"}),"expensive regex times out");
        workbench.Dispatch("export",JsonSerializer.SerializeToElement(new{path=csv,query=new{search="Added",field="original"}})).GetAwaiter().GetResult();
        check(TextExchange.Read(csv).Single().Original=="Added","export uses exactly the same query as the UI");
        string ttf=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts),"arial.ttf");
        if(File.Exists(ttf)){var data=JsonSerializer.SerializeToElement(FontPreview.Read(ttf),Files.Json);check(Convert.FromBase64String(data.GetProperty("data").GetString()!).SequenceEqual(File.ReadAllBytes(ttf)),"actual TTF bytes supplied to browser");}
    }
}
