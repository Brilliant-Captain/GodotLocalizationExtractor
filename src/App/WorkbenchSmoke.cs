using GodotLocalization;
using Microsoft.Web.WebView2.Core;
using System.IO;
using System.Text.Json;

internal sealed partial class MainWindow
{
    async Task SmokeWorkbench(string output)
    {
        var checks=new List<object>();var audits=new List<object>();
        string Q(string value)=>JsonSerializer.Serialize(value);
        async Task Eval(string code)=>await browser.ExecuteScriptAsync(code);
        async Task Wait(string code){for(int n=0;n<300;n++){if(await browser.ExecuteScriptAsync(code)=="true")return;await Task.Delay(60);}throw new IOException("Timeout: "+code+" "+await browser.ExecuteScriptAsync("({error:state.error,query:state.queryError,page:state.page,busy:state.busy,font:previewFontError})"));}
        async Task Check(string name,string code){bool pass=await browser.ExecuteScriptAsync(code)=="true";checks.Add(new{name,pass});if(!pass)throw new IOException("UI assertion failed: "+name);}
        async Task Go(string page){await Eval("document.querySelector('[data-page=\""+page+"\"]').click()");await Wait("state.page==="+Q(page)+"&&!state.busy");if(page=="texts")await Wait("state.queryIndices!==null&&!state.queryError");}
        async Task Change(string selector,string value,string type="change"){await Eval("(()=>{const el=document.querySelector("+Q(selector)+");el.value="+Q(value)+";el.dispatchEvent(new Event("+Q(type)+",{bubbles:true}));})()");}
        try
        {
            string game=Path.Combine(output,"game"),workspace=Path.Combine(output,"project");Directory.CreateDirectory(game);Directory.CreateDirectory(workspace);
            string png=Path.Combine(output,"sample.png");File.WriteAllBytes(png,Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAwAAAAMCAYAAABWdVznAAAAHElEQVR4nGMU9TpezUACYCJFMQiMaiAGDIdQAgDW6wG5NuzYYwAAAABJRU5ErkJggg=="));
            string svg=Path.Combine(output,"unknown.svg");Files.Write(svg,"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"12\" height=\"12\"/>");
            string pack=Path.Combine(game,"game.pck");Pck.Write(pack,Enumerable.Range(0,65).Select(i=>("sample"+i.ToString("D2")+".png",png)).Append(("unknown.svg",svg)));
            var project=new Project{Workspace=workspace,Source=pack,GameExe=Path.Combine(game,"game.exe"),Name="WORKBENCH FIXTURE",Terms=Enumerable.Range(0,135).Select(i=>new Term{Key=i.ToString("D4"),Original="Line "+i.ToString("D3")+" {name}",Translation=i%2==0?"译文 "+i+" {name}":"",Context=i%2==0?"ui.tscn:3":"script.gd:2",Confidence=i%2==0?"ui":"candidate"}).ToList()};project.Save();
            await Eval("window.testReady=false;run(async()=>{state.project=await rpc('open',{path:"+Q(project.ProjectFile)+"});state.page='texts';state.queryIndices=null;window.testReady=true;})");await Wait("window.testReady&&!state.busy&&state.queryIndices?.length===135");
            await Check("text page bounded to 50 rows","document.querySelectorAll('[data-term]').length===50");
            await Change("#textPageJump","3","input");await Eval("document.querySelector('#textPageJump').dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true}))");await Wait("state.pageIndex===2");await Check("text page jump via Enter","document.querySelectorAll('[data-term]').length===35");
            await Change("#textPageJump","999","input");await Eval("document.querySelector('[data-action=jump]').click()");await Wait("!state.busy");await Check("page number clamped","state.pageIndex===2&&document.querySelector('#textPageJump').value==='3'");
            await Eval("state.filtersOpen=true;render()");await Change("#query-field","original");await Change("#search","Line 00","input");await Wait("state.queryIndices?.length===10");await Check("search resets page","state.pageIndex===0");
            await Change("#query-extension",".gd");await Wait("state.queryIndices?.length===5");await Check("combined source and search filter","termsFiltered().every(t=>t.context.endsWith('.gd:2'))");
            await Eval("document.querySelector('[data-action=query-save]').click()");await Wait("state.queryNotice==='筛选配置已保存。'");await Eval("document.querySelector('[data-action=query-reset]').click()");await Wait("state.queryIndices?.length===135");await Eval("document.querySelector('[data-action=query-load]').click()");await Wait("state.queryIndices?.length===5");
            await Check("reusable filter preset","state.search==='Line 00'&&state.textQuery.extension==='.gd'");
            await Eval("document.querySelector('[data-action=query-reset]').click()");await Wait("state.queryIndices?.length===135");await Change("#search","[","input");await Eval("document.querySelector('#query-regex').checked=true;document.querySelector('#query-regex').dispatchEvent(new Event('change'))");await Wait("!!state.queryError");await Check("invalid regex shown without breaking the UI","state.queryIndices.length===0&&document.querySelector('#query-message').textContent.length>0");
            await Eval("document.querySelector('[data-action=query-reset]').click()");await Wait("state.queryIndices?.length===135");
            await Check("named language list includes regional variants","localeOptions.length>=80&&localeOptions.some(o=>o[0]==='es_419')&&localeOptions.some(o=>o[0]==='zh_TW')");
            await Change("#targetLocalePreset","es_419");await Eval("document.querySelector('[data-action=save-locales]').click()");await Wait("!state.busy&&state.project.targetLocale==='es_419'");await Check("named language stores the correct code","document.querySelector('#targetLocale').value==='es_419'");
            await Eval("run(async()=>{state.project=await rpc('configure',{targetLocale:'zh_CN'});})");await Wait("!state.busy&&state.project.targetLocale==='zh_CN'");
            string csv=Path.Combine(output,"exported.csv");await Eval("window.csvDone=false;(async()=>{await rpc('export',{path:"+Q(csv)+",query:{search:'Line 00',field:'original'}});window.csvDone=true;})()");await Wait("window.csvDone&&!state.busy");
            if(TextExchange.Read(csv).Count!=10)throw new IOException("CSV exported row count mismatch");checks.Add(new{name="CSV filtered export through desktop RPC",pass=true});
            Files.Write(csv,"original,translation\r\n\"Line 001 {name}\",\"CSV, 多行\n{name}\"\r\n");await Eval("run(async()=>{state.project=await rpc('import',{path:"+Q(csv)+"});})");await Wait("!state.busy&&state.project.terms[1].translation.startsWith('CSV,')");await Check("CSV import rendered with newline","state.project.terms[1].translation.includes(String.fromCharCode(10)+'{name}')");
            await Go("images");await Eval("document.querySelector('[data-action=image-scan]').click()");await Wait("!state.busy&&state.project.images.length===66");await Wait("document.querySelectorAll('.image-tile img').length>=3");
            await Change("#imagePageJump","2","input");await Eval("document.querySelector('[data-action=image-jump]').click()");await Wait("state.imagePage===1");await Check("image page jump","document.querySelectorAll('[data-image-id]').length===6");
            await Change("#imagePageJump","1","input");await Eval("document.querySelector('[data-action=image-jump]').click()");await Wait("state.imagePage===0");
            await Eval("window.galleryBefore=document.querySelector('#image-gallery');galleryBefore.scrollTop=440;window.scrollBefore=galleryBefore.scrollTop;document.querySelectorAll('[data-image-id]')[18].click()");await Wait("!state.busy&&!!state.imagePreview?.original");
            await Check("image click preserves gallery DOM and scroll","document.querySelector('#image-gallery')===galleryBefore&&Math.abs(galleryBefore.scrollTop-scrollBefore)<=1&&scrollBefore>0");
            await Check("selected image updates detail","document.querySelector('#image-detail .image-path').textContent==='sample18.png'");
            await Change("#imageFilter","unsupported");await Wait("imageItems().length===1");await Check("unsupported image formats are visible","imageItems()[0].displayPath==='unknown.svg'&&!!imageItems()[0].issue");
            await Change("#imageFilter","all");await Go("font");
            foreach(string name in new[]{"times.ttf","msyh.ttc"})
            {
                string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts),name);if(!File.Exists(path))throw new IOException("Required font fixture missing: "+path);
                await Eval("run(async()=>{state.project=await rpc('configure',{font:"+Q(path)+"});previewFontPath='';state.fontResult=null;})");await Wait("!state.busy&&!previewFontLoading&&previewFontFace?.status==='loaded'");
                await Check("actual selected font loaded "+name,"document.fonts.has(previewFontFace)&&document.querySelector('#font-preview-text').style.fontFamily.includes('GlocSelectedFont')&&!previewFontError");
            }
            await Change("#fontSample","Custom 字体 sample","input");await Check("editable preview sample uses selected font","document.querySelector('#font-preview-text').textContent==='Custom 字体 sample'");
            await Eval("document.querySelector('[data-action=check-font]').click()");await Wait("!state.busy&&state.fontResult!==null&&!previewFontLoading");await Check("glyph coverage and preview are independent","state.fontResult.characters>0&&previewFontFace.status==='loaded'");
            using(var shot=File.Create(Path.Combine(output,"font-preview.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,shot);
            // Use an English-named font so a user path does not look like untranslated UI.
            foreach(string language in new[]{"en","zh-CN","en"})
            {
                await Eval("I18n.set("+Q(language)+");render();rpc('ui-language',{language:"+Q(language)+"})");await Wait("!state.busy");
                foreach(string page in new[]{"home","extract","texts","font","images","build","help"})
                {
                    await Go(page);if(page=="font")await Wait("!previewFontLoading");
                    await Check("layout fits "+page+" "+language,"document.documentElement.scrollWidth<=innerWidth");
                    if(language=="en")
                    {
                        string report=await browser.ExecuteScriptAsync("(()=>{const out=[];const walker=document.createTreeWalker(document.body,NodeFilter.SHOW_TEXT);let n;while(n=walker.nextNode()){const e=n.parentElement;if(e.closest('[data-user-content],.source-text,.source-list,.project-name,textarea,script,style,#uiLanguage')&&!e.closest('[data-ui-text]'))continue;if(/[一-鿿]/.test(n.textContent)&&n.textContent.trim())out.push(n.textContent.trim());}return [...new Set(out)];})()");audits.Add(new{page,language,untranslated=JsonSerializer.Deserialize<JsonElement>(report)});
                    }
                }
            }
            await Eval("state.logs=['[12:00] 图片扫描完成：66 张，65 张可处理。','[12:01] 文本包恢复：2387 项导入缺少资源，76 项依赖不全；本次省略了图片、音频、模型等非文本数据，该数字不是失败词条数。','[12:02] ERROR: fixture','[12:03] 正在取消任务，结束后可关闭窗口。'];state.error='正则表达式无效，请检查语法。';render()");
            await Check("errors and logs switch to English","!/[一-鿿]/.test(document.querySelector('#logs').textContent+document.querySelector('#error-area').textContent)");
            await Eval("I18n.set('zh-CN');render()");await Check("logs switch back to Chinese","document.querySelector('#logs').textContent.includes('图片扫描完成')&&document.querySelector('#logs').textContent.includes('组件报告错误')");
            await Go("texts");using(var shot=File.Create(Path.Combine(output,"texts.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,shot);
            Files.Save(Path.Combine(output,"localization-audit.json"),audits);
            bool clean=audits.All(a=>JsonSerializer.SerializeToElement(a).GetProperty("untranslated").GetArrayLength()==0);checks.Add(new{name="all pages free of untranslated Chinese UI in English",pass=clean});if(!clean)throw new IOException("Untranslated UI found; see localization-audit.json");
        }
        catch(Exception ex){checks.Add(new{name="failure",pass=false,error=ex.ToString()});}
        finally{Files.Save(Path.Combine(output,"workbench-report.json"),checks);Files.Save(Path.Combine(output,"localization-audit.json"),audits);}
    }
}
