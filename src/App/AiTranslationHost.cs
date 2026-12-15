using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;
using GodotLocalization;
using GodotLocalization.Ai;
internal sealed partial class MainWindow {
    private static readonly JsonSerializerOptions Json=Files.Json;
    private AiProject? _aiProject;
    private CancellationTokenSource? _aiCancel;
    private bool _aiActive;
    private string _aiSearch="",_aiFilter="";
    private int _aiPage;
    private string _aiWorkspace="";
    private AiAppSettings? _aiApp;
    private string AiSettingsPath=>args.Contains("--smoke")?Path.Combine(Path.GetFullPath(args[Array.IndexOf(args,"--smoke")+1]),"ai-settings.json"):AiAppSettings.DefaultPath;
    private void EnsureAiSettings() {
        if(_aiApp!=null)return;_aiApp=AiAppSettings.Load(AiSettingsPath);
        if(engine.Current==null&&_aiProject==null&&File.Exists(Path.Combine(_aiApp.LastProject,"project.db"))){_aiProject=AiProject.Load(_aiApp.LastProject);_aiApp.Bind(_aiProject);}
    }
    private void BindAiProject(bool fresh=false,bool persistProject=true) {
        EnsureAiSettings();var p=_aiProject!;
        if(!_aiApp!.Providers.Any(v=>v.Model.Length>0)&&p.Providers.Any(v=>v.Model.Length>0))_aiApp.Import(p);
        _aiApp.Bind(p,fresh);_aiApp.LastProject=p.Directory;_aiApp.Save(AiSettingsPath);if(persistProject)p.Save();SendAiLibrary();
    }
    private void SendAiLibrary(){EnsureAiSettings();Send(new{type="aiLibrary",promptTemplates=_aiApp!.PromptTemplates,config=_aiApp.Config()});}
    private void SendAi() {
        if(_aiWorker&&Dispatcher.CheckAccess())return;
        EnsureAiSettings();
        if(_aiProject==null){var config=_aiApp!.Config();SendAiState(new {type="aiState",project=(object?)null,config,busy=_aiActive,hasKey=AiCredentials.Has(config.Provider),counts=new Dictionary<string,int>()});return;}
        var p=_aiProject;string search=_aiSearch,filter=_aiFilter;int requestedPage=_aiPage;var rows=AiActions.FilterRows(p,search,filter).ToList();int page=Math.Clamp(requestedPage,0,Math.Max(0,(rows.Count-1)/100));
        var extractedTerms=p.TermsExtracted.ToHashSet();int termsRemaining=p.Rows.Count(r=>!extractedTerms.Contains(r.Entry.Id));
        var view=new {termsCanResume=p.TermsExtractionSnapshot.Length>0&&termsRemaining>0,termsRemaining,directory=p.Directory,p.Schema,p.Name,p.SourceLanguage,p.TargetLanguage,p.Input,p.Background,p.Rules,p.Prompt,p.ReviewPrompt,p.TranslationTemplateId,p.ReviewTemplateId,p.Spacing,p.Review,p.ValidateTerminology,p.Noise,p.Whitelist,p.Providers,p.ProviderId,p.Terms,p.TermExtraction,p.Run,p.RunState,p.Snapshot,p.Revision,p.AdaptiveBatchSize,p.LastMessage,p.WorkbenchInput,p.WorkbenchRevision,queueCount=p.Queue.Count,rows=rows.Skip(page*100).Take(100),logs=p.Logs.TakeLast(100).Reverse()};
        SendAiState(new {type="aiState",project=view,busy=_aiActive,total=p.Rows.Count,matched=rows.Count,page,search,filter,counts=p.Rows.GroupBy(r=>r.Status).ToDictionary(g=>g.Key,g=>g.Count()),hasKey=AiCredentials.Has(p.Provider),cost=p.Logs.Sum(l=>l.Cost),usage=AiUsage.Summarize(p.Logs)});
    }
    private async Task AcceptAiPath(string field,string path) {
        if(_aiActive||_aiWorker)throw new IOException("Pause the AI task before changing project data.");
        if(_aiApp==null)await AiBackground("open",EnsureAiSettings);
        if(field=="open")await AiBackground("open",()=>{_aiProject=AiProject.Load(path);BindAiProject();Send(new{type="aiOpened"});});
        else await AiBackground("import",()=>Send(new{type="aiPicked",field,path,text=field is "background" or "rules" or "prompt" or "reviewPrompt"?AiActions.ReadContext(path):""}));
    }
    private async Task HandleAi(JsonElement m) {
        string op=AiActions.S(m,"op");
        try {
            if(op=="pause"){_aiCancel?.Cancel();return;}
            if(op=="query"){
                if(_aiWorker){_aiPendingQuery=m.Clone();return;}
                _aiSearch=AiActions.S(m,"search");_aiFilter=AiActions.S(m,"filter");_aiPage=AiActions.N(m,"page");
                await AiBackground("query",()=>{
                    EnsureAiSettings();
                    if(engine.Current is {} current&&_aiWorkspace!=current.Workspace){
                        _aiWorkspace=current.Workspace;
                        _aiProject=current.AiProject.Length>0?AiProject.Load(Files.Under(current.Workspace,current.AiProject)):null;
                        if(_aiProject!=null)BindAiProject(persistProject:false);
                    }
                });return;
            }
            if(_aiWorker&&op=="credential"){_aiPendingCredential=m.Clone();return;}
            if(_aiWorker)throw new IOException("Pause the AI task before changing project data.");
            if(_aiApp==null)await AiBackground("open",EnsureAiSettings);
            EnsureAiSettings();
            if(op=="credential"){var provider=_aiApp!.Providers.FirstOrDefault(v=>v.Id==AiActions.S(m,"providerId"));string value=provider!=null&&provider.BaseUrl.TrimEnd('/')==AiActions.S(m,"baseUrl").TrimEnd('/')?AiCredentials.Get(provider):"";Send(new{type="aiCredential",providerId=AiActions.S(m,"providerId"),baseUrl=AiActions.S(m,"baseUrl"),value});return;}
            if(op=="pause"){_aiCancel?.Cancel();return;}
            if(_aiActive)throw new IOException("Pause the AI task before changing project data.");
            if(op=="limits") {
                var config=_aiProject!=null&&!AiActions.B(m,"globalOnly")?_aiProject:_aiApp!.Config();
                if(config.Directory.Length==0)config.Directory=Path.Combine(Path.GetDirectoryName(AiSettingsPath)!,"capability-checks");
                _aiCancel=new();
                try{await AiBackground(op,async()=>{using var runner=new AiRunner(config);await runner.RefreshParameters(_aiCancel.Token,true);_aiApp!.SyncParameters(config);_aiApp.Save(AiSettingsPath);Send(new{type="aiResult",op,result="Model parameter limits updated"});});}
                finally{_aiCancel.Dispose();_aiCancel=null;}return;
            }
            if(op is "saveTemplate" or "deleteTemplate") {
                await AiBackground(op,()=>{
                object? templateResult;if(op=="saveTemplate")templateResult=AiPromptTemplates.Save(_aiApp!,m);else {var removed=_aiApp!.PromptTemplates.FirstOrDefault(t=>t.Id==AiActions.S(m,"id"))??throw new IOException("Unknown prompt template.");AiPromptTemplates.Delete(_aiApp,removed.Id);templateResult=new{id=removed.Id,kind=removed.Kind};}
                _aiApp!.Save(AiSettingsPath);SendAiLibrary();Send(new{type="aiResult",op,result=templateResult});});return;
            }
            if(op=="providerDelete") {
                await AiBackground(op,()=>{
                if(_aiProject!=null&&m.TryGetProperty("revision",out var revision)&&revision.GetInt64()!=_aiProject.Revision)throw new IOException("Project changed. Refresh before applying this edit.");
                _aiApp!.RemoveProvider(AiActions.S(m,"providerId"));_aiApp.Save(AiSettingsPath);
                if(_aiProject!=null){_aiApp.Bind(_aiProject);_aiProject.Save();}
                SendAiLibrary();Send(new{type="aiResult",op,result="Provider profile deleted"});SendAi();});return;
            }
            if(op is "providerCreate" or "providerClone") {
                await AiBackground(op,()=>{
                if(_aiProject!=null&&!AiActions.B(m,"globalOnly")&&m.TryGetProperty("revision",out var revision)&&revision.GetInt64()!=_aiProject.Revision)throw new IOException("Project changed. Refresh before applying this edit.");
                var provider=_aiApp!.AddProvider(op=="providerClone"?AiActions.S(m,"providerId"):"");
                if(_aiProject!=null){_aiApp.Bind(_aiProject);if(!AiActions.B(m,"globalOnly"))_aiProject.ProviderId=provider.Id;_aiProject.Save();}
                _aiApp.Save(AiSettingsPath);SendAiLibrary();Send(new{type="aiResult",op,result="Provider profile saved"});SendAi();});return;
            }
            if(op=="pick") {
                string field=AiActions.S(m,"field"),path="";
                if(field is "project" or "open"){var dialog=new OpenFolderDialog {Title=UiLanguage.Pick("选择 AI 项目文件夹","Choose AI project folder")};if(dialog.ShowDialog(this)==true)path=dialog.FolderName;}
                else {var dialog=new OpenFileDialog {CheckFileExists=true,Title=UiLanguage.Pick("选择导入文件","Choose a file to import"),Filter=field is "input" or "sourceUpdate"?UiLanguage.Pick("本地化词表 (*.json;*.csv)|*.json;*.csv","Localization (*.json;*.csv)|*.json;*.csv"):field=="reuse"?UiLanguage.Pick("旧译文 (*.json;*.csv)|*.json;*.csv","Translations (*.json;*.csv)|*.json;*.csv"):field=="terms"?UiLanguage.Pick("术语文件 (*.json;*.csv;*.md;*.txt)|*.json;*.csv;*.md;*.txt","Glossary (*.json;*.csv;*.md;*.txt)|*.json;*.csv;*.md;*.txt"):UiLanguage.Pick("文本文件 (*.txt;*.md)|*.txt;*.md","Text (*.txt;*.md)|*.txt;*.md")};if(dialog.ShowDialog(this)==true)path=dialog.FileName;}
                if(path.Length>0)await AcceptAiPath(field,path);return;
            }
            if(op=="create"){await AiBackground(op,()=>{_aiProject=AiProject.Create(AiActions.S(m,"project"),AiActions.S(m,"input"),AiActions.S(m,"background"),AiActions.S(m,"rules"));BindAiProject(true);_aiPage=0;});return;}
            if(op=="open"){await AiBackground(op,()=>{_aiProject=AiProject.Load(AiActions.S(m,"path"));BindAiProject();});return;}
            if(op=="fromWorkbench") {
                if(busy)throw new IOException("Finish the current Godot task first.");
                var project=engine.Required();
                var entries=TextQueries.Apply(project.Terms,TextQueries.Read(m)).Select(i=>project.Terms[i]).ToList();
                await AiBackground(op,()=>{
                    _aiProject=GodotAiAdapter.Create(project,entries);BindAiProject(true);_aiPage=0;_aiSearch="";_aiFilter="";
                    Send(new{type="aiBound",project});Send(new{type="aiOpened"});engine.Log("AI 任务已创建："+entries.Count+" 条词条。");
                });return;
            }
            if(op=="bound") {
                var project=engine.Required();
                if(project.AiProject.Length==0)throw new IOException("Send the current text selection to AI first.");
                await AiBackground(op,()=>{_aiProject=AiProject.Load(Files.Under(project.Workspace,project.AiProject));BindAiProject();Send(new{type="aiOpened"});});return;
            }
            if(op=="settings") {
                await AiBackground(op,()=>{
                var config=m.GetProperty("config").Deserialize<AiProject>(AiProject.Json)??throw new IOException("Invalid settings.");AiActions.ValidateSettings(config);
                if(_aiProject!=null&&!AiActions.B(m,"globalOnly"))AiActions.Apply(_aiProject,m);
                else if(m.TryGetProperty("apiKey",out var key)&&AiActions.B(m,"apiKeyChanged"))AiCredentials.Set(config.Provider,key.GetString()??"");
                _aiApp!.Import(config);if(_aiProject!=null&&AiActions.B(m,"globalOnly")){_aiApp.Bind(_aiProject);_aiProject.Save();}_aiApp.Save(AiSettingsPath);SendAiLibrary();Send(new{type="aiResult",op,result=new{success=true}});SendAi();});return;
            }
            if(_aiProject==null&&(op=="test"||op=="models")) {
                var config=_aiApp!.Config();config.Directory=Path.Combine(Path.GetDirectoryName(AiSettingsPath)!,"connection-tests");_aiCancel=new();
                try{await AiBackground(op,async()=>{using var runner=new AiRunner(config);if(op=="models"){var names=await runner.Models(_aiCancel.Token);_aiApp!.Import(config,false);_aiApp.Save(AiSettingsPath);SendAiLibrary();Send(new{type="aiResult",op,result=names});}else{await runner.Test(_aiCancel.Token);Send(new{type="aiResult",op,result="Connection succeeded"});}_aiApp!.SyncDetection(config);_aiApp.SyncParameters(config);_aiApp.Save(AiSettingsPath);});}
                finally{_aiCancel.Dispose();_aiCancel=null;}return;
            }
            var p=_aiProject??throw new IOException("Create or open an AI project first.");
            if(op=="syncWorkbench") {
                if(busy)throw new IOException("Finish the current Godot task first.");
                var project=engine.Required();var selected=TextQueries.Apply(project.Terms,TextQueries.Read(m)).Select(i=>project.Terms[i]).ToList();
                await AiBackground(op,()=>{var result=GodotAiAdapter.Sync(project,p,selected);Send(new{type="aiResult",op,result});});return;
            }
            if(op=="exportTerms") {
                var terms=AiActions.SelectTerms(p,m,false);
                var dialog=new SaveFileDialog{Title=UiLanguage.Pick("另存术语","Save glossary as"),Filter="JSON (*.json)|*.json|CSV (*.csv)|*.csv",FileName="glossary.json",DefaultExt=".json",AddExtension=true,OverwritePrompt=true};
                if(dialog.ShowDialog(this)!=true)return;
                await AiBackground(op,()=>{string saved=AiExport.WriteTerms(p,terms,dialog.FileName,true);Send(new{type="aiResult",op,result=saved});});return;
            }
            if(op=="select"){await AiBackground(op,()=>{var ids=AiActions.Apply(p,m);Send(new{type="aiSelection",ids,revision=p.Revision,project=p.Directory,search=AiActions.S(m,"search"),filter=AiActions.S(m,"filter")});});return;}
            if(op=="run"||op=="models"||op=="test"||op=="extractTerms") {
                _aiCancel=new();
                try {await AiBackground(op,async()=>{using var runner=new AiRunner(p,SendAi);
                    try {
                    if(op=="run")await runner.Run(AiActions.N(m,"limit"),AiActions.S(m,"scope"),AiActions.B(m,"resume"),_aiCancel.Token);
                    else if(op=="models"){var names=await runner.Models(_aiCancel.Token);p.Save();_aiApp!.Import(p,false);_aiApp.Save(AiSettingsPath);SendAiLibrary();Send(new {type="aiResult",op,result=names});}
                    else if(op=="test"){await runner.Test(_aiCancel.Token);Send(new {type="aiResult",op,result="Connection succeeded"});}
                    else {var report=await runner.ExtractTerms(_aiCancel.Token,AiActions.B(m,"restart"),AiActions.B(m,"resume"));Send(new{type="aiResult",op,result=report});}
                    }finally{_aiApp!.SyncDetection(p);_aiApp.SyncParameters(p);_aiApp.Save(AiSettingsPath);}
                });}finally{_aiCancel.Dispose();_aiCancel=null;}return;
            }
            if(op=="requestLog") {await AiBackground(op,()=>{string id=AiActions.S(m,"id");if(!Guid.TryParseExact(id,"N",out _)||!p.Logs.Any(l=>l.Id==id))throw new IOException("Unknown request.");Send(new{type="aiResult",op="preview",result=File.ReadAllText(Path.Combine(p.Directory,"requests",id+".json"))+(File.Exists(Path.Combine(p.Directory,"requests",id+".response.json"))?"\n\n"+File.ReadAllText(Path.Combine(p.Directory,"requests",id+".response.json")):"")});});return;}
            if(op=="applyWorkbench") {
                if(busy)throw new IOException("Finish the current Godot task first.");
                await AiBackground(op,()=>{int count=GodotAiAdapter.Apply(engine.Required(),p);Send(new{type="aiApplied",project=engine.Required(),count,page="texts"});});return;
            }
            if(op=="preview"){await AiBackground(op,()=>{using var runner=new AiRunner(p);Send(new {type="aiResult",op,result=runner.Preview(p.Rows.Where(r=>r.Status=="pending").Take(3).ToList())});});return;}
            if(op=="toWorkbench"||op=="toMod") {
                if(busy)throw new IOException("Finish the current Godot task first.");
                await AiBackground(op,()=>{int count=GodotAiAdapter.Apply(engine.Required(),p);Send(new{type="aiApplied",project=engine.Required(),count,page=op=="toMod"?"build":"texts"});});return;
            }
            var progress=AiProgress(op);await AiBackground(op,()=>{var result=AiActions.Apply(p,m,progress);Send(new {type="aiResult",op,result});});
        }catch(Exception e){Send(new {type="aiError",text=e.Message});SendAi();}
    }
}
