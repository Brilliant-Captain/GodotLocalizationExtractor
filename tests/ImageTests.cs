using GodotLocalization;
using System.Buffers.Binary;

internal static class ImageTests
{
    public static void Run(string parent,Action<bool,string> check)
    {
        string dir=Path.Combine(parent,"images"),source=Path.Combine(dir,"source");Directory.CreateDirectory(source);
        Files.Write(Path.Combine(source,"project.godot"),"config_version=5\n");
        byte[] png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLttAAAAABJRU5ErkJggg==");
        File.WriteAllBytes(Path.Combine(source,"raw.png"),png);
        byte[] header=new byte[52];"GST2"u8.CopyTo(header);BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(4),1);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(40),16);BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(42),8);BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(44),4);
        File.WriteAllBytes(Path.Combine(source,"label.ctex"),header);
        Files.Write(Path.Combine(source,"label.png.import"),"[remap]\npath=\"res://label.ctex\"\n");
        File.WriteAllBytes(Path.Combine(source,"legacy.stex"),new byte[52]);
        var p=new Project{Source=Path.Combine(source,"project.godot"),Workspace=Path.Combine(dir,"project"),GameExe=Path.Combine(source,"Game.exe")};
        ImageWorkspace.Scan(p,CancellationToken.None,_=>{});
        check(p.Images.Count==3,"image scan lists PNG CTEX and unsupported STEX");
        var native=p.Images.Single(i=>i.Format=="ctex");var raw=p.Images.Single(i=>i.Format=="png");
        check(native.Width==16&&native.Height==8&&native.Mipmaps==4&&native.DisplayPath=="label.png","image import mapping dimensions and mipmaps recovered");
        check(p.Images.Single(i=>i.Format=="stex").Issue.Length>0,"unsupported texture formats are explicit");
        check(ImageWorkspace.PngSize(png)==(1,1),"PNG dimensions decoded");
        bool Reject(Action action){try{action();return false;}catch(Exception e)when(e is InvalidDataException or NotSupportedException or IOException){return true;}}
        check(Reject(()=>ImageWorkspace.PngSize([1,2,3])),"truncated PNG is rejected");
        byte[] huge=(byte[])png.Clone();BinaryPrimitives.WriteUInt32BigEndian(huge.AsSpan(16),uint.MaxValue);
        check(Reject(()=>ImageWorkspace.PngSize(huge)),"oversized PNG dimensions are rejected before decode");
        native.Replacement="preserved";native.ReplacementHash="hash";
        ImageWorkspace.Scan(p,CancellationToken.None,_=>{});
        check(p.Images.Single(i=>i.Format=="ctex").Replacement=="preserved","rescan preserves unchanged image replacements");
        header[51]=1;File.WriteAllBytes(Path.Combine(source,"label.ctex"),header);
        ImageWorkspace.Scan(p,CancellationToken.None,_=>{});
        check(p.Images.Single(i=>i.Format=="ctex").Replacement=="","rescan invalidates replacement when source bytes change");
        var before=p.Images;using var cancelled=new CancellationTokenSource();cancelled.Cancel();
        try{ImageWorkspace.Scan(p,cancelled.Token,_=>{});}catch(OperationCanceledException){}
        check(ReferenceEquals(before,p.Images),"cancelled scan preserves previous image list");
        native=p.Images.Single(i=>i.Format=="ctex");
        check(Reject(()=>ImageWorkspace.Replace(p,"missing-assets",native.Id,Path.Combine(source,"raw.png"),CancellationToken.None).GetAwaiter().GetResult()),"replacement dimension mismatch rejected before conversion");
        native.Replacement="selected";p.EngineMajor=3;
        check(Reject(()=>ImageWorkspace.Stage(p,"missing-assets",Path.Combine(dir,"stage"),"_gloc/Test",CancellationToken.None,_=>{}).GetAwaiter().GetResult()),"Godot 3 image packaging requires explicit support");
        p.EngineMajor=4;native.Replacement="";raw.Replacement="selected";
        string originalId=raw.Id;raw.Id="../../escape";
        check(Reject(()=>ImageWorkspace.Preview(p,"missing-assets",raw.Id,CancellationToken.None).GetAwaiter().GetResult()),"tampered image IDs cannot escape workspace cache");
        raw.Id=originalId;ImageWorkspace.Clear(p,raw.Id);
        check(Files.Load<Project>(p.ProjectFile).Images.Single(i=>i.Id==raw.Id).Replacement=="","clearing an image replacement persists");
        string aliasPack=Path.Combine(dir,"aliases.pck");Pck.Write(aliasPack,[("one.png",Path.Combine(source,"raw.png")),("two.png",Path.Combine(source,"raw.png"))]);
        var aliases=Pck.Open(aliasPack);check(aliases.Entries[0].Offset==aliases.Entries[1].Offset,"resource aliases share one PCK payload");
        string aliasOut=Path.Combine(dir,"alias-out");aliases.Extract(aliasOut,aliases.Entries,CancellationToken.None);
        check(File.ReadAllBytes(Path.Combine(aliasOut,"one.png")).SequenceEqual(File.ReadAllBytes(Path.Combine(aliasOut,"two.png"))),"shared payload aliases both extract correctly");
        string originalSource=p.Source;string pack=Path.Combine(dir,"game.pck");
        Pck.Write(pack,Files.Enumerate(source).Select(f=>(Path.GetRelativePath(source,f).Replace('\\','/'),f)));
        p.Source=pack;ImageWorkspace.Scan(p,CancellationToken.None,_=>{});
        check(p.Images.Single(i=>i.Format=="ctex").DisplayPath=="label.png","packed image import mappings are recovered");
    }
}
