using GodotLocalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

if(args[0]=="scan")
{
    var p=Files.Load<Project>(args[1]);string resource=args[2];var warnings=new List<string>();
    var terms=TextExtractor.Scan(resource,[],warnings,default,_=>{},out int scanned);
    var before=p.Terms.Where(t=>!t.Obsolete).Select(t=>t.Original).ToHashSet(StringComparer.Ordinal);
    var after=terms.Select(t=>t.Original).ToHashSet(StringComparer.Ordinal);
    Files.Save(args[3],new{scanned,before=before.Count,after=after.Count,added=after.Except(before).ToArray(),removed=before.Except(after).ToArray(),warnings});
    Console.WriteLine(JsonSerializer.Serialize(new{scanned,before=before.Count,after=after.Count,added=after.Except(before).Count(),removed=before.Except(after).Count(),warnings}));
}
else if(args[0]=="native")
{
    byte[] plain=Encoding.UTF8.GetBytes("native-encryption-probe"),key=RandomNumberGenerator.GetBytes(32),iv=RandomNumberGenerator.GetBytes(16);
    using var index=new MemoryStream();using(var writer=new BinaryWriter(index,Encoding.UTF8,true))
    {
        byte[] name=Encoding.UTF8.GetBytes("res://sentinel.txt");writer.Write(name.Length);writer.Write(name);
        writer.Write(0UL);writer.Write((ulong)plain.Length);writer.Write(MD5.HashData(plain));writer.Write(0);
    }
    byte[] raw=index.ToArray(),pad=new byte[(raw.Length+15)&~15];raw.CopyTo(pad,0);using var aes=Aes.Create();aes.Key=key;
    byte[] cipher=aes.EncryptCfb(pad,iv,PaddingMode.None,128);
    using(var output=new BinaryWriter(File.Create(args[1])))
    {
        output.Write(0x43504447u);output.Write(2);output.Write(4);output.Write(0);output.Write(0);output.Write(3u);
        output.Write((ulong)(100+40+cipher.Length));output.Write(new byte[64]);output.Write(1);
        output.Write(MD5.HashData(raw));output.Write((ulong)raw.Length);output.Write(iv);output.Write(cipher);output.Write(plain);
    }
    var pack=Pck.Open(args[1],key);
    if(!pack.ReadEntry(pack.Entries.Single(),4096).SequenceEqual(plain))throw new Exception("Native fixture verification failed");
    Console.WriteLine("Native encrypted fixture verified with its random key.");
}
