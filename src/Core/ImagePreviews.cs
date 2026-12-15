using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GodotLocalization;

public sealed record ThumbnailRow(string Id,string Thumbnail,string Error,bool Cached,long? SourceGpuBytes,long? ReplacementGpuBytes,string PixelFormat,string Storage);
public sealed record ThumbnailBatchResult(List<ThumbnailRow> Items,int Generated,int Cached,double ElapsedMs,long DecoderStarts);

public static partial class ImageWorkspace
{
    const string ThumbName="thumbnail-256-v3.png",PreviewName="preview-640-v3.png",ErrorName="thumbnail-error-v3.json";
    static readonly SemaphoreSlim ThumbnailGate=new(1,1),DecoderGate=new(1,1);
    static long decoderStarts;
    public static long DecoderStarts=>Interlocked.Read(ref decoderStarts);
    sealed record PackSnapshot(string Path,long Length,long Modified,Pck Pack,Dictionary<string,PackEntry> Entries);
    sealed class PackSlot{public readonly object Gate=new();public PackSnapshot? Value;}
    static readonly ConditionalWeakTable<Project,PackSlot> PackSlots=new();
    static PackSnapshot SourcePack(Project p)
    {
        var slot=PackSlots.GetValue(p,static _=>new PackSlot());
        lock(slot.Gate)
        {
            var info=new FileInfo(p.Source);
            if(!info.Exists)throw new FileNotFoundException("游戏资源不存在。",p.Source);
            if(slot.Value is {} old&&old.Path==info.FullName&&old.Length==info.Length&&old.Modified==info.LastWriteTimeUtc.Ticks)return old;
            var pack=PackAccess.Open(info.FullName,p.AccessAssets,p.KeyExe.Length>0?p.KeyExe:p.GameExe);
            return slot.Value=new(info.FullName,info.Length,info.LastWriteTimeUtc.Ticks,pack,pack.Entries.ToDictionary(e=>e.Path,StringComparer.Ordinal));
        }
    }
    public static long? EstimateGpuBytes(int width,int height,int mipmaps,int format)
    {
        if(width<=0||height<=0||width>32768||height>32768||mipmaps<0||mipmaps>16)return null;
        int pixelBytes=format switch{0 or 2=>1,1 or 3 or 6 or 7 or 12=>2,4=>3,5 or 8 or 13 or 16=>4,9 or 15=>8,10=>12,11=>16,14=>6,_=>0};
        int blockBytes=format switch{17 or 20=>8,18 or 19 or 21 or 22 or 23 or 24=>16,_=>0};
        if(pixelBytes==0&&blockBytes==0)return null;
        long sum=0;
        for(int i=0;i<=mipmaps;i++)
        {
            sum+=pixelBytes>0?(long)width*height*pixelBytes:(long)((width+3)/4)*((height+3)/4)*blockBytes;
            width=Math.Max(1,width/2);height=Math.Max(1,height/2);
        }
        return sum;
    }
    static string CacheFile(Project p,ImageAsset item,string name)=>Files.Under(Cache(p,item),name);
    static void ValidatePreviewSource(Project p,ImageAsset item)
    {
        if(item.Issue.Length>0)throw new InvalidDataException(item.Issue);
        string rel=Files.Relative(item.ResourcePath);
        if(Id(rel)!=item.Id||!Regex.IsMatch(item.SourceHash,"^[a-f0-9]{32}$"))throw new InvalidDataException("图片记录无效，请重新扫描。");
        if(IsProject(p)){string native=Native(p,item);if(item.PixelFormat<0)Describe(item,Head(native));return;}
        var source=SourcePack(p);
        if(!source.Entries.TryGetValue(rel,out var entry)||Convert.ToHexString(entry.Md5).ToLowerInvariant()!=item.SourceHash)
            throw new InvalidDataException("原图片已变化，请重新扫描。");
        if(item.PixelFormat<0)Describe(item,Read(source.Pack,entry,64,true));
        if(item.Issue.Length>0)throw new InvalidDataException(item.Issue);
    }
    static bool ValidPreview(string path,int size)
    {
        if(string.IsNullOrWhiteSpace(path))return false;
        try
        {
            var info=new FileInfo(path);if(!info.Exists||info.Length<33||info.Length>2*1024*1024)return false;
            var dims=PngSize(Head(path));return dims.Width<=size&&dims.Height<=size;
        }
        catch(IOException){return false;}
    }
    static string DataUri(string path)=>"data:image/png;base64,"+Convert.ToBase64String(File.ReadAllBytes(path));
    static async Task<JsonElement> Job(Project p,string assets,Dictionary<string,object> job,CancellationToken ct,string scriptName="image_tools.gd")
    {
        await DecoderGate.WaitAsync(ct);
        try{return await RunJob(p,assets,job,ct,scriptName);}
        finally{DecoderGate.Release();}
    }
    public static async Task<ThumbnailBatchResult> Thumbnails(Project p,string assets,IEnumerable<string> ids,CancellationToken ct,bool refresh=false)
    {
        string[] wanted=ids.Distinct(StringComparer.Ordinal).ToArray();
        if(wanted.Length>24)throw new InvalidDataException("一次最多生成 24 张缩略图。");
        var timer=Stopwatch.StartNew();long starts=DecoderStarts;var rows=new Dictionary<string,ThumbnailRow>(StringComparer.Ordinal);
        string? cleanupBatch=null;var temporaryFiles=new List<string>();
        await ThumbnailGate.WaitAsync(ct);
        try
        {
            var jobs=new List<Dictionary<string,object>>();var pending=new Dictionary<string,ImageAsset>(StringComparer.Ordinal);
            string batch=Files.Under(p.Workspace,"images/thumbnail-jobs/"+Guid.NewGuid().ToString("N"));cleanupBatch=batch;
            foreach(string id in wanted)
            {
                ct.ThrowIfCancellationRequested();var item=Selected(p,id);
                ThumbnailRow Row(string data,string error,bool cached)=>new(id,data,error,cached,item.SourceGpuBytes,item.ReplacementGpuBytes,item.PixelFormatName,item.Storage);
                try
                {
                    ValidatePreviewSource(p,item);
                    string thumb=CacheFile(p,item,ThumbName),preview=CacheFile(p,item,PreviewName),errorFile=CacheFile(p,item,ErrorName);
                    if(!refresh&&ValidPreview(thumb,256)&&ValidPreview(preview,640)){rows[id]=Row(DataUri(thumb),"",true);continue;}
                    if(!refresh&&File.Exists(errorFile))
                    {
                        try{rows[id]=Row("",Files.Load<string>(errorFile),true);continue;}catch(IOException){}catch(JsonException){}
                    }
                    string legacy=CacheFile(p,item,"thumbnail.png");
                    string source=!refresh&&ValidPreview(preview,640)?preview:!refresh&&ValidPreview(legacy,640)?legacy:Native(p,item);
                    Directory.CreateDirectory(batch);
                    jobs.Add(new(){["id"]=id,["source"]=source,["output"]=Path.Combine(batch,id+".png"),["preview"]=Path.Combine(batch,id+"-preview.png"),["validate_size"]=source!=preview&&source!=legacy,["width"]=item.Width,["height"]=item.Height});
                    temporaryFiles.Add(Path.Combine(batch,id+".png"));temporaryFiles.Add(Path.Combine(batch,id+"-preview.png"));
                    pending[id]=item;
                }
                catch(Exception ex)when(ex is IOException or InvalidDataException or NotSupportedException){rows[id]=Row("",ex.Message,false);}
            }
            if(jobs.Count>0)
            {
                var result=await Job(p,assets,new(){["images"]=jobs},ct,"thumbnail_tools.gd");
                foreach(var response in result.GetProperty("items").EnumerateArray())
                {
                    string id=Workbench.Get(response,"id");if(!pending.TryGetValue(id,out var item))throw new InvalidDataException("缩略图返回了未知资源。");
                    string error=response.GetProperty("ok").GetBoolean()?"":Workbench.Get(response,"error","Image conversion failed");
                    string thumb=CacheFile(p,item,ThumbName),preview=CacheFile(p,item,PreviewName),errorFile=CacheFile(p,item,ErrorName);
                    if(error.Length==0)
                    {
                        string t=Path.Combine(batch,id+".png"),v=Path.Combine(batch,id+"-preview.png");
                        if(!ValidPreview(t,256)||!ValidPreview(v,640))error="缩略图输出无效。";
                        else
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(thumb)!);
                            File.Move(t,thumb,true);File.Move(v,preview,true);
                            if(File.Exists(errorFile))File.Delete(errorFile);
                        }
                    }
                    if(error.Length>0)Files.Save(errorFile,error);
                    rows[id]=new(id,error.Length==0?DataUri(thumb):"",error,false,item.SourceGpuBytes,item.ReplacementGpuBytes,item.PixelFormatName,item.Storage);
                }
                if(pending.Keys.Any(id=>!rows.ContainsKey(id)))throw new InvalidDataException("缩略图结果不完整。");
            }
            var items=wanted.Select(id=>rows[id]).ToList();
            return new(items,items.Count(i=>!i.Cached&&i.Error.Length==0),items.Count(i=>i.Cached),timer.Elapsed.TotalMilliseconds,DecoderStarts-starts);
        }
        finally
        {
            foreach(string file in temporaryFiles)try{if(File.Exists(file))File.Delete(Files.Under(cleanupBatch!,Path.GetFileName(file)));}catch(IOException){}catch(UnauthorizedAccessException){}
            try{if(cleanupBatch!=null&&Directory.Exists(cleanupBatch)&&!Directory.EnumerateFileSystemEntries(cleanupBatch).Any())Directory.Delete(cleanupBatch);}catch(IOException){}catch(UnauthorizedAccessException){}
            ThumbnailGate.Release();
        }
    }
    static async Task<object> CachedPreview(Project p,string assets,string id,CancellationToken ct)
    {
        var item=Selected(p,id);ValidatePreviewSource(p,item);
        string preview=CacheFile(p,item,PreviewName),legacy=CacheFile(p,item,"thumbnail.png");bool cached=ValidPreview(preview,640)||ValidPreview(legacy,640);
        if(!cached)
        {
            var batch=await Thumbnails(p,assets,[id],ct);
            if(batch.Items[0].Error.Length>0)throw new InvalidDataException(batch.Items[0].Error);
        }
        string original=ValidPreview(preview,640)?preview:legacy;
        string replacement=item.Replacement.Length>0?Path.ChangeExtension(item.Replacement,"thumb.png"):"";
        return new{original=DataUri(original),replacement=ValidPreview(replacement,640)?DataUri(replacement):"",item.Width,item.Height,item.Mipmaps,cacheHit=cached,item.SourceGpuBytes,item.ReplacementGpuBytes,pixelFormat=item.PixelFormatName,item.Storage};
    }
}
