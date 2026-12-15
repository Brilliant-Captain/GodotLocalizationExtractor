using GodotLocalization;
using Microsoft.Web.WebView2.Core;
using System.IO;
using System.Text.Json;

internal sealed partial class MainWindow
{
    async Task SmokeEncrypted(string output)
    {
        var checks=new List<object>();
        string Q(string s)=>JsonSerializer.Serialize(s);
        async Task Wait(string js){for(int n=0;n<400;n++){if(await browser.ExecuteScriptAsync(js)=="true")return;await Task.Delay(60);}throw new IOException("Encrypted UI timeout: "+js+" "+await browser.ExecuteScriptAsync("state.error"));}
        async Task Check(string name,string js){bool pass=await browser.ExecuteScriptAsync(js)=="true";checks.Add(new{name,pass});if(!pass)throw new IOException("Encrypted UI check: "+name);}
        try
        {
            int n=Array.IndexOf(args,"--crypto-project");string project=Path.GetFullPath(args[n+1]);
            await browser.ExecuteScriptAsync("run(async()=>{state.project=await rpc('open',{path:"+Q(project)+"});syncProjectInput();state.page='extract';})");await Wait("!state.busy&&state.page==='extract'&&!!state.project");
            await browser.ExecuteScriptAsync("document.querySelector('[data-action=aes-detect]').click()");await Wait("!state.busy&&state.aesInfo?.encrypted===true");
            await Check("encrypted PCK verified by actual desktop workflow","state.aesInfo.resourceCount===state.project.resourceCount&&state.aesInfo.directoryEncrypted&&state.aesInfo.encryptedFiles===0&&state.aesInfo.keySource==='KeyDot'");
            await Check("key hidden by default","!state.aesKey&&!/[0-9a-f]{64}/i.test(document.querySelector('[data-aes-key]').textContent)");
            await browser.ExecuteScriptAsync("document.querySelector('[data-action=aes-show]').click()");await Wait("!state.busy&&!!state.aesKey");
            await Check("explicit key reveal has 64 hex digits","/^[0-9a-f]{64}$/i.test(state.aesKey)&&document.querySelector('[data-aes-key]').textContent==='0x'+state.aesKey");
            await Check("revealed key absent from logs and project metadata","!state.logs.join('').includes(state.aesKey)&&!JSON.stringify(state.project).includes(state.aesKey)");
            await Check("copy action is available","!!document.querySelector('[data-action=aes-copy]')");
            await browser.ExecuteScriptAsync("document.querySelector('[data-action=aes-hide]').click()");await Wait("!state.aesKey");
            await Check("hide removes key from rendered content","!/[0-9a-f]{64}/i.test(document.querySelector('[data-aes-key]').textContent)");
            foreach(string language in new[]{"zh-CN","en"})
            {
                await browser.ExecuteScriptAsync("I18n.set("+Q(language)+");render()");
                await Check("glass selected and primary backgrounds "+language,"getComputedStyle(document.querySelector('.nav.active')).backgroundColor.startsWith('rgba(')&&getComputedStyle(document.querySelector('.nav.active')).backdropFilter.includes('blur')&&getComputedStyle(document.querySelector('.primary')).backgroundColor.startsWith('rgba(')&&getComputedStyle(document.querySelector('.primary')).backgroundImage.includes('linear-gradient')");
                await Check("footer version text is centered "+language,"(()=>{const el=document.querySelector('.sidebar-footer span'),r=document.createRange();r.selectNodeContents(el);const a=r.getBoundingClientRect(),b=el.getBoundingClientRect();return Math.abs((a.left+a.right)-(b.left+b.right))<3;})()");
                if(language=="en")await Check("AES panel fully localized","!/[一-鿿]/.test(document.querySelector('.aes-pane').innerText)");
                using var file=File.Create(Path.Combine(output,"aes-"+language+".png"));await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
            }
            await browser.ExecuteScriptAsync("state.form.resourceKey='0'.repeat(64);document.querySelector('[data-disclosure=encrypted-resources]').open=true;document.querySelector('#resourceKey').value=state.form.resourceKey;document.querySelector('[data-action=aes-detect]').click()");
            await Wait("!state.busy&&!!state.error");await Check("wrong key cannot retain a verified result","!state.aesInfo&&!state.aesKey&&!!state.error");
            await browser.ExecuteScriptAsync("document.querySelector('#resourceKey').value='';document.querySelector('[data-action=aes-detect]').click()");await Wait("!state.busy&&state.aesInfo?.encrypted===true");
            await Check("automatic detection recovers after invalid input","state.error===''&&state.form.resourceKey===''");
            await browser.ExecuteScriptAsync("document.querySelector('[data-page=images]').click()");await Wait("state.page==='images'&&!state.busy");await Wait("document.querySelectorAll('.image-tile img').length>0");
            await Check("encrypted directory supports thumbnail gallery","state.project.images.length>0&&document.querySelectorAll('.image-tile img').length>0");
            await browser.ExecuteScriptAsync("document.querySelector('[data-image-id]').click()");await Wait("!state.busy&&!!state.imagePreview?.original");await Check("encrypted project image preview renders","!!document.querySelector('.image-previews img')");
            using(var shot=File.Create(Path.Combine(output,"encrypted-images.png")))await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,shot);
        }
        catch(Exception e){checks.Add(new{name="failure",pass=false,error=e.ToString()});}
        finally{Files.Save(Path.Combine(output,"encrypted-ui-report.json"),checks);}
    }
}
