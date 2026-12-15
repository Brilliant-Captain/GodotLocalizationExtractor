using System.Buffers.Binary;
using System.Text;

namespace GodotLocalization;

public static class FontCoverage
{
    public static object Check(string path,IEnumerable<Term> terms)
    {
        if(!File.Exists(path))throw new FileNotFoundException("请选择 TTF、OTF 或 TTC 字体。",path);
        if(new FileInfo(path).Length>128*1024*1024)throw new InvalidDataException("字体超过 128 MiB。");
        byte[] b=File.ReadAllBytes(path);
        ushort U16(int p)=>BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(p,2));
        uint U32(int p)=>BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(p,4));
        int sfnt=0;if(b.Length<12)throw new InvalidDataException("字体文件过短。");
        if(Encoding.ASCII.GetString(b,0,4)=="ttcf")sfnt=checked((int)U32(12));
        int cmap=0;int tableCount=U16(sfnt+4);
        for(int i=0;i<tableCount;i++){int p=sfnt+12+i*16;if(Encoding.ASCII.GetString(b,p,4)=="cmap")cmap=checked((int)U32(p+8));}
        if(cmap==0)throw new InvalidDataException("字体缺少 Unicode cmap 字符表。");
        var subtables=new List<int>();int count=U16(cmap+2);
        for(int i=0;i<count;i++){int p=cmap+4+i*8;int platform=U16(p),encoding=U16(p+2);if(platform==0||platform==3&&encoding is 1 or 10){int at=checked(cmap+(int)U32(p+4));if(U16(at) is 4 or 12)subtables.Add(at);}}
        if(subtables.Count==0)throw new InvalidDataException("字体 cmap 格式暂不支持（需要格式 4 或 12）。");
        bool Has(int code)
        {
            foreach(int at in subtables)
            {
                if(U16(at)==12){uint groups=U32(at+12);if(groups>1_000_000)throw new InvalidDataException("字体字符表过大。");int lo=0,hi=(int)groups-1;while(lo<=hi){int m=(lo+hi)/2,p=at+16+m*12;uint a=U32(p),z=U32(p+4);if(code<a)hi=m-1;else if(code>z)lo=m+1;else return U32(p+8)+(uint)code-a!=0;}}
                else if(code<=65535){int n=U16(at+6)/2;for(int i=0;i<n;i++){int end=U16(at+14+i*2),start=U16(at+16+2*n+i*2);if(code<start||code>end)continue;int delta=U16(at+16+4*n+i*2),rangeAt=at+16+6*n+i*2,range=U16(rangeAt);if(range==0)return ((code+delta)&65535)!=0;int glyph=U16(rangeAt+range+2*(code-start));return glyph!=0&&((glyph+delta)&65535)!=0;}}
            }return false;
        }
        var codes=string.Concat(terms.Where(t=>!t.Obsolete).Select(t=>t.Translation)).EnumerateRunes().Where(r=>!Rune.IsWhiteSpace(r)&&!Rune.IsControl(r)).Select(r=>r.Value).Distinct().ToList();
        var missing=codes.Where(c=>!Has(c)).ToList();
        return new {font=Path.GetFileName(path),characters=codes.Count,covered=codes.Count-missing.Count,missingCount=missing.Count,missing=string.Concat(missing.Take(200).Select(char.ConvertFromUtf32)),collection=sfnt!=0,note=sfnt!=0?"TTC 按首个字体面检查，与运行时默认字体面一致。":"按当前非过期译文检查。"};
    }
}
