using System.Security.Cryptography;
using System.Text;
using GodotLocalization;

internal static class AudioTests
{
    public static void Run(string root,Action<bool,string> check)
    {
        string dir=Path.Combine(root,"audio"),waves=Path.Combine(dir,"waves");Directory.CreateDirectory(waves);
        var project=new Project{Workspace=Path.Combine(dir,"project"),Source=Path.Combine(dir,"source","project.godot")};
        Files.Write(project.Source,"config_version=5\n");
        AudioAsset Item(string id,string path)=>new(){Id=id,ResourcePath="imported/"+id+".oggvorbisstr",SourcePaths=[path],SourceHash=new string('a',32),Format="oggvorbisstr"};
        project.Audio=[Item("a","voices/one/line.ogg"),Item("b","voices/two/line.ogg"),Item("c","voices/unique.ogg")];
        Files.Write(Path.Combine(waves,"line.wav"),"fixture");Files.Write(Path.Combine(waves,"unique.wav"),"fixture");
        var matches=AudioWorkspace.Match(project,waves);
        check(matches.Where(i=>i.Id is "a" or "b").All(i=>i.Path==""&&i.Issue.Contains("Duplicate")),"ambiguous source basenames are not guessed");
        check(matches.Single(i=>i.Id=="c").Path.EndsWith("unique.wav")&&matches.Single(i=>i.Id=="c").Issue=="","unique basename fallback matches");
        Files.Write(Path.Combine(waves,"voices/one/line.wav"),"fixture");
        matches=AudioWorkspace.Match(project,waves);
        check(matches.Single(i=>i.Id=="a").Issue==""&&matches.Single(i=>i.Id=="b").Issue.Contains("Duplicate"),"relative folders resolve only their own resource");
        Files.Write(Path.Combine(waves,"voices/one/line.ogg"),"fixture");
        check(AudioWorkspace.Match(project,waves).Single(i=>i.Id=="a").Issue.Contains("Multiple"),"multiple replacement formats remain explicit");
        check(PathDrops.Resolve(Path.Combine(waves,"line.wav"),"audio").Target=="audio","audio file drop resolves");
        check(PathDrops.Resolve(waves,"audio-folder").Target=="audio-folder","audio folder drop resolves");
        project.Audio[2].Replacement="audio/replacements/c/take.oggvorbisstr";project.Audio[2].ReplacementName="new.wav";project.Audio[2].ReplacementSeconds=2;project.Save();
        AudioWorkspace.Enable(project,"c",false);
        var reopened=Files.Load<Project>(project.ProjectFile);
        check(reopened.Audio[2].HasReplacement&&!reopened.Audio[2].Enabled&&reopened.Audio[2].ReplacementName=="new.wav","assignment and disabled state survive reopen");
        check(AudioWorkspace.Stage(project,Path.Combine(dir,"stage"),"_gloc/Audio",default,_=>{})==0,"disabled audio is omitted from staging");
        AudioWorkspace.Clear(project,"c");
        check(!project.Audio[2].HasReplacement&&project.Audio[2].ReplacementSeconds==0,"clear removes assignment metadata");
        check(Files.Load<Project>(project.ProjectFile).Audio.Count==3,"audio project saves preserve inventory");
        Files.Write(Path.Combine(dir,"legacy.json"),"{\"schema\":1}");
        check(Files.Load<Project>(Path.Combine(dir,"legacy.json")).Audio.Count==0,"legacy projects start with an empty audio inventory");
        string wave=Path.Combine(dir,"tone.wav"),ogg=Path.Combine(dir,"tone.ogg");
        using(var writer=new BinaryWriter(File.Create(wave)))
        {
            int frames=2400;writer.Write("RIFF"u8);writer.Write(36+frames*2);writer.Write("WAVEfmt "u8);writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(24000);writer.Write(48000);writer.Write((short)2);writer.Write((short)16);writer.Write("data"u8);writer.Write(frames*2);
            for(int i=0;i<frames;i++)writer.Write((short)(Math.Sin(i*Math.PI*2*440/24000)*12000));
        }
        string hash=Files.Hash(wave);AudioVorbis.Encode(wave,ogg,default);
        byte[] encoded=File.ReadAllBytes(ogg);
        check(encoded.AsSpan(0,4).SequenceEqual("OggS"u8)&&encoded.Length>100,"PCM input produces an Ogg stream");
        long endGranule=-1;
        for(int offset=0;offset<encoded.Length;)
        {
            int segments=encoded[offset+26],body=0;for(int s=0;s<segments;s++)body+=encoded[offset+27+s];
            if((encoded[offset+5]&4)!=0)endGranule=System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(encoded.AsSpan(offset+6,8));
            offset+=27+segments+body;
        }
        check(endGranule==2400,"Vorbis end granule preserves the complete input duration");
        check(Files.Hash(wave)==hash,"encoding preserves the input WAV");
        bool Reject(Action action){try{action();return false;}catch(Exception e)when(e is IOException or InvalidDataException or OperationCanceledException){return true;}}
        check(Reject(()=>AudioVorbis.Encode(Path.Combine(waves,"line.wav"),ogg,default)),"malformed WAV is rejected before encoding");
        using var cancelled=new CancellationTokenSource();cancelled.Cancel();
        check(Reject(()=>AudioVorbis.Encode(wave,ogg,cancelled.Token)),"audio encoding observes cancellation");
        string rel="tone.wav";File.Copy(wave,Path.Combine(Path.GetDirectoryName(project.Source)!,rel));
        var sourceHash=Convert.ToHexString(MD5.HashData(File.ReadAllBytes(wave))).ToLowerInvariant();
        var id=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rel)))[..24].ToLowerInvariant();
        var item=new AudioAsset{Id=id,ResourcePath=rel,SourceHash=sourceHash,Format="wav",Replacement="audio/replacements/"+id+"/take.wav",Enabled=true};
        string staged=Files.Under(project.Workspace,item.Replacement);Directory.CreateDirectory(Path.GetDirectoryName(staged)!);File.Copy(wave,staged);item.ReplacementHash=Files.Hash(staged);project.Audio=[item];
        check(AudioWorkspace.Stage(project,Path.Combine(dir,"valid-stage"),"_gloc/Audio",default,_=>{})==1,"enabled replacement stages at the original resource path");
        Files.Write(staged,"changed");
        check(Reject(()=>AudioWorkspace.Stage(project,Path.Combine(dir,"bad-stage"),"_gloc/Audio",default,_=>{})),"changed staged audio is rejected");
        check(Reject(()=>PathDrops.Resolve(Path.Combine(dir,"legacy.json"),"audio")),"non-audio drops are rejected");
    }
}
