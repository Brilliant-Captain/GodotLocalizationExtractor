using System.Buffers.Binary;
using System.Security.Cryptography;

namespace GodotLocalization;

public sealed class PackKeyRequiredException():IOException("资源已加密，请选择匹配的游戏 EXE 或填写有效密钥。");

internal static class PackEncryption
{
    // Godot FileAccessEncrypted framing with p_with_magic=false (PCK directory/files).
    internal static byte[] Read(Stream input,byte[]? key,int limit,bool prefix=false,long? expectedSize=null,byte[]? expectedMd5=null,CancellationToken ct=default)
    {
        if(key==null)throw new PackKeyRequiredException();
        if(key.Length!=32)throw new InvalidDataException("资源密钥需要 64 位十六进制字符。");
        ct.ThrowIfCancellationRequested();Span<byte> header=stackalloc byte[40];input.ReadExactly(header);
        ulong rawLength=BinaryPrimitives.ReadUInt64LittleEndian(header[16..24]);
        if(rawLength>long.MaxValue-15)throw new InvalidDataException("加密资源长度无效。");
        long length=(long)rawLength,aligned=(length+15)&~15L;
        if(aligned>input.Length-input.Position||expectedSize is {} size&&size!=length)throw new InvalidDataException("加密资源长度无效。");
        if(expectedMd5!=null&&!CryptographicOperations.FixedTimeEquals(header[..16],expectedMd5))throw new InvalidDataException("加密资源校验信息不一致。");
        if(!prefix&&length>limit)throw new InvalidDataException("加密资源超出当前读取范围。");
        int wanted=checked((int)Math.Min(length,limit)),cipherLength=checked((wanted+15)&~15);
        var encrypted=new byte[cipherLength];input.ReadExactly(encrypted);ct.ThrowIfCancellationRequested();
        using var aes=Aes.Create();aes.Key=key;
        byte[] decrypted=aes.DecryptCfb(encrypted,header[24..40],PaddingMode.None,128);
        byte[] data=decrypted.AsSpan(0,wanted).ToArray();ct.ThrowIfCancellationRequested();
        if(wanted==length&&!CryptographicOperations.FixedTimeEquals(MD5.HashData(data),header[..16]))throw new InvalidDataException("资源解密校验失败，请检查密钥和原文件。");
        return data;
    }
}
