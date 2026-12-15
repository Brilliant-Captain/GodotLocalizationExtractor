using GodotLocalization;
using System.Buffers.Binary;

internal static class LayeredImageTests
{
    public static void Run(string root,Action<bool,string> check)
    {
        string source=Path.Combine(root,"layered-source"),workspace=Path.Combine(root,"layered-project");Directory.CreateDirectory(source);Directory.CreateDirectory(workspace);Files.Write(Path.Combine(source,"project.godot"),"config_version=5\n");
        var header=new byte[52];"GSTL"u8.CopyTo(header);BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4),1);BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(8),4);BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(40),128);BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(42),128);BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(48),24);string array=Path.Combine(source,"array.ctexarray");File.WriteAllBytes(array,header);
        var p=new Project{Source=Path.Combine(source,"project.godot"),Workspace=workspace};ImageWorkspace.Scan(p,CancellationToken.None,_=>{});var image=p.Images.Single();
        check(image.IsArray&&image.IsHdr&&image.LayerCount==4&&image.Width==128&&image.Height==128&&image.Issue=="","array dimensions, layer count and HDR type discovered");
        check(image.SourceGpuBytes==65536&&image.ReplacementGpuBytes==786432,"array memory estimates include every layer and HDR output");
        image.LayerReplacements.Add(new(){Layer=1,Path="fixture",Hash="hash"});image.LayerReplacements.Add(new(){Layer=2,Path="fixture",Hash="hash"});
        check(image.HasReplacement,"array replacements count as patch content");ImageWorkspace.Scan(p,CancellationToken.None,_=>{});image=p.Images.Single();check(image.LayerReplacements.Count==2,"unchanged arrays retain staged layers after rescan");
        ImageWorkspace.Clear(p,image.Id,1);check(image.LayerReplacements.Count==1&&image.LayerReplacements[0].Layer==2,"clearing one layer preserves other staged layers");
        bool rejected=false;try{ImageWorkspace.Preview(p,"",image.Id,CancellationToken.None,4).GetAwaiter().GetResult();}catch(InvalidDataException){rejected=true;}check(rejected,"out-of-range layer rejected before decoding");
        ImageWorkspace.Clear(p,image.Id);check(!image.HasReplacement&&image.LayerReplacements.Count==0,"whole-array clear removes all staged layers");
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(8),257);File.WriteAllBytes(array,header);ImageWorkspace.Scan(p,CancellationToken.None,_=>{});check(p.Images.Single().Issue.Length>0,"excessive layer count is explicit");
        byte[] png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLttAAAAABJRU5ErkJggg==");BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(16),8192);BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(20),4096);check(ImageWorkspace.PngSize(png)==(8192,4096),"8192 by 4096 image metadata accepted");
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(16),8193);BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(20),8193);rejected=false;try{ImageWorkspace.PngSize(png);}catch(InvalidDataException){rejected=true;}check(rejected,"image pixel budget remains bounded");
    }
}
