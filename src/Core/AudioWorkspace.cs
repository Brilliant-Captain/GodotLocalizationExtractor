using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GodotLocalization;

public sealed class AudioAsset
{
    public string Id {get;set;}="";
    public string ResourcePath {get;set;}="";
    public List<string> SourcePaths {get;set;}=[];
    public string SourceHash {get;set;}="";
    public string Format {get;set;}="";
    public string Codec {get;set;}="";
    public long Bytes {get;set;}
    public double Seconds {get;set;}
    public int SampleRate {get;set;}
    public int Channels {get;set;}
    public bool Loop {get;set;}
    public string Issue {get;set;}="";
    public string Replacement {get;set;}="";
    public string ReplacementName {get;set;}="";
    public string ReplacementHash {get;set;}="";
    public double ReplacementSeconds {get;set;}
    public bool Enabled {get;set;}=true;
    public bool HasReplacement=>Replacement.Length>0;
    public string DisplayPath=>SourcePaths.FirstOrDefault()??ResourcePath;
}

public sealed record AudioAssignment(string Id,string Path);
public sealed record AudioMatch(string Id,string Resource,string Path,string Issue);

public static class AudioWorkspace
{
    public const int MaxFile=128*1024*1024;
    static readonly HashSet<string> Extensions=new(StringComparer.OrdinalIgnoreCase){".sample",".oggvorbisstr",".mp3str",".wav",".ogg",".mp3"};
    static readonly HashSet<string> Inputs=new(StringComparer.OrdinalIgnoreCase){".wav",".ogg",".mp3"};
    sealed record Snapshot(string Path,long Length,long Modified,Pck Pack,Dictionary<string,PackEntry> Entries);
    sealed class Slot {public Snapshot? Value;}
    static readonly ConditionalWeakTable<Project,Slot> Packs=new();
    static string Id(string path)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..24].ToLowerInvariant();
    static string Md5(string path){using var input=File.OpenRead(path);return Convert.ToHexString(MD5.HashData(input)).ToLowerInvariant();}
    static bool IsProject(Project p)=>Path.GetFileName(p.Source).Equals("project.godot",StringComparison.OrdinalIgnoreCase);
    static string SourceRoot(Project p)=>Path.GetDirectoryName(Path.GetFullPath(p.Source))!;
    static string Cache(Project p,AudioAsset item)=>Files.Under(p.Workspace,"audio/cache/"+item.Id+"/"+item.SourceHash);
    static AudioAsset Selected(Project p,string id)=>p.Audio.SingleOrDefault(i=>i.Id==id)??throw new InvalidDataException("Select an audio resource first.");
    static Snapshot Source(Project p)
    {
        var file=new FileInfo(p.Source);var slot=Packs.GetValue(p,_=>new());
        if(slot.Value is {} old&&old.Path==file.FullName&&old.Length==file.Length&&old.Modified==file.LastWriteTimeUtc.Ticks)return old;
        var pack=PackAccess.Open(p.Source,p.AccessAssets,p.KeyExe.Length>0?p.KeyExe:p.GameExe);
        return slot.Value=new(file.FullName,file.Length,file.LastWriteTimeUtc.Ticks,pack,pack.Entries.ToDictionary(e=>e.Path,StringComparer.Ordinal));
    }
    static string Native(Project p,AudioAsset item)
    {
        string relative=Files.Relative(item.ResourcePath);
        if(item.Id!=Id(relative)||!Regex.IsMatch(item.SourceHash,"^[a-f0-9]{32}$")||!Extensions.Contains("."+item.Format))
            throw new InvalidDataException("Audio record is invalid. Scan again.");
        string target=Files.Under(Cache(p,item),"source."+item.Format);
        if(IsProject(p))
        {
            string source=Files.Under(SourceRoot(p),relative);
            if(new FileInfo(source).Length>MaxFile||Md5(source)!=item.SourceHash)throw new IOException("Source audio changed. Scan again.");
            if(!File.Exists(target)||Md5(target)!=item.SourceHash){Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.Copy(source,target,true);}
        }
        else
        {
            var snapshot=Source(p);var entry=snapshot.Entries.GetValueOrDefault(relative)??throw new IOException("Source audio is missing. Scan again.");
            if(Convert.ToHexString(entry.Md5).ToLowerInvariant()!=item.SourceHash)throw new IOException("Source audio changed. Scan again.");
            if(!File.Exists(target)||Md5(target)!=item.SourceHash){Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.WriteAllBytes(target,snapshot.Pack.ReadEntry(entry,MaxFile));}
        }
        return target;
    }
    static async Task<JsonElement> Job(Project p,string assets,Dictionary<string,object> job,CancellationToken ct)
    {
        string root=Files.Under(p.Workspace,"audio/jobs/"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try
        {
            string request=Path.Combine(root,"job.json"),result=Path.Combine(root,"result.json");
            job["result"]=result;Files.Save(request,job);Files.Write(Path.Combine(root,"project.godot"),"config_version=5\n[audio]\ndriver/mix_rate=48000\n");
            var start=new ProcessStartInfo(Path.Combine(assets,"vendor","gdre","gdre_tools.exe")){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            foreach(string value in new[]{"--headless","--path",root,"--script",Path.Combine(assets,"runtime","audio_tools.gd"),"--",request})start.ArgumentList.Add(value);
            using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(5));using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct,timeout.Token);
            using var process=Process.Start(start)??throw new IOException("Audio converter did not start.");
            using var registration=linked.Token.Register(()=>{try{process.Kill(true);}catch(InvalidOperationException){}});
            var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();string diagnostic=await stdout+"\n"+await stderr;
            ct.ThrowIfCancellationRequested();if(timeout.IsCancellationRequested)throw new IOException("Audio conversion timed out.");
            if(!File.Exists(result))throw new IOException("Audio conversion failed. "+diagnostic[^Math.Min(1200,diagnostic.Length)..]);
            var response=Files.Load<JsonElement>(result);
            if(process.ExitCode!=0||!response.GetProperty("ok").GetBoolean())throw new IOException(Workbench.Get(response,"error","Audio conversion failed."));
            return response;
        }
        finally{Directory.Delete(root,true);}
    }
    public static async Task<Project> Scan(Project p,string assets,CancellationToken ct,Action<string> log)
    {
        var found=new List<AudioAsset>();var mappings=new Dictionary<string,List<string>>(StringComparer.Ordinal);
        void Map(string path,string text)
        {
            foreach(Match match in Regex.Matches(text,"(?m)^path\\s*=\\s*\"res://([^\"]+)\""))
            {
                string target=Files.Relative(match.Groups[1].Value);
                if(!mappings.TryGetValue(target,out var values))mappings[target]=values=[];
                values.Add(path[..^7]);
            }
        }
        void Add(string path,long size,string hash,uint flags=0)
        {
            if(!Extensions.Contains(Path.GetExtension(path)))return;
            if(found.Count>=10000)throw new IOException("Scan at most 10,000 audio resources.");
            found.Add(new(){Id=Id(path),ResourcePath=path,SourceHash=hash,Bytes=size,Format=Path.GetExtension(path)[1..].ToLowerInvariant(),
                Issue=p.EngineMajor!=4?"Audio replacement requires Godot 4.":size>MaxFile?"Audio exceeds 128 MiB.":(flags&4)!=0?"Differential audio requires an adapter.":""});
        }
        if(IsProject(p))
        {
            foreach(string path in Files.Enumerate(SourceRoot(p)))
            {
                ct.ThrowIfCancellationRequested();string rel=Path.GetRelativePath(SourceRoot(p),path).Replace('\\','/');long size=new FileInfo(path).Length;
                if(rel.EndsWith(".import",StringComparison.OrdinalIgnoreCase)&&size<65536)Map(rel,File.ReadAllText(path));
                if(Extensions.Contains(Path.GetExtension(path)))Add(rel,size,Md5(path));
            }
        }
        else
        {
            var pack=Source(p).Pack;
            foreach(var entry in pack.Entries)
            {
                ct.ThrowIfCancellationRequested();
                if(entry.Path.EndsWith(".import",StringComparison.OrdinalIgnoreCase)&&entry.Size<65536&&(entry.Flags&4)==0)Map(entry.Path,Encoding.UTF8.GetString(pack.ReadEntry(entry,65536)));
                Add(entry.Path,entry.Size,Convert.ToHexString(entry.Md5).ToLowerInvariant(),entry.Flags);
            }
        }
        foreach(var item in found)if(mappings.TryGetValue(item.ResourcePath,out var paths))item.SourcePaths=paths.Distinct(StringComparer.Ordinal).ToList();
        var mappedSources=found.SelectMany(i=>i.SourcePaths).ToHashSet(StringComparer.Ordinal);
        found.RemoveAll(i=>mappedSources.Contains(i.ResourcePath));
        int done=0;
        foreach(var batch in found.Where(i=>i.Issue.Length==0).Chunk(64))
        {
            var requests=new List<object>();
            foreach(var item in batch)
            {
                try{requests.Add(new{id=item.Id,source=Native(p,item)});}
                catch(Exception ex)when(ex is IOException or NotSupportedException){item.Issue=ex.Message;}
            }
            if(requests.Count>0)
            {
                var result=await Job(p,assets,new(){["operation"]="inspect",["items"]=requests},ct);
                foreach(var row in result.GetProperty("items").EnumerateArray())
                {
                    var item=batch.Single(i=>i.Id==Workbench.Get(row,"id"));item.Issue=Workbench.Get(row,"issue");
                    if(item.Issue.Length==0){item.Seconds=row.GetProperty("seconds").GetDouble();item.SampleRate=row.GetProperty("sampleRate").GetInt32();item.Channels=row.GetProperty("channels").GetInt32();item.Loop=row.GetProperty("loop").GetBoolean();item.Codec=Workbench.Get(row,"codec");}
                }
            }
            done+=batch.Length;log($"Audio: {done} / {found.Count}");
        }
        var old=p.Audio.ToDictionary(i=>i.ResourcePath,StringComparer.Ordinal);
        foreach(var item in found)
            if(old.TryGetValue(item.ResourcePath,out var previous)&&previous.SourceHash==item.SourceHash)
            {item.Replacement=previous.Replacement;item.ReplacementHash=previous.ReplacementHash;item.ReplacementName=previous.ReplacementName;item.ReplacementSeconds=previous.ReplacementSeconds;item.Enabled=previous.Enabled;}
        ct.ThrowIfCancellationRequested();p.Audio=found.OrderBy(i=>i.DisplayPath,StringComparer.OrdinalIgnoreCase).ToList();p.AudioScannedAt=DateTime.UtcNow;p.Save();
        log($"Audio scan complete: {found.Count} resources, {found.Count(i=>i.Issue.Length==0)} supported.");return p;
    }
    static string Replacement(Project p,AudioAsset item)
    {
        string path=Files.Under(p.Workspace,item.Replacement);
        string root=Files.Under(p.Workspace,"audio/replacements")+Path.DirectorySeparatorChar;
        if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase)||!File.Exists(path)||Files.Hash(path)!=item.ReplacementHash)throw new IOException("Staged audio changed. Import the replacement again.");
        return path;
    }
    public static async Task<object> Preview(Project p,string assets,string id,bool replacement,CancellationToken ct)
    {
        var item=Selected(p,id);if(item.Issue.Length>0)throw new IOException(item.Issue);
        string source=replacement?Replacement(p,item):Native(p,item),key=replacement?item.ReplacementHash:item.SourceHash;
        string output=Files.Under(Cache(p,item),"preview-v1-"+key+".wav");
        if(!File.Exists(output))
        {
            string temporary=output+"-"+Guid.NewGuid().ToString("N")+".wav";
            try
            {
                await Job(p,assets,new(){["operation"]="decode",["source"]=source,["output"]=temporary,["limit"]=60},ct);
                ct.ThrowIfCancellationRequested();
                if(new FileInfo(temporary).Length is <44 or >MaxFile)throw new IOException("Audio preview is invalid.");
                File.Move(temporary,output,true);
            }
            finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
        return new{id,replacement,seconds=replacement?item.ReplacementSeconds:item.Seconds,clipped=(replacement?item.ReplacementSeconds:item.Seconds)>60,
            data="data:audio/wav;base64,"+Convert.ToBase64String(await File.ReadAllBytesAsync(output,ct))};
    }
    public static List<AudioMatch> Match(Project p,string directory)
    {
        if(!Directory.Exists(directory))throw new IOException("Choose the replacement audio folder.");
        var files=Files.Enumerate(directory).Where(f=>Inputs.Contains(Path.GetExtension(f))).Take(10001).ToArray();
        if(files.Length>10000)throw new IOException("Match at most 10,000 audio files.");
        string Stem(string value)=>Path.ChangeExtension(value,null).Replace('\\','/');
        var paths=files.GroupBy(f=>Stem(Path.GetRelativePath(directory,f)),StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.OrdinalIgnoreCase);
        var names=files.GroupBy(f=>Path.GetFileNameWithoutExtension(f),StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.OrdinalIgnoreCase);
        var sourceNames=p.Audio.GroupBy(i=>Path.GetFileNameWithoutExtension(i.DisplayPath),StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.OrdinalIgnoreCase);
        return p.Audio.Select(item=>
        {
            var candidates=item.SourcePaths.Append(item.ResourcePath).SelectMany(path=>paths.GetValueOrDefault(Stem(path))??[]).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            string basename=Path.GetFileNameWithoutExtension(item.DisplayPath);
            if(candidates.Length==0&&names.TryGetValue(basename,out var same))
            {
                if(sourceNames[basename]>1)return new AudioMatch(item.Id,item.DisplayPath,"","Duplicate source filename. Keep the relative folders.");
                candidates=same;
            }
            return new AudioMatch(item.Id,item.DisplayPath,candidates.Length==1?candidates[0]:"",
                item.Issue.Length>0?item.Issue:candidates.Length==0?"No matching file.":candidates.Length>1?"Multiple replacement files match.":
                item.Format is "mp3" or "mp3str"&&!Path.GetExtension(candidates[0]).Equals(".mp3",StringComparison.OrdinalIgnoreCase)?"MP3 resources require an MP3 replacement.":"");
        }).ToList();
    }
    public static async Task<Project> Apply(Project p,string assets,IReadOnlyList<AudioAssignment> assignments,CancellationToken ct,Action<string> log)
    {
        if(p.EngineMajor!=4)throw new IOException("Audio replacement requires Godot 4.");
        if(assignments.Count is 0 or >5000||assignments.Select(a=>a.Id).Distinct().Count()!=assignments.Count)throw new IOException("Choose 1–5000 distinct audio resources.");
        var prepared=new List<(AudioAsset Item,string File,string Name,string Hash,double Seconds)>();
        string transaction=Files.Under(p.Workspace,"audio/jobs/"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(transaction);
        var created=new List<string>();bool committed=false;
        try
        {
            foreach(var assignment in assignments)
            {
                ct.ThrowIfCancellationRequested();var item=Selected(p,assignment.Id);if(item.Issue.Length>0)throw new IOException(item.Issue);
                string input=Path.GetFullPath(assignment.Path),extension=Path.GetExtension(input).ToLowerInvariant();
                if(!Inputs.Contains(extension)||!File.Exists(input)||new FileInfo(input).Length>MaxFile)throw new IOException("Choose WAV, OGG or MP3 audio up to 128 MiB.");
                if(item.Format is "mp3" or "mp3str"&&extension!=".mp3")throw new IOException("MP3 resources require an MP3 replacement.");
                string copy=Path.Combine(transaction,item.Id+extension);File.Copy(input,copy);
                if(item.Format is "ogg" or "oggvorbisstr"&&extension!=".ogg")
                {
                    string wave=Path.Combine(transaction,item.Id+"-pcm.wav"),ogg=Path.Combine(transaction,item.Id+"-encoded.ogg");
                    await Job(p,assets,new(){["operation"]="decode",["source"]=copy,["output"]=wave},ct);
                    AudioVorbis.Encode(wave,ogg,ct);copy=ogg;
                }
                string relative="audio/replacements/"+item.Id+"/"+Guid.NewGuid().ToString("N")+"."+item.Format,output=Files.Under(p.Workspace,relative);
                Directory.CreateDirectory(Path.GetDirectoryName(output)!);created.Add(output);
                var result=await Job(p,assets,new(){["operation"]="replace",["source"]=Native(p,item),["input"]=copy,["output"]=output},ct);
                prepared.Add((item,relative,Path.GetFileName(input),Files.Hash(output),result.GetProperty("seconds").GetDouble()));
                log($"Audio import: {prepared.Count} / {assignments.Count}");
            }
            ct.ThrowIfCancellationRequested();
            var backup=prepared.Select(r=>(r.Item,r.Item.Replacement,r.Item.ReplacementName,r.Item.ReplacementHash,r.Item.ReplacementSeconds,r.Item.Enabled)).ToArray();
            try
            {
                foreach(var row in prepared){row.Item.Replacement=row.File;row.Item.ReplacementName=row.Name;row.Item.ReplacementHash=row.Hash;row.Item.ReplacementSeconds=row.Seconds;row.Item.Enabled=true;}
                p.Save();committed=true;
            }
            catch
            {
                foreach(var row in backup){row.Item.Replacement=row.Replacement;row.Item.ReplacementName=row.ReplacementName;row.Item.ReplacementHash=row.ReplacementHash;row.Item.ReplacementSeconds=row.ReplacementSeconds;row.Item.Enabled=row.Enabled;}
                throw;
            }
            foreach(var row in backup)DeleteReplacement(p,row.Replacement);
            return p;
        }
        finally{if(!committed)foreach(string path in created)if(File.Exists(path))File.Delete(path);Directory.Delete(transaction,true);}
    }
    static void DeleteReplacement(Project p,string relative)
    {
        if(!relative.StartsWith("audio/replacements/",StringComparison.Ordinal))return;
        try{string path=Files.Under(p.Workspace,relative);if(File.Exists(path))File.Delete(path);}catch(IOException){}
    }
    public static Project Clear(Project p,string id)
    {
        var item=Selected(p,id);string old=item.Replacement;item.Replacement="";item.ReplacementName="";item.ReplacementHash="";item.ReplacementSeconds=0;p.Save();DeleteReplacement(p,old);return p;
    }
    public static Project Enable(Project p,string id,bool enabled){Selected(p,id).Enabled=enabled;p.Save();return p;}
    public static async Task<object> Export(Project p,string assets,IReadOnlyList<string> ids,string parent,CancellationToken ct,Action<string> log)
    {
        parent=Path.GetFullPath(parent);string source=SourceRoot(p);
        if(parent.Equals(source,StringComparison.OrdinalIgnoreCase)||parent.StartsWith(source+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Export audio outside the source directory.");
        if(ids.Count is 0 or >5000||ids.Distinct().Count()!=ids.Count)throw new IOException("Choose 1–5000 distinct audio resources.");
        string output=Files.Under(parent,"GodotAudio-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]);Directory.CreateDirectory(output);
        bool completed=false;
        try
        {
            var files=new List<object>();var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string id in ids)
            {
                ct.ThrowIfCancellationRequested();var item=Selected(p,id);if(item.Issue.Length>0)throw new IOException(item.Issue);
                string relative=Files.Relative(Path.ChangeExtension(item.DisplayPath,".wav"));
                if(!used.Add(relative))throw new IOException("Export paths overlap. Export these resources separately.");
                string target=Files.Under(output,relative);Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                await Job(p,assets,new(){["operation"]="decode",["source"]=Native(p,item),["output"]=target},ct);
                files.Add(new{item.Id,item.ResourcePath,item.SourcePaths,file=relative,item.Seconds});log($"Audio export: {files.Count} / {ids.Count}");
            }
            Files.Save(Path.Combine(output,"audio-map.json"),files);completed=true;return new{output,count=files.Count};
        }
        finally{if(!completed)Directory.Delete(output,true);}
    }
    public static string ReloadPath(string mount,AudioAsset item)=>mount+"/audio/"+item.Id+"."+item.Format;
    public static int Stage(Project p,string stage,string mount,CancellationToken ct,Action<string> log)
    {
        var selected=p.Audio.Where(i=>i.HasReplacement&&i.Enabled).ToArray();if(selected.Length==0)return 0;
        if(p.EngineMajor!=4)throw new IOException("Audio replacement requires Godot 4.");
        foreach(var item in selected)
        {
            ct.ThrowIfCancellationRequested();if(item.Issue.Length>0)throw new IOException(item.Issue);Native(p,item);
            string relative=Files.Relative(item.ResourcePath);if(relative.StartsWith("_gloc/",StringComparison.Ordinal))throw new IOException("Audio path conflicts with patch resources.");
            string output=Files.Under(stage,relative);Directory.CreateDirectory(Path.GetDirectoryName(output)!);File.Copy(Replacement(p,item),output);
            log("Audio staged: "+item.DisplayPath);
        }
        Files.Save(Files.Under(stage,mount+"/audio.json"),selected.Select(i=>new{i.ResourcePath,i.SourcePaths,reloadPath=ReloadPath(mount,i)}));
        return selected.Length;
    }
}
