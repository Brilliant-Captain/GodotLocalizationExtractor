using GodotLocalization;
using GodotLocalization.Ai;
using System.Text.Json;

static class CommandLineTests
{
    public static void Run(string root,Action<bool,string> check)
    {
        var output=new StringWriter();var errors=new StringWriter();int assetCalls=0;
        string Assets(string? _){assetCalls++;return AppContext.BaseDirectory;}
        int Call(params string[] args){output.GetStringBuilder().Clear();errors.GetStringBuilder().Clear();return CommandLine.Run(args,Assets,output,errors).GetAwaiter().GetResult();}
        check(Call("--help")==0&&output.ToString().Contains("ai run")&&assetCalls==0,"CLI help avoids resource initialization");
        check(Call("--version")==0&&output.ToString().Trim()==typeof(Workbench).Assembly.GetName().Version!.ToString(3)&&assetCalls==0,"CLI version uses assembly version");
        check(Call("unknown")==2&&assetCalls==0,"unknown CLI command fails before IO");
        check(Call("create","--source","missing")==2&&assetCalls==0,"missing required options fail before IO");
        check(Call("inspect","--source","a","--source","b")==2,"CLI rejects duplicate options");
        check(Call("inspect","--source")==2,"CLI rejects missing values");
        check(Call("inspect","--source","a","--surprise","b")==2,"CLI rejects unknown options");
        string source=Path.Combine(root,"CLI 源目录"),workspace=Path.Combine(root,"CLI 工作区");Directory.CreateDirectory(source);
        Files.Write(Path.Combine(source,"project.godot"),"config_version=5\n[application]\nconfig/name=\"Example\"\n");
        Files.Write(Path.Combine(source,"menu.tscn"),"[gd_scene format=3]\n[node name=\"Menu\" type=\"Label\"]\ntext = \"Hello {name}\"\n");
        check(Call("inspect","--source",source)==0&&JsonDocument.Parse(output.ToString()).RootElement.GetProperty("kind").GetString()=="project","CLI inspects Unicode paths");
        check(Call("create","--source",source,"--workspace",workspace)==0&&File.Exists(Path.Combine(workspace,"project.gloc.json")),"CLI creates workspace");
        check(Call("extract","--project",workspace)==0&&JsonDocument.Parse(output.ToString()).RootElement.GetProperty("active").GetInt32()>0,"CLI extracts through shared engine");
        string dictionary=Path.Combine(root,"CLI 词表.csv");
        check(Call("export","--project",workspace,"--output",dictionary)==0&&File.Exists(dictionary),"CLI exports CSV");
        var terms=TextExchange.Read(dictionary);terms[0].Translation="你好 {name}";TextExchange.Write(dictionary,terms);
        check(Call("import","--project",workspace,"--input",dictionary)==0&&JsonDocument.Parse(output.ToString()).RootElement.GetProperty("translated").GetInt32()==1,"CLI imports translations");
        check(Call("configure","--project",workspace,"--target-locale","ja")==0,"CLI configures language");
        check(Call("configure","--project",workspace,"--font-size","129")==2,"CLI bounds numeric arguments");
        check(Call("status","--project",Path.Combine(workspace,"project.gloc.json"))==0,"CLI accepts project file paths");
        var logs=Enumerable.Range(0,150).Select(i=>new AiLog{InputTokens=100,OutputTokens=20,CachedInputTokens=50,ReasoningTokens=10,Cost=0.1m,Estimated=i==0}).ToList();
        var usage=AiUsage.Summarize(logs);check(usage.TotalTokens==18000&&usage.TotalCost==15&&usage.Requests==150&&usage.EstimatedRequests==1,"usage aggregates full history without double-counting");
        check(AiUsage.Summarize([]).TotalTokens==0&&AiUsage.Summarize([]).TotalCost==0,"empty usage is zero");
        string context=Path.Combine(root,"提示词.md");Files.Write(context,"Context");
        foreach(string field in new[]{"background","rules","prompt","reviewPrompt","terms"})check(PathDrops.Resolve(context,"ai."+field).Path==context,"AI text drop "+field);
        foreach(string field in new[]{"input","sourceUpdate","reuse"})check(PathDrops.Resolve(dictionary,"ai."+field).Path==dictionary,"AI dictionary drop "+field);
        check(PathDrops.Resolve(context,"ai.project").Path==root,"AI folder picker accepts containing folder");
        check(PathDrops.Resolve(dictionary,"migration").Target=="migration","migration drop retains preview workflow");
        check(PathDrops.Resolve(dictionary,"image-output").Path==root,"image export drop resolves folder");
        string aiFolder=Path.Combine(root,"AI 项目");
        check(Call("ai","create","--input",dictionary,"--workspace",aiFolder)==0,"CLI creates AI project");
        check(PathDrops.Resolve(Path.Combine(aiFolder,"project.db"),"ai.open").Path==aiFolder,"AI database drop resolves project");
        check(Call("ai","status","--project",aiFolder)==0&&JsonDocument.Parse(output.ToString()).RootElement.GetProperty("usage").GetProperty("totalTokens").GetInt64()==0,"AI CLI reports usage offline");
        check(Call("ai","run","--project",aiFolder,"--scope","bad")==2,"AI CLI validates scope before networking");
        check(Call("ai","run","--project",aiFolder,"--limit","-1")==2,"AI CLI validates limit before networking");
    }
}
