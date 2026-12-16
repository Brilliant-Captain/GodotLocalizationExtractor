using System.Text.Json;
using GodotLocalization.Ai;

namespace GodotLocalization;

public static class CommandLine
{
    static readonly string[] DesktopOptions=["--assets","--cache-root","--dev","--smoke","--inspect","--request","--ai-request","--bundle-check"];
    public static bool Handles(string[] args)=>args.Length>0&&!DesktopOptions.Contains(args[0]);
    public static async Task<int> Run(string[] args,Func<string?,string> resolveAssets,TextWriter? output=null,TextWriter? errors=null,TextReader? input=null)
    {
        output??=Console.Out;errors??=Console.Error;input??=Console.In;
        using var cancel=new CancellationTokenSource();
        ConsoleCancelEventHandler handler=(_,e)=>{e.Cancel=true;cancel.Cancel();};
        Console.CancelKeyPress+=handler;
        try
        {
            if(args.Length==0||args.Any(a=>a is "--help" or "-h")||args[0]=="help"){await output.WriteLineAsync(Help);return 0;}
            if(args[0] is "--version" or "version"){await output.WriteLineAsync(typeof(Workbench).Assembly.GetName().Version!.ToString(3));return 0;}
            string command=args[0],sub="";int start=1;
            if(command=="ai"){if(args.Length<2)throw new ArgumentException("Choose an AI command. / 请选择 AI 命令。");sub=args[1];start=2;}
            var options=new Dictionary<string,string>(StringComparer.Ordinal);
            for(int i=start;i<args.Length;i++)
            {
                string name=args[i];if(!name.StartsWith("--",StringComparison.Ordinal)||name.Length<3)throw new ArgumentException("Unexpected argument: "+name);
                if(options.ContainsKey(name))throw new ArgumentException("Duplicate option: "+name);
                if(name is "--resume" or "--full-json" or "--draft" or "--clear-empty")options[name]="true";
                else {if(i+1>=args.Length||args[i+1].StartsWith("--",StringComparison.Ordinal))throw new ArgumentException("Missing value: "+name);options[name]=args[++i];}
            }
            string allowed=command switch
            {
                "inspect"=>"source key-exe key", "create"=>"source workspace name key-exe key",
                "extract" or "status" or "validate" or "scan-images" or "scan-audio"=>"project",
                "import"=>"project input", "import-all"=>"project input encoding delimiter clear-empty", "export"=>"project output",
                "configure"=>"project font font-size target-locale source-locale game-exe output mod-id mod-protection",
                "build"=>"project output", "font"=>"project font", "request"=>"file", "ai-request"=>"file",
                "ai"=>sub switch {"create"=>"input workspace background rules", "status" or "accept"=>"project", "run"=>"project limit scope resume", "export"=>"project draft", "request"=>"file",_=>throw new ArgumentException("Unknown AI command: "+sub)},
                _=>throw new ArgumentException("Unknown command: "+command)
            };
            var valid=(allowed+" assets cache-root full-json").Split(' ').Select(v=>"--"+v).ToHashSet();
            foreach(string name in options.Keys)if(!valid.Contains(name))throw new ArgumentException("Unknown option for "+command+": "+name);
            string Get(string name,string fallback="")=>options.GetValueOrDefault("--"+name,fallback);
            string Required(string name)=>Get(name) is {Length:>0} value?value:throw new ArgumentException("Required option: --"+name);
            void Print(object? result)
            {
                if(result is Project p&&!options.ContainsKey("--full-json"))result=new{project=p.ProjectFile,p.Name,p.EngineVersion,p.ResourceCount,p.ScannedFiles,audio=p.Audio.Count,audioReplacements=p.Audio.Count(i=>i.HasReplacement&&i.Enabled),active=p.Terms.Count(t=>!t.Obsolete),translated=p.Terms.Count(t=>!t.Obsolete&&t.Translation.Length>0),p.Warnings};
                output.WriteLine(JsonSerializer.Serialize(result,Files.Json));
            }
            JsonElement Element(object value)=>JsonSerializer.SerializeToElement(value,Files.Json);
            string ProjectPath(){string path=Path.GetFullPath(Required("project"));return Directory.Exists(path)?Path.Combine(path,"project.gloc.json"):path;}
            async Task<string> RequestText(){string file=Required("file");return file=="-"?await input.ReadToEndAsync(cancel.Token):await File.ReadAllTextAsync(file,cancel.Token);}
            if(command=="ai-request"||command=="ai"&&sub=="request")
            {
                using var document=JsonDocument.Parse(await RequestText());
                var request=document.RootElement;var project=AiProject.Load(AiActions.S(request,"project"));
                Print(AiActions.Apply(project,request));return 0;
            }
            if(command=="ai")
            {
                if(sub=="create")
                {
                    string context=Get("background"),rules=Get("rules");
                    var created=AiProject.Create(Required("workspace"),Required("input"),context.Length>0?AiActions.ReadContext(context):"",rules.Length>0?AiActions.ReadContext(rules):"");
                    var settings=AiAppSettings.Load(AiAppSettings.DefaultPath);settings.Bind(created,true);created.Save();Print(new{project=created.Directory,rows=created.Rows.Count});return 0;
                }
                var project=AiProject.Load(Required("project"));
                if(sub=="run")
                {
                    string scope=Get("scope","pending");if(scope is not ("pending" or "failed"))throw new ArgumentException("--scope expects pending or failed.");
                    if(!int.TryParse(Get("limit","0"),out int limit)||limit<0)throw new ArgumentException("--limit must be a nonnegative integer.");
                    using var runner=new AiRunner(project);await runner.Run(limit,scope,options.ContainsKey("--resume"),cancel.Token);
                }
                else if(sub is "accept" or "export"){Print(AiActions.Apply(project,Element(new{op=sub,draft=options.ContainsKey("--draft")})));return 0;}
                Print(new{project=project.Directory,project.Name,total=project.Rows.Count,project.RunState,counts=project.Rows.GroupBy(r=>r.Status).ToDictionary(g=>g.Key,g=>g.Count()),usage=AiUsage.Summarize(project.Logs)});return 0;
            }
            // Validate required arguments before unpacking components or creating an engine.
            if(command is "inspect" or "create")Required("source");
            if(command=="create")Required("workspace");
            if(command is "import" or "import-all")Required("input");
            if(command is "export")Required("output");
            if(command=="request")Required("file");
            string? projectFile=command is not ("inspect" or "create" or "request")?ProjectPath():null;
            string assets=Get("assets");if(assets.Length==0)assets=resolveAssets(Get("cache-root") is {Length:>0} cache?cache:null);else assets=Path.GetFullPath(assets);
            var engine=new Workbench(assets){Log=s=>errors.WriteLine(s)};
            if(projectFile!=null)await engine.Dispatch("open",Element(new{path=projectFile}),cancel.Token);
            if(command=="request")
            {
                using var document=JsonDocument.Parse(await RequestText());
                var root=document.RootElement;var actions=root.ValueKind==JsonValueKind.Array?root.EnumerateArray().ToArray():[root];
                var results=new List<object?>();
                foreach(var action in actions)results.Add(await engine.Dispatch(action.GetProperty("method").GetString()!,action.TryGetProperty("args",out var a)?a:Element(new{}),cancel.Token));
                Print(results);return 0;
            }
            var data=new Dictionary<string,object?>();
            var mapping=new Dictionary<string,string>{{"source","source"},{"workspace","workspace"},{"name","name"},{"key-exe","keyExe"},{"key","key"},{"target-locale","targetLocale"},{"source-locale","sourceLocale"},{"game-exe","gameExe"},{"mod-id","modId"},{"mod-protection","modProtection"},{"font","font"},{"output","output"}};
            foreach(var entry in mapping)if(options.TryGetValue("--"+entry.Key,out var value))data[entry.Value]=value;
            if(options.TryGetValue("--font-size",out var size)){if(!int.TryParse(size,out int number)||number<0||number>128)throw new ArgumentException("--font-size expects 0–128.");data["fontSize"]=number;}
            if(command is "import" or "import-all")data["path"]=Required("input");
            if(command=="import-all"){data["encoding"]=Get("encoding","auto");data["delimiter"]=Get("delimiter","auto");data["clearEmpty"]=options.ContainsKey("--clear-empty");}
            if(command=="export")data["path"]=Required("output");
            if(command=="font"&&Get("font").Length>0)data["path"]=Get("font");
            if(command=="build"&&Get("output").Length>0)await engine.Dispatch("configure",Element(new{output=Get("output")}),cancel.Token);
            Print(await engine.Dispatch(command,Element(data),cancel.Token));return 0;
        }
        catch(OperationCanceledException){await errors.WriteLineAsync("Cancelled / 已取消");return 130;}
        catch(ArgumentException e){await errors.WriteLineAsync(e.Message+"\nUse --help / 使用 --help 查看帮助。");return 2;}
        catch(Exception e){await errors.WriteLineAsync(e.Message);return 1;}
        finally{Console.CancelKeyPress-=handler;}
    }
    public const string Help="""
    GodotLocalizationExtractor — Godot本地化提取器
    One EXE for GUI and CLI / 图形界面与命令行共用一个 EXE
    No arguments: open the desktop UI / 无参数：打开图形界面

    inspect    --source PATH                       识别资源 / Inspect resources
    create     --source PATH --workspace DIR        新建工程 / Create a workspace
               [--name NAME] [--key-exe EXE] [--key HEX]
    extract    --project PATH                      提取词条 / Extract text
    status     --project PATH                      工程状态 / Project status
    import     --project PATH --input JSON_OR_CSV   导入译文 / Import translations
    import-all --project PATH --input JSON_OR_CSV  整表译文导入 / Import all translations
               [--encoding auto|utf-8|utf-16le|utf-16be|gb18030|windows-1252]
               [--delimiter auto|comma|semicolon|tab] [--clear-empty]
    export     --project PATH --output JSON_OR_CSV  导出词表 / Export dictionary
    configure  --project PATH [--font PATH] [--font-size 0..128]
               [--target-locale zh_CN] [--source-locale auto]
               [--game-exe PATH] [--output DIR] [--mod-id NAME]
               [--mod-protection none|loader-aes]
    font       --project PATH [--font PATH]         字体覆盖 / Font coverage
    scan-images --project PATH                     图片清单 / Image inventory
    scan-audio --project PATH                      音频清单 / Audio inventory
    validate   --project PATH                      检查工程 / Check a project
    build      --project PATH [--output DIR]        生成补丁 / Build a patch
    request    --file FILE_OR_DASH                  JSON 请求 / JSON actions (stdin: -)
    ai create  --input JSON_OR_CSV --workspace DIR [--background TXT] [--rules TXT]
    ai status  --project DIR                        AI 状态与用量 / AI status & usage
    ai run     --project DIR [--limit N] [--scope pending|failed] [--resume]
    ai accept  --project DIR                        采用候选 / Accept candidates
    ai export  --project DIR [--draft]              导出译文 / Export translations
    ai request --file FILE_OR_DASH                  AI JSON 操作 / AI JSON action

    Options / 选项: --assets DIR, --cache-root DIR, --full-json, --help, --version
    Paths containing spaces must be quoted / 含空格的路径请加引号。
    Project PATH: project.gloc.json or its folder / 工程文件或所在文件夹。
    stdout: JSON results; stderr: progress and errors / 标准输出为 JSON，进度与错误写入标准错误。
    Exit codes / 退出码: 0 success, 1 operation error, 2 arguments, 130 cancelled.
    """;
}
