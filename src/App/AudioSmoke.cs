using GodotLocalization;
using System.IO;
using System.Text.Json;

internal sealed partial class MainWindow
{
    async Task SmokeAudio(string output)
    {
        var checks=new List<object>();string Q(string s)=>JsonSerializer.Serialize(s);
        async Task Eval(string code)=>await browser.ExecuteScriptAsync(code);
        async Task Wait(string code){for(int i=0;i<1000;i++){if(await browser.ExecuteScriptAsync(code)=="true")return;await Task.Delay(40);}throw new IOException("Audio UI timeout: "+code+" "+await browser.ExecuteScriptAsync("state.error"));}
        async Task Check(string name,string code){bool pass=await browser.ExecuteScriptAsync(code)=="true";checks.Add(new{name,pass});if(!pass)throw new IOException(name);}
        static void Wave(string path,double seconds)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);using var w=new BinaryWriter(File.Create(path));
            int count=(int)(24000*seconds);w.Write("RIFF"u8);w.Write(36+count*2);w.Write("WAVEfmt "u8);w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(24000);w.Write(48000);w.Write((short)2);w.Write((short)16);w.Write("data"u8);w.Write(count*2);
            for(int i=0;i<count;i++)w.Write((short)(Math.Sin(i*Math.PI*880/24000)*10000));
        }
        try
        {
            string source=Path.Combine(output,"source"),workspace=Path.Combine(output,"workspace"),wave=Path.Combine(output,"incoming","voice-000.wav");
            Files.Write(Path.Combine(source,"project.godot"),"config_version=5\n");Wave(wave,.75);
            for(int i=0;i<121;i++)Wave(Path.Combine(source,"voices",$"voice-{i:D3}.wav"),.1);
            var p=new Project{Workspace=workspace,Source=Path.Combine(source,"project.godot"),GameExe="AudioGame.exe",EngineVersion="4.8.0",Name="Audio workspace"};p.Save();
            await Eval("window.audioReady=false;(async()=>{state.project=await rpc('open',{path:"+Q(p.ProjectFile)+"});state.page='audio';render();window.audioReady=true;})()");
            await Wait("window.audioReady&&document.querySelector('[data-action=audio-scan]')&&!state.busy");
            await Check("audio navigation and empty state","!!document.querySelector('[data-page=audio]')&&!!document.querySelector('.audio-empty')");
            await Eval("document.querySelector('[data-action=audio-scan]').click()");
            await Wait("state.project.audio?.length===121&&!state.busy");
            await Check("paged audio inventory","document.querySelectorAll('[data-audio-id]').length===50&&!document.querySelector('[data-action=audio-page-next]').disabled&&document.querySelector('[data-action=audio-page-prev]').disabled");
            await Eval("document.querySelector('[data-action=audio-page-next]').click()");
            await Wait("state.audioPage===1");
            await Eval("{const s=document.querySelector('#audio-search');s.value='voice-120';s.dispatchEvent(new Event('input',{bubbles:true}));}");
            await Check("search spans pages","document.querySelectorAll('[data-audio-id]').length===1&&document.querySelector('[data-audio-id]').textContent.includes('voice-120')");
            await Eval("{const s=document.querySelector('#audio-search');s.value='voice-000';s.dispatchEvent(new Event('input',{bubbles:true}));document.querySelector('[data-audio-id]').click();}");
            await Wait("!!selectedAudio()");
            await Check("replacement controls disabled before assignment","document.querySelector('[data-action=audio-clear]').disabled&&document.querySelector('[data-action=audio-play-replacement]').disabled");
            await Eval("document.querySelector('[data-action=audio-play-original]').click()");
            await Wait("!!state.audioOriginal&&!state.busy&&document.querySelector('#audio-player-original').readyState>=2");
            await Check("original media decodes in WebView2","document.querySelector('#audio-player-original').duration>.09&&!document.querySelector('#audio-player-original').error");
            await Eval("{const f=document.createElement('input');f.id='audio-native-file';f.type='file';document.body.appendChild(f);}");
            using var dom=JsonDocument.Parse(await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.getDocument","{}"));
            using var query=JsonDocument.Parse(await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.querySelector",JsonSerializer.Serialize(new{nodeId=dom.RootElement.GetProperty("root").GetProperty("nodeId").GetInt32(),selector="#audio-native-file"})));
            await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.setFileInputFiles",JsonSerializer.Serialize(new{nodeId=query.RootElement.GetProperty("nodeId").GetInt32(),files=new[]{wave}}));
            await Eval("{const t=new DataTransfer();t.items.add(document.querySelector('#audio-native-file').files[0]);document.querySelector('[data-action=audio-import]').dispatchEvent(new DragEvent('drop',{bubbles:true,cancelable:true,dataTransfer:t}));}");
            await Wait("selectedAudio()?.hasReplacement&&!state.busy");
            await Check("native drop stages replacement","audioCount()===1&&selectedAudio().replacementSeconds>.74");
            await Eval("document.querySelector('[data-action=audio-play-replacement]').click()");
            await Wait("!!state.audioReplacement&&!state.busy&&document.querySelector('#audio-player-replacement').readyState>=2");
            await Check("replacement media decodes in WebView2","document.querySelector('#audio-player-replacement').duration>.74&&!document.querySelector('#audio-player-replacement').error");
            await Eval("document.querySelector('[data-audio-enabled]').click()");
            await Wait("audioCount()===0&&!state.busy");
            await Check("disabled assignment remains editable","selectedAudio().hasReplacement&&document.querySelector('[data-action=audio-package]').disabled");
            await Eval("document.querySelector('[data-audio-enabled]').click()");
            await Wait("audioCount()===1&&!state.busy");
            await Eval("window.audioMatched=false;(async()=>{state.audioMatches=await rpc('match-audio',{path:"+Q(Path.GetDirectoryName(wave)!)+"});render();window.audioMatched=true;})()");
            await Wait("window.audioMatched&&!state.busy");
            await Check("batch matches and conflicts have their own panel","state.audioMatches.filter(i=>!i.issue).length===1&&!!document.querySelector('.audio-match-panel')&&!document.querySelector('.audio-toolbar .audio-match-panel')&&!document.querySelector('.audio-match-panel details').open");
            await Eval("document.querySelector('[data-action=audio-apply]').click()");
            await Wait("!state.audioMatches&&!state.busy");
            foreach(string language in new[]{"zh-CN","en"})
            {
                await Eval("I18n.set("+Q(language)+");render()");
                await Check("audio heading follows language "+language,"document.querySelector('.topline h1').textContent.includes("+Q(language=="en"?"Audio localization":"音频汉化")+")");
                foreach(int width in new[]{1020,1320})
                {
                    Width=width;Height=720;await Task.Delay(100);
                    await Check("audio workspace fits "+language+" "+width,"document.documentElement.scrollWidth<=innerWidth&&document.querySelector('.audio-grid').getBoundingClientRect().height>150&&document.querySelector('.audio-library').scrollWidth<=document.querySelector('.audio-library').clientWidth");
                }
            }
            if(args.Contains("--capture-audio"))
            {
                Width=1320;Height=900;await Eval("I18n.set('zh-CN');state.audioSearch='';render()");await Task.Delay(150);
                using var image=File.Create(Path.Combine(output,"audio-page.png"));await browser.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,image);
            }
            await Eval("document.querySelector('[data-action=audio-package]').click()");
            await Wait("state.page==='build'");
            await Check("audio reaches unified packaging","document.querySelector('.package-summary').textContent.includes(I18n.language==='en'?'Audio replacements':'替换音频')");
            await Eval("window.audioReopened=false;(async()=>{state.project=await rpc('open',{path:"+Q(p.ProjectFile)+"});state.page='audio';render();window.audioReopened=true;})()");
            await Wait("window.audioReopened&&!state.busy");
            await Check("reopen keeps the enabled assignment","audioCount()===1");
            await Eval("audioSelect(state.project.audio.find(i=>i.hasReplacement).id);render();document.querySelector('[data-action=audio-clear]').click()");
            await Wait("audioCount()===0&&!state.busy");
            await Check("clear removes the persisted replacement","!state.project.audio.some(i=>i.hasReplacement)");
        }
        catch(Exception error){checks.Add(new{name="Audio UI",pass=false,error=error.ToString()});}
        finally{Files.Save(Path.Combine(output,"audio-ui.json"),checks);allowClose=true;Close();}
    }
}
