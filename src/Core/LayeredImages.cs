namespace GodotLocalization;

public sealed class ImageLayerReplacement
{
    public int Layer {get;set;}
    public string Path {get;set;}="";
    public string Hash {get;set;}="";
}

public static partial class ImageWorkspace
{
    static void CheckLayer(ImageAsset item,int layer)
    {
        if(layer<0||layer>=item.LayerCount)throw new InvalidDataException("图层编号超出范围。");
    }
    static async Task<object> PreviewLayer(Project p,string assets,ImageAsset item,int layer,CancellationToken ct)
    {
        CheckLayer(item,layer);ValidatePreviewSource(p,item);
        string original=CacheFile(p,item,$"layer-{layer}-preview-v3.png"),thumb=CacheFile(p,item,$"layer-{layer}-thumb-v3.png");bool cached=ValidPreview(original,640);
        if(!cached)
        {
            var result=await Job(p,assets,new(){["images"]=new[]{new Dictionary<string,object>{["id"]=item.Id,["source"]=Native(p,item),["layer"]=layer,["output"]=thumb,["preview"]=original,["validate_size"]=true,["width"]=item.Width,["height"]=item.Height}}},ct,"thumbnail_tools.gd");
            var response=result.GetProperty("items")[0];if(!response.GetProperty("ok").GetBoolean())throw new InvalidDataException("图片转换失败："+Workbench.Get(response,"error"));
            if(!ValidPreview(original,640))throw new InvalidDataException("缩略图输出无效。");
        }
        var replacement=item.LayerReplacements.SingleOrDefault(r=>r.Layer==layer);
        string path=replacement==null?"":Path.ChangeExtension(replacement.Path,"thumb.png");
        return new{original=DataUri(original),replacement=ValidPreview(path,640)?DataUri(path):"",item.Width,item.Height,item.Mipmaps,item.LayerCount,layer,item.IsHdr,cacheHit=cached,item.SourceGpuBytes,item.ReplacementGpuBytes,pixelFormat=item.PixelFormatName,item.Storage};
    }
    static async Task<string> DecodeLayer(Project p,string assets,ImageAsset item,int layer,CancellationToken ct)
    {
        CheckLayer(item,layer);string native=Native(p,item),path=CacheFile(p,item,$"layer-{layer}."+(item.IsHdr?"exr":"png"));
        if(!File.Exists(path))await Job(p,assets,new(){["operation"]="decode",["source"]=native,["layer"]=layer,["hdr"]=item.IsHdr,["format"]=item.ReplacementPixelFormat,["output"]=path,["width"]=item.Width,["height"]=item.Height},ct);
        return path;
    }
    static async Task<Project> ReplaceLayer(Project p,string assets,ImageAsset item,int layer,string path,CancellationToken ct)
    {
        CheckLayer(item,layer);Native(p,item);
        string extension=item.IsHdr?".exr":".png";
        if(!Path.GetExtension(path).Equals(extension,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException(item.IsHdr?"HDR 图层请导入 EXR 文件。":"请选择有效的 PNG 图片。");
        if(new FileInfo(path).Length>MaxFile)throw new InvalidDataException("图片资源超过 128 MiB。");
        string replacement=Files.Under(p.Workspace,"images/replacements/"+item.Id+"/"+Guid.NewGuid().ToString("N")+extension);Directory.CreateDirectory(Path.GetDirectoryName(replacement)!);
        await Job(p,assets,new(){["operation"]="normalize",["source"]=Path.GetFullPath(path),["hdr"]=item.IsHdr,["format"]=item.ReplacementPixelFormat,["output"]=replacement,["thumbnail"]=Path.ChangeExtension(replacement,"thumb.png"),["width"]=item.Width,["height"]=item.Height},ct);
        ct.ThrowIfCancellationRequested();string hash=Files.Hash(replacement);item.LayerReplacements.RemoveAll(r=>r.Layer==layer);item.LayerReplacements.Add(new(){Layer=layer,Path=replacement,Hash=hash});p.Save();return p;
    }
    static async Task StageArray(Project p,string assets,ImageAsset item,string native,string output,CancellationToken ct)
    {
        if(item.LayerReplacements.Select(r=>r.Layer).Distinct().Count()!=item.LayerReplacements.Count)throw new InvalidDataException("图层替换记录重复。");
        foreach(var replacement in item.LayerReplacements)
        {
            CheckLayer(item,replacement.Layer);
            if(!File.Exists(replacement.Path)||new FileInfo(replacement.Path).Length>MaxFile||Files.Hash(replacement.Path)!=replacement.Hash)throw new InvalidDataException("暂存图层已变化，请重新导入。");
        }
        await Job(p,assets,new(){["operation"]="encode-array",["template"]=native,["output"]=output,["replacements"]=item.LayerReplacements.Select(r=>new{layer=r.Layer,path=r.Path}).ToArray()},ct);
    }
}
