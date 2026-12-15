using GodotLocalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;

internal static class Bundle
{
    // The distribution is one EXE; helper executables require physical files at runtime.
    public static string Ensure(string? cacheBase = null)
    {
        using var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("GodotLocalization.Payload");
        if (payload == null)
        {
            if (File.Exists(Path.Combine(AppContext.BaseDirectory, "web", "index.html"))) return AppContext.BaseDirectory;
            throw new IOException("内置组件缺失，请重新构建运行包。 / Embedded components are missing.");
        }
        string id = Convert.ToHexString(SHA256.HashData(payload))[..24].ToLowerInvariant();
        payload.Position = 0;
        cacheBase ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GodotLocalizationExtractor", "components");
        string root = Path.Combine(Path.GetFullPath(cacheBase), id);
        using var mutex = new Mutex(false, "Local\\GodotLocalizationExtractor-" + id);
        bool held = false;
        try
        {
            try { held = mutex.WaitOne(TimeSpan.FromSeconds(60)); } catch (AbandonedMutexException) { held = true; }
            if (!held) throw new IOException("组件正在初始化，请稍后再试。 / Component initialization is busy.");
            using var archive = new ZipArchive(payload, ZipArchiveMode.Read);
            var manifestEntry = archive.GetEntry("manifest.json") ?? throw new InvalidDataException("Component manifest missing.");
            using var manifestStream = manifestEntry.Open();
            var manifest = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(manifestStream, Files.Json) ?? throw new InvalidDataException("Invalid component manifest.");
            foreach (var entry in manifest)
            {
                string target = Files.Under(root, entry.Key);
                if (File.Exists(target) && Files.Hash(target).Equals(entry.Value, StringComparison.OrdinalIgnoreCase)) continue;
                var source = archive.GetEntry(entry.Key) ?? throw new InvalidDataException("Missing component: " + entry.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                string temporary = target + ".tmp-" + Guid.NewGuid().ToString("N");
                try
                {
                    using (var input = source.Open()) using (var output = File.Create(temporary)) input.CopyTo(output);
                    if (!Files.Hash(temporary).Equals(entry.Value, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Component checksum mismatch: " + entry.Key);
                    File.Move(temporary, target, true);
                }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            }
            return root;
        }
        finally { if (held) mutex.ReleaseMutex(); }
    }
}
