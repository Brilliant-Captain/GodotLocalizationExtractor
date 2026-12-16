using System.Text.RegularExpressions;

namespace GodotLocalization;

public sealed class ModManifest
{
    public int Schema {get;set;}=1;
    public string DeploymentMode {get;set;}="drop-in";
    public string ModId {get;set;}="";
    public string GameExe {get;set;}="";
    public string SteamAppId {get;set;}="";
    public string Name {get;set;}="";
    public string Loader {get;set;}="";
    public Dictionary<string,string> Files {get;set;}=[];
}
public static class ModBuilder
{
    public static object Build(Project p,string assets,CancellationToken ct,Action<string> log)
    {
        if(!Regex.IsMatch(p.ModId,@"^[A-Za-z][A-Za-z0-9_]{0,47}$"))throw new ArgumentException("模组 ID 以字母开头，仅含字母、数字和下划线，最长 48 位。");
        if(p.EngineMajor is not (3 or 4))throw new NotSupportedException("当前运行脚本支持 Godot 3/4。");
        if(p.ModProtection is not ("none" or "loader-aes"))throw new InvalidDataException("模组保护方式无效。");
        bool protect=p.ModProtection=="loader-aes";
        if(protect&&p.EngineMajor!=4)throw new InvalidDataException("加密封装目前支持 Godot 4。");
        p.DeploymentMode="drop-in";
        string deploymentIssue=DeploymentIssue(p);if(deploymentIssue.Length>0)throw new IOException(deploymentIssue);
        var terms=p.Terms.Where(t=>!t.Obsolete&&t.Translation.Length>0).ToList();if(terms.Count==0&&!p.Images.Any(i=>i.HasReplacement)&&!p.Audio.Any(i=>i.HasReplacement&&i.Enabled))throw new InvalidOperationException("请至少填写一条译文，或启用图片、音频替换。");
        if(terms.Any(t=>TextExtractor.Issues(t).Any(i=>i.Contains("占位符"))))throw new InvalidDataException("存在占位符或富文本标签不一致的译文，请先在文本工作台修正。");
        if(!Workbench.ValidLocale(p.TargetLocale))throw new InvalidDataException("目标语言代码无效。");
        if(p.Font.Length>0&&terms.Count>0)
        {
            if(!File.Exists(p.Font))throw new FileNotFoundException("所选字体文件不存在。");
            var fontCheck=System.Text.Json.JsonSerializer.SerializeToElement(FontCoverage.Check(p.Font,terms),Files.Json);
            if(fontCheck.GetProperty("missingCount").GetInt32()>0)throw new InvalidDataException("字体缺少译文中的字形，请先更换字体或修正译文。");
        }
        string exe=Path.GetFileName(p.GameExe);if(exe.Length==0||!exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("请指定游戏 EXE 文件名。");
        string parent=p.Output.Length>0?Path.GetFullPath(p.Output):Path.Combine(p.Workspace,"builds");string gameDir=GameDirectory(p);
        if(parent.Equals(gameDir,StringComparison.OrdinalIgnoreCase)||parent.StartsWith(gameDir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("发布目录请放在游戏目录之外。");
        string sourceDir=Directory.Exists(p.Source)?Path.GetFullPath(p.Source):Path.GetDirectoryName(Path.GetFullPath(p.Source))!;
        if(parent.Equals(sourceDir,StringComparison.OrdinalIgnoreCase)||parent.StartsWith(sourceDir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("发布目录请放在原始资源目录之外。");
        string output=Path.Combine(parent,p.ModId+"-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..4]);
        string mount="_gloc/"+p.ModId;string stage=Path.Combine(p.Workspace,"build-staging",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
        bool completed=false;try
        {
        if(terms.Count>0)
        {
        Files.Save(Files.Under(stage,mount+"/translations.json"),terms);
        string runtime=File.ReadAllText(Path.Combine(assets,"runtime",$"translator{p.EngineMajor}.gd")).Replace("__MOUNT__",mount).Replace("__FONT_SIZE__",p.FontSize.ToString()).Replace("__TARGET_LOCALE__",p.TargetLocale);
        Files.Write(Files.Under(stage,mount+"/runtime.gd"),runtime);
        if(p.Font.Length>0)File.Copy(p.Font,Files.Under(stage,mount+"/font.bin"));
        }
        int images=ImageWorkspace.Stage(p,assets,stage,mount,ct,log).GetAwaiter().GetResult();
        int audio=AudioWorkspace.Stage(p,stage,mount,ct,log);
        if(audio>0)Files.Write(Files.Under(stage,mount+"/audio_runtime.gd"),File.ReadAllText(Path.Combine(assets,"runtime","audio4.gd")).Replace("__MOUNT__",mount));
        string modDir="localization/"+p.ModId;Directory.CreateDirectory(Files.Under(output,modDir));
        var payloads=Files.Enumerate(stage).Select(f=>(Path.GetRelativePath(stage,f).Replace('\\','/'),f)).ToList();
        foreach(var image in p.Images.Where(i=>i.HasReplacement&&(i.Format=="ctex"||i.IsArray)))payloads.Add((ImageWorkspace.ReloadPath(mount,image),Files.Under(stage,image.ResourcePath)));
        foreach(var item in p.Audio.Where(i=>i.HasReplacement&&i.Enabled))payloads.Add((AudioWorkspace.ReloadPath(mount,item),Files.Under(stage,item.ResourcePath)));
        string packPath=Files.Under(output,modDir+(protect?"/translation.gmod":"/translation.pck"));
        string plainPath=protect?Path.Combine(stage,".package.pck"):packPath;
        Pck.Write(plainPath,payloads,p.EngineMajor,0,ct);
        string loader=File.ReadAllText(Path.Combine(assets,"runtime",protect?"protected_loader4.gd":"loader.gd")).Replace("__MOUNT__",mount).Replace("__MOD_ID__",p.ModId);
        if(protect)
        {
            byte[] key=ModProtection.Encrypt(plainPath,packPath,ct);
            loader=loader.Replace("__KEY__",Convert.ToHexString(key).ToLowerInvariant());
            File.Delete(plainPath);
            log("已生成 AES-256 封装。加载器携带密钥；运行时临时解密到游戏用户目录。");
        }
        Files.Write(Files.Under(output,modDir+"/loader.gd"),loader);
        Files.Write(Path.Combine(output,"override.cfg"),Configuration(p.ModId));
        string steamId=p.SteamAppId.Length>0?p.SteamAppId:SteamSupport.Detect(p.GameExe);if(steamId.Length==0)steamId=SteamSupport.Detect(p.Source);
        if(steamId.Length>0&&!SteamSupport.Valid(steamId))throw new InvalidDataException("Steam App ID 无效。");
        p.SteamAppId=steamId;
        var manifest=new ModManifest {DeploymentMode=p.DeploymentMode,ModId=p.ModId,GameExe=exe,SteamAppId=steamId,Name=p.Name,Loader=modDir+"/loader.gd"};
        foreach(var f in Files.Enumerate(Files.Under(output,modDir)))manifest.Files[Path.GetRelativePath(output,f).Replace('\\','/')]=Files.Hash(f);
        manifest.Files["override.cfg"]=Files.Hash(Path.Combine(output,"override.cfg"));
        Files.Save(Path.Combine(output,"localization-mod.json"),manifest);
        Files.Write(Path.Combine(output,"README.txt"),DropInInstructions(p,modDir));
        Files.Save(Path.Combine(output,"build-report.json"),new{p.DeploymentMode,p.ModProtection,toolVersion=typeof(Workbench).Assembly.GetName().Version!.ToString(3),p.EngineVersion,p.PackVersion,p.SourceLocale,p.TargetLocale,translated=terms.Count,images,audio,audioResources=p.Audio.Where(i=>i.HasReplacement&&i.Enabled).Select(i=>new{i.ResourcePath,i.SourceHash,i.ReplacementHash,i.Seconds,i.ReplacementSeconds}),imageResources=p.Images.Where(i=>i.HasReplacement).Select(i=>new{i.ResourcePath,i.SourceHash,i.ReplacementHash,i.Width,i.Height,i.Mipmaps,i.LayerCount,replacedLayers=i.LayerReplacements.Select(r=>r.Layer)}),font=terms.Count>0?Path.GetFileName(p.Font):"",fontSha256=terms.Count>0&&p.Font.Length>0?Files.Hash(p.Font):null,p.FontSize,warnings=p.Warnings});
        p.Save();completed=true;log("模组发布包已生成："+output);return new {output,deploymentMode=p.DeploymentMode,protection=p.ModProtection,translated=terms.Count,images,audio,pack=packPath};
        }finally{Directory.Delete(stage,true);if(!completed&&Directory.Exists(output))Directory.Delete(output,true);}
    }
    public static string Configuration(string id)=>"; Godot localization: "+id+"\n[autoload]\nGloc_"+id+"=\"*res://localization/"+id+"/loader.gd\"\n";
    static string GameDirectory(Project p)
    {
        if(Path.IsPathFullyQualified(p.GameExe)&&File.Exists(p.GameExe))return Path.GetDirectoryName(Path.GetFullPath(p.GameExe))!;
        return Directory.Exists(p.Source)?Path.GetFullPath(p.Source):Path.GetDirectoryName(Path.GetFullPath(p.Source))!;
    }
    public static string DeploymentIssue(Project p)
    {
        string dir=GameDirectory(p);
        string config=Files.Under(dir,"override.cfg");
        bool own=File.Exists(config)&&File.ReadAllText(config).TrimStart('\uFEFF').Replace("\r\n","\n").Trim()==Configuration(p.ModId).Trim();
        if((File.Exists(config)||Directory.Exists(config))&&!own)return "游戏目录已有其他 override.cfg，请保留原配置，在独立副本中移除旧汉化或合并挂载项后再操作。";
        if(!Regex.IsMatch(p.ModId,@"^[A-Za-z][A-Za-z0-9_]{0,47}$"))return "模组 ID 无效。";
        string folder=Files.Under(dir,"localization/"+p.ModId);
        if((Directory.Exists(folder)||File.Exists(folder))&&!own)return "游戏目录已有同名本地化补丁，请先移走旧补丁或选择新的模组 ID。";
        return "";
    }
    static string DropInInstructions(Project p,string modDir)
    {
        int text=p.Terms.Count(t=>!t.Obsolete&&t.Translation.Length>0),images=p.Images.Count(i=>i.HasReplacement),layers=p.Images.Sum(i=>i.LayerReplacements.Count);
        bool includesFont=text>0&&p.Font.Length>0;
        return $"本地化补丁 / Localization Patch\nID: {p.ModId}\n目标语言 / Target locale: {p.TargetLocale}\n\n"+
            $"中文\n内容：{text} 条译文，{p.Audio.Count(i=>i.HasReplacement&&i.Enabled)} 条音频替换，{images} 个纹理资源，其中 {layers} 个数组图层替换；字体：{(includesFont?"包含后备字体":"沿用游戏")}。\n"+
            (p.ModProtection=="loader-aes"?"资源保护：AES-256 封装用于阻挡普通直接解包；加载器携带密钥，运行时会产生临时明文缓存。正常退出时清理；异常退出后可删除用户目录 gloc-cache 中本模组目录。运行时提取仍然可能。\n":"")+
            "安装：退出游戏，将 override.cfg 和 localization 放到游戏程序旁，再正常启动；Steam 版本从 Steam 启动。\n"+
            $"已有配置：保留原设置，在 [autoload] 中合并 Gloc_{p.ModId} 项。\n"+
            $"移除：退出游戏，删除 {modDir} 并移除该 autoload 项。仅当 override.cfg 为本补丁独占且未修改时才删除整个文件。\n"+
            "注意：保留存档和其他模组；图片格式及显存占用可能变化，先检查实际效果。\n\n"+
            $"English\nContents: {text} translations, {p.Audio.Count(i=>i.HasReplacement&&i.Enabled)} audio replacements, {images} texture resources, including {layers} replaced array layers. Font: {(includesFont?"fallback included":"game default")}.\n"+
            (p.ModProtection=="loader-aes"?"Protection: AES-256 wrapping deters ordinary unpacking. The loader includes its key and creates a temporary plaintext cache. Normal exit removes it; after a crash, remove this mod's directory under gloc-cache in game user data. Runtime extraction remains possible.\n":"")+
            "Install: close the game, copy override.cfg and localization beside the game executable, then launch normally (through Steam when applicable).\n"+
            $"Existing configuration: preserve settings and merge Gloc_{p.ModId} into [autoload].\n"+
            $"Remove: close the game, delete {modDir} and remove that autoload entry. Delete the whole override.cfg only if it belongs solely to this patch and was not modified.\n"+
            "Keep saves and other mods. Image formats and texture memory may change; verify the result before distribution.\n\n"+
            "README.txt、localization-mod.json、build-report.json 为说明和记录，运行时可省略。\nREADME.txt, localization-mod.json and build-report.json are documentation and records; they are optional at runtime.\n";
    }
}
