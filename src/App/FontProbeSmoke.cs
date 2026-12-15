using GodotLocalization;
using System.IO;
using System.Text.Json;

internal sealed partial class MainWindow
{
    async Task SmokeFonts(string output)
    {
        var messages=new List<JsonElement>();
        var receiver=browser.CoreWebView2.GetDevToolsProtocolEventReceiver("Log.entryAdded");
        receiver.DevToolsProtocolEventReceived+=(_,e)=>messages.Add(JsonDocument.Parse(e.ParameterObjectAsJson).RootElement.Clone());
        await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("Log.enable","{}");
        var paths=new List<string>();for(int n=0;n<args.Length-1;n++)if(args[n]=="--test-font")paths.Add(args[n+1]);
        var results=new List<object>();
        foreach(string path in paths)
        {
            var info=JsonSerializer.SerializeToElement(FontPreview.Read(path),Files.Json);File.WriteAllBytes(Path.Combine(output,"prepared-"+results.Count+".ttf"),Convert.FromBase64String(info.GetProperty("data").GetString()!));
            string data=info.GetRawText();
            await browser.ExecuteScriptAsync("window.fontProbeDone=false;window.fontProbe={};(async()=>{try{const f="+data+";const face=await new FontFace('Probe',Uint8Array.from(atob(f.data),c=>c.charCodeAt(0))).load();document.fonts.add(face);window.fontProbe={ok:true,status:face.status};}catch(e){window.fontProbe={ok:false,error:e.message};}finally{window.fontProbeDone=true;}})()");
            for(int n=0;n<300;n++){if(await browser.ExecuteScriptAsync("window.fontProbeDone")=="true")break;await Task.Delay(50);}
            string result=await browser.ExecuteScriptAsync("window.fontProbe");results.Add(new{path,result=JsonSerializer.Deserialize<JsonElement>(result)});
        }
        Files.Save(Path.Combine(output,"font-probe.json"),new{results,messages});
    }
}
