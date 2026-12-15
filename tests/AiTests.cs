using GodotLocalization;
using GodotLocalization.Ai;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

internal static class AiTests
{
    public static void Run(string root,Action<bool,string> check)=>RunAsync(root,check).GetAwaiter().GetResult();
    static async Task RunAsync(string root,Action<bool,string> check)
    {
        string dir=Path.Combine(root,"ai");Directory.CreateDirectory(dir);
        void Reject(Action action,string label){bool rejected=false;try{action();}catch(Exception e)when(e is IOException or FormatException){rejected=true;}check(rejected,label);}
        var original="Hello [color=red][b]{name}[/b][/color] %v %*.*f\nHP 10";
        var protectedText=AiQuality.Protect(original);
        check(!protectedText.Text.Contains("[b]")&&!protectedText.Text.Contains("%v")&&AiQuality.Restore(protectedText.Text,protectedText)==original,"AI protects Godot BBCode, vector and width placeholders");
        Reject(()=>AiQuality.Restore(protectedText.Text.Replace(protectedText.Prefix+"0⟧",""),protectedText),"AI rejects missing protected markers");
        var row=new AiRow{Entry=new(0,"","key","[b]Hello[/b]","[b]Hello[/b]")};
        check(AiQuality.Check("[b]Hello[/b]","[/b]你好[b]",[],row,"zh-CN").Contains("Tag sequence differs"),"AI validates BBCode nesting order");
        check(AiQuality.RestoreEdges("  Hello\t","你好")=="  你好\t","AI restores source edge spacing after translation");
        check(AiQuality.Check(" Hello ","你好",[],row,"zh-CN").Contains("Edge spaces differ"),"AI manual edits validate edge spaces");
        var extra=JsonSerializer.SerializeToElement(new{offset=123});
        var godot=new Project{Workspace=dir,Name="AI fixture",Terms=[
            new(){Key="original-key",Original=original,Context="scene.tscn:5",Sources=["scene.tscn:5"],Extra=new(){{"location",extra}}},
            new(){Key="keep",Original="Existing",Translation="已有译文"},
            new(){Key="old",Original="Obsolete",Obsolete=true}
        ]};godot.Save();
        var task=GodotAiAdapter.Create(godot,godot.Terms);
        check(task.Rows.Count==2&&task.Rows[1].Locked&&task.Rows[1].Translation=="已有译文","AI snapshot excludes obsolete rows and locks existing translations");
        check(task.Rows[0].SourceContext.Contains("scene.tscn:5"),"AI requests retain Godot resource context");
        await using var mock=new Mock();
        void Configure(AiProject p){p.Provider.BaseUrl=mock.Url;p.Provider.Model="mock-model";p.Provider.BatchSize=3;p.Provider.ParameterMode="manual";p.Provider.OutputMode="json_schema";p.Provider.RequestsPerMinute=600;p.Provider.Retries=1;}
        Configure(task);
        string key="fixture-secret-"+Guid.NewGuid().ToString("N");
        try
        {
            AiCredentials.Set(task.Provider,key);
            check(AiCredentials.Get(task.Provider)==key&&!JsonSerializer.Serialize(task,AiProject.Json).Contains(key),"AI key is stored outside task data");
            mock.RateLimitOnce=true;task.Review=true;
            using(var runner=new AiRunner(task)){check((await runner.Models(default)).Contains("mock-model"),"AI model listing uses compatible endpoint");await runner.Run(0,"pending",false,default);}
            check(task.RunState=="complete"&&task.Rows[0].Status=="candidate"&&task.Rows[0].Candidate.Contains("[b]{name}[/b]")&&task.Rows[0].Candidate.Contains("%v"),"AI translate and review restore exact Godot markers");
            check(task.Logs.Any(l=>l.Action=="review")&&task.Logs.Any(l=>l.Detail=="HTTP 429")&&mock.Authorization=="Bearer "+key,"AI review, rate-limit retry and bearer authentication");
            check(task.Logs.Where(l=>l.Status=="ok").All(l=>l.CachedInputTokens==20&&l.ReasoningTokens==5)&&mock.Structured,"AI structured output and token usage accounting");
            check(!Directory.GetFiles(Path.Combine(task.Directory,"requests")).Any(f=>File.ReadAllText(f).Contains(key)),"AI request records exclude the API key");
            Reject(()=>AiExport.Run(task),"AI final export requires adoption");
            string draft=AiExport.Run(task,true);check(File.Exists(Path.Combine(draft,"ai-review.json")),"AI draft preserves review candidates separately");
            AiActions.Apply(task,JsonSerializer.SerializeToElement(new{op="accept"}));
            check(task.Rows[0].Status=="accepted","AI validated candidates can be adopted");
            check(GodotAiAdapter.Apply(godot,task)==1&&godot.Terms[0].Key=="original-key"&&godot.Terms[0].Extra!["location"].GetProperty("offset").GetInt32()==123,"AI application preserves Godot keys and custom metadata");
            check(godot.LastTextOperation!=null&&File.Exists(Files.Under(dir,godot.LastTextOperation.Backup)),"AI application creates a reversible dictionary backup");
            string exported=AiExport.Run(task);
            var output=TextExchange.Read(Path.Combine(exported,"translations.json"));
            check(output[0].Translation==godot.Terms[0].Translation&&output[0].Context=="scene.tscn:5","AI JSON export roundtrip retains source metadata");
            check(TextExchange.Read(Path.Combine(exported,"translations.csv")).Count==2,"AI CSV export roundtrip");
            TextMaintenance.Undo(godot);check(godot.Terms[0].Translation=="","AI application uses existing undo");
            Reject(()=>GodotAiAdapter.Apply(godot,task),"AI refuses stale workbench after later edits or undo");
        }
        finally{AiCredentials.Delete(task.Provider);}
        int sequence=0;
        AiProject New(params string[] sources)
        {
            string folder=Path.Combine(dir,"task-"+(++sequence));Directory.CreateDirectory(folder);
            string input=Path.Combine(folder,"source.json");TextExchange.Write(input,sources.Select(s=>new Term{Original=s}));
            var p=AiProject.Create(folder,input);Configure(p);return p;
        }
        var paused=New("Hello one","Hello two","Hello three");paused.Provider.BatchSize=1;
        using(var cancel=new CancellationTokenSource())
        using(var runner=new AiRunner(paused,()=>{if(paused.Rows.Any(r=>r.Status=="candidate")&&paused.Queue.Count>0)cancel.Cancel();}))
            await runner.Run(0,"pending",false,cancel.Token);
        check(paused.RunState=="paused"&&paused.Queue.Count==2,"AI pause preserves remaining queue");
        var resumed=AiProject.Load(paused.Directory);
        using(var runner=new AiRunner(resumed))await runner.Run(0,"pending",true,default);
        check(resumed.Rows.All(r=>r.Status=="candidate")&&resumed.RunState=="complete"&&resumed.Logs.Count==3,"AI database resume does not repeat completed entries");
        var split=New("Hello A","Hello B","Hello C");mock.TruncateOnce=true;
        using(var runner=new AiRunner(split))await runner.Run(0,"pending",false,default);
        check(split.Rows.All(r=>r.Status=="candidate")&&split.Logs.Any(l=>l.FinishReason=="length"),"AI truncated responses split the batch without losing progress");
        var recover=New("Hello {name}","Hello valid");mock.DropMarkerOnce=true;
        using(var runner=new AiRunner(recover))await runner.Run(0,"pending",false,default);
        check(recover.Rows.All(r=>r.Status=="candidate")&&recover.Logs.Count==2&&recover.Logs[1].Items==1,"AI retries only the invalid marker entry");
        var invalid=New("Hello {name}");invalid.Provider.Retries=0;mock.DropMarkerOnce=true;
        using(var runner=new AiRunner(invalid))await runner.Run(0,"pending",false,default);
        check(invalid.Rows[0].Status=="review"&&invalid.Rows[0].Translation=="","AI invalid marker response stays out of accepted translations");
        var exhausted=New("Hello {name}");mock.DropMarkerAlways=true;
        using(var runner=new AiRunner(exhausted))await runner.Run(0,"pending",false,default);
        mock.DropMarkerAlways=false;check(exhausted.Rows[0].Status=="review"&&exhausted.Logs.Count==2,"AI bounded marker retries retain unresolved review state");
        var malformed=New("Hello");mock.UnknownIdOnce=true;
        using(var runner=new AiRunner(malformed))await runner.Run(0,"pending",false,default);
        check(malformed.Rows[0].Status=="failed","AI rejects unknown response IDs");
        var terminology=New("Sword damage 10","Hello");
        using(var runner=new AiRunner(terminology))await runner.ExtractTerms(default);
        check(terminology.Terms.Count==1&&terminology.Terms[0].Source=="Sword"&&terminology.Terms[0].Status=="draft","AI terminology extraction produces draft terms");
        AiActions.Apply(terminology,JsonSerializer.SerializeToElement(new{op="setTermStatus",project=terminology.Directory,revision=terminology.Revision,ids=terminology.Terms.Select(t=>t.Id),status="preferred"}));
        check(terminology.Terms[0].Status=="preferred","AI bulk glossary adoption");
        string glossary=Path.Combine(dir,"glossary.csv");AiExport.WriteTerms(terminology,terminology.Terms,glossary);
        check(AiExport.ReadTerms(glossary,"zh-CN")[0].Target=="剑","AI glossary CSV metadata roundtrip");
        terminology.Undo();check(terminology.Terms[0].Status=="draft","AI glossary bulk changes are undoable");
        var budget=New("Hello budget");budget.Provider.Budget=.000001m;budget.Provider.InputPrice=1;budget.Provider.OutputPrice=1;
        int requests=mock.Requests;bool stopped=false;
        try{using var runner=new AiRunner(budget);await runner.Run(0,"pending",false,default);}catch(IOException){stopped=true;}
        check(stopped&&mock.Requests==requests,"AI budget stops before sending a request");
        var changed=New("Hello changed");File.AppendAllText(changed.Input," ");
        Reject(changed.CheckSource,"AI validates the saved source snapshot");
        Reject(()=>AiRunner.Endpoint(new(){BaseUrl="http://example.com/v1"}),"AI endpoint avoids plaintext remote credentials");
        var templates=AiPromptTemplates.BuiltIns();
        check(templates.Any(t=>t.Kind=="translation")&&templates.Any(t=>t.Kind=="review"),"AI translation and review prompt libraries retained");
        var syncProject=new Project{Workspace=Path.Combine(dir,"sync-main"),Terms=[new(){Original="Alpha",Key="A"},new(){Original="Beta",Key="B"}]};syncProject.Save();
        var syncTask=GodotAiAdapter.Create(syncProject,syncProject.Terms);syncTask.Rows[0].Candidate="阿尔法";syncTask.Rows[0].Translation="阿尔法";syncTask.Rows[0].Status="accepted";syncTask.Save();
        syncProject.Terms[0].Context="new-scene.tscn:8";syncProject.Terms[1].Translation="人工译文";syncProject.Terms.Add(new(){Original="Gamma",Key="C"});syncProject.Save();
        GodotAiAdapter.Sync(syncProject,syncTask,syncProject.Terms);
        check(syncTask.Rows[0].Status=="accepted"&&syncTask.Rows[0].Translation=="阿尔法"&&syncTask.Rows[2].Status=="pending","AI source sync retains unchanged results and queues additions");
        check(syncTask.Rows[1].Locked&&syncTask.Rows[1].Translation=="人工译文"&&syncTask.Rows[0].SourceContext.Contains("new-scene"),"AI source sync prioritizes workbench edits and refreshes contexts");
        check(GodotAiAdapter.Apply(syncProject,syncTask)==1&&syncProject.Terms[0].Context=="new-scene.tscn:8"&&Directory.GetFiles(Path.Combine(syncTask.Directory,"versions")).Length==1,"AI synchronized results apply with a preserved version snapshot");
        check(new AiAppSettings().Providers.Any(p=>p.Name=="LM Studio (local)"&&p.BaseUrl=="http://127.0.0.1:1234/v1"),"AI has a local LM Studio connection preset");
    }
    sealed class Mock:IAsyncDisposable
    {
        readonly HttpListener listener=new();readonly Task loop;
        public string Url {get;}
        public bool RateLimitOnce,TruncateOnce,DropMarkerOnce,DropMarkerAlways,UnknownIdOnce,Structured;
        public int Requests;
        public string Authorization="";
        public Mock()
        {
            var socket=new TcpListener(IPAddress.Loopback,0);socket.Start();int port=((IPEndPoint)socket.LocalEndpoint).Port;socket.Stop();
            Url=$"http://127.0.0.1:{port}/v1";listener.Prefixes.Add($"http://127.0.0.1:{port}/");listener.Start();loop=Loop();
        }
        async Task Loop()
        {
            while(listener.IsListening)
            {
                HttpListenerContext context;try{context=await listener.GetContextAsync();}catch(Exception e)when(e is HttpListenerException or ObjectDisposedException){break;}
                try
                {
                    Requests++;object response;
                    if(context.Request.HttpMethod=="GET")response=new{data=new[]{new{id="mock-model"}}};
                    else
                    {
                        Authorization=context.Request.Headers["Authorization"]??"";
                        using var input=JsonDocument.Parse(await new StreamReader(context.Request.InputStream).ReadToEndAsync());
                        Structured|=input.RootElement.TryGetProperty("response_format",out _);
                        if(RateLimitOnce){RateLimitOnce=false;context.Response.StatusCode=429;context.Response.Headers["Retry-After"]="0";response=new{error="rate limit"};}
                        else
                        {
                            string content=input.RootElement.GetProperty("messages").EnumerateArray().Last().GetProperty("content").GetString()!;
                            using var data=JsonDocument.Parse(content);
                            string system=input.RootElement.GetProperty("messages")[0].GetProperty("content").GetString()!;
                            bool terms=system.Contains("source/target")||system.Contains("term objects")||system.Contains("terminology",StringComparison.OrdinalIgnoreCase)&&!system.Contains("ID:string");
                            var result=new Dictionary<string,object>();
                            foreach(var item in data.RootElement.EnumerateObject())
                            {
                                string source=item.Value.ValueKind==JsonValueKind.String?item.Value.GetString()!:item.Value.GetProperty("source").GetString()!;
                                if(terms){result[item.Name]=source.Contains("Sword")?new[]{new{source="Sword",target="剑"}}:Array.Empty<object>();continue;}
                                string text=item.Value.ValueKind==JsonValueKind.Object&&item.Value.TryGetProperty("existing",out var existing)&&existing.ValueKind==JsonValueKind.String?existing.GetString()!:source;
                                text=text.Replace("Hello","你好").Replace("HP","生命").Replace("Sword","剑");
                                if(DropMarkerOnce||DropMarkerAlways){DropMarkerOnce=false;text=Regex.Replace(text,"⟦[^⟧]+⟧","");}
                                result[item.Name]=text;
                            }
                            if(UnknownIdOnce){UnknownIdOnce=false;result["999999"]="Unknown";}
                            string finish=TruncateOnce?"length":"stop";TruncateOnce=false;
                            response=new{choices=new[]{new{message=new{content=JsonSerializer.Serialize(result)},finish_reason=finish}},usage=new{prompt_tokens=120,completion_tokens=30,prompt_tokens_details=new{cached_tokens=20},completion_tokens_details=new{reasoning_tokens=5}}};
                        }
                    }
                    byte[] bytes=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(response));context.Response.ContentType="application/json";context.Response.ContentLength64=bytes.Length;await context.Response.OutputStream.WriteAsync(bytes);
                }
                catch(Exception){context.Response.StatusCode=500;}
                finally{context.Response.Close();}
            }
        }
        public async ValueTask DisposeAsync(){listener.Stop();listener.Close();await loop;}
    }
}
