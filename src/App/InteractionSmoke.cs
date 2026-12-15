using GodotLocalization;
using GodotLocalization.Ai;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

internal sealed partial class MainWindow
{
    async Task SmokeInteraction(string output)
    {
        var results=new List<object>();var times=new Dictionary<string,long>();
        string Q(string s)=>JsonSerializer.Serialize(s);
        const string D="document.querySelector('#ai-frame').contentDocument";
        async Task Eval(string code)=>await browser.ExecuteScriptAsync(code);
        async Task Wait(string code){for(int n=0;n<250;n++){if(await browser.ExecuteScriptAsync(code)=="true")return;await Task.Delay(40);}throw new IOException("Timeout: "+code+" "+await browser.ExecuteScriptAsync("({error:state.error,body:document.querySelector('#ai-frame')?.contentDocument?.body?.innerText.slice(0,500)})"));}
        async Task Check(string label,string code){bool pass=await browser.ExecuteScriptAsync(code)=="true";results.Add(new{label,pass});if(!pass)throw new IOException(label);}
        try
        {
            string workspace=Path.Combine(output,"workspace");Directory.CreateDirectory(workspace);
            var p=new Project{Workspace=workspace,Name="Example",Source=Path.Combine(output,"project.godot"),Terms=Enumerable.Range(0,2000).Select(i=>new Term{Original="Menu item "+i,Key=i.ToString()}).ToList()};p.Save();
            var ai=GodotAiAdapter.Create(p,p.Terms);ai.Provider.BaseUrl="http://127.0.0.1:9/v1";ai.Provider.Model="offline";ai.Provider.ParameterMode="auto";
            ai.Logs=Enumerable.Range(0,150).Select(i=>new AiLog{InputTokens=100,OutputTokens=20,Cost=0.1m,Status="ok"}).ToList();ai.Save();p.Save();
            await Eval("window.loaded=false;(async()=>{state.project=await rpc('open',{path:"+Q(p.ProjectFile)+"});window.loaded=true;})()");await Wait("window.loaded");
            var timer=Stopwatch.StartNew();await Eval("state.page='ai';render()");await Wait("!!document.querySelector('#ai-frame')?.contentDocument?.querySelector('#ai-start')");times["firstLoadMs"]=timer.ElapsedMilliseconds;
            await Wait("!"+D+".querySelector('#ai-start').disabled");
            await Eval("window.keptDocument="+D+";window.keptFrame=document.querySelector('#ai-frame');render()");
            await Check("rerender retains iframe context","window.keptDocument==="+D+"&&window.keptFrame===document.querySelector('#ai-frame')");
            await Eval("state.page='texts';render()");await Check("frame hides outside AI page","document.querySelector('#ai-frame').style.display==='none'");
            timer.Restart();await Eval("state.page='ai';render()");await Wait("document.querySelector('#ai-frame').style.display==='block'");times["returnMs"]=timer.ElapsedMilliseconds;
            await Check("navigation retains React document","window.keptDocument==="+D);
            await Eval("[..."+D+".querySelectorAll('.ai-tabs button')].find(b=>b.textContent.includes('用量')).click()");await Wait("!!"+D+".querySelector('#ai-total-tokens')");
            await Check("usage includes all 150 historical records",D+".querySelector('#ai-total-tokens').textContent.replaceAll(',','')==='18000'&&"+D+".querySelector('#ai-total-cost').textContent==='15.000000'");
            await Eval("I18n.set('en');render()");await Wait(D+".documentElement.lang==='en'");
            await Check("language changes without reload","window.keptDocument==="+D+"&&"+D+".querySelector('#ai-usage-summary').textContent.includes('Tokens / 词元')");
            await Eval(D+".querySelector('#ai-global-settings').click()");await Wait("!!"+D+".querySelector('#ai-model')");await Task.Delay(700);
            results.Add(new{label="model page avoids endpoint discovery",pass=!_aiWorker});if(_aiWorker)throw new IOException("Unexpected model request");
            await Eval("{const w=document.querySelector('#ai-frame').contentWindow,e="+D+".querySelector('#ai-model');Object.getOwnPropertyDescriptor(w.HTMLInputElement.prototype,'value').set.call(e,'unsaved-model');e.dispatchEvent(new w.Event('input',{bubbles:true}));}");
            await Eval("state.page='texts';render();state.page='ai';render()");await Task.Delay(250);
            await Check("unsaved model draft survives navigation",D+".querySelector('#ai-model').value==='unsaved-model'");
            string prompt=Path.Combine(output,"提示词 文件.md");Files.Write(prompt,"Preserve every placeholder.");
            await Eval("{const e=document.createElement('input');e.type='file';e.id='native-drop';e.style.display='none';document.body.appendChild(e);}");
            using var root=JsonDocument.Parse(await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.getDocument","{}"));int rootId=root.RootElement.GetProperty("root").GetProperty("nodeId").GetInt32();
            using var node=JsonDocument.Parse(await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.querySelector",JsonSerializer.Serialize(new{nodeId=rootId,selector="#native-drop"})));int nodeId=node.RootElement.GetProperty("nodeId").GetInt32();
            await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.setFileInputFiles",JsonSerializer.Serialize(new{nodeId,files=new[]{prompt}}));
            await Eval("{const w=document.querySelector('#ai-frame').contentWindow,d=new w.DataTransfer();d.items.add(document.querySelector('#native-drop').files[0]);"+D+".querySelector('#ai-translation-prompt').dispatchEvent(new w.DragEvent('drop',{bubbles:true,cancelable:true,dataTransfer:d}));}");
            await Wait(D+".querySelector('#ai-translation-prompt').value==='Preserve every placeholder.'");
            await Check("native file drop fills AI prompt",D+".querySelector('#ai-translation-prompt').value==='Preserve every placeholder.'");
            foreach(int width in new[]{1020,1320}){Width=width;await Task.Delay(150);await Check("frame fits window "+width,"document.querySelector('#ai-frame').getBoundingClientRect().right<=innerWidth+1&&"+D+".documentElement.scrollWidth<="+D+".documentElement.clientWidth");}
            await Eval("state.about=true;render()");await Check("about dialog stays above frame","document.querySelector('#ai-frame').style.display==='none'");
            await Check("About links to source and exposes updates","document.querySelector('[data-external=repository]').getAttribute('href')==='https://github.com/Brilliant-Captain/GodotLocalizationExtractor'&&!!document.querySelector('[data-update=check]')");
            await Eval("receiveUpdate({type:'updateState',status:'available',release:{version:'9.0.0',fileName:'GodotLocalizationExtractor.exe',bytes:1024,notes:'<b>Release notes</b>'}})");
            await Check("release notes render as plain text","!!document.querySelector('[data-update=download]')&&!document.querySelector('#application-update-panel b')");
            await Eval("receiveUpdate({type:'updateState',status:'downloading',release:applicationUpdate.release});receiveUpdate({type:'updateProgress',received:512,total:1024})");
            await Check("download progress and cancellation are available","document.querySelector('#application-update-panel progress').value===512&&!!document.querySelector('[data-update=cancel]')");
            await SmokeLocalization(output);
        }
        catch(Exception e){results.Add(new{label="interaction",pass=false,error=e.ToString()});}
        finally{Files.Save(Path.Combine(output,"interaction.json"),new{times,results});allowClose=true;Close();}
    }
}
