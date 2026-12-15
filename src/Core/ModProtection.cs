using System.Security.Cryptography;

namespace GodotLocalization;

public static class ModProtection
{
    // Godot FileAccessEncrypted (GDEC + MD5 + uint64 length + IV + AES-CFB128).
    // The loader carries the key. This deters ordinary unpacking, not runtime access.
    public static byte[] Encrypt(string source,string output,CancellationToken ct=default)
    {
        byte[] key=RandomNumberGenerator.GetBytes(32),iv=RandomNumberGenerator.GetBytes(16);
        using var input=File.OpenRead(source);
        byte[] digest=MD5.HashData(input);input.Position=0;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        using var destination=File.Create(output);
        using(var header=new BinaryWriter(destination,System.Text.Encoding.UTF8,true))
        {header.Write(0x43454447u);header.Write(digest);header.Write((ulong)input.Length);header.Write(iv);}
        using var aes=Aes.Create();aes.Key=key;aes.IV=iv;aes.Mode=CipherMode.CFB;aes.FeedbackSize=128;aes.Padding=PaddingMode.None;
        using(var encrypted=new CryptoStream(destination,aes.CreateEncryptor(),CryptoStreamMode.Write,true))
        {
            byte[] buffer=new byte[1024*1024];int length;
            while((length=input.Read(buffer))>0){ct.ThrowIfCancellationRequested();encrypted.Write(buffer,0,length);}
            int pad=(int)((16-input.Length%16)%16);if(pad>0)encrypted.Write(new byte[pad]);
        }
        return key;
    }
}
