using GodotLocalization;
using System.IO;
using System.Text.Json;

internal sealed partial class MainWindow
{
    async Task SmokeLocalization(string output)
    {
        var checks=new List<object>();
        string Q(string s)=>JsonSerializer.Serialize(s);
        async Task Eval(string code)=>await browser.ExecuteScriptAsync(code);
        string Residual(string root)=>"(()=>{const root="+root+";return [...root.querySelectorAll('*')].filter(e=>e.getClientRects().length&&!e.closest('[data-user-content],script,style,textarea,option,input,.source-text,.source-list,.project-name,#font-preview-text,.license-body')).flatMap(e=>[...e.childNodes].filter(n=>n.nodeType===3).map(n=>n.textContent.trim())).filter(s=>/[一-鿿]/.test(s.replaceAll('词元',''))).slice(0,40)})()";
        foreach(string language in new[]{"zh-CN","en"})
        {
            await Eval("I18n.set("+Q(language)+");state.about=false;state.project.warnings=['请先预览本次迁移。'];state.error='Unsupported file type for this field.';state.logs=['[12:00:00] AI 任务已创建：42 条词条。','[12:00:01] 工程已创建：Example'];state.logOpen=true");
            await HandleLanguage(language);
            foreach(string page in new[]{"home","extract","texts","font","images","build","help"})
            {
                await Eval("state.page="+Q(page)+";render()");await Task.Delay(80);
                string error=await browser.ExecuteScriptAsync("document.querySelector('#error-area').textContent");
                bool translated=error.Contains(language=="en"?"Unsupported file type":"此输入框不支持该文件格式");
                string residual=language=="en"?await browser.ExecuteScriptAsync(Residual("document.querySelector('#app')")):"[]";
                checks.Add(new{page,language,errorTranslated=translated,residual=JsonSerializer.Deserialize<JsonElement>(residual)});
            }
            await Eval("state.error='';state.page='ai';render()");await Task.Delay(200);
            const string D="document.querySelector('#ai-frame').contentDocument";
            await Eval("forwardAi({type:'aiError',text:'Unsupported file type for this field.'})");await Task.Delay(80);
            for(int tab=0;tab<6;tab++)
            {
                await Eval(D+".querySelectorAll('.ai-tabs button')["+tab+"].click()");await Task.Delay(100);
                string residual=language=="en"?await browser.ExecuteScriptAsync(Residual(D)):"[]";
                checks.Add(new{page="ai",tab,language,residual=JsonSerializer.Deserialize<JsonElement>(residual)});
            }
            await Eval("state.about=true;render()");await Task.Delay(50);
            string about=language=="en"?await browser.ExecuteScriptAsync(Residual("document.querySelector('#about-dialog')")):"[]";
            checks.Add(new{page="about",language,residual=JsonSerializer.Deserialize<JsonElement>(about),nativeLanguage=english?"en":"zh-CN"});
        }
        Files.Save(Path.Combine(output,"localization.json"),checks);
    }
    Task HandleLanguage(string language)
    {
        english=language=="en";GodotLocalization.Ai.UiLanguage.Current=language;return Task.CompletedTask;
    }
}
