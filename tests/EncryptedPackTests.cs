using GodotLocalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal static class EncryptedPackTests
{
    static readonly byte[] Key=Enumerable.Range(1,32).Select(i=>(byte)i).ToArray();
    static byte[] Block(byte[] plain)
    {
        byte[] iv=Enumerable.Range(41,16).Select(i=>(byte)i).ToArray(),padded=new byte[(plain.Length+15)&~15];plain.CopyTo(padded,0);
        using var aes=Aes.Create();aes.Key=Key;byte[] encrypted=aes.EncryptCfb(padded,iv,PaddingMode.None,128);
        using var buffer=new MemoryStream();using var writer=new BinaryWriter(buffer);writer.Write(MD5.HashData(plain));writer.Write((ulong)plain.Length);writer.Write(iv);writer.Write(encrypted);return buffer.ToArray();
    }
    static string Make(string root,int version,bool directory,bool files,bool embedded=false)
    {
        byte[] text=Encoding.UTF8.GetBytes("[gd_scene format=3]\n[node name=\"UI\" type=\"Label\"]\ntext = \"Encrypted fixture\"\n"),payload=files?Block(text):text;
        using var indexBuffer=new MemoryStream();using(var index=new BinaryWriter(indexBuffer,Encoding.UTF8,true)){byte[] name=Encoding.UTF8.GetBytes("res://ui.tscn");index.Write(name.Length);index.Write(name);index.Write(0UL);index.Write((ulong)text.Length);index.Write(MD5.HashData(text));index.Write(files?1u:0u);}
        byte[] indexData=directory?Block(indexBuffer.ToArray()):indexBuffer.ToArray();
        string path=Path.Combine(root,$"encrypted-{version}-{directory}-{files}-{embedded}.pck");using(var writer=new BinaryWriter(File.Create(path)))
        {
            writer.Write(0x43504447u);writer.Write(version);writer.Write(4);writer.Write(7);writer.Write(2);writer.Write((directory?1u:0u)|2u);
            long fileBase=version==2?100+indexData.Length:112;writer.Write((ulong)fileBase);
            if(version>=3){writer.Write((ulong)(fileBase+payload.Length));writer.Write(new byte[72]);writer.Write(payload);writer.Write(1);writer.Write(indexData);}
            else{writer.Write(new byte[64]);writer.Write(1);writer.Write(indexData);writer.Write(payload);}
        }
        if(!embedded)return path;
        byte[] pack=File.ReadAllBytes(path);string exe=path+".exe";using(var writer=new BinaryWriter(File.Create(exe))){writer.Write(new byte[80]);writer.Write(pack);writer.Write((ulong)pack.Length);writer.Write(0x43504447u);}return exe;
    }
    public static void Run(string root,Action<bool,string> check)
    {
        void Reject(Action fn,string name){bool failed=false;try{fn();}catch(Exception e)when(e is IOException or InvalidDataException or CryptographicException){failed=true;}check(failed,name);}
        foreach(int version in new[]{2,3,4})foreach(bool directory in new[]{false,true})foreach(bool files in new[]{false,true})
        {
            string path=Make(root,version,directory,files);var p=Pck.Open(path,Key);check(p.Entries.Count==1&&p.IsEncrypted==(directory||files),$"PCK v{version} encryption flags {directory}/{files}");
            byte[] bytes=p.ReadEntry(p.Entries.Single(),4096);check(Encoding.UTF8.GetString(bytes).Contains("Encrypted fixture"),$"PCK v{version} exact decrypted content {directory}/{files}");
            check(p.ReadEntry(p.Entries[0],7,true).SequenceEqual(bytes.Take(7)),"encrypted/plain bounded prefix read");
            if(directory||files){Reject(()=>Pck.Open(path),"encrypted pack requires a key");Reject(()=>PackAccess.Open(path,keyHex:new string('0',64)),"wrong key rejected by content verification");}
        }
        string embedded=Make(root,4,true,true,true);var embeddedPack=Pck.Open(embedded,Key);check(Encoding.UTF8.GetString(embeddedPack.ReadEntry(embeddedPack.Entries[0],4096)).Contains("Encrypted fixture"),"encrypted embedded PCK honors relative offsets");
        string good=Make(root,4,true,true);check(PackAccess.Open(good,keyHex:"0x"+Convert.ToHexString(Key)).DirectoryEncrypted,"manual AES accepts UE-style 0x prefix");check(PackAccess.Reveal(good,"")==Convert.ToHexString(Key),"explicit reveal returns only a previously verified key");var pack=Pck.Open(good,Key);string target=Path.Combine(root,"encrypted-extract");pack.Extract(target,pack.Entries,CancellationToken.None);check(File.ReadAllText(Path.Combine(target,"ui.tscn")).Contains("Encrypted fixture"),"encrypted extraction writes verified plaintext");
        var raw=File.ReadAllBytes(good);raw[(int)pack.Entries[0].Offset+40]^=0x01;File.WriteAllBytes(good,raw);var corrupt=Pck.Open(good,Key);Reject(()=>corrupt.ReadEntry(corrupt.Entries[0],4096),"modified ciphertext fails MD5");
        Reject(()=>PackAccess.Open(good,keyHex:"short"),"invalid key length rejected");
        string truncated=Make(root,3,true,false);var truncatedBytes=File.ReadAllBytes(truncated);File.WriteAllBytes(truncated,truncatedBytes[..^4]);Reject(()=>Pck.Open(truncated,Key),"truncated encrypted directory rejected");
        using var cancel=new CancellationTokenSource();cancel.Cancel();bool cancelled=false;try{embeddedPack.ReadEntry(embeddedPack.Entries[0],4096,ct:cancel.Token);}catch(OperationCanceledException){cancelled=true;}check(cancelled,"encrypted reads honor cancellation");
        check(!JsonSerializer.Serialize(new Project{KeyExe="game.exe",EncryptedSource=true},Files.Json).Contains(Convert.ToHexString(Key),StringComparison.OrdinalIgnoreCase),"project metadata does not contain encryption key bytes");
    }
}
