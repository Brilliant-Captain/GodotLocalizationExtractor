using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GodotLocalization;

public static class Files
{
    public static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true, PropertyNameCaseInsensitive = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public static string Hash(string path) { using var stream = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant(); }
    public static void Write(string path, string text, Encoding? encoding = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".tmp-" + Guid.NewGuid().ToString("N");
        try { File.WriteAllText(tmp, text, encoding ?? new UTF8Encoding(false)); File.Move(tmp, path, true); }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
    public static void Save<T>(string path, T value) => Write(path, JsonSerializer.Serialize(value, Json));
    public static T Load<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json) ?? throw new InvalidDataException("文件内容为空。");
    public static string Relative(string path)
    {
        if (path.StartsWith("res://", StringComparison.Ordinal)) path = path[6..];
        path = path.Replace('\\', '/');
        if (string.IsNullOrEmpty(path) || path.StartsWith('/') || path.Contains(':') || path.Any(char.IsControl)) throw new InvalidDataException("资源路径无效。");
        var parts = path.Split('/');
        if (parts.Any(p => p is "" or "." or ".." || p.EndsWith(' ') || p.EndsWith('.') || p.IndexOfAny(['<','>','"','|','?','*']) >= 0 || System.Text.RegularExpressions.Regex.IsMatch(p, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase))) throw new InvalidDataException("资源路径含有不支持的片段。");
        return path;
    }
    public static string Under(string root, string relative)
    {
        relative = Relative(relative);
        root = Path.GetFullPath(root);
        var target = Path.GetFullPath(Path.Combine(root, relative));
        if (!target.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("路径超出输出目录。");
        for (var p = new DirectoryInfo(Path.GetDirectoryName(target)!); p != null; p = p.Parent)
            if (p.Exists && (p.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("输出目录含有链接，请选择普通目录。");
        if (File.Exists(target) && (File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0) throw new IOException("目标文件为链接。");
        return target;
    }
    public static IEnumerable<string> Enumerate(string root) => Directory.EnumerateFiles(root, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false });
}

public sealed class Term
{
    [JsonConverter(typeof(TermKeyConverter))]
    public string Key { get; set; } = "";
    public string Original { get; set; } = "";
    public string Translation { get; set; } = "";
    public string Context { get; set; } = "";
    public string Confidence { get; set; } = "candidate";
    public List<string> Sources { get; set; } = [];
    public bool Obsolete { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class TermKeyConverter:JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
        =>reader.TokenType==JsonTokenType.String?reader.GetString()!:
          reader.TokenType==JsonTokenType.Number&&reader.TryGetUInt64(out var number)?number.ToString(System.Globalization.CultureInfo.InvariantCulture):
          throw new JsonException("Key 需要字符串或非负整数。");
    public override void Write(Utf8JsonWriter writer,string value,JsonSerializerOptions options)=>writer.WriteStringValue(value);
}

public sealed class Project
{
    public int Schema { get; set; } = 1;
    public string Name { get; set; } = "未命名工程";
    public string Source { get; set; } = "";
    public string Workspace { get; set; } = "";
    public string GameExe { get; set; } = "";
    public string SteamAppId { get; set; } = "";
    public string KeyExe { get; set; } = "";
    public bool EncryptedSource { get; set; }
    [JsonIgnore] public string AccessAssets { get; set; } = "";
    public string EngineVersion { get; set; } = "";
    public int EngineMajor { get; set; } = 4;
    public int PackVersion { get; set; }
    public string Font { get; set; } = "";
    public string SourceLocale { get; set; } = "auto";
    public string TargetLocale { get; set; } = "zh_CN";
    public int FontSize { get; set; } = 0;
    public string DeploymentMode { get; set; } = "drop-in";
    public string AiProject { get; set; } = "";
    public string ModProtection { get; set; } = "none";
    public ExtractionRules ExtractionRules { get; set; } = new();
    public TextOperation? LastTextOperation { get; set; }
    public string ModId { get; set; } = "Bistarso_CN";
    public string Output { get; set; } = "";
    public RecoveryOverview? Recovery { get; set; }
    public DateTime? ExtractedAt { get; set; }
    public int ScannedFiles { get; set; }
    public int ResourceCount { get; set; }
    public List<ImageAsset> Images { get; set; } = [];
    public List<AudioAsset> Audio { get; set; } = [];
    public DateTime? AudioScannedAt { get; set; }
    public List<Term> Terms { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
    [JsonIgnore] public string ProjectFile => Path.Combine(Workspace, "project.gloc.json");
    public void Save() => Files.Save(ProjectFile, this);
}
