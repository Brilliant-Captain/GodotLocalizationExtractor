using GodotLocalization;
using Microsoft.Web.WebView2.Core;
using System.IO;
using System.Text.Json;

internal sealed partial class MainWindow
{
    async Task SmokeRevision(string output)
    {
        var checks=new List<object>();
        string Q(string value)=>JsonSerializer.Serialize(value);
        async Task WaitFor(string expression)
        {
            for(int n=0;n<120;n++)
            {
                if(await browser.ExecuteScriptAsync(expression) is "true")return;
                await Task.Delay(75);
            }
            string state=await browser.ExecuteScriptAsync("({error:state.error,busy:state.busy,page:state.page})");
            throw new IOException("UI condition timed out: "+expression+" "+state);
        }
        async Task Check(string name,string expression)
        {
            bool pass=await browser.ExecuteScriptAsync(expression) is "true";
            checks.Add(new{name,pass});if(!pass)throw new IOException("UI assertion failed: "+name);
        }
        async Task Go(string page)
        {
            await browser.ExecuteScriptAsync($"document.querySelector('[data-page=\"{page}\"]').click()");
            await WaitFor($"state.page==={Q(page)}&&!state.busy");
        }
        async Task Drop(string path,string selector,string condition)
        {
            string result=await browser.ExecuteScriptAsync("(()=>{const e=document.querySelector("+Q(selector)+");if(!e)throw Error('missing target');e.scrollIntoView({block:'center'});const r=e.getBoundingClientRect();return {x:r.left+Math.min(30,r.width/2),y:r.top+Math.min(18,r.height/2)};})()");
            var point=JsonSerializer.Deserialize<JsonElement>(result);
            foreach(string phase in new[]{"dragEnter","dragOver","drop"})
            {
                await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchDragEvent",JsonSerializer.Serialize(new{type=phase,x=point.GetProperty("x").GetDouble(),y=point.GetProperty("y").GetDouble(),data=new{items=Array.Empty<object>(),files=new[]{path},dragOperationsMask=1}}));
                await Task.Delay(100);
            }
            await WaitFor(condition);await WaitFor("!state.busy");
        }
        try
        {
            foreach(string language in new[]{"zh-CN","en"})
            {
                await browser.ExecuteScriptAsync("document.getElementById('uiLanguage').value="+Q(language)+";document.getElementById('uiLanguage').dispatchEvent(new Event('change',{bubbles:true}))");
                await WaitFor("document.documentElement.lang==="+Q(language)+"&&!state.busy");
                await Check("language selector in sidebar "+language,"!!document.querySelector('.sidebar-language #uiLanguage')");
                await Check("brand contains only selected language "+language,"document.querySelector('.brand strong').textContent==="+Q(language=="en"?"Godot Localization Extractor":"Godot 本地化提取器"));
                await Check("Godot SVG loaded "+language,"document.querySelector('.brand img').naturalWidth>0&&document.querySelector('.brand img').getAttribute('src').endsWith('godot.svg')");
                await Check("two-line name and version footer "+language,"document.querySelector('.sidebar-footer strong').textContent==='GodotLocalizationExtractor'&&document.querySelector('.sidebar-footer span').textContent==='v'+state.version&&!document.querySelector('.top-actions .badge')");
                await Check("window title "+language,Q(Title)+"==="+Q(language=="en"?"Godot Localization Extractor":"Godot 本地化提取器"));
                if(Icon==null)throw new IOException("Window icon missing.");checks.Add(new{name="window icon "+language,pass=true});
                using(var shot=File.Create(Path.Combine(output,"home-"+language+".png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,shot);
                await browser.ExecuteScriptAsync("document.getElementById('about-button').click()");await WaitFor("!!document.querySelector('#about-dialog[open]')&&!state.busy");
                await Check("About team and license "+language,"!!document.querySelector('#about-dialog .about-team')&&document.querySelector('.license-body').textContent.includes('MIT License')");
                await Check("no open-source marketing "+language,"!document.body.innerText.includes('为开源维护而设计')&&!document.body.innerText.includes('Built for open-source maintenance')");
                using(var shot=File.Create(Path.Combine(output,"about-"+language+".png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,shot);
                await browser.ExecuteScriptAsync("document.querySelector('[data-action=\"close-about\"]').click()");await WaitFor("!state.about");
            }
            string fixture=Path.Combine(output,"fixtures");Directory.CreateDirectory(fixture);
            string game=Path.Combine(fixture,"Game");Directory.CreateDirectory(game);
            string scene=Path.Combine(fixture,"scene.tscn");Files.Write(scene,"[gd_scene format=3]\n[node name=\"UI\" type=\"Label\"]\ntext = \"ORIGINAL\"\n");
            string exe=Path.Combine(game,"Game.exe"),pack=Path.Combine(game,"Game.pck");Files.Write(exe,"fixture, not executable");string image=Path.Combine(fixture,"sample.png");File.WriteAllBytes(image,Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAwAAAAMCAYAAABWdVznAAAAHElEQVR4nGMU9TpezUACYCJFMQiMaiAGDIdQAgDW6wG5NuzYYwAAAABJRU5ErkJggg=="));Pck.Write(pack,new[]{("main.tscn",scene)}.Concat(Enumerable.Range(0,65).Select(n=>("sample"+n.ToString("D2")+".png",image))));
            string workspace=Path.Combine(fixture,"Project");Directory.CreateDirectory(workspace);
            var project=new Project{Workspace=workspace,Source=pack,GameExe=exe,Name="DROP FIXTURE",Terms=[new(){Key="1",Original="ORIGINAL",Translation="",Context="fixture"}]};project.Save();
            string font=Path.Combine(fixture,"Font.ttf");Files.Write(font,"path routing fixture");
            string dictionary=Path.Combine(fixture,"translations.json");Files.Save(dictionary,new[]{new Term{Original="ORIGINAL",Translation="IMPORTED BY DROP"}});
            string destination=Path.Combine(fixture,"Output");Directory.CreateDirectory(destination);
            string empty=Path.Combine(fixture,"Empty");Directory.CreateDirectory(empty);
            await Drop(workspace,"h1","state.project?.name==='DROP FIXTURE'");checks.Add(new{name="native project folder drop",pass=true});
            await Drop(dictionary,"h1","state.project?.terms[0].translation==='IMPORTED BY DROP'");checks.Add(new{name="native JSON dictionary drop",pass=true});
            await Drop(font,"h1","state.project?.font==="+Q(font));checks.Add(new{name="native font file drop",pass=true});
            await Go("build");await Drop(destination,"#output","state.project?.output==="+Q(destination));checks.Add(new{name="native output directory drop",pass=true});
            await Drop(exe,"#gameExe","document.querySelector('#gameExe')?.value==="+Q(exe));checks.Add(new{name="native game EXE field drop",pass=true});
            await Check("legacy deployment selector removed","!document.getElementById('deploymentMode')");
            await Go("images");
            await browser.ExecuteScriptAsync("document.querySelector('[data-action=\"image-scan\"]').click()");
            await WaitFor("!state.busy&&state.project.images.length===65");
            await WaitFor("document.querySelectorAll('.image-tile img').length>=6");
            await Check("thumbnail gallery page bounded","document.querySelectorAll('[data-image-id]').length===60");
            await browser.ExecuteScriptAsync("document.querySelector('[data-action=\"image-next\"]').click()");
            await WaitFor("state.imagePage===1&&document.querySelectorAll('[data-image-id]').length===5");
            await Check("gallery next page","document.querySelectorAll('[data-image-id]').length===5");
            await browser.ExecuteScriptAsync("document.getElementById('imageSearch').value='sample64.png';document.getElementById('imageSearch').dispatchEvent(new Event('input',{bubbles:true}))");
            await WaitFor("document.querySelectorAll('[data-image-id]').length===1");
            await Check("gallery search updates without duplicate handlers","imageItems().length===1");
            await browser.ExecuteScriptAsync("document.querySelector('[data-image-id]').click()");
            await WaitFor("!state.busy&&!!state.imagePreview?.original");
            await WaitFor("document.querySelector('.image-previews img')?.naturalWidth>0");
            await Check("image preview rendered","document.querySelector('.image-previews img').naturalWidth===12");
            await Check("image import and export actions available","!!document.querySelector('[data-action=\"image-import\"]')&&!!document.querySelector('[data-action=\"image-export\"]')");
            foreach(string language in new[]{"zh-CN","en"})
            {
                await browser.ExecuteScriptAsync("I18n.set("+Q(language)+");render()");
                await Check("image page localized "+language,"document.querySelector('h1').textContent==="+Q(language=="en"?"Image localization":"图片汉化"));
                await Check("image page fits window "+language,"document.documentElement.scrollWidth<=innerWidth");
            }
            await Go("extract");await Drop(exe,"#source","state.info?.source==="+Q(pack));checks.Add(new{name="native game EXE sidecar drop",pass=true});
            await Drop(empty,"#workspace","state.form.workspace==="+Q(empty));checks.Add(new{name="native workspace directory drop",pass=true});
            await Drop(project.ProjectFile,"[data-action=\"open\"]","state.page==='home'&&state.project?.name==='DROP FIXTURE'");checks.Add(new{name="native project file drop",pass=true});
            await Check("native drop result has no error","state.error===''");
            using(var shot=File.Create(Path.Combine(output,"drop-result.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,shot);
        }
        catch(Exception ex){checks.Add(new{name="failure",pass=false,error=ex.ToString()});throw;}
        finally
        {
            Files.Save(Path.Combine(output,"revision-report.json"),checks);
            await browser.ExecuteScriptAsync("I18n.set('zh-CN')");
        }
    }
}
