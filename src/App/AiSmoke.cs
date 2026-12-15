using GodotLocalization;
using GodotLocalization.Ai;
using Microsoft.Web.WebView2.Core;
using System.IO;
using System.Text.Json;

internal sealed partial class MainWindow
{
    async Task SmokeAi(string output)
    {
        var checks=new List<object>();
        string Q(string value)=>JsonSerializer.Serialize(value);
        async Task Eval(string code)=>await browser.ExecuteScriptAsync(code);
        async Task Wait(string code)
        {
            for(int n=0;n<750;n++){if(await browser.ExecuteScriptAsync(code)=="true")return;await Task.Delay(80);}
            throw new IOException("AI UI timeout: "+code+" "+await browser.ExecuteScriptAsync("({error:state.error,frame:document.querySelector('#ai-frame')?.contentDocument?.body?.innerText?.slice(0,800)})"));
        }
        async Task Check(string label,string code){bool pass=await browser.ExecuteScriptAsync(code)=="true";checks.Add(new{label,pass});if(!pass)throw new IOException(label);}
        string D="document.querySelector('#ai-frame').contentDocument";
        try
        {
            string workspace=Path.Combine(output,"project");Directory.CreateDirectory(workspace);
            var p=new Project{Workspace=workspace,Name="Godot AI fixture",Source=Path.Combine(output,"project.godot"),Terms=[
                new(){Original="Hello [b]{name}[/b] %v",Key="100",Context="ui.tscn:3"},
                new(){Original="Sword HP 10",Key="200",Context="ui.tscn:4"},
                new(){Original="Hello existing",Translation="已有译文",Key="300"}
            ]};p.Save();
            await Eval("window.aiReady=false;(async()=>{state.project=await rpc('open',{path:"+Q(p.ProjectFile)+"});state.page='texts';render();window.aiReady=true;})()");
            await Wait("window.aiReady===true&&!state.busy");
            await Eval("document.querySelector('[data-action=ai-from-texts]').click()");
            await Wait("state.page==='ai'&&!!document.querySelector('#ai-frame')?.contentDocument?.querySelector('#ai-start')");
            await Check("AI is a separate page with a workbench entry","!!document.querySelector('[data-page=ai]')&&!!"+D+".querySelector('#ai-entry-table')");
            string endpoint=args[Array.IndexOf(args,"--ai-mock-url")+1];
            var config=JsonSerializer.Deserialize<AiProject>(JsonSerializer.Serialize(_aiProject,AiProject.Json),AiProject.Json)!;
            config.Provider.BaseUrl=endpoint;config.Provider.Name=args.Contains("--ai-test-model")?"LM Studio":"Local test provider";config.Provider.Model=args.Contains("--ai-test-model")?args[Array.IndexOf(args,"--ai-test-model")+1]:"mock-model";config.Provider.ParameterMode="manual";config.Provider.OutputMode=args.Contains("--ai-test-model")?"auto":"prompt";config.Provider.ContextOverride=8192;config.Provider.InputBudget=4096;config.Provider.OutputBudget=2048;if(args.Contains("--ai-test-prompt"))config.Prompt=File.ReadAllText(args[Array.IndexOf(args,"--ai-test-prompt")+1]);config.Provider.RequestsPerMinute=600;
            await HandleAi(JsonSerializer.SerializeToElement(new{op="settings",config},AiProject.Json));
            await Wait("!"+D+".querySelector('#ai-start').disabled");
            await Eval(D+".querySelector('#ai-start').click()");
            await Wait(D+".querySelector('#ai-run-state').textContent.includes('完成')||"+D+".querySelector('#ai-run-state').textContent.includes('Complete')");
            await Check("model result remains a candidate before adoption","state.project.terms[0].translation===''");
            await Eval(D+".querySelector('#ai-accept').click()");
            await Wait("!"+D+".querySelector('#ai-apply-workbench').disabled");
            await Task.Delay(250);
            await Eval(D+".querySelector('#ai-apply-workbench').click()");
            await Wait("state.page==='texts'&&state.project.terms[0].translation.length>0");
            await Check("desktop roundtrip preserves Godot markers and existing text","textIssues(state.project.terms[0]).length===0&&state.project.terms[0].translation.includes('[b]{name}[/b]')&&state.project.terms[0].key==='100'&&state.project.terms[2].translation==='已有译文'");
            await Check("desktop AI apply creates history","!!state.project.lastTextOperation");
            await Eval("(async()=>{await rpc('ai',{op:'bound'});state.page='ai';render();})()");
            await Wait("!!document.querySelector('#ai-frame')?.contentDocument?.querySelector('#ai-start')");
            engine.Required().Terms.Add(new(){Original="Hello new",Key="400"});engine.Required().Save();
            await Eval(D+".querySelector('#ai-update-source').click()");
            await Wait(D+".querySelectorAll('#ai-entry-table tbody tr').length===4");
            await Check("AI source sync is available through the desktop UI",D+".querySelector('#ai-entry-table').textContent.includes('Hello new')");
            foreach(int width in new[]{1320,1020})
            foreach(string language in new[]{"zh-CN","en"})
            {
                Width=width;Height=width==1020?720:900;
                await Eval("I18n.set("+Q(language)+");state.page='ai';render()");
                await Wait("!!document.querySelector('#ai-frame')?.contentDocument?.querySelector('#ai-start')");
                foreach(string tab in new[]{"task","models","terms"})
                {
                    if(tab=="models")await Eval(D+".querySelector('#ai-global-settings').click()");
                    else await Eval("[..."+D+".querySelectorAll('.ai-tabs button')].find(b=>b.textContent.includes("+Q(tab=="task"?(language=="en"?"Translation":"翻译任务"):(language=="en"?"Glossary":"术语"))+"))?.click()");
                    await Task.Delay(150);
                    await Check("AI layout "+tab+" "+language+" "+width,D+".documentElement.scrollWidth<="+D+".documentElement.clientWidth&&document.documentElement.scrollWidth<=innerWidth");
                    using var image=File.Create(Path.Combine(output,$"ai-{tab}-{language}-{width}.png"));
                    await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
                }
            }
        }
        catch(Exception error){checks.Add(new{label="failure",pass=false,error=error.ToString()});}
        finally{Files.Save(Path.Combine(output,"ai-ui-report.json"),checks);}
    }
}
