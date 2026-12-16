using OggVorbisEncoder;
using System.Buffers.Binary;
namespace GodotLocalization;

public static class AudioVorbis
{
    public static void Encode(string wave,string output,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var reader=new BinaryReader(File.OpenRead(wave));var source=reader.BaseStream;
        if(source.Length>AudioWorkspace.MaxFile||source.Length<44||reader.ReadUInt32()!=0x46464952)throw new InvalidDataException("Invalid PCM WAV.");
        long end=reader.ReadUInt32()+8L;if(end>source.Length||reader.ReadUInt32()!=0x45564157)throw new InvalidDataException("Invalid WAV length.");
        int channels=0,rate=0,bits=0,format=0,alignment=0;long data=0,size=0;
        while(source.Position+8<=end)
        {
            uint type=reader.ReadUInt32(),length=reader.ReadUInt32();long next=source.Position+length+(length&1);
            if(next>end)throw new InvalidDataException("Truncated WAV chunk.");
            if(type==0x20746d66)
            {
                if(length<16)throw new InvalidDataException("Truncated WAV format.");
                format=reader.ReadUInt16();channels=reader.ReadUInt16();rate=reader.ReadInt32();reader.ReadUInt32();alignment=reader.ReadUInt16();bits=reader.ReadUInt16();
            }
            else if(type==0x61746164){if(data!=0)throw new InvalidDataException("Duplicate WAV data.");data=source.Position;size=length;}
            source.Position=next;
        }
        if(format!=1||bits!=16||channels is <1 or >2||rate is <8000 or >192000||alignment!=channels*2||data==0||size==0||size%alignment!=0||size/(double)alignment/rate>600.001)
            throw new InvalidDataException("Expected mono/stereo PCM16 WAV up to 10 minutes.");
        source.Position=data;var info=VorbisInfo.InitVariableBitRate(channels,rate,0.5f);var stream=new OggStream(Random.Shared.Next(1,int.MaxValue));
        stream.PacketIn(HeaderPacketBuilder.BuildInfoPacket(info));stream.PacketIn(HeaderPacketBuilder.BuildCommentsPacket(new Comments()));stream.PacketIn(HeaderPacketBuilder.BuildBooksPacket(info));
        using var destination=File.Create(output);long totalFrames=size/alignment;bool ended=false;
        void Flush(bool force)
        {
            while(stream.PageOut(out OggPage page,force))
            {
                // Pin the EOS granule to the input frame count, independent of encoder priming.
                if((page.Header[5]&4)!=0)
                {
                    BinaryPrimitives.WriteInt64LittleEndian(page.Header.AsSpan(6,8),totalFrames);
                    page.Header.AsSpan(22,4).Clear();uint crc=0;
                    foreach(byte value in page.Header.Concat(page.Body))
                    {
                        crc^=(uint)value<<24;
                        for(int bit=0;bit<8;bit++)crc=(crc&0x80000000)!=0?(crc<<1)^0x04c11db7:crc<<1;
                    }
                    BinaryPrimitives.WriteUInt32LittleEndian(page.Header.AsSpan(22,4),crc);ended=true;
                }
                destination.Write(page.Header);destination.Write(page.Body);
            }
        }
        Flush(true);var processing=ProcessingState.Create(info);var samples=Enumerable.Range(0,channels).Select(_=>new float[4096]).ToArray();long frames=size/alignment;
        while(frames>0)
        {
            ct.ThrowIfCancellationRequested();int count=(int)Math.Min(frames,4096);
            for(int i=0;i<count;i++)for(int channel=0;channel<channels;channel++)samples[channel][i]=reader.ReadInt16()/32768f;
            processing.WriteData(samples,count,0);frames-=count;
            while(!stream.Finished&&processing.PacketOut(out OggPacket packet)){stream.PacketIn(packet);Flush(false);}
        }
        processing.WriteEndOfStream();
        while(!stream.Finished&&processing.PacketOut(out OggPacket packet)){ct.ThrowIfCancellationRequested();stream.PacketIn(packet);Flush(false);}
        Flush(true);
        if(!ended)throw new InvalidDataException("Incomplete Vorbis stream.");
    }
}
