using System.Text.Json.Serialization;

namespace Qiyu.Core;

// An association is indexed by a discriminable surface, never by a stop or a save slot.
public enum Surface { Brass, Woven, Beads, Occluded }
public sealed class BoxTrace
{
    public Estimate Left {get;set;}=new();
    public Estimate Right {get;set;}=new();
    public Estimate Grip {get;set;}=new();
    public Estimate Yield {get;set;}=new();
    public int Visits {get;set;}
    public double LastVisit {get;set;}=-100;
    public double Bias {get;set;}
    public double StoredAt {get;set;}
    public Observation? FirstOpening {get;set;}
    public Observation? FirstSlip {get;set;}
    public Observation? FirstBlock {get;set;}
    public Observation? LatestStroke {get;set;}
    public Observation? LatestReversal {get;set;}
    public Observation? LatestReward {get;set;}

    internal bool Valid()
    {
        static bool Ok(Estimate e)=>e!=null && e.Blocked>=0 && e.Success>=0 && e.Positive>=0 &&
            e.Negative>=0 && e.Positive<=e.Success && e.Negative<=e.Blocked;
        return Ok(Left)&&Ok(Right)&&Ok(Grip)&&Ok(Yield)&&Visits>=0&&Math.Abs(Bias)<=.56&&
            Left.Success+Right.Success+Left.Blocked+Right.Blocked==Grip.Success &&
            Yield.Success+Yield.Blocked<=Left.Success+Right.Success;
    }
    internal void Forget()
    {
        Left.Age(0);Right.Age(0);Grip.Age(0);Yield.Age(0);Bias=0;
    }
}
public sealed partial class Memory
{
    public Surface? Recognized {get;set;}
    public BoxTrace?[] Boxes {get;set;}=new BoxTrace?[4];
    public bool ArchiveAfterContact {get;set;}
    [JsonIgnore] public int TotalAttempts=>Problem.Attempts+Attempts+Boxes.Sum(x=>x==null?0:x.Grip.Success+x.Grip.Blocked)+(LegacyMixed?.Grip.Success??0)+(LegacyMixed?.Grip.Blocked??0);
    [JsonIgnore] public int TotalRewards=>Problem.Rewards+Rewards+Boxes.Sum(x=>x?.Yield.Success??0)+(LegacyMixed?.Yield.Success??0);
    public BoxTrace? LegacyMixed {get;set;}
    public int Meals {get;set;}
    public int Grains {get;set;}
    public int Sips {get;set;}
    public double LastDrink {get;set;}=-600;
    public double[] PatchValue {get;set;}=[.5,.5,.5,.5];

    internal BoxTrace Capture(double now)=>new()
    {
        Left=Left,Right=Right,Grip=Grip,Yield=Yield,Visits=Visits,LastVisit=LastVisit,
        Bias=Social.BoxBias,StoredAt=now,FirstOpening=FirstOpening,FirstSlip=FirstSlip,FirstBlock=FirstBlock,
        LatestStroke=LatestStroke,LatestReversal=LatestReversal,LatestReward=LatestReward
    };
    internal void Select(Surface key,double time)
    {
        if(Recognized==key)return;
        if(Recognized is {} prev) Boxes[(int)prev]=Capture(time);
        var box=Boxes[(int)key]??new BoxTrace();
        Boxes[(int)key]=null;
        Recognized=key;
        Left=box.Left;Right=box.Right;Grip=box.Grip;Yield=box.Yield;Visits=box.Visits;LastVisit=box.LastVisit;
        FirstOpening=box.FirstOpening;FirstSlip=box.FirstSlip;FirstBlock=box.FirstBlock;
        LatestStroke=box.LatestStroke;LatestReversal=box.LatestReversal;LatestReward=box.LatestReward;
        Social.BoxBias=box.Bias*Math.Exp(-.003*Math.Max(0,time-box.StoredAt));
        Social.BoxInterest=0;Social.Witness=0;
    }
}

public sealed partial class State
{
    public Surface Cover {get;set;}
    public bool AutoLight {get;set;}
    public long ClockTicks {get;set;}=8*3600*60;
    [JsonIgnore] public double Hour=>ClockTicks/216000d;
    [JsonIgnore] public double Light=>!AutoLight ? Night?0:1 :
        Ease(6.5,7.5,Hour)*(1-Ease(18.5,19.5,Hour));
    public double SleepDebt {get;set;}=.06;
    public int Mouthful {get;set;}
    public int Patch {get;set;}
    public double[] GrainBed {get;set;}=[1,1,1,1];
    public double ForageX {get;set;}
    public double ForageZ {get;set;}
    [JsonIgnore] public string? FeedingName=>Action switch
    {
        Act.Peck when Progress<.22=>"选粒",
        Act.Peck when Progress>.67=>"剥壳",
        Act.Peck=>"啄食",Act.Drink when Progress>.59=>"吞咽",_=>null
    };
}

public sealed partial class Habitat
{
    internal static bool ValidDaily(State s)
    {
        var m=s.Memory;
        if(m.Recognized==null)
        {
            s.Cover=(Surface)s.Toy;
            // Earlier versions mixed histories. Keep the old evidence, without attaching
            // ambiguous outcomes to a newly fitted cover.
            bool mixed=s.ToyTries.Where((x,i)=>x>0&&i!=s.Toy).Any();
            if(!mixed)m.Recognized=s.Cover;
            else if(s.Place==Site.Box && (s.Action==Act.Push||s.Lid!=0))
            {m.ArchiveAfterContact=true;m.Recognized=s.Cover;}
            else {m.LegacyMixed=m.Capture(s.Time);m.Select(s.Cover,s.Time);}
        }
        static bool Four(double[] a)=>a is {Length:4} && a.All(x=>x is >=0 and <=1);
        return Enum.IsDefined(s.Cover) && m.Recognized is {} k && Enum.IsDefined(k) &&
            m.Boxes is {Length:4} && m.Boxes[(int)k]==null && m.Boxes.All(t=>t==null||t.Valid()) &&
            (m.LegacyMixed==null || m.LegacyMixed.Valid()) &&
            Four(s.GrainBed) && Four(m.PatchValue) && s.Patch is >=0 and <4 &&
            Math.Abs(s.ForageX)<=.24 && Math.Abs(s.ForageZ)<=.24 &&
            s.ClockTicks is >=0 and <5184000 && s.SleepDebt is >=0 and <=1 && s.Mouthful>=0;
    }

    internal void Identify(Surface cover)
    {
        S.Cover=cover;
        M.Select(S.Night ? Surface.Occluded : cover,S.Time);
    }

    internal void LightMode(bool automatic,bool night)
    {
        S.AutoLight=automatic;
        SetNight(automatic ? S.Layout>=3 && S.Sky is {} sky ? sky.DarkAt(S.Hour) : S.Hour<7||S.Hour>=19 : night);
    }

    internal void Metabolism(bool resting)
    {
        S.ClockTicks=(S.ClockTicks+1)%5184000;
        if(S.AutoLight && S.ClockTicks%3600==0) LightMode(true,false);
        if(M.ArchiveAfterContact && S.Lid==0 && S.Action is not (Act.Push or Act.Reward))
        {
            M.LegacyMixed=M.Capture(S.Time);M.Recognized=null;M.ArchiveAfterContact=false;
            M.Select(S.Cover,S.Time);
        }
        if(!S.Night && M.Recognized!=S.Cover && S.Action is Act.Idle or Act.Look or Act.Inspect)
            M.Select(S.Cover,S.Time);
        if(S.Space.Domestic)
        {
            S.Thermal.TrackActivity(S);
            double quality=(1-S.Thermal.Load*.53)*(S.Night?1-.56*S.Thermal.Brightness:1);
            S.SleepDebt=Math.Clamp(S.SleepDebt+(resting?-.000018*quality:.0000045),0,1);
        }
        else
        {
            if(S.Thermal.Tracking||S.Thermal.RestTicks+S.Thermal.ActiveTicks+S.Thermal.FlyTicks>0)S.Thermal.Release();
            S.SleepDebt=Math.Clamp(S.SleepDebt+(resting?-.000018:.0000045),0,1);
        }
        bool strenuous=S.Action==Act.Fly;
        double energy=strenuous ? S.Mode==Passage.Flight ? 3.4 : 1.5 : S.Action==Act.Preen?1.13:1;
        S.Hunger=Math.Min(1,S.Hunger+(S.Night?.095:1)*(resting?.00000115:.0000064*energy));
        if(!S.Space.Domestic)S.Thirst=Math.Min(1,S.Thirst+(S.Night?.095:1)*(resting?.0000009:.0000051*energy));
        S.Fatigue=Math.Clamp(S.Fatigue+(resting?-.000039:.0000063*energy*energy),0,1);
        if(S.Space.Domestic)
        {
            S.Hunger=Math.Min(1,S.Hunger+.0000021*(S.Night?.095:1)*Math.Max(0,-S.Thermal.Heat));
            S.Fatigue=Math.Min(1,S.Fatigue+.0000022*S.Thermal.Load);
        }
        // Each patch represents exposed grains. New material settles into a picked area.
        for(int k=0;k<4;k++) S.GrainBed[k]+=(1-S.GrainBed[k])*.00034;
    }

    private void Forage()
    {
        if(S.Action!=Act.Peck)
        {
            if(S.Action is Act.Fly or Act.Rest)S.Mouthful=0;
            return;
        }
        if(S.Mouthful==0)M.Meals++;
        double best=-1;
        for(int k=0;k<4;k++)
        {
            double visible=S.GrainBed[k]*(.42+M.PatchValue[k])*S.Timing.Range(.68,1.29);
            if(visible>best){S.Patch=k;best=visible;}
        }
        double scale=S.Species==Species.PeachFaced?.69:1;
        S.ForageX=scale*((S.Patch%2==0?-1:1)*S.Timing.Range(.036,.16));
        S.ForageZ=scale*((S.Patch<2?-1:1)*S.Timing.Range(.025,.104));
        S.Length=(int)(S.Length*(S.Mouthful==0?1.27:1));
    }

    private void EatSeed()
    {
        int patch=S.Patch;
        double density=S.GrainBed[patch];
        if(S.Learning) M.PatchValue[patch]+=.26*(density-M.PatchValue[patch]);
        S.GrainBed[patch]=Math.Max(0,density-.28);
        S.Digestion.Crop+=.064*(.7+.3*density);
        M.Grains++;S.Mouthful++;
        S.Hunger=Math.Max(0,S.Hunger-.044*(.7+.3*density));
        M.LastMeal=S.Time;
        if(S.Mouthful==1)Log("eat","在食盘里挑了一颗谷粒");
        else if(S.Mouthful%4==0) Log("husking","换个位置继续啄食");
    }
}

public sealed partial class Flock
{
    public void AutomaticLight()
    {
        First.LightMode(true,false);Second?.LightMode(true,false);RefreshClimate();
    }
    // Also used in cue-substitution trials. Changing the cover never changes the stop.
    public bool SetCover(Surface cue)
    {
        if(!Enum.IsDefined(cue) || Reserved(First.S,Site.Box)|| Second!=null&&Reserved(Second.S,Site.Box))return false;
        First.Identify(cue);Second?.Identify(cue);
        return true;
    }
}
