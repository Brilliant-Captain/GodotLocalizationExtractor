using GodotLocalization;
using System.Buffers.Binary;
using System.Text;

internal static class FontPreviewTests
{
    static ushort U16(byte[] b,int p)=>BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(p,2));
    static uint U32(byte[] b,int p)=>BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(p,4));
    static void Put16(byte[] b,int p,int n)=>BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(p,2),(ushort)n);
    static void Put32(byte[] b,int p,int n)=>BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(p,4),(uint)n);
    static Dictionary<string,byte[]> Tables(byte[] b){var result=new Dictionary<string,byte[]>();for(int i=0;i<U16(b,4);i++){int at=12+i*16;result.Add(Encoding.ASCII.GetString(b,at,4),b.AsSpan((int)U32(b,at+8),(int)U32(b,at+12)).ToArray());}return result;}
    static int[] Mapping(byte[] cmap)
    {
        int at=0;for(int i=0;i<U16(cmap,2);i++){int row=4+i*8;if(U16(cmap,row)==3&&U16(cmap,row+2)==1){at=(int)U32(cmap,row+4);break;}}
        if(at==0)throw new Exception("Missing fixture cmap");int count=U16(cmap,at+6)/2;var glyphs=new int[65536];
        for(int i=0;i<count;i++){int start=U16(cmap,at+16+count*2+i*2),end=U16(cmap,at+14+i*2),delta=U16(cmap,at+16+count*4+i*2),rangeAt=at+16+count*6+i*2,range=U16(cmap,rangeAt);for(int c=start;c<=end;c++){int glyph=range==0?c:U16(cmap,rangeAt+range+2*(c-start));glyphs[c]=range!=0&&glyph==0?0:(glyph+delta)&65535;}}return glyphs;
    }
    public static void Run(Action<bool,string> check)
    {
        byte[] fixture=new byte[12+48+1+54+46+4];Put32(fixture,0,0x10000);Put16(fixture,4,3);int offset=61;
        foreach(var (tag,length,row) in new[]{("head",54,12),("cmap",46,28),("glyf",4,44)}){Encoding.ASCII.GetBytes(tag).CopyTo(fixture,row);Put32(fixture,row+8,offset);Put32(fixture,row+12,length);offset+=length;}
        int cmap=115;Put16(fixture,cmap+2,1);Put16(fixture,cmap+4,3);Put16(fixture,cmap+6,1);Put32(fixture,cmap+8,12);int f=cmap+12;
        Put16(fixture,f,4);Put16(fixture,f+2,32);Put16(fixture,f+6,4);Put16(fixture,f+14,65);Put16(fixture,f+16,65535);Put16(fixture,f+20,65);Put16(fixture,f+22,65535);Put16(fixture,f+26,1);Put16(fixture,f+28,4);Put16(fixture,f+32,3);
        var before=fixture.ToArray();var prepared=FontPreview.Prepare(fixture,out var collection,out var changed);var tables=Tables(prepared);
        check(changed&&!collection&&fixture.SequenceEqual(before),"preview normalizes a copy without modifying input bytes");
        check(Enumerable.Range(0,3).All(i=>U32(prepared,12+i*16+8)%4==0),"legacy font tables aligned to four bytes");
        check(U16(tables["cmap"],14)==34,"short cmap declaration includes existing glyph bytes");
        check(Mapping(Tables(fixture)["cmap"]).SequenceEqual(Mapping(tables["cmap"])),"all BMP glyph mappings preserved during normalization");
        check(Tables(fixture)["glyf"].SequenceEqual(tables["glyf"]),"glyph outline payload is unchanged");
        uint sum=0;for(int i=0;i<prepared.Length;i+=4)sum=unchecked(sum+U32(prepared,i));check(sum==0xB1B0AFBAu,"repacked font checksum adjustment is valid");
        byte[] invalid=fixture.ToArray();Put16(invalid,f+28,60000);bool rejected=false;try{FontPreview.Prepare(invalid,out _,out _);}catch(InvalidDataException){rejected=true;}check(rejected,"cmap references beyond owned bytes are rejected");
        foreach(byte[] malformed in new[]{Array.Empty<byte>(),new byte[8],new byte[30]}){rejected=false;try{FontPreview.Prepare(malformed,out _,out _);}catch(InvalidDataException){rejected=true;}check(rejected,"truncated font structure rejected");}
        string real=Environment.GetEnvironmentVariable("GLOC_TEST_FONT")??"";
        if(File.Exists(real))
        {
            var source=File.ReadAllBytes(real);var output=FontPreview.Prepare(source,out _,out bool normalized);var old=Tables(source);var current=Tables(output);
            check(normalized&&source.SequenceEqual(File.ReadAllBytes(real)),"selected font source remains unchanged");
            check(Mapping(old["cmap"]).SequenceEqual(Mapping(current["cmap"])),"selected font complete 65536-codepoint BMP mapping parity");
            check(old.Where(t=>t.Key is not ("cmap" or "head")).All(t=>t.Value.SequenceEqual(current[t.Key])),"selected font outlines, metrics, names and hinting remain byte-identical");
        }
    }
}
