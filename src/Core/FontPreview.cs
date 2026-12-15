using System.Buffers.Binary;

namespace GodotLocalization;

public static class FontPreview
{
    const int Limit=64*1024*1024;
    static ushort U16(byte[] b,int at)=>BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(at,2));
    static uint U32(byte[] b,int at)=>BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(at,4));
    static void Put16(byte[] b,int at,int value)=>BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(at,2),checked((ushort)value));
    static void Put32(byte[] b,int at,uint value)=>BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(at,4),value);
    static uint Checksum(byte[] b){uint sum=0;for(int i=0;i<b.Length;i++)sum=unchecked(sum+((uint)b[i]<<(24-(i%4)*8)));return sum;}
    public static object Read(string path)
    {
        if(!File.Exists(path))throw new FileNotFoundException("所选字体文件不存在。");
        if(!new[]{".ttf",".otf",".ttc"}.Contains(Path.GetExtension(path).ToLowerInvariant()))throw new InvalidDataException("请选择 TTF、OTF 或 TTC 字体。");
        if(new FileInfo(path).Length>Limit)throw new InvalidDataException("字体预览最多支持 64 MiB。");
        byte[] bytes=Prepare(File.ReadAllBytes(path),out bool collection,out bool normalized);
        return new{name=Path.GetFileName(path),data=Convert.ToBase64String(bytes),collection,normalized};
    }
    public static byte[] Prepare(byte[] source,out bool collection,out bool normalized)
    {
        collection=false;normalized=false;
        try
        {
            if(source.Length>Limit)throw new InvalidDataException("字体预览最多支持 64 MiB。");
            collection=source.AsSpan().StartsWith("ttcf"u8);
            int start=collection?checked((int)U32(source,12)):0;
            if(!source.AsSpan(start,4).SequenceEqual("OTTO"u8)&&U32(source,start)!=0x10000)throw Invalid();
            int count=U16(source,start+4);if(count==0||count>4096)throw Invalid();
            int directory=checked(12+count*16),size=directory;var tables=new List<(byte[] Tag,byte[] Data)>();var seen=new HashSet<string>();bool change=collection;
            for(int i=0;i<count;i++)
            {
                int row=start+12+i*16,offset=checked((int)U32(source,row+8)),length=checked((int)U32(source,row+12));
                byte[] tag=source.AsSpan(row,4).ToArray(),data=source.AsSpan(offset,length).ToArray();
                if(!seen.Add(Convert.ToHexString(tag)))throw Invalid();
                change|=(offset&3)!=0;
                if(tag.AsSpan().SequenceEqual("cmap"u8))change|=CompleteCmapLengths(data);
                size=checked(size+((length+3)&~3));if(size>Limit)throw Invalid();
                tables.Add((tag,data));
            }
            if(!change)return source;
            // Repack only the preview copy; outlines and metrics retain their bytes.
            byte[] output=new byte[size];source.AsSpan(start,12).CopyTo(output);int at=directory,head=-1;
            for(int i=0;i<count;i++)
            {
                var (tag,data)=tables[i];int row=12+i*16;tag.CopyTo(output,row);
                if(tag.AsSpan().SequenceEqual("head"u8)){if(data.Length<12)throw Invalid();head=at;data.AsSpan(8,4).Clear();}
                Put32(output,row+4,Checksum(data));Put32(output,row+8,(uint)at);Put32(output,row+12,(uint)data.Length);data.CopyTo(output,at);at=checked(at+((data.Length+3)&~3));
            }
            if(head>=0)Put32(output,head+8,unchecked(0xB1B0AFBAu-Checksum(output)));
            normalized=true;return output;
        }
        catch(Exception e)when(e is ArgumentOutOfRangeException or OverflowException or IndexOutOfRangeException){throw Invalid();}
    }
    static bool CompleteCmapLengths(byte[] cmap)
    {
        int count=U16(cmap,2);var offsets=new SortedSet<int>();
        for(int i=0;i<count;i++)offsets.Add(checked((int)U32(cmap,4+i*8+4)));
        bool changed=false;var starts=offsets.ToArray();
        for(int i=0;i<starts.Length;i++)
        {
            int at=starts[i],bound=i+1<starts.Length?starts[i+1]:cmap.Length;
            if(at<4+count*8||bound>cmap.Length||at>=bound)throw Invalid();
            if(U16(cmap,at)!=4)continue;
            int length=U16(cmap,at+2),segCount=U16(cmap,at+6)/2,required=16+segCount*8;
            if(segCount==0||length<required||at+length>bound)throw Invalid();
            for(int n=0;n<segCount;n++)
            {
                int end=U16(cmap,at+14+n*2),start=U16(cmap,at+16+segCount*2+n*2),rangeAt=16+segCount*6+n*2,range=U16(cmap,at+rangeAt);
                if(start>end)throw Invalid();
                if(range!=0)required=Math.Max(required,checked(rangeAt+range+2*(end-start)+2));
            }
            // Extend only into existing bytes before the next subtable; never invent glyphs.
            if(required>length){if(at+required>bound||required>ushort.MaxValue)throw Invalid();Put16(cmap,at+2,required);changed=true;}
        }
        return changed;
    }
    static InvalidDataException Invalid()=>new("字体文件格式无效。");
}

