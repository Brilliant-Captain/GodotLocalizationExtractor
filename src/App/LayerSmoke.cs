using GodotLocalization;
using Microsoft.Web.WebView2.Core;
using System.IO;
using System.Text.Json;

internal sealed partial class MainWindow
{
    async Task SmokeLayers(string output)
    {
        var checks=new List<object>();
        async Task Wait(string js){for(int n=0;n<300;n++){if(await browser.ExecuteScriptAsync(js)=="true")return;await Task.Delay(60);}throw new IOException("Layer UI timeout: "+js+" "+await browser.ExecuteScriptAsync("state.error"));}
        async Task Check(string name,string js){bool ok=await browser.ExecuteScriptAsync(js)=="true";checks.Add(new{name,pass=ok});if(!ok)throw new IOException("Layer UI check: "+name);}
        try
        {
            int at=Array.IndexOf(args,"--layer-project");string path=JsonSerializer.Serialize(Path.GetFullPath(args[at+1]));
            await browser.ExecuteScriptAsync("run(async()=>{state.project=await rpc('open',{path:"+path+"});state.page='images';state.imageSelected=null;state.imageSearch='';state.imageFilter='all';})");await Wait("!state.busy&&state.page==='images'&&!!state.project");
            await browser.ExecuteScriptAsync("document.querySelector('[data-image-id=\"'+state.project.images.find(i=>i.isArray).id+'\"]').click()");await Wait("!state.busy&&state.imagePreview?.layer===0");
            await Check("array exposes layer selector","document.querySelector('#imageLayer').options.length===4");
            await browser.ExecuteScriptAsync("window.layerGallery=document.querySelector('#image-gallery');document.querySelector('#imageLayer').value='1';document.querySelector('#imageLayer').dispatchEvent(new Event('change'))");await Wait("!state.busy&&state.imagePreview?.layer===1");
            await Check("layer selection preserves gallery","document.querySelector('#image-gallery')===layerGallery");
            await Check("edited HDR layer preview is available","!!state.imagePreview.original&&!!state.imagePreview.replacement&&state.imagePreview.isHdr");
            foreach(string language in new[]{"zh-CN","en"})
            {
                await browser.ExecuteScriptAsync("I18n.set("+JsonSerializer.Serialize(language)+");render()");await Wait("!state.busy");await Check("layer controls fit "+language,"document.documentElement.scrollWidth<=innerWidth&&!!document.querySelector('[data-action=image-export]')&&!!document.querySelector('[data-action=image-import]')");
                if(language=="en")await Check("layer labels localized","!/[一-鿿]/.test(document.querySelector('.layer-picker').textContent)&&!/[一-鿿]/.test(document.querySelector('#image-detail .button-row').textContent)");
                using var file=File.Create(Path.Combine(output,"layers-"+language+".png"));await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
            }
            await browser.ExecuteScriptAsync("I18n.set('en');state.page='help';render();document.querySelectorAll('#view details').forEach(e=>e.open=true)");
            await Check("help contains only general usage text","document.querySelector('#view').innerText.length>0&&!/[A-Z]:[\\\\/]/.test(document.querySelector('#view').innerText)");
            using(var file=File.Create(Path.Combine(output,"help.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
        }
        catch(Exception e){checks.Add(new{name="failure",pass=false,error=e.ToString()});}
        finally{Files.Save(Path.Combine(output,"layers-ui-report.json"),checks);}
    }
}
