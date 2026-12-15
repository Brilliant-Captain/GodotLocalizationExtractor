using GodotLocalization;
using Microsoft.Web.WebView2.Core;
using System.IO;
using System.Text.Json;

internal sealed partial class MainWindow
{
    async Task SmokeLayout(string output)
    {
        var checks=new List<object>();var measures=new List<object>();
        string Q(string s)=>JsonSerializer.Serialize(s);
        async Task Wait(string condition){for(int i=0;i<300;i++){if(await browser.ExecuteScriptAsync(condition)=="true")return;await Task.Delay(50);}throw new IOException("Layout timeout: "+condition);}
        async Task Check(string name,string js){bool pass=await browser.ExecuteScriptAsync(js)=="true";checks.Add(new{name,pass});if(!pass)throw new IOException("Layout assertion: "+name);}
        try
        {
            await browser.ExecuteScriptAsync("state.filtersOpen=false;state.disclosures={};state.logOpen=false;state.queryError='';state.error='';render()");
            int fi=Array.IndexOf(args,"--test-font");if(fi>=0)
            {
                await browser.ExecuteScriptAsync("run(async()=>{state.project=await rpc('configure',{font:"+Q(args[fi+1])+"});state.page='font';state.fontResult=null;previewFontPath='';state.fontSample='汉化测试 字体预览\\nFont preview 0123456789';})");
                await Wait("!state.busy&&!previewFontLoading&&previewFontFace?.status==='loaded'");
                await Check("user selected font has a real loaded face","document.fonts.has(previewFontFace)&&previewFontNormalized&&!previewFontError");
                using(var image=File.Create(Path.Combine(output,"hei-preview.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,image);
            }
            foreach(var (width,height) in new[]{(1320,900),(1020,720)})
            {
                Width=width;Height=height;await Task.Delay(180);
                foreach(string language in new[]{"zh-CN","en"})
                foreach(string page in new[]{"home","extract","texts","font","images","build","help"})
                {
                    await browser.ExecuteScriptAsync("I18n.set("+Q(language)+");state.page="+Q(page)+";render()");await Wait("!state.busy");if(page=="font")await Wait("!previewFontLoading");if(page=="texts")await Wait("state.queryIndices!==null");await Task.Delay(80);
                    string label=page+" "+language+" "+width;
                    await Check("no window overflow "+label,"document.documentElement.scrollWidth<=innerWidth&&document.documentElement.scrollHeight<=innerHeight");
                    await Check("two-line footer stays visible "+label,"(()=>{const f=document.querySelector('.sidebar-footer'),a=f.querySelector('strong').getBoundingClientRect(),b=f.querySelector('span').getBoundingClientRect();return b.top>=a.bottom&&b.bottom<=innerHeight&&f.textContent.includes('v'+state.version);})()");
                    await Check("no repeated workflow strip "+label,"!document.querySelector('.steps')");
                    await Check("glass active background and centered version "+label,"getComputedStyle(document.querySelector('.nav.active')).backgroundColor.startsWith('rgba(')&&getComputedStyle(document.querySelector('.nav.active')).backdropFilter.includes('blur')&&getComputedStyle(document.querySelector('.sidebar-footer span')).textAlign==='center'");
                    await Check("Godot blue theme and retained sidebar "+label,"getComputedStyle(document.documentElement).getPropertyValue('--accent').trim()==='#478cbf'&&getComputedStyle(document.querySelector('.sidebar')).backgroundColor==='rgb(37, 43, 51)'");
                    if(page=="home")await Check("distinct overview action labels "+label,"new Set([...document.querySelectorAll('.route-list strong')].map(e=>e.textContent)).size===4");
                    if(page=="texts")await Check("text list gets working space "+label,"document.querySelector('.table-wrap').getBoundingClientRect().height>=250&&document.querySelector('.pagination').getBoundingClientRect().bottom<=innerHeight");
                    if(page=="images")await Check("thumbnail cards retain actual size "+label,"document.querySelector('.thumbnail-frame').getBoundingClientRect().height>=100&&document.querySelector('.thumbnail-name').getBoundingClientRect().height>=30&&document.querySelector('.image-tile').getBoundingClientRect().height>=175");
                    if(page=="images")await Check("gallery and page controls visible "+label,"document.querySelector('#image-gallery').getBoundingClientRect().height>=250&&document.querySelector('.image-pager').getBoundingClientRect().bottom<=innerHeight");
                    string value=await browser.ExecuteScriptAsync("({page:state.page,width:innerWidth,height:innerHeight,visibleText:document.querySelector('#view').innerText.length,viewHeight:document.querySelector('#view').clientHeight,bodyOverflow:document.documentElement.scrollWidth-innerWidth})");measures.Add(JsonSerializer.Deserialize<JsonElement>(value));
                    if(page=="texts")await browser.ExecuteScriptAsync("document.querySelector('#filter').focus()");
                    if(page=="build")await browser.ExecuteScriptAsync("document.querySelector('#modProtection').focus()");
                    using(var shot=File.Create(Path.Combine(output,$"layout-{page}-{language}-{width}.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,shot);
                    if(page=="texts")
                    {
                        await browser.ExecuteScriptAsync("document.querySelector('[data-disclosure=text-transfer]').open=true");
                        await Task.Delay(100);
                        using(var expanded=File.Create(Path.Combine(output,$"layout-transfer-{language}-{width}.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,expanded);
                        await browser.ExecuteScriptAsync("document.querySelector('[data-disclosure=text-transfer]').open=false");
                    }
                }
            }
            await browser.ExecuteScriptAsync("I18n.set('zh-CN');state.page='texts';render()");await Wait("state.queryIndices!==null");
            await browser.ExecuteScriptAsync("document.querySelector('[data-term]').click()");await Wait("!!document.querySelector('#translation')&&!state.busy");
            await browser.ExecuteScriptAsync("document.querySelector('#translation').value='Draft {name}';document.querySelector('[data-action=toggle-log]').click();document.querySelector('[data-action=clear-log]').click()");
            await Check("log drawer preserves translation draft","document.querySelector('#translation').value==='Draft {name}'&&document.querySelector('.log-card').classList.contains('is-open')");
            await browser.ExecuteScriptAsync("document.querySelector('[data-action=save-term]').click()");await Wait("!state.busy");
        }
        catch(Exception e){checks.Add(new{name="failure",pass=false,error=e.ToString()});}
        finally{Files.Save(Path.Combine(output,"layout-report.json"),new{checks,measures});}
    }
}
