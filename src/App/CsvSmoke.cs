using GodotLocalization;
using System.IO;
using System.Text;
using System.Text.Json;

internal sealed partial class MainWindow
{
    async Task SmokeCsv(string output)
    {
        var checks=new List<object>();string Q(string s)=>JsonSerializer.Serialize(s);
        async Task Eval(string code)=>await browser.ExecuteScriptAsync(code);
        async Task Wait(string code){for(int i=0;i<250;i++){if(await browser.ExecuteScriptAsync(code)=="true")return;await Task.Delay(40);}throw new IOException("CSV UI timeout: "+code+" "+await browser.ExecuteScriptAsync("({error:state.error,notice:textImport.notice})"));}
        async Task Check(string name,string code){bool pass=await browser.ExecuteScriptAsync(code)=="true";checks.Add(new{name,pass});if(!pass)throw new IOException(name);}
        try
        {
            string workspace=Path.Combine(output,"workspace");Directory.CreateDirectory(workspace);
            var project=new Project{Workspace=workspace,Name="CSV example",Terms=Enumerable.Range(0,140).Select(i=>new Term{Key=i.ToString(),Original="Line "+i,Translation="Old "+i,Context="menu:"+i}).ToList()};project.Save();
            await Eval("window.csvReady=false;(async()=>{state.project=await rpc('open',{path:"+Q(project.ProjectFile)+"});state.page='texts';state.search='Line 0';render();window.csvReady=true;})()");await Wait("window.csvReady&&!state.busy&&state.queryIndices?.length===1");
            await Check("whole import and explicit UTF-8 export controls","!!document.querySelector('[data-action=import-all]')&&document.querySelector('[data-action=export-csv]').textContent.includes('UTF-8')");
            string exported=Path.Combine(output,"exported.csv");await Eval("window.exportReady=false;(async()=>{await rpc('export',{path:"+Q(exported)+"});window.exportReady=true;})()");await Wait("window.exportReady&&!state.busy");
            bool bom=File.ReadAllBytes(exported).AsSpan().StartsWith(new byte[]{239,187,191});checks.Add(new{name="desktop export has UTF-8 BOM",pass=bom});if(!bom)throw new IOException("Missing BOM");
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);string incoming=Path.Combine(output,"译文.csv");
            File.WriteAllText(incoming,"original;翻译\r\nLine 0;你好\r\nLine 120;跨页译文\r\nLine 1;\r\nMissing;未匹配\r\n",Encoding.GetEncoding(54936));
            await Eval("{const input=document.createElement('input');input.id='csv-native-file';input.type='file';document.body.appendChild(input);}");
            using var doc=JsonDocument.Parse(await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.getDocument","{}"));int rootId=doc.RootElement.GetProperty("root").GetProperty("nodeId").GetInt32();
            using var node=JsonDocument.Parse(await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.querySelector",JsonSerializer.Serialize(new{nodeId=rootId,selector="#csv-native-file"})));int nodeId=node.RootElement.GetProperty("nodeId").GetInt32();
            await browser.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.setFileInputFiles",JsonSerializer.Serialize(new{nodeId,files=new[]{incoming}}));
            await Eval("{const transfer=new DataTransfer();transfer.items.add(document.querySelector('#csv-native-file').files[0]);document.querySelector('[data-action=import-all]').dispatchEvent(new DragEvent('drop',{bubbles:true,cancelable:true,dataTransfer:transfer}));}");
            await Wait("textImport.report?.updated===2&&!state.busy");
            await Check("native drop imports beyond filter and current page","state.project.terms[120].translation==='跨页译文'&&state.project.terms[1].translation==='Old 1'&&state.search==='Line 0'&&textImport.report.encoding==='gb18030'&&textImport.report.delimiter==='semicolon'");
            await Check("import summary and undo visible","!!document.querySelector('#text-import-result')&&!!document.querySelector('[data-action=import-undo]')");
            await Check("feedback is outside the options toolbar","!document.querySelector('.workbench-options #text-import-result')&&document.querySelector('#text-import-result').parentElement.classList.contains('text-workspace')");
            await Check("detailed counts are initially collapsed","!document.querySelector('#text-import-details').open&&document.querySelector('#text-import-result').getBoundingClientRect().height<150");
            await Eval("document.querySelector('#text-import-details').open=true");await Check("counts can be expanded","document.querySelector('.import-feedback-statistics').getBoundingClientRect().height>0");
            await Eval("document.querySelector('#text-import-details').open=false");

            await Eval("document.querySelector('[data-action=import-undo]').click()");await Wait("!state.busy&&state.project.terms[120].translation==='Old 120'");
            await Eval("document.querySelector('#import-clear-empty').checked=true;document.querySelector('#import-clear-empty').dispatchEvent(new Event('change'));window.importReady=false;run(async()=>{await importAllText("+Q(incoming)+");window.importReady=true;})");await Wait("window.importReady&&!state.busy");
            await Check("optional clear-empty applies explicitly","state.project.terms[1].translation===''");
            File.WriteAllText(incoming,"original,translation\nLine 0,\"broken\"quote\n",new UTF8Encoding(true));
            await Eval("window.importReady=false;run(async()=>{try{await importAllText("+Q(incoming)+");}finally{window.importReady=true;}})");await Wait("window.importReady&&!state.busy&&!!state.error");
            await Check("quote error preserves all prior translations","state.project.terms[0].translation==='你好'&&state.error.includes('line 2')");

            File.WriteAllText(incoming,"original,translation,sources\nLine 2,,[\"ui.csv:3\"]\n",new UTF8Encoding(true));
            await Eval("textImport.clearEmpty=false;window.emptyReady=false;run(async()=>{await importAllText("+Q(incoming)+");window.emptyReady=true;})");await Wait("window.emptyReady&&!state.busy");
            await Check("empty import reports no translations instead of success","textImport.report.updated===0&&document.querySelector('#text-import-result').textContent.includes('没有导入译文')&&!document.querySelector('#text-import-result').textContent.includes('已导入全部文本')");
            await Eval("state.error='CSV 第 2 行、第 17 列：结束引号后有多余字符；这不是 BOM 编码错误。 / CSV line 2, column 17: Unexpected text after a closing quote. This is not a BOM encoding error.'");
            foreach(string language in new[]{"en","zh-CN"}){
                await Eval("I18n.set("+Q(language)+");render()");await Task.Delay(80);
                await Check("CSV error uses active language "+language,language=="en"?"document.querySelector('#error-area').textContent.includes('CSV line 2')&&!/[一-鿿]/.test(document.querySelector('#error-area').textContent)":"document.querySelector('#error-area').textContent.includes('CSV 第 2 行')&&!document.querySelector('#error-area').textContent.includes('CSV line')");
                await Check("import options follow language "+language,"document.querySelector('[data-action=import-all]').textContent.includes("+Q(language=="en"?"Import all text":"导入全部文本")+")");
                foreach(int width in new[]{1020,1320}){Width=width;await Task.Delay(80);await Check("text page fits "+language+" "+width,"document.documentElement.scrollWidth<=innerWidth");}
            }
            if(args.Contains("--capture-csv")){
                await Eval("I18n.set('zh-CN');state.error='';render()");Width=1320;Height=900;await Task.Delay(150);
                using(var image=File.Create(Path.Combine(output,"csv-empty-feedback.png")))await browser.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,image);
                await Eval("textImport.report={...textImport.report,updated:12,matched:120,unchanged:100,emptySkipped:8,unmatched:0,obsoleteSkipped:0,total:120};render()");await Task.Delay(100);
                using(var image=File.Create(Path.Combine(output,"csv-success-feedback.png")))await browser.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,image);
            }
            await Eval("document.querySelector('[data-action=import-dismiss]').click()");await Check("feedback is dismissible","!document.querySelector('#text-import-result')");
        }
        catch(Exception error){checks.Add(new{name="CSV UI",pass=false,error=error.ToString()});}
        finally{Files.Save(Path.Combine(output,"csv-ui.json"),checks);allowClose=true;Close();}
    }
}
