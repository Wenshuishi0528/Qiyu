using Qiyu.Core;
using System.Text;

// Deterministic field regressions. Only writes into the supplied test folder.
internal static partial class FieldChecks
{
    private static void Need(bool ok,string detail){if(!ok)throw new InvalidOperationException(detail);}
    public static void Run(string folder)
    {
        Directory.CreateDirectory(folder);
        Voices(folder);
        Melody(folder);
        RoomTrials.Run();
        SharedRoom();
        BodyTrials.Run();
        WeatherTrials.Run();
        StationTests.Run(folder);
    }
    private static void WriteWave(string path,float[] data)
    {
        using var o=new BinaryWriter(File.Create(path));
        void Tag(string v)=>o.Write(Encoding.ASCII.GetBytes(v));
        Tag("RIFF");o.Write(data.Length*2+36);Tag("WAVEfmt ");o.Write(16);o.Write((short)1);o.Write((short)1);
        o.Write(Phonation.Rate);o.Write(Phonation.Rate*2);o.Write((short)2);o.Write((short)16);
        Tag("data");o.Write(data.Length*2);
        foreach(float v in data)o.Write((short)(Math.Clamp(v,-1,1)*30400));
    }
    private static void Voices(string folder)
    {
        foreach(var species in Enum.GetValues<Species>())
        {
            List<float> medley=[];
            for(ulong i=0;i<30;i++)
            {
                var wave=Phonation.Call(species,373,i,i%2==0,i%3==0,.9);
                Need(wave.All(x=>float.IsFinite(x)&&Math.Abs(x)<1)&&wave.Max()>.02,"bad waveform");
                Need(wave.SequenceEqual(Phonation.Call(species,373,i,i%2==0,i%3==0,.9)),"voice repeatability");
                Need(!wave.SequenceEqual(Phonation.Call(species,677,i,i%2==0,i%3==0,.9)),"acoustic identity");
                if(i<4){medley.AddRange(wave);medley.AddRange(new float[5800]);}
            }
            WriteWave(Path.Combine(folder,species+".wav"),medley.ToArray());
            var early=new Flock(species,seed:991);
            early.First.Begin(new(Act.Call,Site.PerchA));early.Join();early.Advance(1.5);
            Need(early.Second!.S.Memory.Social.Calls==0,"joined after sound began");
            var f=Flock.Adopt(species,LifeStage.Adult,998);
            Need(f.Join(150),"join");
            f.First.Begin(new(Act.Call,Site.PerchA));
            var take=f.First.S.VoiceNow!;
            Need(take.Dry.Length<=f.First.S.Length*400,"voice longer than posture");
            f.Advance(.05);
            var cloned=Flock.Load(f.Save());
            Need(take.Dry.SequenceEqual(cloned.First.S.VoiceNow!.Dry),"load altered call");
            f.Advance(.017);cloned.Advance(.017);
            Need(f.Save()==cloned.Save(),"mid-voice snapshot not stable");
            var muted=f.Fork();muted.View=Exposure.None;
            f.Advance(2);cloned.Advance(2);muted.Advance(2);
            Need(f.Second!.S.Memory.Social.Calls==1&&muted.Second!.S.Memory.Social.Calls==0,"sound isolation");
            Need(f.Save()==cloned.Save(),"diverged voices");
            f.Advance(1800);
            int n=f.First.S.Memory.Social.Calls+f.Second.S.Memory.Social.Calls;
            Need(n>=1&&n<=302,"call feedback storm");
            Console.WriteLine($"{species}   calls heard in 30 min {n}, replies {f.First.S.Memory.Social.Replies+f.Second.S.Memory.Social.Replies}");
        }
        for(int i=0;i<3;i++)
        {
            var notes=Phonation.Hear(Phonation.Transmit(Phonation.Guide(Phonation.Motif(i)),1.6,.0015,127));
            Console.WriteLine($"reference {i} "+string.Join(", ",notes.Select(n=>$"{n.Hz:F0}Hz {n.Seconds:F2}s {n.Glide:+0.0;-0.0}")));
            Need(VoicePath.Recognise(notes).key==i,"failed recognition");
        }
        Need(Phonation.Hear(new float[35000]).Length==0,"silence");
    }
}
