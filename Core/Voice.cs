using System.Numerics;
using System.Text.Json.Serialization;

namespace Qiyu.Core;

// Immutable gesture. Save the control sequence and seed, never the sound samples.
public sealed record VoiceTake(ulong Identity,Species Kind,ulong Take,bool Near,bool Reply,double Breath,Syllable[] Notes)
{
    private float[]? pcm;
    [JsonIgnore] public float[] Dry=>pcm??=Notes.Length==0 ?
        Phonation.Call(Kind,Identity,Take,Near,Reply,Breath) :
        Phonation.Perform(Notes,Kind,Identity,Take,Breath);
    internal bool Valid(State s)=>Identity==s.Seed&&Kind==s.Species&&Breath is >=.5 and <=1&&
        Notes is {Length:<=10} && Notes.All(VoicePath.Safe);
}

public sealed partial class State
{
    public VoiceTake? VoiceNow {get;set;}
    public long CanHearSince {get;set;}
    [JsonIgnore] public double EarNoise {get;set;}=.0016;
    [JsonIgnore] internal double PeerDistance {get;set;}=double.PositiveInfinity;
    [JsonIgnore] public Vector3 EarPosition
    {
        get
        {
            var foot=Space.At(Place,StepX+.73*((TransitSeat??Seat)-Seat));
            if(Action==Act.Fly)
            {
                var end=Space.At(Destination);
                float t=Math.Clamp(((float)Progress-.09f)/.82f,0,1);
                foot=Space.Domestic&&!GroundTravel&&!Climbing?Space.Air(Place,Destination,foot,end,t):Vector3.Lerp(foot,end,t);
            }
            return foot+Vector3.UnitY*(Species==Species.PeachFaced?.92f:1.22f);
        }
    }
    [JsonIgnore] public float ReplayGape {get;set;}
    [JsonIgnore] public float ReplayBreath {get;set;}
    public float Opening(double t)=>VoiceNow is {} v?(float)Phonation.Gape(v.Dry,t):ReplayGape;
    public float Exhale(double t)=>VoiceNow is {} v?(float)Phonation.Chest(v.Dry,t):ReplayBreath;
}

internal static class VoicePath
{
    internal static bool Safe(Syllable n)=>n.Hz is >=380 and <=3200 && n.Seconds is >=.048 and <=1.5 &&
        n.Gap is >=0 and <=1.2 && Math.Abs(n.Glide)<=16;
    internal static readonly Syllable[][] Keys=Enumerable.Range(0,3).Select(Phonation.Motif).ToArray();
    internal static readonly float[][] Signals=Keys.Select(Phonation.Guide).ToArray();

    // Recognition has no access to the singer's chosen motif, coordination or intention.
    internal static (int key,double fit) Recognise(Syllable[] heard)
    {
        double best=1.0;
        int which=-1;
        for(int i=0;i<Keys.Length;i++)
        {
            var proto=Keys[i];
            if(heard.Length!=proto.Length)continue;
            double err=0;
            for(int k=0;k<proto.Length;k++)
            {
                var a=heard[k];var b=proto[k];
                err+=Math.Abs(Math.Log2(a.Hz/b.Hz))*1.55+Math.Abs(a.Seconds-b.Seconds)*2.65
                    +Math.Abs(a.Glide-b.Glide)*.077+Math.Abs(a.Gap-b.Gap);
            }
            err/=proto.Length;
            if(err<best){best=err;which=i;}
        }
        return best<.43?(which,1-best):(-1,0);
    }
    internal static double Audible(float[] x,double noise)
    {
        double e=0;
        for(int j=0;j<x.Length;j+=7)e+=x[j]*x[j];
        return Math.Clamp((Math.Sqrt(e*7/Math.Max(x.Length,1))/Math.Max(.0001,noise)-1.55)*.26,0,1);
    }
}
public sealed partial class Habitat
{
    internal float[] HumanSignal(float[] dry,double gain=1)
    {
        var p=S.EarPosition;
        var listener=S.Space.Domestic?new Vector3(5,7,12):new Vector3(1,3,6);
        return Phonation.Transmit(gain==1?dry:Array.ConvertAll(dry,x=>(float)(x*gain)),
            Vector3.Distance(p,listener)*.1,S.EarNoise,S.Seed^((ulong)S.Ticks*709));
    }
    private void PrepareVoice()
    {
        bool near=S.PeerDistance<.74 || S.Answering&&S.PeerDistance<1.6 || S.Auditory<.16&&(S.Ticks%89)<32;
        var effort=Math.Clamp(1-.29*S.Fatigue-.16*S.Thirst-.12*S.SleepDebt-(S.Space.Domestic?.24*S.Thermal.Breath:0),.5,1);
        var notes=SelectSong();
        S.VoiceNow=new(S.Seed,S.Species,S.Seed^((ulong)S.Started*7919),near,S.Answering,effort,notes);
        S.Length=Math.Max(S.Length,(int)Math.Ceiling(S.VoiceNow.Dry.Length*(60d/Phonation.Rate))+4);
    }
    internal void ReceiveCall(float[] wave,bool sociallyVisible)
    {
        double clarity=VoicePath.Audible(wave,S.EarNoise);
        if(clarity<.11)return;
        M.Social.Calls++;
        if(S.Night||S.Action is Act.Rest or Act.Call)return;
        if(sociallyVisible&&(!S.Space.Domestic||S.Thermal.Load<.77))HearPeer();
        if(S.Action is Act.Idle or Act.Look) S.Auditory=Math.Max(S.Auditory,.38*clarity);
        if(!S.SongLearning)return;
        var heard=Phonation.Hear(wave);
        var match=VoicePath.Recognise(heard);
        if(match.key>=0&&match.fit>=.70)
        {
            HearMotif(match.key,match.fit*.55*clarity,true);
            S.Songs.Keep(S,heard,match.key,true,match.fit*.55*clarity);
        }
        else if(heard.Length>=3 && heard.All(n=>n.Hz<=2400&&Math.Abs(n.Glide)<7))
            S.Songs.Keep(S,heard,-1,true,.48*clarity);
    }
}
public sealed partial class Flock
{
    private static void PassVoice(State source,Habitat receiver,Exposure exposure)
    {
        if(exposure is not (Exposure.Full or Exposure.Sound) || source.Action!=Act.Call ||
            source.VoiceNow is not {} take || source.Started<source.CanHearSince)return;
        long end=(take.Dry.Length+399)/400;
        if(source.Ticks-source.Started!=end)return;
        var ear=receiver.S;
        double distance=Vector3.Distance(source.EarPosition,ear.EarPosition)*.1;
        receiver.ReceiveCall(Phonation.Transmit(take.Dry,distance,ear.EarNoise,ear.Seed^(ulong)ear.Ticks),exposure==Exposure.Full);
    }
}
