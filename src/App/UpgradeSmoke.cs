using GodotLocalization;
using System.IO;
using System.Text.Json;

internal sealed partial class MainWindow
{
    async Task SmokeUpgrade(string output)
    {
        var checks=new List<object>();
        async Task Wait(string expression)
        {
            for(int i=0;i<120;i++){if(await browser.ExecuteScriptAsync(expression)=="true")return;await Task.Delay(100);}
            throw new Exception("UI wait timed out: "+expression+"; "+await browser.ExecuteScriptAsync("state.error"));
        }
        async Task Check(string label,string expression)
        {
            bool ok=await browser.ExecuteScriptAsync(expression)=="true";checks.Add(new{label,ok});if(!ok)throw new Exception(label);
        }
        try
        {
            string workspace=Path.Combine(output,"project");Directory.CreateDirectory(workspace);
            var p=new Project{Workspace=workspace,Source=Path.Combine(output,"project.godot"),GameExe="Game.exe",EngineMajor=4,EngineVersion="4.0",Terms=[new(){Original="Hello",Translation="Current",Key="a"},new(){Original="Welcome",Key="b"}]};
            p.Save();string incoming=Path.Combine(output,"old.csv");TextExchange.Write(incoming,[new(){Original="Hello",Translation="你好",Key="a"},new(){Original="Welcome",Translation="欢迎",Key="b"}]);
            await browser.ExecuteScriptAsync("window.upgradeReady=false;(async()=>{state.project=await rpc('open',{path:"+JsonSerializer.Serialize(p.ProjectFile)+"});state.page='texts';render();window.upgradeReady=true;})()");
            await Wait("window.upgradeReady===true");
            await Check("transfer controls rendered","!!document.querySelector('#maint-mode')&&!!document.querySelector('#maint-match')");
            await browser.ExecuteScriptAsync("migration.path="+JsonSerializer.Serialize(incoming)+";migration.mode='overwrite';state.disclosures={'text-transfer':true};render();document.querySelector('[data-action=maint-preview]').click()");
            await Wait("!state.busy&&migration.preview?.updated===2");
            await Check("preview leaves dictionary unchanged","state.project.terms[0].translation==='Current'&&document.querySelectorAll('.transfer-preview tbody tr').length===2");
            await browser.ExecuteScriptAsync("document.querySelector('[data-action=maint-apply]').click()");
            await Wait("!state.busy&&state.project.terms[1].translation==='欢迎'");
            await Check("apply creates history and export action","!!state.project.lastTextOperation&&!!document.querySelector('[data-action=maint-export]')");
            await browser.ExecuteScriptAsync("document.querySelector('[data-action=maint-undo]').click()");
            await Wait("!state.busy&&state.project.terms[0].translation==='Current'&&state.project.terms[1].translation===''");
            await Check("undo restores terms","state.project.lastTextOperation===null");
            await browser.ExecuteScriptAsync("state.page='extract';state.disclosures={'extraction-rules':true};render();document.querySelector('#rule-preset').value='ui';document.querySelector('#rule-paths').value='addons/*';document.querySelector('[data-action=rules-save]').click()");
            await Wait("!state.busy&&state.project.extractionRules.preset==='ui'");
            await Check("extraction rules persisted","state.project.extractionRules.excludePaths==='addons/*'");
            await browser.ExecuteScriptAsync("state.page='build';render();document.querySelector('#modProtection').value='loader-aes';window.protectionSaved=false;(async()=>{await configureBuild();window.protectionSaved=true;})()");
            await Wait("window.protectionSaved===true");
            await Check("protection selection persisted","state.project.modProtection==='loader-aes'");
            await browser.ExecuteScriptAsync("I18n.set('en');state.page='texts';render()");
            await Check("English maintenance controls","document.querySelector('[data-action=maint-preview]').textContent==='Preview transfer'");
            await Check("no horizontal page overflow","document.documentElement.scrollWidth<=innerWidth");
            await browser.ExecuteScriptAsync("state.page='build';render()");
            await Check("English protection controls","document.querySelector('#modProtection').selectedOptions[0].textContent==='AES-256 wrapped package'");
        }
        catch(Exception ex){checks.Add(new{label=ex.Message,ok=false});}
        finally{Files.Save(Path.Combine(output,"upgrade-ui-report.json"),checks);}
    }
}
