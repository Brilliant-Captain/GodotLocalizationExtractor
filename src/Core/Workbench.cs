using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GodotLocalization;

public sealed class Workbench(string assets)
{
    readonly TextMaintenance maintenance=new();
    public Project? Current { get; private set; }
    public Action<string> Log { get; set; } = _=>{};
    public string Assets { get; } = assets;
    public static string Get(JsonElement a,string key,string fallback="")=>a.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??fallback:fallback;
    public Project Required()=>Current??throw new InvalidOperationException("请先创建或打开工程。");
    static string FindSource(string source)
    {
        source=Path.GetFullPath(source);
        if(File.Exists(source))
        {
            if(Path.GetExtension(source).Equals(".exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.ChangeExtension(source,".pck")))return Path.ChangeExtension(source,".pck");
            return source;
        }
        if(!Directory.Exists(source))throw new DirectoryNotFoundException("输入路径不存在。");
        if(File.Exists(Path.Combine(source,"project.godot")))return Path.Combine(source,"project.godot");
        var packs=Directory.GetFiles(source,"*.pck");if(packs.Length==1)return packs[0];
        if(packs.Length>1)throw new InvalidOperationException("目录中存在多个 PCK，请选择主游戏 PCK 文件。");
        var exes=Directory.GetFiles(source,"*.exe");foreach(var exe in exes){try{Pck.Open(exe);return exe;}catch(PackKeyRequiredException){return exe;}catch(InvalidDataException){}}
        throw new InvalidDataException("目录中未找到 project.godot 或游戏 PCK。");
    }
    public static object Inspect(string source,string assets="",string executable="",string key="",CancellationToken ct=default,Action<string>? log=null)
    {
        var path=FindSource(source);
        if(Path.GetFileName(path).Equals("project.godot",StringComparison.OrdinalIgnoreCase))
        {
            string t=File.ReadAllText(path);string v=Regex.Match(t,"config/features\\s*=.*?\"(\\d+\\.\\d+)(?:\\.\\d+)?\"").Groups[1].Value;int major=t.Contains("config_version=4")?3:4;
            return new {source=path,name=Regex.Match(t,"config/name\\s*=\\s*\"([^\"]+)\"").Groups[1].Value,engineVersion=v==""?$"{major}.x":v,engineMajor=major,packVersion=0,resourceCount=Files.Enumerate(Path.GetDirectoryName(path)!).Count(),gameExe="",steamAppId=SteamSupport.Detect(path),kind="project"};
        }
        var pack=PackAccess.Open(path,assets,executable,key,ct,log);string dir=Path.GetDirectoryName(path)!;string exe=Path.ChangeExtension(path,".exe");
        return new {source=path,name=Path.GetFileNameWithoutExtension(path),engineVersion=pack.EngineVersion,engineMajor=pack.Major,packVersion=pack.Format,resourceCount=pack.Entries.Count,gameExe=File.Exists(exe)?exe:Path.GetExtension(path).Equals(".exe",StringComparison.OrdinalIgnoreCase)?path:"",kind="pack",encrypted=pack.IsEncrypted,directoryEncrypted=pack.DirectoryEncrypted,encryptedFiles=pack.Entries.Count(e=>(e.Flags&1)!=0),keySource=pack.KeySource,steamAppId=SteamSupport.Detect(path),formats=pack.Entries.GroupBy(e=>Path.GetExtension(e.Path).ToLowerInvariant()).OrderByDescending(g=>g.Count()).Take(18).Select(g=>new{extension=g.Key,count=g.Count()})};
    }
    public string ResourceKey(JsonElement a,CancellationToken ct=default)
    {
        string source=Get(a,"source",Current?.Source??"");if(string.IsNullOrWhiteSpace(source))throw new InvalidDataException("请先识别资源容器。");
        string path=FindSource(source);return PackAccess.Reveal(path,Assets,Get(a,"keyExe",Current?.KeyExe??""),ct);
    }
    public async Task<object?> Dispatch(string method,JsonElement a,CancellationToken ct=default)
    {
        switch(method)
        {
            case "status": return new {project=Current,gdre=File.Exists(Path.Combine(Assets,"vendor","gdre","gdre_tools.exe")),version=typeof(Workbench).Assembly.GetName().Version!.ToString(3)};
            case "inspect": return Inspect(Get(a,"source"),Assets,Get(a,"keyExe"),Get(a,"key"),ct,Log);
            case "create":
            {
                var info=JsonSerializer.SerializeToElement(Inspect(Get(a,"source"),Assets,Get(a,"keyExe"),Get(a,"key"),ct,Log),Files.Json);string root=Path.GetFullPath(Get(a,"workspace"));
                string source=info.GetProperty("source").GetString()!;string sourceDir=Path.GetDirectoryName(source)!;
                if(root.Equals(sourceDir,StringComparison.OrdinalIgnoreCase)||root.StartsWith(sourceDir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("工程目录请放在游戏或原始项目目录之外。");
                if(Directory.Exists(root)&&Directory.EnumerateFileSystemEntries(root).Any())throw new IOException("请选择空目录创建工程，已有工程请使用打开。");
                var p=new Project{AccessAssets=Assets,KeyExe=Get(a,"keyExe"),EncryptedSource=info.TryGetProperty("encrypted",out var encrypted)&&encrypted.GetBoolean(),DeploymentMode="drop-in",Name=Get(a,"name",info.GetProperty("name").GetString()??"Godot 游戏"),Source=source,Workspace=root,EngineVersion=Get(info,"engineVersion"),EngineMajor=info.GetProperty("engineMajor").GetInt32(),PackVersion=info.GetProperty("packVersion").GetInt32(),ResourceCount=info.GetProperty("resourceCount").GetInt32(),GameExe=Get(info,"gameExe"),SteamAppId=Get(info,"steamAppId")};
                Directory.CreateDirectory(root);p.Save();Current=p;Log("工程已创建："+p.Name);return p;
            }
            case "open":
            {
                var path=Get(a,"path");var p=Files.Load<Project>(path);if(p.Schema!=1)throw new InvalidDataException("工程版本尚未支持。");p.Workspace=Path.GetDirectoryName(Path.GetFullPath(path))!;p.DeploymentMode="drop-in";p.AccessAssets=Assets;Current=p;Log("已打开工程："+p.Name);return p;
            }
            case "unlock":
            {
                var p=Required();string exe=Get(a,"keyExe",p.KeyExe);var pack=PackAccess.Open(p.Source,Assets,exe.Length>0?exe:p.GameExe,Get(a,"key"),ct,Log);p.KeyExe=exe;p.EncryptedSource=pack.IsEncrypted;p.Save();return new{encrypted=pack.IsEncrypted,resources=pack.Entries.Count,keySource=pack.KeySource};
            }
            case "extract": return await Extract(ct);
            case "text-preview": return maintenance.Preview(Required(),Get(a,"path"),new(Get(a,"mode","fill"),Get(a,"match","original"),!a.TryGetProperty("validate",out var validateTransfer)||validateTransfer.GetBoolean()));
            case "text-apply": return maintenance.Apply(Required(),Get(a,"token"));
            case "text-undo": return TextMaintenance.Undo(Required());
            case "text-export-changes": return TextMaintenance.ExportChanges(Required(),Get(a,"path"));
            case "extraction-rules":
            {
                var rules=JsonSerializer.Deserialize<ExtractionRules>(a.GetRawText(),Files.Json)??new();rules.Validate();
                var project=Required();project.ExtractionRules=rules;project.Save();return project;
            }
            case "configure":
            {
                var p=Required();int size=a.TryGetProperty("fontSize",out var fs)?fs.GetInt32():p.FontSize;if(size<0||size>128)throw new ArgumentException("字号应在 0–128 之间。");
                string target=Get(a,"targetLocale",p.TargetLocale).Replace('-','_'),source=Get(a,"sourceLocale",p.SourceLocale).Replace('-','_');
                if(!ValidLocale(target)||source!="auto"&&!ValidLocale(source))throw new ArgumentException("请输入有效语言代码，例如 zh_CN、en、ja、pt_BR。");
                string deployment=Get(a,"deploymentMode",p.DeploymentMode);
                if(deployment!="drop-in")throw new InvalidDataException("发布方式无效。");
                string protection=Get(a,"modProtection",p.ModProtection);
                if(protection is not ("none" or "loader-aes"))throw new InvalidDataException("模组保护方式无效。");
                if(protection=="loader-aes"&&p.EngineMajor!=4)throw new InvalidDataException("加密封装目前支持 Godot 4。");
                p.DeploymentMode=deployment;p.ModProtection=protection;
                p.SourceLocale=source;p.TargetLocale=target;p.Font=Get(a,"font",p.Font);p.GameExe=Get(a,"gameExe",p.GameExe);p.ModId=Get(a,"modId",p.ModId);p.Output=Get(a,"output",p.Output);p.FontSize=size;p.Save();return p;
            }
            case "edit":
            {
                var p=Required();var original=Get(a,"original");var term=p.Terms.FirstOrDefault(t=>t.Original==original)??throw new InvalidDataException("词条不存在。");term.Translation=Get(a,"translation");p.Save();return new {issues=TextExtractor.Issues(term),translated=p.Terms.Count(t=>!t.Obsolete&&t.Translation.Length>0)};
            }
            case "import-all":
            {
                var result=TranslationImport.Apply(Required(),Get(a,"path"),a.TryGetProperty("clearEmpty",out var clearEmpty)&&clearEmpty.GetBoolean(),Get(a,"encoding","auto"),Get(a,"delimiter","auto"));
                var summary=JsonSerializer.SerializeToElement(result,Files.Json).GetProperty("report");
                Log($"整表译文导入完成：更新 {summary.GetProperty("updated").GetInt32()} 条，读取编码 {summary.GetProperty("encoding").GetString()}。");return result;
            }
            case "import":
            {
                var p=Required();var incoming=TextExchange.Read(Get(a,"path"));var map=p.Terms.ToDictionary(t=>t.Original,StringComparer.Ordinal);int updated=0,added=0;
                foreach(var term in incoming){if(map.TryGetValue(term.Original,out var t)){if(term.Translation.Length>0){t.Translation=term.Translation;updated++;}}else{term.Confidence="imported";p.Terms.Add(term);map.Add(term.Original,term);added++;}}
                p.Save();Log($"译文导入：更新 {updated} 条，新增 {added} 条。");return p;
            }
            case "export":
            {
                var p=Required();string path=Get(a,"path");if(Path.GetFullPath(path).Equals(p.ProjectFile,StringComparison.OrdinalIgnoreCase))throw new IOException("词表输出路径与工程文件相同。");var selected=a.TryGetProperty("query",out _)?TextQueries.Apply(p.Terms,TextQueries.Read(a)).Select(i=>p.Terms[i]):p.Terms.Where(t=>!t.Obsolete);TextExchange.Write(path,selected);Log("词表已导出："+path);return new{path};
            }
            case "query-terms":return new { indices=TextQueries.Apply(Required().Terms,TextQueries.Read(a)) };
            case "resource-key":return ResourceKey(a,ct);
            case "font-preview":return FontPreview.Read(Get(a,"path",Required().Font));
            case "font":return FontCoverage.Check(Get(a,"path",Required().Font),Required().Terms);
            case "scan-images":return ImageWorkspace.Scan(Required(),ct,Log);
            case "image-thumbnails":return await ImageWorkspace.Thumbnails(Required(),Assets,a.GetProperty("ids").EnumerateArray().Select(v=>v.GetString()??""),ct,a.TryGetProperty("refresh",out var refresh)&&refresh.ValueKind==JsonValueKind.True);
            case "preview-image":return await ImageWorkspace.Preview(Required(),Assets,Get(a,"id"),ct,a.TryGetProperty("layer",out var previewLayer)?previewLayer.GetInt32():0);
            case "export-image":return await ImageWorkspace.Export(Required(),Assets,Get(a,"id"),Get(a,"output"),ct,a.TryGetProperty("layer",out var exportLayer)?exportLayer.GetInt32():0);
            case "replace-image":return await ImageWorkspace.Replace(Required(),Assets,Get(a,"id"),Get(a,"path"),ct,a.TryGetProperty("layer",out var importLayer)?importLayer.GetInt32():0);
            case "clear-image":return ImageWorkspace.Clear(Required(),Get(a,"id"),a.TryGetProperty("layer",out var clearLayer)?clearLayer.GetInt32():null);
            case "scan-audio":return await AudioWorkspace.Scan(Required(),Assets,ct,Log);
            case "preview-audio":return await AudioWorkspace.Preview(Required(),Assets,Get(a,"id"),Get(a,"side")=="replacement",ct);
            case "match-audio":return AudioWorkspace.Match(Required(),Get(a,"path"));
            case "replace-audio":return await AudioWorkspace.Apply(Required(),Assets,[new(Get(a,"id"),Get(a,"path"))],ct,Log);
            case "import-audio":return await AudioWorkspace.Apply(Required(),Assets,JsonSerializer.Deserialize<List<AudioAssignment>>(a.GetProperty("items"),Files.Json)??[],ct,Log);
            case "clear-audio":return AudioWorkspace.Clear(Required(),Get(a,"id"));
            case "enable-audio":return AudioWorkspace.Enable(Required(),Get(a,"id"),a.GetProperty("enabled").GetBoolean());
            case "export-audio":return await AudioWorkspace.Export(Required(),Assets,a.GetProperty("ids").EnumerateArray().Select(i=>i.GetString()??"").ToArray(),Get(a,"output"),ct,Log);
            case "validate":return Validate(Required());
            case "build":return ModBuilder.Build(Required(),Assets,ct,Log);
            default:throw new ArgumentException("未知操作："+method);
        }
    }
    public static bool ValidLocale(string locale)=>Regex.IsMatch(locale,@"^[a-z]{2,3}(?:_[A-Z][a-z]{3})?(?:_(?:[A-Z]{2}|[0-9]{3}))?$");
    public static object Validate(Project p)=>new{audio=p.Audio.Count(i=>i.HasReplacement&&i.Enabled),images=p.Images.Count(i=>i.HasReplacement),deploymentIssue=ModBuilder.DeploymentIssue(p),active=p.Terms.Count(t=>!t.Obsolete),translated=p.Terms.Count(t=>!t.Obsolete&&t.Translation.Length>0),untranslated=p.Terms.Count(t=>!t.Obsolete&&t.Translation.Length==0),obsolete=p.Terms.Count(t=>t.Obsolete),issues=p.Terms.Where(t=>!t.Obsolete).Select(t=>new{t.Key,t.Original,issues=TextExtractor.Issues(t)}).Where(t=>t.issues.Count>0).ToList(),font=File.Exists(p.Font),gameExe=File.Exists(p.GameExe),warnings=p.Warnings};
    async Task<Project> Extract(CancellationToken ct)
    {
        var p=Required();var warnings=new List<string>();string run=Path.Combine(p.Workspace,"runs",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]);Directory.CreateDirectory(run);
        string scanRoot;RecoveryOverview? recovery=null;
        if(Path.GetFileName(p.Source)=="project.godot")scanRoot=Path.GetDirectoryName(p.Source)!;
        else
        {
            var pack=PackAccess.Open(p.Source,Assets,p.KeyExe.Length>0?p.KeyExe:p.GameExe,ct:ct,log:Log);p.ResourceCount=pack.Entries.Count;scanRoot=Path.Combine(run,"resources");
            var selected=pack.Entries.Where(e=>TextExtractor.TextExtensions.Contains(Path.GetExtension(e.Path))||TextExtractor.RecoverExtensions.Contains(Path.GetExtension(e.Path))).ToList();
            Log($"PCK v{pack.Format} / Godot {pack.EngineVersion}：{pack.Entries.Count} 个资源，读取 {selected.Count} 个与文本相关的文件。");
            pack.Extract(scanRoot,selected,ct,Log);
            string gdre=Path.Combine(Assets,"vendor","gdre","gdre_tools.exe");
            if(selected.Any(e=>Path.GetExtension(e.Path) is ".gdc" or ".scn" or ".res" or ".translation"))
            {
                if(File.Exists(gdre))
                {
                    Log("正在使用随包 GDRE 恢复文本资源；无需启动游戏编辑器。");
                    string recovered=Path.Combine(run,"recovered");
                    // Package only selected resources. Native packaging isolates format support from resource decoding.
                    string mini=Path.Combine(run,"text-resources.pck");
                    Pck.Write(mini,Files.Enumerate(scanRoot).Select(f=>(Path.GetRelativePath(scanRoot,f).Replace('\\','/'),f)),pack.Major,pack.Minor,ct);
                    var psi=new ProcessStartInfo(gdre){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=Path.GetDirectoryName(gdre)!};
                    foreach(var arg in new[]{"--headless","--recover="+mini,"--output="+recovered})psi.ArgumentList.Add(arg);
                    using var process=Process.Start(psi)??throw new IOException("恢复组件启动失败。");
                    using var reg=ct.Register(()=>{try{process.Kill(true);}catch(InvalidOperationException){}});
                    var output=new StringBuilder();var error=new StringBuilder();
                    async Task Pump(StreamReader reader,StringBuilder b){while(await reader.ReadLineAsync(ct) is {} line){b.AppendLine(line);if(line.StartsWith("ERROR:")||line.StartsWith("Decompiled scripts:")||line.StartsWith("Scripts not decompiled:"))Log(line.Length>240?line[..240]:line);}}
                    await Task.WhenAll(Pump(process.StandardOutput,output),Pump(process.StandardError,error),process.WaitForExitAsync(ct));ct.ThrowIfCancellationRequested();
                    Files.Write(Path.Combine(run,"recovery.log"),output+"\n"+error);
                    bool OriginalHasConflict(string resource)
                    {
                        string rel=Files.Relative(resource);var entry=pack.Entries.FirstOrDefault(e=>e.Path==rel);
                        if(entry==null||(entry.Flags&4)!=0)return false;
                        byte[] bytes=pack.ReadEntry(entry,131072,true,ct);
                        return RecoveryDiagnostics.HasMergeMarkers(Encoding.UTF8.GetString(bytes));
                    }
                    recovery=RecoveryDiagnostics.Analyze(output+"\n"+error,process.ExitCode,OriginalHasConflict);
                    foreach(string note in recovery.Notes)Log(note);
                    warnings.AddRange(recovery.Warnings);
                    if(Directory.Exists(recovered))
                    {
                        foreach(var file in Files.Enumerate(recovered).ToList())
                        {
                            string rel=Path.GetRelativePath(recovered,file);if(TextExtractor.TextExtensions.Contains(Path.GetExtension(file))){var dest=Files.Under(scanRoot,rel);Directory.CreateDirectory(Path.GetDirectoryName(dest)!);File.Copy(file,dest,true);}
                        }
                    }
                    // Decode PackedScene bundles independently from full project recovery.
                    // This preserves candidate strings even when meshes/imports are unavailable.
                    string converted=Path.Combine(run,"scene-text");Directory.CreateDirectory(converted);
                    var binaryScenes=Files.Enumerate(scanRoot).Where(f=>Path.GetExtension(f)==".scn").ToList();
                    int convertedCount=0;
                    foreach(var batch in binaryScenes.Chunk(40))
                    {
                        ct.ThrowIfCancellationRequested();var convertStart=new ProcessStartInfo(gdre){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=Path.GetDirectoryName(gdre)!};
                        convertStart.ArgumentList.Add("--headless");convertStart.ArgumentList.Add("--output="+converted);foreach(string file in batch)convertStart.ArgumentList.Add("--bin-to-txt="+file);
                        using var converter=Process.Start(convertStart)??throw new IOException("场景转换组件启动失败。");
                        using var cancelConvert=ct.Register(()=>{try{converter.Kill(true);}catch(InvalidOperationException){}});
                        var stdout=converter.StandardOutput.ReadToEndAsync(ct);var stderr=converter.StandardError.ReadToEndAsync(ct);
                        await converter.WaitForExitAsync(ct);string details=await stdout+"\n"+await stderr;File.AppendAllText(Path.Combine(run,"scene-conversion.log"),details,Encoding.UTF8);
                    }
                    foreach(var file in Files.Enumerate(converted))
                    {
                        using var probe=new StreamReader(file);var first=probe.ReadLine();
                        if(first!=null&&(first.StartsWith("[gd_resource")||first.StartsWith("[gd_scene")))
                        {
                            string destination=Files.Under(scanRoot,"__binary_scenes/"+Path.GetFileName(file)+".tres");Directory.CreateDirectory(Path.GetDirectoryName(destination)!);File.Copy(file,destination,true);convertedCount++;
                        }
                    }
                    if(recovery!=null){recovery.ScenesExpected=binaryScenes.Count;recovery.ScenesConverted=convertedCount;}
                    int scripts=selected.Count(e=>Path.GetExtension(e.Path)==".gdc"),scenes=selected.Count(e=>Path.GetExtension(e.Path)==".scn");
                    int gd=Files.Enumerate(scanRoot).Count(f=>Path.GetExtension(f)==".gd"),tscn=Files.Enumerate(scanRoot).Count(f=>Path.GetExtension(f)==".tscn");
                    Log($"脚本候选 {scripts}，恢复后 GD 文件 {gd}；场景候选 {scenes}，恢复后 TSCN 文件 {tscn}。");
                    if(scripts>gd)warnings.Add($"脚本覆盖待检查：{scripts} 个 GDC，{gd} 个可扫描 GD。");
                    Log($"二进制场景独立转换：{convertedCount} / {scenes}；低置信度字符串作为候选保留。");
                    if(scenes>convertedCount)warnings.Add($"场景覆盖待检查：{scenes} 个 SCN，{convertedCount} 个独立文本转换结果，{tscn} 个恢复 TSCN。");
                }
                else warnings.Add("缺少 GDRE 组件：本次仅扫描明文资源。请安装随包兼容组件后重新提取。");
            }
            if(pack.Entries.Any(e=>e.Path.EndsWith(".dll",StringComparison.OrdinalIgnoreCase)))warnings.Add("存在原生／托管扩展；扩展内部字符串不在静态提取范围。");
        }
        ct.ThrowIfCancellationRequested();Log("扫描文本、去重并复用已有译文…");
        var terms=TextExtractor.Scan(scanRoot,p.Terms,warnings,ct,Log,out int scanned,p.ExtractionRules,p.SourceLocale);ct.ThrowIfCancellationRequested();
        p.Terms=terms;p.ScannedFiles=scanned;p.Warnings=warnings;p.Recovery=recovery;p.ExtractedAt=DateTime.UtcNow;p.Save();
        if(recovery!=null)Files.Save(Path.Combine(run,"recovery-summary.json"),recovery);
        Files.Save(Path.Combine(run,"coverage.json"),new{recovery,p.EngineVersion,p.PackVersion,p.ResourceCount,scanned,active=terms.Count(t=>!t.Obsolete),warnings});
        Log($"提取完成：{scanned} 个文本文件，{terms.Count(t=>!t.Obsolete)} 条有效词条，{warnings.Count} 条覆盖提示。");return p;
    }
}
