using System.Text.Json.Serialization;
namespace Qiyu.Core;

/// Sound-contingency learning is separate from motor imitation. A single trace is
/// resolved once by an outcome, a competing cue or a period without an outcome.
public sealed class Listener
{
    public double[] Adaptation {get;set;}=new double[3];
    public double[] Box {get;set;}=new double[3];
    public double[] Door {get;set;}=new double[3];
    public int[] Heard {get;set;}=new int[3];
    public int[] Outcomes {get;set;}=new int[3];
    public int Pending {get;set;}=-1;
    public long Onset {get;set;}=-600;
    public int Predictions {get;set;}
    public bool PendingLook {get;set;}
    public long LastPrediction {get;set;}=-600;
    public Site? Expected {get;set;}
    public bool Valid()
    {
        static bool Unit(double[] a)=>a is {Length:3} && a.All(x=>x is >=0 and <=1);
        return Unit(Adaptation)&&Unit(Box)&&Unit(Door)&&Heard is {Length:3}&&Outcomes is {Length:3}&&
            Pending is >=-1 and <3 && Expected is null or Site.Box or Site.Gate &&
            Heard.All(n=>n>=0)&&Outcomes.All(n=>n>=0);
    }
}

public sealed class Biography
{
    public bool Initialized {get;set;}
    public int EarlyMinutes {get;set;}
    public int EarlyMeals {get;set;}
    public int EarlyAttempts {get;set;}
    public double Sociability {get;set;}
    public double Persistence {get;set;}
    public double Vigilance {get;set;}
    public double Preference {get;set;}
    public double Confidence {get;set;}=.5;
    public int QuietVisits {get;set;}
    public int Disruptions {get;set;}
    public List<Observation> Milestones {get;set;}=[];
    [JsonIgnore] public string Trait=>Vigilance>.68?"警觉":Persistence>.68?"专注":Sociability>.63?"亲近同伴":
        Preference>.16?"偏爱第一根栖木":Preference<-.16?"偏爱第二根栖木":"安静";
}

public sealed partial class Memory
{
    public Listener Ear {get;set;}=new();
    public Biography Life {get;set;}=new();
}

public sealed partial class Habitat
{
    private void Identity()
    {
        var life=M.Life;
        if(life.Initialized)return;
        var rng=new Stream64{Value=S.Seed^0x30BA4D11AD13UL};
        life.Initialized=true;
        life.Persistence=rng.Range(.23,.87);
        life.Sociability=rng.Range(.16,.89);
        life.Vigilance=rng.Range(.16,.83);
        life.Preference=S.PerchBias*.22;
        M.Ear.Adaptation[0]=M.Habituation;
        if(S.Ticks>0)
        {
            foreach(var ev in M.Boxes.Select(b=>b?.FirstOpening)
                    .Append(M.LegacyMixed?.FirstOpening).Append(M.FirstOpening).Append(M.Gate.FirstExit)
                    .Concat(S.Events).OfType<Observation>().Where(x=>x.Text!=null&&x.Serial<=S.Serial)
                    .OrderBy(x=>x.Serial)) Milestone(ev);
        }
    }
    private static bool ValidIdentity(State s)
    {
        var life=s.Memory.Life;
        return life!=null&&s.Memory.Ear?.Valid()==true&&life.Milestones is {Count:<=24}&&
            life.Milestones.All(x=>x!=null&&x.Text!=null&&x.Serial<=s.Serial)&&
            life.Preference is >=-1 and <=1 && life.Confidence is >=0 and <=1 &&
            life.Persistence is >=0 and <=1 && life.Sociability is >=0 and <=1 &&
            life.Vigilance is >=0 and <=1 && life.EarlyMinutes is >=0 and <=720;
    }

    // Run the same animal before it enters this home. Only general skills,
    // preferences and summary counts cross the boundary to the unfamiliar world.
    internal void Childhood()
    {
        if(S.Ticks!=0 || S.Stage!=LifeStage.Adult || M.Life.EarlyMinutes>0)return;
        var past=new Stream64{Value=S.Seed^0x9C15F0CA17UL};
        var young=new Habitat(S.Seed,true,past.Unit()<.5?-1:1);
        young.S.Choice.Value=past.Next();young.S.Stroke.Value=past.Next();young.S.Motor.Value=past.Next();
        young.SetProfile(S.Species,LifeStage.Juvenile);
        young.S.Layout=1;
        young.S.Food=Site.FoodRight;
        young.M.FoodKnown=false;
        young.Advance(State.JuvenileDuration/60d);
        var y=young.M;var life=M.Life;
        life.EarlyMinutes=(int)(young.S.Time/60);
        life.EarlyMeals=y.Meals;
        life.EarlyAttempts=y.Attempts;
        life.Preference=y.Life.Preference*.46;
        life.Confidence=y.Life.Confidence;
        M.GripCorrection=y.GripCorrection;
        for(int i=0;i<4;i++)M.PatchValue[i]=.5+.5*(y.PatchValue[i]-.5);
        Log("history","带着幼年练习的经验来到新家");
    }

    private void Milestone(Observation e)
    {
        if(e.Kind is not ("history" or "open" or "adult" or "exit" or "observe" or
            "forecast" or "climb" or "duet" or "groom-peer" or "solve" or "practice"))return;
        var history=M.Life.Milestones;
        if(history.Any(old=>old.Kind==e.Kind))return;
        if(history.Count<24)history.Add(e);
    }
    private void Experience()
    {
        var life=M.Life;
        if(!S.Learning || S.Action==Act.Fly)return;
        if(S.Place is Site.PerchA or Site.PerchB && S.Elapsed>4)
        {
            double safety=S.Alert>.25?-.5:1;
            double target=(S.Place==Site.PerchA?1:-1)*safety;
            life.Preference+=.046*(target-life.Preference);
            if(S.Alert<.2)life.QuietVisits++;
        }
    }
    private void ResolveSound(Site? eventSite)
    {
        var ear=M.Ear;
        int i=ear.Pending;
        if(i<0)return;
        ear.Pending=-1;ear.PendingLook=false;
        double elapsed=(S.Ticks-ear.Onset)/60d;
        if(!S.Learning||elapsed<.15)return;
        double rate=.28*(1-.19*S.Maturity);
        double result=eventSite!=null && elapsed<=7 && !S.Night ? Math.Exp(-elapsed/11) : 0;
        if(result>0)ear.Outcomes[i]++;
        ear.Box[i]+=rate*((eventSite==Site.Box?result:0)-ear.Box[i]);
        ear.Door[i]+=rate*((eventSite==Site.Gate?result:0)-ear.Door[i]);
    }
    private double Listen(int i)
    {
        var ear=M.Ear;
        ResolveSound(null);
        double strength=(1-ear.Adaptation[i])*(S.Night?.23:1);
        ear.Heard[i]++;
        if(S.Learning)ear.Adaptation[i]+=.43*(1-ear.Adaptation[i]);
        M.Habituation=ear.Adaptation[i];
        if(S.Night || S.Action==Act.Rest)return strength;
        ear.Pending=i;ear.Onset=S.Ticks;
        double activation=Math.Max(ear.Box[i],ear.Door[i]);
        if(activation>.20&&S.Action is Act.Look or Act.Idle or Act.Preen &&
            S.Sensory.Unit()<activation*(1.16-.42*S.Fatigue))
        {
            bool box=ear.Box[i]>ear.Door[i];
            ear.Expected=box?Site.Box:Site.Gate;
            ear.LastPrediction=S.Ticks;
            ear.PendingLook=true;
            Orient(box?Attention.FoodBox:Attention.Latch,activation);
        }
        return strength;
    }
    private void ListenTick()
    {
        var ear=M.Ear;
        for(int i=0;i<3;i++)ear.Adaptation[i]*=.99983;
        if(ear.PendingLook && S.OrientWeight>.6 && S.Watching==null &&
           S.Action is Act.Look or Act.Idle or Act.Preen &&
           (S.Focus==Attention.FoodBox&&ear.Expected==Site.Box || S.Focus==Attention.Latch&&ear.Expected==Site.Gate))
        {
            ear.PendingLook=false;
            ear.Predictions++;
            Log("forecast",ear.Expected==Site.Box?"口哨响后，先望向食盒":"口哨响后，先望向门闩");
        }
        if(ear.Pending>=0&&S.Ticks-ear.Onset>420)ResolveSound(null);
        if(S.Ticks-ear.LastPrediction>240)ear.Expected=null;
    }
}

public sealed partial class Flock
{
    public static Flock Adopt(Species kind,LifeStage age,ulong seed)
    {
        var f=new Flock(kind,age,seed);
        f.First.Childhood();
        f.First.S.Layout=3;f.AutomaticLight();
        return f;
    }
}
