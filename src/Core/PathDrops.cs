namespace GodotLocalization;

public sealed record DropResolution(string Target, string Path);

public static class PathDrops
{
    static readonly string[] Fonts = [".ttf", ".otf", ".ttc"];
    public static DropResolution Resolve(string dropped, string target = "auto")
    {
        if (string.IsNullOrWhiteSpace(dropped)) throw new IOException("拖入的路径无效。");
        string path = Path.GetFullPath(dropped);
        bool directory = Directory.Exists(path);
        if (!directory && !File.Exists(path)) throw new IOException("拖入的文件或文件夹不存在。");
        string extension = System.IO.Path.GetExtension(path).ToLowerInvariant();
        string OneFile(Func<string, bool> predicate)
        {
            var matches = Directory.EnumerateFiles(path, "*", SearchOption.TopDirectoryOnly).Where(predicate).Take(2).ToArray();
            return matches.Length switch
            {
                1 => matches[0],
                0 => throw new IOException("文件夹中没有匹配的文件，请拖入具体文件。"),
                _ => throw new IOException("文件夹中有多个匹配文件，请拖入要使用的具体文件。")
            };
        }
        if(target.StartsWith("ai.",StringComparison.Ordinal))
        {
            string field=target[3..];
            if(field is "project" or "open"){
                if(!directory){if(field=="open"&&!System.IO.Path.GetFileName(path).Equals("project.db",StringComparison.OrdinalIgnoreCase))throw new IOException("Drop an AI project folder or project.db.");path=System.IO.Path.GetDirectoryName(path)!;}
                if(field=="open"&&!File.Exists(System.IO.Path.Combine(path,"project.db")))throw new IOException("AI project.db was not found.");
                return new(target,path);
            }
            string[] extensions=field switch {"input" or "sourceUpdate" or "reuse"=>[".json",".csv"],"terms"=>[".json",".csv",".md",".txt"],"background" or "rules" or "prompt" or "reviewPrompt"=>[".txt",".md"],_=>throw new IOException("Unknown AI path field.")};
            if(directory)path=OneFile(f=>extensions.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant())&&!f.EndsWith(".gloc.json",StringComparison.OrdinalIgnoreCase));
            if(!extensions.Contains(System.IO.Path.GetExtension(path).ToLowerInvariant()))throw new IOException("Unsupported file type for this field.");
            return new(target,path);
        }
        if(target=="audio-folder"){if(!directory)throw new IOException("Choose the replacement audio folder.");return new(target,path);}
        if(target=="audio"){
            if(directory)path=OneFile(f=>new[]{".wav",".ogg",".mp3"}.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant()));
            if(!new[]{".wav",".ogg",".mp3"}.Contains(System.IO.Path.GetExtension(path).ToLowerInvariant()))throw new IOException("Choose WAV, OGG or MP3 audio up to 128 MiB.");
            return new(target,path);
        }
        if(target=="keyExe")return Resolve(path,"gameExe") with {Target=target};
        if(target=="migration")return Resolve(path,"dictionary") with {Target=target};
        if(target is "image" or "image-hdr"){
            string ext=target=="image-hdr"?".exr":".png";
            if(directory)path=OneFile(f=>f.EndsWith(ext,StringComparison.OrdinalIgnoreCase));
            if(!path.EndsWith(ext,StringComparison.OrdinalIgnoreCase))throw new IOException("Expected "+ext+" image.");
            return new("image",path);
        }
        if(target is "image-output" or "export" or "export-csv" or "changes")return new(target,directory?path:System.IO.Path.GetDirectoryName(path)!);
        if (target is "workspace" or "output") return new(target, directory ? path : System.IO.Path.GetDirectoryName(path)!);
        if (target == "font")
        {
            if (directory) path = OneFile(f => Fonts.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant()));
            if (!Fonts.Contains(System.IO.Path.GetExtension(path).ToLowerInvariant())) throw new IOException("请拖入 TTF、OTF、TTC 字体或包含单个字体的文件夹。");
            return new("font", path);
        }
        if (target == "gameExe")
        {
            if (directory) path = OneFile(f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !System.IO.Path.GetFileName(f).Contains("Uninstall", StringComparison.OrdinalIgnoreCase) && !System.IO.Path.GetFileName(f).Contains("Launcher", StringComparison.OrdinalIgnoreCase));
            if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) throw new IOException("请拖入游戏 EXE 文件。");
            return new("gameExe", path);
        }
        if (target == "dictionary")
        {
            if (directory) path = OneFile(f => (f.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) && !f.EndsWith(".gloc.json", StringComparison.OrdinalIgnoreCase));
            if (!(path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) || path.EndsWith(".gloc.json", StringComparison.OrdinalIgnoreCase)) throw new IOException("请拖入 JSON 或 CSV 翻译词表。");
            return new("dictionary", path);
        }
        if (target == "project")
        {
            if (directory) path = System.IO.Path.Combine(path, "project.gloc.json");
            if (!File.Exists(path) || !path.EndsWith(".gloc.json", StringComparison.OrdinalIgnoreCase)) throw new IOException("请拖入本地化工程文件或工程文件夹。");
            return new("project", path);
        }
        if (target == "source")
        {
            if (!directory && extension is not (".exe" or ".pck") && !System.IO.Path.GetFileName(path).Equals("project.godot", StringComparison.OrdinalIgnoreCase)) throw new IOException("请拖入游戏文件夹、PCK、EXE 或 project.godot。");
            return new("source", path);
        }
        if (target != "auto") throw new IOException("此输入框不接受路径拖放。");
        if (directory)
        {
            if (File.Exists(System.IO.Path.Combine(path, "project.gloc.json"))) return Resolve(path, "project");
            if (File.Exists(System.IO.Path.Combine(path, "project.godot")) || Directory.EnumerateFiles(path, "*.pck").Any() || Directory.EnumerateFiles(path, "*.exe").Any()) return Resolve(path, "source");
            if (Directory.EnumerateFiles(path).Any(f => Fonts.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant()))) return Resolve(path, "font");
            throw new IOException("请把此文件夹拖到对应的工程或输出路径框。");
        }
        if (path.EndsWith(".gloc.json", StringComparison.OrdinalIgnoreCase)) return Resolve(path, "project");
        if (Fonts.Contains(extension)) return Resolve(path, "font");
        if (extension is ".json" or ".csv") return Resolve(path, "dictionary");
        return Resolve(path, "source");
    }
}
