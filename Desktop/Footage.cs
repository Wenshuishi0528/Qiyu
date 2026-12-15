using System;
using System.Collections.Generic;
using System.Text.Json;
using System.IO;
using System.IO.Compression;
using Qiyu.Core;

namespace Qiyu;

// A bounded visual track, independent of the simulation. A replay never advances a Habitat,
// rolls a random draw or calls a learning function. Read these values from the world, never back into it.
internal sealed class Footage
{
    public readonly record struct Sample(long Tick,long Start,int Length,Act Action,Site Place, Site End,
        Site Food,bool Night,float Alert,float Sound,float Offer,float Origin,float Step,float Bill,float Reach,float Lid,double Gate=0,ulong Seed=37, Species Kind=Species.Cockatiel,int Layout=0,int Toy=0,LifeStage Age=LifeStage.Adult,long Grown=0,Passage Mode=Passage.Flight,bool Bridge=false,int Zone=0,long Groom=0,int Pass=115,Site? Look=null,Attention Focus=Attention.Surroundings,long Orient=-600,long Until=-600,int Seat=0,int? TransitSeat=null,Surface? Cover=null,float PX=0,float PZ=0,bool Auto=false,long Clock=1728000,float G0=1,float G1=1,float G2=1,float G3=1,int Motif=-1,float Fidelity=0,Encounter Meeting=Encounter.None,bool Puzzle=false,int Control=0,int Mask=0,int A=0,int B=0,double Slide=0,int Relief=0,float Gape=0,float Exhale=0,float Fluff=0,float Wing=0,float Breath=0)
    {
        public static Sample Of(State s)=>new(s.Ticks,s.Started,s.Length,s.Action,s.Place,s.Destination,s.Food,
            s.Night,(float)s.Alert,(float)s.Auditory,(float)s.OfferSignal,(float)s.StepOrigin,
            (float)s.StepDistance,(float)s.BillX,(float)s.Reach,(float)s.Lid,s.GateLid,s.Seed,s.Species,s.Layout,s.Toy,s.Stage,s.GrowthTicks,s.Mode,s.Bridge,s.Zone,s.GroomTicks,s.PassTicks,s.LookAt,s.Focus,s.Oriented,s.FocusUntil,s.Seat,s.TransitSeat,s.Cover,(float)s.ForageX,(float)s.ForageZ,s.AutoLight,s.ClockTicks,(float)s.GrainBed[0],(float)s.GrainBed[1],(float)s.GrainBed[2],(float)s.GrainBed[3],s.Motif,(float)s.Fidelity,s.Meeting,s.Puzzle,s.Control,s.Displaced,s.FirstSide,s.SecondSide,s.ActiveSlide,s.Digestion.Posture,s.Opening(s.Elapsed),s.Exhale(s.Elapsed),(float)s.Thermal.Fluff,(float)s.Thermal.WingLift,(float)s.Thermal.Breath);
        public void Display(State s)
        {
            s.Ticks=Tick;s.Started=Start;s.Length=Length;s.Action=Action;s.Place=Place;s.Destination=End;
            s.Food=Food;s.Night=Night;s.Alert=Alert;s.Auditory=Sound;s.OfferSignal=Offer;s.StepOrigin=Origin;
            s.StepDistance=Step;s.BillX=Bill;s.Reach=Reach;s.Lid=Lid;s.GateLid=Gate;s.Seed=Seed;s.Species=Kind;s.Layout=Layout;s.Toy=Toy;s.Stage=Age;s.GrowthTicks=Grown;
            s.Mode=Mode;s.Climbing=Mode==Passage.Ladder;s.Bridge=Bridge;s.Zone=Zone;s.GroomTicks=Groom;s.PassTicks=Math.Max(30,Pass);
            s.LookAt=Look;s.Focus=Focus;s.Oriented=Orient;s.FocusUntil=Until;s.Seat=Seat;s.TransitSeat=TransitSeat;
            s.Cover=Cover??(Surface)Toy;s.ForageX=PX;s.ForageZ=PZ;s.AutoLight=Auto;s.ClockTicks=Clock;
            s.GrainBed[0]=G0;s.GrainBed[1]=G1;s.GrainBed[2]=G2;s.GrainBed[3]=G3;s.Motif=Motif;s.Fidelity=Fidelity;s.Meeting=Meeting;s.Puzzle=Puzzle;s.Control=Control;s.Displaced=Mask;s.FirstSide=A;s.SecondSide=B;s.ActiveSlide=Slide;s.Digestion.Posture=Relief;s.ReplayGape=Gape;s.ReplayBreath=Exhale;s.Thermal.Fluff=Fluff;s.Thermal.WingLift=Wing;s.Thermal.Breath=Breath;
        }
    }
    private readonly Queue<Sample> recent=new();
    private readonly State pose=new();
    private List<Sample> reel=new();
    private long last=-1,finish=-1;
    private double cursor;
    public bool Playing{get;private set;}
    public bool Matches(double time)=>HasReel && reel[0].Tick<=Math.Round(time*60) && reel[^1].Tick>=Math.Round(time*60);
    public bool HasReel=>reel.Count>=2;
    public float Fraction=>HasReel?(float)(cursor/Math.Max(1,reel[^1].Tick-reel[0].Tick)):0;
    public void Record(State s)
    {
        if(s.Ticks==last)return;
        last=s.Ticks;
        var shot=Sample.Of(s);
        recent.Enqueue(shot);
        while(recent.Peek().Tick<last-(s.Puzzle?600:162))recent.Dequeue();
        if((s.Puzzle?s.Memory.Problem.Latest:s.Memory.LatestStroke) is {} action)
        {
            long end=(long)Math.Round(action.Time*60)+160;
            if(end>finish && end-160>=last-1)
            {
                finish=end;reel=new(recent);
            }
            else if(last<=finish)reel.Add(shot);
        }
    }
    public bool Start()
    {
        if(!HasReel)return false;
        cursor=0;Playing=true;return true;
    }
    public State Play(float dt)
    {
        cursor+=dt*36;
        double time=reel[0].Tick+cursor;
        int ix=reel.FindLastIndex(x=>x.Tick<=time);
        reel[Math.Max(ix,0)].Display(pose);
        if(time>=reel[^1].Tick+10)Playing=false;
        return pose;
    }
    public void Stop()=>Playing=false;
    public string Pack()
    {
        if(!HasReel)return "";
        using var raw=new MemoryStream();
        using(var zip=new BrotliStream(raw,CompressionLevel.Fastest,true))
            JsonSerializer.Serialize(zip,reel);
        return Convert.ToBase64String(raw.ToArray());
    }
    public void Restore(string? text,State s)
    {
        if(string.IsNullOrEmpty(text))return;
        try{
            using var zip=new BrotliStream(new MemoryStream(Convert.FromBase64String(text)),CompressionMode.Decompress);
            var shot=JsonSerializer.Deserialize<List<Sample>>(zip);
            if(shot==null||shot.Count<2||shot.Count>770||shot[^1].Tick>s.Ticks||
                shot.Exists(v=>v.Length<=0||v.Toy is <0 or >2||v.Cover is {} cover&&!Enum.IsDefined(cover)||v.Control is <0 or >1||v.Mask is <0 or >3||v.Look is {} look&&!Enum.IsDefined(look)||!Enum.IsDefined(v.Mode)||v.Seat is <-1 or >1||!Enum.IsDefined(v.Place)||!Enum.IsDefined(v.End)||!Enum.IsDefined(v.Food)))return;
            reel=shot;
            if((s.Puzzle?s.Memory.Problem.Latest:s.Memory.LatestStroke) is {} a)finish=(long)Math.Round(a.Time*60)+160;
        } catch(Exception){reel.Clear();}
    }
}
