using System.Buffers.Binary;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GodotLocalization;

public sealed class ImageAsset
{
    public string Id {get;set;}="";
    public string ResourcePath {get;set;}="";
    public List<string> SourcePaths {get;set;}=[];
    public string SourceHash {get;set;}="";
    public string Format {get;set;}="";
    public int Width {get;set;}
    public int Height {get;set;}
    public int Mipmaps {get;set;}
    public int PixelFormat {get;set;}=-1;
    public int LayerCount {get;set;}=1;
    public List<ImageLayerReplacement> LayerReplacements {get;set;}=[];
    public bool IsArray=>Format=="ctexarray";
    public bool IsHdr=>IsArray&&(PixelFormat is >=8 and <=16 or 23 or 24);
    public int ReplacementPixelFormat=>!IsHdr?5:PixelFormat is 8 or 12?8:PixelFormat is 9 or 13?9:PixelFormat is 11 or 15?11:10;
    public bool HasReplacement=>Replacement.Length>0||LayerReplacements.Count>0;
    public string Storage {get;set;}="";
    public string PixelFormatName=>PixelFormat switch{0=>"L8",1=>"LA8",2=>"R8",3=>"RG8",4=>"RGB8",5=>"RGBA8",17=>"BC1",18=>"BC2",19=>"BC3",20=>"BC4",21=>"BC5",22=>"BC7",23=>"BC6H signed",24=>"BC6H unsigned",8=>"RF",9=>"RGF",10=>"RGBF",11=>"RGBAF",12=>"RH",13=>"RGH",14=>"RGBH",15=>"RGBAH",16=>"RGBE9995",_=>"Unknown"};
    public long? SourceGpuBytes=>Storage=="BasisU"?null:ImageWorkspace.EstimateGpuBytes(Width,Height,Mipmaps,PixelFormat)*LayerCount;
    public long? ReplacementGpuBytes=>ImageWorkspace.EstimateGpuBytes(Width,Height,Mipmaps,ReplacementPixelFormat)*LayerCount;
    public string Issue {get;set;}="";
    public string Replacement {get;set;}="";
    public string ReplacementHash {get;set;}="";
    public string DisplayPath=>SourcePaths.FirstOrDefault()??ResourcePath;
}

public static partial class ImageWorkspace
{
    const int MaxFile=128*1024*1024;
    static readonly HashSet<string> Extensions=new(StringComparer.OrdinalIgnoreCase){".ctex",".stex",".png",".jpg",".jpeg",".webp",".svg",".bmp",".tga",".exr",".hdr",".dds",".ktx",".ktx2",".basis",".ctex3d",".ctexarray",".ccube",".ccubearray",".tex",".atlastex"};
    static string Id(string path)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..24].ToLowerInvariant();
    static string Md5(string path){using var file=File.OpenRead(path);return Convert.ToHexString(MD5.HashData(file)).ToLowerInvariant();}
    static bool IsProject(Project p)=>Path.GetFileName(p.Source).Equals("project.godot",StringComparison.OrdinalIgnoreCase);
    static string SourceRoot(Project p)=>Path.GetDirectoryName(Path.GetFullPath(p.Source))!;
    static string Cache(Project p,ImageAsset image)=>Files.Under(p.Workspace,"images/cache/"+Id(image.ResourcePath)+"/"+image.SourceHash);
    static byte[] Read(Pck pack,PackEntry entry,int limit,bool partial=false)=>pack.ReadEntry(entry,limit,partial);
    static byte[] Head(string path){using var f=File.OpenRead(path);var bytes=new byte[(int)Math.Min(64,f.Length)];f.ReadExactly(bytes);return bytes;}
    public static (int Width,int Height) PngSize(ReadOnlySpan<byte> data)
    {
        if(data.Length<33||!data[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})||!data.Slice(12,4).SequenceEqual("IHDR"u8))
            throw new InvalidDataException("请选择有效的 PNG 图片。");
        uint width=BinaryPrimitives.ReadUInt32BigEndian(data[16..]),height=BinaryPrimitives.ReadUInt32BigEndian(data[20..]);
        if(width==0||height==0||width>32768||height>32768||(ulong)width*height>67_108_864)throw new InvalidDataException("图片尺寸超出范围，最多 6710 万像素。");
        return ((int)width,(int)height);
    }
    static void Describe(ImageAsset item,byte[] head)
    {
        try
        {
            if(item.Format=="png"){(item.Width,item.Height)=PngSize(head);item.PixelFormat=head[24]==8?head[25] switch{2=>4,6=>5,_=>-1}:-1;item.Storage="PNG";return;}
            if(item.IsArray){if(head.Length<52||!head.AsSpan(0,4).SequenceEqual("GSTL"u8)||BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(12))!=0)throw new InvalidDataException("纹理数组布局尚未支持。");item.LayerCount=checked((int)BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(8)));if(item.LayerCount<1||item.LayerCount>256)throw new InvalidDataException("纹理图层数量超出范围。");}
            if((item.Format!="ctex"&&!item.IsArray)||head.Length<52||(!item.IsArray&&!head.AsSpan(0,4).SequenceEqual("GST2"u8))||BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(4))!=1)
                throw new InvalidDataException("当前图片替换支持 Godot 4 标准 CTEX 和 PNG；此格式需单独适配。");
            item.PixelFormat=BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(48));
            item.Storage=BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(36)) switch{0=>"GPU/raw",1=>"PNG",2=>"WebP",3=>"BasisU",_=>"Unknown"};
            if(item.IsArray&&(item.PixelFormat<0||item.PixelFormat>24||item.Storage=="BasisU"))throw new InvalidDataException("纹理数组像素格式尚未支持。");
            item.Width=BinaryPrimitives.ReadUInt16LittleEndian(head.AsSpan(40));
            item.Height=BinaryPrimitives.ReadUInt16LittleEndian(head.AsSpan(42));
            item.Mipmaps=checked((int)BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(44)));
            int fullMips=0;for(int size=Math.Max(item.Width,item.Height);size>1;size/=2)fullMips++;
            if(item.Mipmaps!=0&&item.Mipmaps!=fullMips)throw new InvalidDataException("纹理缩略层级不完整，需要单独适配。");
            if((long)item.Width*item.Height>67_108_864)throw new InvalidDataException($"图片尺寸 {item.Width} × {item.Height} 超过 6710 万像素上限。");
            if(item.Width==0||item.Height==0||item.Mipmaps>16)
                throw new InvalidDataException("纹理尺寸或缩略层级超出支持范围。");
        }
        catch(Exception e)when(e is InvalidDataException or OverflowException){item.Issue=e.Message;}
    }
    public static Project Scan(Project p,CancellationToken ct,Action<string> log)
    {
        var found=new List<ImageAsset>();var imports=new Dictionary<string,List<string>>(StringComparer.Ordinal);
        void Mapping(string path,string text)
        {
            foreach(Match match in Regex.Matches(text,"(?m)^path(?:\\.[^=\\r\\n]+)?\\s*=\\s*\"res://([^\"]+)\""))
            {
                string target=Files.Relative(match.Groups[1].Value);
                if(!imports.TryGetValue(target,out var sources))imports[target]=sources=[];
                sources.Add(path[..^7]);
            }
        }
        if(IsProject(p))
        {
            foreach(string file in Files.Enumerate(SourceRoot(p)))
            {
                ct.ThrowIfCancellationRequested();string rel=Path.GetRelativePath(SourceRoot(p),file).Replace('\\','/');
                if(file.EndsWith(".import",StringComparison.OrdinalIgnoreCase)&&new FileInfo(file).Length<65536)Mapping(rel,File.ReadAllText(file));
                if(!Extensions.Contains(Path.GetExtension(file)))continue;
                if(found.Count>=10000)throw new InvalidDataException("单次最多扫描 10000 张图片。");
                var item=new ImageAsset{Id=Id(rel),ResourcePath=rel,SourceHash=Md5(file),Format=Path.GetExtension(file)[1..].ToLowerInvariant()};
                Describe(item,Head(file));if(new FileInfo(file).Length>MaxFile)item.Issue="图片资源超过 128 MiB。";found.Add(item);
            }
        }
        else
        {
            var pack=SourcePack(p).Pack;
            foreach(var e in pack.Entries)
            {
                ct.ThrowIfCancellationRequested();
                if(e.Path.EndsWith(".import",StringComparison.OrdinalIgnoreCase)&&e.Size<65536&&(e.Flags&4)==0)
                    Mapping(e.Path,Encoding.UTF8.GetString(Read(pack,e,65536)));
                if(!Extensions.Contains(Path.GetExtension(e.Path)))continue;
                if(found.Count>=10000)throw new InvalidDataException("单次最多扫描 10000 张图片。");
                var item=new ImageAsset{Id=Id(e.Path),ResourcePath=e.Path,SourceHash=Convert.ToHexString(e.Md5).ToLowerInvariant(),Format=Path.GetExtension(e.Path)[1..].ToLowerInvariant()};
                if((e.Flags&4)!=0)item.Issue="图片资源采用加密或差分格式。";
                else{Describe(item,Read(pack,e,64,true));if(e.Size>MaxFile)item.Issue="图片资源超过 128 MiB。";}
                found.Add(item);
            }
        }
        var previous=p.Images.ToDictionary(i=>i.ResourcePath,StringComparer.Ordinal);
        foreach(var item in found)
        {
            if(imports.TryGetValue(item.ResourcePath,out var paths))item.SourcePaths=paths.Distinct(StringComparer.Ordinal).ToList();
            if(previous.TryGetValue(item.ResourcePath,out var old)&&old.SourceHash==item.SourceHash)
            {item.Replacement=old.Replacement;item.ReplacementHash=old.ReplacementHash;item.LayerReplacements=old.LayerReplacements;}
        }
        ct.ThrowIfCancellationRequested();p.Images=found.OrderBy(i=>i.DisplayPath,StringComparer.OrdinalIgnoreCase).ToList();p.Save();
        log($"图片扫描完成：{found.Count} 张，{found.Count(i=>i.Issue.Length==0)} 张可处理。");return p;
    }
    static ImageAsset Selected(Project p,string id)=>p.Images.SingleOrDefault(i=>i.Id==id)??throw new InvalidDataException("请先选择图片。");
    static string Native(Project p,ImageAsset item)
    {
        if(item.Issue.Length>0)throw new InvalidDataException(item.Issue);
        string rel=Files.Relative(item.ResourcePath);
        if(Id(rel)!=item.Id||!Regex.IsMatch(item.SourceHash,"^[a-f0-9]{32}$"))throw new InvalidDataException("图片记录无效，请重新扫描。");
        string target=Files.Under(Cache(p,item),"source."+item.Format);
        if(IsProject(p))
        {
            string source=Files.Under(SourceRoot(p),rel);
            if(new FileInfo(source).Length>MaxFile||Md5(source)!=item.SourceHash)throw new InvalidDataException("原图片已变化，请重新扫描。");
            if(!File.Exists(target)||Md5(target)!=item.SourceHash){Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.Copy(source,target,true);}
        }
        else
        {
            var snapshot=SourcePack(p);var pack=snapshot.Pack;var entry=snapshot.Entries.GetValueOrDefault(rel)??throw new InvalidDataException("原图片路径已变化，请重新扫描。");
            if(Convert.ToHexString(entry.Md5).ToLowerInvariant()!=item.SourceHash)throw new InvalidDataException("原图片已变化，请重新扫描。");
            if(!File.Exists(target)||Md5(target)!=item.SourceHash)
            {Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.WriteAllBytes(target,Read(pack,entry,MaxFile));}
        }
        return target;
    }
    static async Task<JsonElement> RunJob(Project p,string assets,Dictionary<string,object> job,CancellationToken ct,string scriptName)
    {
        string gdre=Path.Combine(assets,"vendor","gdre","gdre_tools.exe"),script=Path.Combine(assets,"runtime",scriptName);
        if(!File.Exists(gdre)||!File.Exists(script))throw new FileNotFoundException("图片转换组件缺失，请重新构建工具。");
        string root=Files.Under(p.Workspace,"images/jobs/"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        string result=Path.Combine(root,"result.json"),request=Path.Combine(root,"job.json");job["result"]=result;Files.Save(request,job);
        Files.Write(Path.Combine(root,"project.godot"),"config_version=5\n[application]\nconfig/name=\"GLOC Image Tools\"\n");
        var psi=new ProcessStartInfo(gdre){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=root};
        foreach(string a in new[]{"--headless","--path",root,"--script",script,"--",request})psi.ArgumentList.Add(a);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(90));using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct,timeout.Token);
        using var proc=Process.Start(psi)??throw new IOException("图片转换组件启动失败。");
        Interlocked.Increment(ref decoderStarts);
        using var registration=linked.Token.Register(()=>{try{proc.Kill(true);}catch(InvalidOperationException){}});
        var stdout=proc.StandardOutput.ReadToEndAsync();var stderr=proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync();Files.Write(Path.Combine(root,"conversion.log"),await stdout+"\n"+await stderr);
        ct.ThrowIfCancellationRequested();if(timeout.IsCancellationRequested)throw new IOException("图片转换超时。");
        if(!File.Exists(result))throw new IOException("图片转换失败，请检查 images/jobs 中的日志。");
        var response=Files.Load<JsonElement>(result);
        if(proc.ExitCode!=0||!response.GetProperty("ok").GetBoolean())throw new InvalidDataException("图片转换失败："+Workbench.Get(response,"error"));
        return response;
    }
    static async Task<string> Decoded(Project p,string assets,ImageAsset item,CancellationToken ct)
    {
        string native=Native(p,item),cache=Cache(p,item),png=Path.Combine(cache,"original.png"),thumb=Path.Combine(cache,"thumbnail.png");
        if(!File.Exists(png)||!File.Exists(thumb))
            await Job(p,assets,new(){["operation"]="decode",["source"]=native,["output"]=png,["thumbnail"]=thumb,["width"]=item.Width,["height"]=item.Height},ct);
        return png;
    }
    public static Task<object> Preview(Project p,string assets,string id,CancellationToken ct,int layer=0){var item=Selected(p,id);CheckLayer(item,layer);return item.IsArray?PreviewLayer(p,assets,item,layer,ct):CachedPreview(p,assets,id,ct);}
    public static async Task<Project> Replace(Project p,string assets,string id,string path,CancellationToken ct,int layer=0)
    {
        var item=Selected(p,id);CheckLayer(item,layer);if(item.IsArray)return await ReplaceLayer(p,assets,item,layer,path,ct);Native(p,item);
        if(!Path.GetExtension(path).Equals(".png",StringComparison.OrdinalIgnoreCase)||new FileInfo(path).Length>MaxFile)throw new InvalidDataException("请选择不超过 128 MiB 的 PNG 图片。");
        var size=PngSize(Head(path));if(size!=(item.Width,item.Height))throw new InvalidDataException($"替换图片必须保持 {item.Width} × {item.Height} 像素。");
        string replacement=Files.Under(p.Workspace,"images/replacements/"+item.Id+"/"+Guid.NewGuid().ToString("N")+".png");Directory.CreateDirectory(Path.GetDirectoryName(replacement)!);
        await Job(p,assets,new(){["operation"]="normalize",["source"]=Path.GetFullPath(path),["output"]=replacement,["thumbnail"]=Path.ChangeExtension(replacement,"thumb.png"),["width"]=item.Width,["height"]=item.Height},ct);
        item.Replacement=replacement;item.ReplacementHash=Files.Hash(replacement);p.Save();return p;
    }
    public static Project Clear(Project p,string id,int? layer=null){var item=Selected(p,id);if(layer.HasValue)CheckLayer(item,layer.Value);if(item.IsArray){if(layer.HasValue)item.LayerReplacements.RemoveAll(r=>r.Layer==layer.Value);else item.LayerReplacements.Clear();}else{item.Replacement="";item.ReplacementHash="";}p.Save();return p;}
    public static async Task<object> Export(Project p,string assets,string id,string parent,CancellationToken ct,int layer=0)
    {
        var item=Selected(p,id);CheckLayer(item,layer);string png=item.IsArray?await DecodeLayer(p,assets,item,layer,ct):await Decoded(p,assets,item,ct);
        parent=Path.GetFullPath(parent);string source=SourceRoot(p);
        if(parent.Equals(source,StringComparison.OrdinalIgnoreCase)||parent.StartsWith(source+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("PNG 输出目录请放在游戏目录之外。");
        string output=Files.Under(parent,"GodotImage-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(output);string filename=Path.GetFileNameWithoutExtension(item.DisplayPath)+(item.IsArray?$"-layer-{layer+1:D3}":"")+(item.IsHdr?".exr":".png");File.Copy(png,Files.Under(output,filename));
        Files.Save(Path.Combine(output,"image.json"),new{item.Id,item.ResourcePath,item.SourcePaths,item.Width,item.Height,item.SourceHash,item.LayerCount,layer,item.IsHdr});
        return new{output,file=Path.Combine(output,filename)};
    }
    public static string ReloadPath(string mount,ImageAsset item)=>(item.Format=="ctex"||item.IsArray)?mount+"/images/"+item.Id+"."+item.Format:item.ResourcePath;
    public static async Task<int> Stage(Project p,string assets,string stage,string mount,CancellationToken ct,Action<string> log)
    {
        var selected=p.Images.Where(i=>i.HasReplacement).ToList();if(selected.Count==0)return 0;
        if(p.EngineMajor!=4)throw new NotSupportedException("本版图片补丁运行层支持 Godot 4；Godot 3 图片替换仍需适配。");
        foreach(var item in selected)
        {
            ct.ThrowIfCancellationRequested();string native=Native(p,item),rel=Files.Relative(item.ResourcePath);
            if(rel.StartsWith("_gloc/",StringComparison.Ordinal)||!Extensions.Contains(Path.GetExtension(rel)))throw new InvalidDataException("图片路径与补丁运行资源冲突。");
            if(item.IsArray){string arrayOutput=Files.Under(stage,rel);Directory.CreateDirectory(Path.GetDirectoryName(arrayOutput)!);await StageArray(p,assets,item,native,arrayOutput,ct);log("已回填图片："+item.DisplayPath);continue;}
            if(!File.Exists(item.Replacement)||Files.Hash(item.Replacement)!=item.ReplacementHash)throw new InvalidDataException("暂存图片已变化，请重新导入替换 PNG。");
            if(PngSize(Head(item.Replacement))!=(item.Width,item.Height))throw new InvalidDataException("暂存图片尺寸已变化。");
            string output=Files.Under(stage,rel);Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            if(item.Format=="png")File.Copy(item.Replacement,output);
            else await Job(p,assets,new(){["operation"]="encode",["source"]=item.Replacement,["template"]=native,["output"]=output,["width"]=item.Width,["height"]=item.Height},ct);
            log("已回填图片："+item.DisplayPath);
        }
        Files.Save(Files.Under(stage,mount+"/images.json"),selected.Select(i=>new{i.ResourcePath,reloadPath=ReloadPath(mount,i),i.SourcePaths,i.Width,i.Height,i.Mipmaps,i.LayerCount}));
        Files.Write(Files.Under(stage,mount+"/images_runtime.gd"),File.ReadAllText(Path.Combine(assets,"runtime","images4.gd")).Replace("__MOUNT__",mount));
        return selected.Count;
    }
}
