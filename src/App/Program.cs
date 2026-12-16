using GodotLocalization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

internal static class Program
{
    [DllImport("kernel32.dll")] static extern bool FreeConsole();
    [STAThread] public static int Main(string[] args)
    {
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        try
        {
            if(CommandLine.Handles(args))return CommandLine.Run(args,cache=>Bundle.Ensure(cache)).GetAwaiter().GetResult();
            int ai=Array.IndexOf(args,"--assets"),ci=Array.IndexOf(args,"--cache-root");
            string assets=ai>=0?Path.GetFullPath(args[ai+1]):Bundle.Ensure(ci>=0?args[ci+1]:null);
            if(args.Contains("--bundle-check")){Console.WriteLine(JsonSerializer.Serialize(new{root=assets,version=typeof(Workbench).Assembly.GetName().Version!.ToString(3),web=File.Exists(Path.Combine(assets,"web","index.html")),gdre=File.Exists(Path.Combine(assets,"vendor","gdre","gdre_tools.exe")),images=File.Exists(Path.Combine(assets,"runtime","image_tools.gd")),audio=File.Exists(Path.Combine(assets,"runtime","audio_tools.gd")),deploymentMode="drop-in"},Files.Json));return 0;}
            if(args.Contains("--ai-request"))return GodotLocalization.Ai.AiActions.Cli(["--ai-request",args[Array.IndexOf(args,"--ai-request")+1]]);
            if(args.Contains("--request"))
            {
                var engine=new Workbench(assets);engine.Log=s=>Console.Error.WriteLine(s);
                int i=Array.IndexOf(args,"--request");using var doc=JsonDocument.Parse(File.ReadAllText(args[i+1]));
                var actions=doc.RootElement.ValueKind==JsonValueKind.Array?doc.RootElement.EnumerateArray().ToArray():[doc.RootElement];
                foreach(var action in actions)
                {
                    var result=engine.Dispatch(action.GetProperty("method").GetString()!,action.GetProperty("args")).GetAwaiter().GetResult();
                    object? printable=result;
                    if(result is Project project&&!args.Contains("--full-json"))printable=new{project=project.ProjectFile,project.Name,project.EngineVersion,project.PackVersion,project.ResourceCount,project.ScannedFiles,audio=project.Audio.Count,audioReplacements=project.Audio.Count(i=>i.HasReplacement&&i.Enabled),active=project.Terms.Count(t=>!t.Obsolete),translated=project.Terms.Count(t=>!t.Obsolete&&t.Translation.Length>0),project.Warnings};
                    Console.WriteLine(JsonSerializer.Serialize(printable,Files.Json));
                }return 0;
            }
            if(args.Contains("--inspect")){int i=Array.IndexOf(args,"--inspect");Console.WriteLine(JsonSerializer.Serialize(Workbench.Inspect(args[i+1],assets),Files.Json));return 0;}
            FreeConsole();var app=new Application();return app.Run(new MainWindow(assets,args));
        }
        catch(Exception ex){if(args.Length>0)Console.Error.WriteLine(ex);else MessageBox.Show(ex.Message,"Godot 本地化提取器",MessageBoxButton.OK,MessageBoxImage.Error);return 1;}
    }
}

internal sealed partial class MainWindow:Window
{
    readonly WebView2 browser=new();readonly Workbench engine;CancellationTokenSource? cancel;bool busy;
    readonly string assets;readonly string[] args;bool allowClose;bool english;bool windowClosed;
    CancellationTokenSource thumbnailCancel=new();
    public MainWindow(string assets,string[] args)
    {
        this.assets=assets;this.args=args;engine=new(assets);Title="Godot 本地化提取器";Width=1320;Height=900;MinWidth=1020;MinHeight=720;WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=new SolidColorBrush(Color.FromRgb(247,248,250));Content=browser;
        Icon=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/godot.ico"));
        engine.Log=s=>Dispatcher.BeginInvoke(()=>Send(new{type="log",message=s,time=DateTime.Now.ToString("HH:mm:ss")}));
        Loaded+=async (_,_)=>await Initialize();
        Closing+=async(_,e)=>
        {
            if(_aiWorker){e.Cancel=true;_closeAfterAi=true;_aiCancel?.Cancel();engine.Log("正在暂停 AI 任务并保存进度…");return;}
            if(busy){e.Cancel=true;cancel?.Cancel();engine.Log("正在取消任务，结束后可关闭窗口。");return;}
            if(allowClose||browser.CoreWebView2==null||args.Contains("--smoke")&&!args.Contains("--test-close-save"))return;
            e.Cancel=true;
            try
            {
                if(await browser.ExecuteScriptAsync("typeof saveTerm !== 'function'") is "true"){allowClose=true;Close();return;}
                await browser.ExecuteScriptAsync("window.__closeSaved=false;window.__closeError='';(async()=>{try{await saveTerm();window.__closeSaved=true;}catch(e){window.__closeError=e.message;}})()");
                for(int n=0;n<50;n++)
                {
                    if(await browser.ExecuteScriptAsync("window.__closeSaved===true") is "true"){allowClose=true;Close();return;}
                    if(await browser.ExecuteScriptAsync("Boolean(window.__closeError)") is "true")break;
                    await Task.Delay(100);
                }
                engine.Log("关闭前保存尚未完成，请先保存当前译文后重试。");
            }
            catch(Exception ex){engine.Log("关闭前保存失败："+ex.Message);}
        };
        Closed+=(_,_)=>{windowClosed=true;CloseUpdateChecks();thumbnailCancel.Cancel();thumbnailCancel.Dispose();cancel?.Cancel();browser.Dispose();};
    }
    async Task Initialize()
    {
        try
        {
            string browserCache=args.Contains("--smoke")?Path.Combine(Path.GetFullPath(args[Array.IndexOf(args,"--smoke")+1]),"WebView2"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GodotLocalizationExtractor","WebView2");
            var env=await CoreWebView2Environment.CreateAsync(null,browserCache);
            await browser.EnsureCoreWebView2Async(env);browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled=false;browser.CoreWebView2.Settings.AreDevToolsEnabled=args.Contains("--dev");
            browser.CoreWebView2.SetVirtualHostNameToFolderMapping("gloc.local",Path.Combine(assets,"web"),CoreWebView2HostResourceAccessKind.DenyCors);
            browser.CoreWebView2.NavigationStarting+=(_,e)=>{if(!e.Uri.StartsWith("https://gloc.local/",StringComparison.Ordinal))e.Cancel=true;};
            browser.CoreWebView2.NewWindowRequested+=(_,e)=>e.Handled=true;
            browser.CoreWebView2.WebMessageReceived+=Handle;
            bool updatesStarted=false;browser.CoreWebView2.NavigationCompleted+=(_,e)=>{if(e.IsSuccess&&!updatesStarted){updatesStarted=true;StartUpdateChecks();}};
            browser.Source=new Uri("https://gloc.local/index.html");
            if(args.Contains("--smoke"))browser.CoreWebView2.NavigationCompleted+=async(_,e)=>{if(e.IsSuccess)await Smoke();};
        }
        catch(Exception ex){MessageBox.Show("桌面界面启动失败，请检查 WebView2 Runtime。 / Desktop UI failed to start; check WebView2 Runtime.\n"+ex.Message,Title);Close();}
    }
    void Send(object value){string json=JsonSerializer.Serialize(value,Files.Json);if(windowClosed)return;if(Dispatcher.CheckAccess())SendJson(json);else Dispatcher.BeginInvoke(()=>SendJson(json));}
    void SendJson(string json){if(!windowClosed)browser.CoreWebView2?.PostWebMessageAsJson(json);}
    void CancelThumbnails(){var old=thumbnailCancel;thumbnailCancel=new();old.Cancel();old.Dispose();}
    async void Handle(object? sender,CoreWebView2WebMessageReceivedEventArgs e)
    {
        string id="";bool ownsBusy=false;
        try
        {
            if(!e.Source.StartsWith("https://gloc.local/",StringComparison.Ordinal))return;
            using var doc=JsonDocument.Parse(e.WebMessageAsJson);var msg=doc.RootElement;id=msg.GetProperty("id").GetString()!;string method=msg.GetProperty("method").GetString()!;var a=msg.GetProperty("args");
            if(method=="application-update"){await HandleApplicationUpdate(a.Clone());Send(new{type="result",id,result=true});return;}
            if(method=="ai"){await HandleAi(a.Clone());Send(new{type="result",id,result=true});return;}
            if(method=="cancel"){_aiCancel?.Cancel();cancel?.Cancel();CancelThumbnails();Send(new{type="result",id,result=true});return;}
            if(method=="ui-language"){english=Workbench.Get(a,"language")=="en";GodotLocalization.Ai.UiLanguage.Current=english?"en":"zh-CN";Title=english?"Godot Localization Extractor":"Godot 本地化提取器";Send(new{type="result",id,result=true});return;}
            if(method=="about-data"){Send(new{type="result",id,result=new{version=typeof(Workbench).Assembly.GetName().Version!.ToString(3),license=File.Exists(Path.Combine(assets,"LICENSE"))?File.ReadAllText(Path.Combine(assets,"LICENSE")):"MIT License",gdre=File.Exists(Path.Combine(assets,"vendor","gdre","gdre_tools.exe"))}});return;}
            if(method=="open-link")
            {
                string url=Workbench.Get(a,"name") switch{"repository"=>ApplicationUpdates.Repository,"releases"=>ApplicationUpdates.LatestPage,"bilibili"=>"https://space.bilibili.com/261836236","discord"=>"https://discord.com/invite/2cWbAahVsn",_=>throw new ArgumentException("Unknown link.")};
                Process.Start(new ProcessStartInfo(url){UseShellExecute=true});Send(new{type="result",id,result=true});return;
            }
            if(method=="open-licenses"){Process.Start(new ProcessStartInfo("explorer.exe"){ArgumentList={Path.Combine(assets,"licenses")},UseShellExecute=false});Send(new{type="result",id,result=true});return;}
            if(method=="cancel-thumbnails"){CancelThumbnails();Send(new{type="result",id,result=true});return;}
            if(method=="image-thumbnails")
            {
                var project=engine.Required();
                if(!string.Equals(Workbench.Get(a,"workspace"),project.Workspace,StringComparison.OrdinalIgnoreCase))throw new IOException("工程已切换。");
                var ids=a.GetProperty("ids").EnumerateArray().Select(v=>v.GetString()??"").ToArray();
                bool refresh=a.TryGetProperty("refresh",out var flag)&&flag.ValueKind==JsonValueKind.True;
                var token=thumbnailCancel.Token;
                var batch=await Task.Run(()=>ImageWorkspace.Thumbnails(project,assets,ids,token,refresh));
                Send(new{type="result",id,result=batch});return;
            }
            if(method=="query-terms"){var terms=engine.Required().Terms.ToArray();var query=TextQueries.Read(a);var indices=await Task.Run(()=>TextQueries.Apply(terms,query));Send(new{type="result",id,result=new{indices}});return;}
            if(_aiWorker)throw new InvalidOperationException("请先暂停 AI 任务，再修改工程。");
            if(busy)throw new InvalidOperationException("当前任务进行中，请等待完成或取消。");
            if(method=="copy-resource-key")
            {
                busy=true;ownsBusy=true;cancel=new();Send(new{type="busy",value=true});var keyArgs=a.Clone();string key=await Task.Run(()=>engine.ResourceKey(keyArgs,cancel.Token));
                Clipboard.SetText("0x"+key);Send(new{type="result",id,result=true});return;
            }
            if(method=="drop")
            {
                if(e.AdditionalObjects.Count!=1)throw new IOException("请每次拖入一个文件或文件夹。");
                if(args.Contains("--smoke-revision")){string directory=Path.GetFullPath(args[Array.IndexOf(args,"--smoke")+1]);Files.Save(Path.Combine(directory,"native-drop-types.json"),e.AdditionalObjects.Select(o=>o.GetType().FullName).ToArray());}
                string dropped=e.AdditionalObjects[0] switch{CoreWebView2File file=>file.Path,CoreWebView2FileSystemHandle handle=>handle.Path,_=>throw new IOException("拖入的路径无效。")};
                busy=true;ownsBusy=true;cancel=new();Send(new{type="busy",value=true});
                string target=Workbench.Get(a,"target","auto");
                var resolved=await Task.Run(()=>PathDrops.Resolve(dropped,target));
                if(target.StartsWith("ai.",StringComparison.Ordinal)){await AcceptAiPath(target[3..],resolved.Path);Send(new{type="result",id,result=true});return;}
                object? inspection=null;string suggestedWorkspace="";
                if(resolved.Target=="source")
                {
                    inspection=await Task.Run(()=>Workbench.Inspect(resolved.Path,assets,ct:cancel.Token,log:engine.Log));
                    var info=JsonSerializer.SerializeToElement(inspection,Files.Json);
                    string name=Workbench.Get(info,"name","Godot Project");foreach(char bad in Path.GetInvalidFileNameChars())name=name.Replace(bad,'_');name=name.Trim().TrimEnd('.');if(name.Length==0)name="Godot Project";if(name.Length>64)name=name[..64];
                    string parent=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"GodotLocalizations");suggestedWorkspace=Path.Combine(parent,name);int suffix=2;while(Directory.Exists(suggestedWorkspace))suggestedWorkspace=Path.Combine(parent,name+"-"+(suffix++));
                }
                Send(new{type="result",id,result=new{target=resolved.Target,path=resolved.Path,inspection,suggestedWorkspace}});return;
            }
            if(method=="browse")
            {
                string kind=Workbench.Get(a,"kind"),path="";
                if(kind=="folder"){var dialog=new OpenFolderDialog{Title=english?"Choose folder":"选择文件夹"};if(dialog.ShowDialog(this)==true)path=dialog.FolderName;}
                else if(kind is "save" or "save-csv"){bool csv=kind=="save-csv";var dialog=new SaveFileDialog{Title=english?"Save as":"另存为",InitialDirectory=Workbench.Get(a,"directory"),Filter=csv?(english?"CSV UTF-8 dictionary|*.csv":"CSV UTF-8 词表|*.csv"):(english?"JSON dictionary|*.json":"JSON 词表|*.json"),FileName=csv?"translations.csv":"translations.json",AddExtension=true,DefaultExt=csv?".csv":".json"};if(dialog.ShowDialog(this)==true)path=dialog.FileName;}
                else {var dialog=new OpenFileDialog{Title=english?"Choose file":"请选择文件",Filter=kind switch{"audio"=>english?"Audio files|*.wav;*.ogg;*.mp3":"音频文件|*.wav;*.ogg;*.mp3","image-hdr"=>english?"HDR image|*.exr":"HDR 图片|*.exr","image"=>english?"PNG images|*.png":"PNG 图片|*.png","font"=>english?"Font files|*.ttf;*.otf;*.ttc":"字体文件|*.ttf;*.otf;*.ttc","project"=>english?"Localization project|*.gloc.json":"本地化工程|*.gloc.json","json"=>english?"Translation dictionary|*.json;*.csv|JSON dictionary|*.json|CSV dictionary|*.csv":"翻译词表|*.json;*.csv|JSON 词表|*.json|CSV 词表|*.csv","exe"=>english?"Game executable|*.exe":"游戏程序|*.exe",_=>english?"Godot resources|*.pck;*.exe;project.godot|All files|*.*":"Godot 游戏资源|*.pck;*.exe;project.godot|所有文件|*.*"}};if(dialog.ShowDialog(this)==true)path=dialog.FileName;}
                Send(new{type="result",id,result=path});return;
            }
            if(method=="reveal"){string path=Path.GetFullPath(Workbench.Get(a,"path"));if(!Directory.Exists(path))throw new DirectoryNotFoundException("目录不存在。");Process.Start(new ProcessStartInfo("explorer.exe"){ArgumentList={path},UseShellExecute=false});Send(new{type="result",id,result=true});return;}
            if(method is not ("preview-image" or "validate" or "status" or "inspect"))CancelThumbnails();
            busy=true;ownsBusy=true;cancel=new();Send(new{type="busy",value=true});
            var clone=a.Clone();object? result=await Task.Run(()=>engine.Dispatch(method,clone,cancel.Token));Send(new{type="result",id,result});
        }
        catch(OperationCanceledException){Send(new{type="result",id,error="任务已取消，原有词表保持完整。"});}
        catch(Exception ex){Send(new{type="result",id,error=ex.Message});}
        finally{if(ownsBusy){busy=false;cancel?.Dispose();cancel=null;Send(new{type="busy",value=false});}}
    }
    async Task Smoke()
    {
        try
        {
            await Task.Delay(1000);int i=Array.IndexOf(args,"--smoke");string output=Path.GetFullPath(args[i+1]);Directory.CreateDirectory(output);
            if(args.Contains("--smoke-csv")){await SmokeCsv(output);return;}
            if(args.Contains("--smoke-interaction")){await SmokeInteraction(output);return;}
            if(args.Contains("--smoke-audio")){await SmokeAudio(output);return;}
            if(args.Contains("--smoke-ai")){await SmokeAi(output);return;}
            if(args.Contains("--smoke-upgrade")){await SmokeUpgrade(output);return;}
            if(args.Contains("--smoke-layers")){await SmokeLayers(output);return;}
            if(args.Contains("--smoke-encrypted")){await SmokeEncrypted(output);return;}
            if(args.Contains("--smoke-fonts")){await SmokeFonts(output);return;}
            if(args.Contains("--smoke-v023")){await SmokeWorkbench(output);await SmokeLayout(output);return;}
            if(args.Contains("--smoke-v022")){await SmokeWorkbench(output);return;}
            if(args.Contains("--smoke-revision")){await SmokeRevision(output);return;}
            if(args.Contains("--smoke-en")){await browser.ExecuteScriptAsync("I18n.set('en');render();rpc('ui-language',{language:'en'})");await Task.Delay(200);}
            var reports=new List<object>();
            var report=await browser.ExecuteScriptAsync("({title:document.title,nav:document.querySelectorAll('[data-page]').length,buttons:document.querySelectorAll('button').length,overflow:document.documentElement.scrollWidth>innerWidth})");
            reports.Add(new{page="startup",result=JsonSerializer.Deserialize<JsonElement>(report)});
            using(var stream=File.Create(Path.Combine(output,"workbench.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
            int pi=Array.IndexOf(args,"--smoke-project");
            if(pi>=0)
            {
                string path=JsonSerializer.Serialize(Path.GetFullPath(args[pi+1]));
                await browser.ExecuteScriptAsync("window.__smokeLoaded=false;(async()=>{try{state.project=await rpc('open',{path:"+path+"});state.page='home';render();window.__smokeLoaded=true;}catch(e){window.__smokeError=e.message;}})()");
                for(int n=0;n<80;n++){if(await browser.ExecuteScriptAsync("window.__smokeLoaded===true") is "true")break;await Task.Delay(100);}
                foreach(string page in new[]{"home","extract","texts","font","build","help"})
                {
                    await browser.ExecuteScriptAsync($"document.querySelector('[data-page=\"{page}\"]').click()");await Task.Delay(180);
                    report=await browser.ExecuteScriptAsync("({title:document.querySelector('h1').textContent,active:document.querySelector('.nav.active').dataset.page,error:state.error,overflow:document.documentElement.scrollWidth>innerWidth,untranslated:[...document.querySelectorAll('body *')].filter(e=>!e.closest('[data-user-content],.source-text,.source-list,.project-name,option,textarea,script,style')).flatMap(e=>[...e.childNodes].filter(n=>n.nodeType===3&&/[一-鿿]/.test(n.textContent)).map(n=>n.textContent.trim())).filter(Boolean)})");reports.Add(new{page,result=JsonSerializer.Deserialize<JsonElement>(report)});
                }
                await browser.ExecuteScriptAsync("document.querySelector('[data-page=\"texts\"]').click()");await Task.Delay(150);
                await browser.ExecuteScriptAsync("document.querySelector('[data-term]').click()");await Task.Delay(150);
                await browser.ExecuteScriptAsync("document.querySelector('#translation').value='开始游戏';document.querySelector('[data-action=\"save-term\"]').click()");
                for(int n=0;n<80;n++){await Task.Delay(100);if(await browser.ExecuteScriptAsync("!state.busy && state.project.terms[0].translation==='开始游戏'") is "true")break;}
                report=await browser.ExecuteScriptAsync("({saved:state.project.terms[0].translation==='开始游戏',error:state.error,selected:state.selected})");reports.Add(new{page="edit-save",result=JsonSerializer.Deserialize<JsonElement>(report)});
                using var textShot=File.Create(Path.Combine(output,"texts.png"));await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,textShot);
            }
            Files.Save(Path.Combine(output,"ui-report.json"),reports);
            if(args.Contains("--test-close-save"))await browser.ExecuteScriptAsync("document.querySelector('#translation').value='关闭前保存'");
            if(args.Contains("--smoke-en"))await browser.ExecuteScriptAsync("I18n.set('zh-CN')");
        }
        catch(Exception ex){Files.Write(Path.Combine(assets,"ui-smoke-error.txt"),ex.ToString());}
        finally{Close();}
    }
}
