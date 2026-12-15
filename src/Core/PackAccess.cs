using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace GodotLocalization;

public static class PackAccess
{
    sealed record CachedKey(long PackLength,long PackTime,long ExeLength,long ExeTime,byte[] Key,string Source);
    static readonly ConcurrentDictionary<string,CachedKey> Keys=new(StringComparer.OrdinalIgnoreCase);
    static string ExeFor(string source,string executable)
    {
        if(!string.IsNullOrWhiteSpace(executable))return Path.GetFullPath(executable);
        if(Path.GetExtension(source).Equals(".exe",StringComparison.OrdinalIgnoreCase))return source;
        string adjacent=Path.ChangeExtension(source,".exe");return File.Exists(adjacent)?adjacent:"";
    }
    public static string Reveal(string source,string assets,string executable="",CancellationToken ct=default)
    {
        source=Path.GetFullPath(source);var pack=Open(source,assets,executable,ct:ct);
        if(!pack.IsEncrypted)throw new InvalidDataException("该资源包未加密，无需 AES 密钥。");
        string id=source+"|"+ExeFor(source,executable);
        if(!Keys.TryGetValue(id,out var cached))throw new InvalidDataException("密钥会话已失效，请重新识别。");
        return Convert.ToHexString(cached.Key);
    }
    public static Pck Open(string source,string assets="",string executable="",string keyHex="",CancellationToken ct=default,Action<string>? log=null)
    {
        ct.ThrowIfCancellationRequested();source=Path.GetFullPath(source);string exe=ExeFor(source,executable);
        var file=new FileInfo(source);var binary=exe.Length>0?new FileInfo(exe):null;
        long exeSize=binary?.Exists==true?binary.Length:0,exeTime=binary?.Exists==true?binary.LastWriteTimeUtc.Ticks:0;
        string cacheId=source+"|"+exe;
        Pck Validated(byte[] key,string origin)
        {
            var pack=Pck.Open(source,key);ct.ThrowIfCancellationRequested();
            // An unencrypted directory cannot verify the key. Verify one encrypted file instead.
            if(!pack.DirectoryEncrypted){var first=pack.Entries.Where(e=>(e.Flags&1)!=0&&(e.Flags&4)==0).OrderBy(e=>e.Size).FirstOrDefault();if(first!=null)pack.ReadEntry(first,512*1024*1024,false,ct);}
            if(!pack.IsEncrypted)return pack;
            pack.KeySource=origin;
            if(Keys.Count>=64)Keys.Clear();
            Keys[cacheId]=new(file.Length,file.LastWriteTimeUtc.Ticks,exeSize,exeTime,key.ToArray(),origin);
            return pack;
        }
        if(!string.IsNullOrWhiteSpace(keyHex))
        {
            keyHex=keyHex.Trim();if(keyHex.StartsWith("0x",StringComparison.OrdinalIgnoreCase))keyHex=keyHex[2..];if(!Regex.IsMatch(keyHex,"^[0-9a-fA-F]{64}$"))throw new InvalidDataException("资源密钥需要 64 位十六进制字符。");
            var pack=Validated(Convert.FromHexString(keyHex),"manual");log?.Invoke(pack.IsEncrypted?"资源密钥校验通过，仅在当前会话中保留。":"资源包未加密，可直接提取。");return pack;
        }
        if(Keys.TryGetValue(cacheId,out var cached)&&cached.PackLength==file.Length&&cached.PackTime==file.LastWriteTimeUtc.Ticks&&cached.ExeLength==exeSize&&cached.ExeTime==exeTime)
        {
            try{return Validated(cached.Key,cached.Source);}catch(InvalidDataException){Keys.TryRemove(cacheId,out _);}
        }
        try{return Pck.Open(source);}catch(PackKeyRequiredException){}
        if(exe.Length==0||!File.Exists(exe))throw new IOException("资源已加密，请在加密资源设置中选择匹配的游戏 EXE 或填写密钥。");
        string helper=Path.Combine(assets,"vendor","keydot","keydot.exe");
        if(!File.Exists(helper))throw new IOException("缺少 KeyDot 组件，请恢复随包组件或手动填写资源密钥。");
        log?.Invoke("检测到加密资源，正在静态分析游戏 EXE…");
        var psi=new ProcessStartInfo(helper){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};psi.ArgumentList.Add(exe);
        using var proc=Process.Start(psi)??throw new IOException("KeyDot 组件启动失败。");
        using var registration=ct.Register(()=>{try{proc.Kill(true);}catch(InvalidOperationException){}});
        var stdout=proc.StandardOutput.ReadToEndAsync();var stderr=proc.StandardError.ReadToEndAsync();
        if(!proc.WaitForExit(30000)){try{proc.Kill(true);}catch(InvalidOperationException){}throw new IOException("资源密钥识别超时，请手动填写密钥。");}
        string output=stdout.GetAwaiter().GetResult();_ = stderr.GetAwaiter().GetResult();ct.ThrowIfCancellationRequested();
        // Raw helper output contains key material: never log, persist or send it to the UI.
        var candidates=Regex.Matches(output,@"(?im)^\s*(?:32-byte \(hex\)|Effective key|WASM key)\s*:\s*([a-f0-9]{64})\s*$").Select(m=>m.Groups[1].Value).Distinct(StringComparer.OrdinalIgnoreCase).Reverse().ToList();
        foreach(string candidate in candidates){try{var pack=Validated(Convert.FromHexString(candidate),"KeyDot");log?.Invoke("加密目录和资源密钥校验通过，可继续提取。");return pack;}catch(InvalidDataException){}}
        throw new InvalidDataException("自动识别未取得可校验的密钥，请选择匹配的游戏 EXE 或手动填写密钥。");
    }
}
