using System.Security.Cryptography;
using System.Text;

namespace GodotLocalization;

public sealed record PackEntry(string Path, long Offset, long Size, uint Flags, byte[] Md5);
public sealed class Pck
{
    const uint Magic = 0x43504447;
    public string FilePath { get; private set; } = "";
    public uint Format { get; private set; }
    public int Major { get; private set; }
    public int Minor { get; private set; }
    public int Patch { get; private set; }
    public List<PackEntry> Entries { get; } = [];
    byte[]? encryptionKey;
    public bool DirectoryEncrypted {get;private set;}
    public bool IsEncrypted=>DirectoryEncrypted||Entries.Any(e=>(e.Flags&1)!=0);
    public string KeySource {get;internal set;}="";
    public string EngineVersion => $"{Major}.{Minor}.{Patch}";

    static long Header(BinaryReader r)
    {
        if (r.BaseStream.Length < 88) throw new InvalidDataException("文件过短，未检测到 PCK。");
        if (r.ReadUInt32() == Magic) return 0;
        var f = r.BaseStream;
        f.Position = f.Length - 4;
        if (r.ReadUInt32() == Magic)
        {
            f.Position = f.Length - 12;
            var size = r.ReadUInt64();
            if (size <= (ulong)(f.Length - 12)) { long start = f.Length - 12 - (long)size; f.Position = start; if (r.ReadUInt32() == Magic) return start; }
        }
        // PE's pck section is used when the executable carries an embedded package.
        f.Position = 0;
        if (r.ReadUInt16() == 0x5a4d)
        {
            f.Position = 0x3c; var pe = r.ReadUInt32();
            if (pe + 24 < f.Length)
            {
                f.Position = pe; if (r.ReadUInt32() == 0x4550)
                {
                    r.ReadUInt16(); int count = r.ReadUInt16(); f.Position = pe + 20; int opt = r.ReadUInt16();
                    for (int i=0; i< Math.Min(count,96); i++)
                    {
                        long section=pe+24+opt+i*40; if(section+40>f.Length)break;
                        f.Position=section; string name=Encoding.ASCII.GetString(r.ReadBytes(8)).TrimEnd('\0');
                        if(name is "pck" or ".pck")
                        {
                            f.Position=section+20; long offset=r.ReadUInt32();
                            for(int j=0;j<8 && offset+j+4<=f.Length;j++){ f.Position=offset+j;if(r.ReadUInt32()==Magic)return offset+j; }
                        }
                    }
                }
            }
        }
        throw new InvalidDataException("未找到 PCK 数据。请选择游戏目录、独立 PCK 或带内嵌资源的 EXE。");
    }
    public static Pck Open(string path,byte[]? key=null)
    {
        using var r = new BinaryReader(File.OpenRead(path)); var f = r.BaseStream;
        long start=Header(r); f.Position=start+4;
        var pack=new Pck { encryptionKey=key?.ToArray(), FilePath=Path.GetFullPath(path), Format=r.ReadUInt32(), Major=r.ReadInt32(), Minor=r.ReadInt32(), Patch=r.ReadInt32() };
        if(pack.Format is <1 or >4)throw new NotSupportedException($"PCK v{pack.Format} 尚未支持。");
        long fileBase=0; uint flags=0;
        if(pack.Format>=2)
        {
            flags=r.ReadUInt32(); fileBase=checked((long)r.ReadUInt64());
            pack.DirectoryEncrypted=(flags&1)!=0;
            if ((flags & 4)!=0) throw new NotSupportedException("稀疏 PCK 需要额外的数据文件，当前读取器暂不支持。");
            if(pack.Format>=3 || (flags&2)!=0)fileBase=checked(fileBase+start);
        }
        if(pack.Format>=3) { long directory=checked(start+(long)r.ReadUInt64()); if(directory<0||directory>f.Length-4)throw new InvalidDataException("PCK 目录越界。"); f.Position=directory; }
        else f.Position+=64;
        uint count=r.ReadUInt32(); if(count>2_000_000 || count>(f.Length-f.Position)/36)throw new InvalidDataException("PCK 条目数量无效。");
        using var directoryData=pack.DirectoryEncrypted?new MemoryStream(PackEncryption.Read(f,key,128*1024*1024)):null;
        var index=directoryData!=null?new BinaryReader(directoryData):r;
        var data=index.BaseStream;
        if(count>2_000_000||count>(data.Length-data.Position)/36)throw new InvalidDataException("PCK 条目数量无效。");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for(uint i=0;i<count;i++)
        {
            uint len=index.ReadUInt32(); if(len==0||len>32768||len>data.Length-data.Position)throw new InvalidDataException("PCK 路径长度无效。");
            var name=Files.Relative(new UTF8Encoding(false,true).GetString(index.ReadBytes((int)len)).TrimEnd('\0'));
            long offset=checked(fileBase+(long)index.ReadUInt64()); long size=checked((long)index.ReadUInt64()); byte[] md5=index.ReadBytes(16); if(md5.Length!=16)throw new EndOfStreamException();
            uint ef=pack.Format>=2?index.ReadUInt32():0;
            if((ef&2)!=0)continue;
            if(offset<0||size<0||offset>f.Length||size>f.Length-offset)throw new InvalidDataException($"PCK 文件范围越界：{name}");
            if(!seen.Add(name))throw new InvalidDataException($"重复的 PCK 路径：{name}");
            pack.Entries.Add(new(name,offset,size,ef,md5));
        }
        if(pack.IsEncrypted&&key==null)throw new PackKeyRequiredException();
        return pack;
    }
    public byte[] ReadEntry(PackEntry entry,int limit,bool prefix=false,CancellationToken ct=default)
    {
        ct.ThrowIfCancellationRequested();if((entry.Flags&4)!=0)throw new NotSupportedException("差分资源暂不支持。");
        if(limit<0||entry.Size<0||!prefix&&entry.Size>limit)throw new InvalidDataException("资源超出当前读取范围。");
        using var input=File.OpenRead(FilePath);input.Position=entry.Offset;
        if((entry.Flags&1)!=0)return PackEncryption.Read(input,encryptionKey,limit,prefix,entry.Size,entry.Md5,ct);
        var bytes=new byte[checked((int)Math.Min(entry.Size,limit))];input.ReadExactly(bytes);ct.ThrowIfCancellationRequested();
        if(!prefix&&!CryptographicOperations.FixedTimeEquals(MD5.HashData(bytes),entry.Md5))throw new InvalidDataException("资源校验失败："+entry.Path);
        return bytes;
    }
    public void Extract(string output, IEnumerable<PackEntry> entries, CancellationToken ct, Action<string>? log=null)
    {
        using var input=File.OpenRead(FilePath); byte[] buffer=new byte[128*1024]; int n=0;
        foreach(var e in entries)
        {
            ct.ThrowIfCancellationRequested(); if((e.Flags&4)!=0)throw new NotSupportedException($"加密或差分资源暂不支持：{e.Path}");
            string dest=Files.Under(output,e.Path); Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            if(File.Exists(dest))throw new IOException($"输出中已有文件：{e.Path}");
            if((e.Flags&1)!=0){var bytes=ReadEntry(e,512*1024*1024,false,ct);ct.ThrowIfCancellationRequested();using(var target=new FileStream(dest,FileMode.CreateNew,FileAccess.Write)){target.Write(bytes);}if(++n%100==0)log?.Invoke($"已读取 {n} 个资源");continue;}
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.MD5);
            using(var file=new FileStream(dest,FileMode.CreateNew,FileAccess.Write))
            {
                input.Position=e.Offset; long remaining=e.Size;
                while(remaining>0) { ct.ThrowIfCancellationRequested(); int read=input.Read(buffer,0,(int)Math.Min(buffer.Length,remaining)); if(read==0)throw new EndOfStreamException();file.Write(buffer,0,read);hash.AppendData(buffer,0,read);remaining-=read; }
            }
            if(!CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(),e.Md5)){File.Delete(dest);throw new InvalidDataException($"资源校验失败：{e.Path}");}
            if(++n%100==0)log?.Invoke($"已读取 {n} 个资源");
        }
    }
    public static void Write(string output, IEnumerable<(string Resource,string Source)> files, int major=4, int minor=0, CancellationToken ct=default)
    {
        var entries=files.Select(e=>(Name:Files.Relative(e.Resource),e.Source)).OrderBy(e=>e.Name,StringComparer.Ordinal).ToList();
        if(entries.Select(e=>e.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=entries.Count)throw new InvalidDataException("打包资源路径重复。");
        if(major is not (3 or 4))throw new NotSupportedException("仅支持 Godot 3/4 模组。");
        int version=major==3?1:2;
        var paths=entries.Select(e=>Encoding.UTF8.GetBytes("res://"+e.Name)).ToList();
        long header=version==1?88:100;
        long baseOffset=Align(header+paths.Sum(p=>4L+Align(p.Length+1,4)+32+(version>=2?4:0)),16);
        string tmp=output+".tmp-"+Guid.NewGuid().ToString("N");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        try
        {
            using(var w=new BinaryWriter(new FileStream(tmp,FileMode.CreateNew,FileAccess.ReadWrite)))
            {
                w.Write(Magic);w.Write(version);w.Write(major);w.Write(minor);w.Write(0);
                if(version>=2){w.Write(0);w.Write((ulong)baseOffset);}
                w.Write(new byte[64]);w.Write(entries.Count);
                long dataOffset=baseOffset;
                var blobs=new Dictionary<string,(long Offset,long Size,byte[] Hash)>(StringComparer.Ordinal);
                var sources=new List<string>();
                for(int i=0;i<entries.Count;i++)
                {
                    ct.ThrowIfCancellationRequested(); var p=paths[i];int plen=(int)Align(p.Length+1,4);w.Write(plen);w.Write(p);w.Write(new byte[plen-p.Length]);
                    string source=Path.GetFullPath(entries[i].Source);
                    if(!blobs.TryGetValue(source,out var blob))
                    {
                        using var input=File.OpenRead(source);blob=(dataOffset,input.Length,MD5.HashData(input));
                        blobs.Add(source,blob);sources.Add(source);dataOffset=Align(dataOffset+blob.Size,16);
                    }
                    w.Write((ulong)(version==1?blob.Offset:blob.Offset-baseOffset));w.Write((ulong)blob.Size);w.Write(blob.Hash);if(version>=2)w.Write(0);
                }
                w.Write(new byte[checked((int)(baseOffset-w.BaseStream.Position))]);
                foreach(var source in sources)
                {
                    ct.ThrowIfCancellationRequested();using var input=File.OpenRead(source);input.CopyTo(w.BaseStream);long next=Align(w.BaseStream.Position,16);w.Write(new byte[(int)(next-w.BaseStream.Position)]);
                }
            }
            File.Move(tmp,output,false);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static long Align(long n,int alignment)=>(n+alignment-1)/alignment*alignment;
}
