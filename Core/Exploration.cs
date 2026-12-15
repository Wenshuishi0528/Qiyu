using System.Text.Json.Serialization;

namespace Qiyu.Core;

public sealed class ProblemMemory
{
    // Eight possible contacts (two directions on each handle, before/after
    // visible displacement). No mechanism state is stored in this learner.
    public Estimate[] Actions {get;set;}=Enumerable.Range(0,8).Select(_=>new Estimate()).ToArray();
    public double[] Return {get;set;}=new double[8];
    public int Attempts {get;set;}
    public int Partial {get;set;}
    public int Solved {get;set;}
    public int Rewards {get;set;}
    public int Slips {get;set;}
    public int First {get;set;}=-1;
    public int Last {get;set;}=-1;
    public int LastAttempt {get;set;}=-1;
    public Observation? Latest {get;set;}
    public Observation? FirstSolution {get;set;}
    public bool Transfer {get;set;}=true;

    internal static int Key(int which,int dir,bool progressed)=>(progressed?4:0)+2*which+(dir>0?1:0);
    internal void Clear()
    {
        foreach(var a in Actions)a.Age(0);
        Array.Clear(Return);First=Last=LastAttempt=-1;
    }
    internal bool Valid()=>Actions is {Length:8}&&Actions.All(x=>x!=null&&x.Positive>=0&&x.Negative>=0&&
        x.Success>=x.Positive&&x.Blocked>=x.Negative)&&Return is {Length:8}&&Return.All(x=>x is >=0 and <=1)&&
        First is >=-1 and <4&&Last is >=-1 and <8&&LastAttempt is >=-1 and <8&&
        Attempts>=0&&Partial>=Solved&&Solved>=Rewards&&Rewards>=0&&Slips>=0&&Attempts==Slips+Actions.Sum(e=>e.Success+e.Blocked) &&
        Partial==Actions.Take(4).Sum(e=>e.Success)&&Solved==Actions.Skip(4).Sum(e=>e.Success);
}

public sealed partial class Memory
{
    public ProblemMemory Problem {get;set;}=new();
}

public sealed partial class State
{
    public bool Puzzle {get;set;}
    public bool BoltFirst {get;set;}
    public int Control {get;set;}
    public int Displaced {get;set;}
    public int FirstSide {get;set;}
    public int SecondSide {get;set;}
    public double ActiveSlide {get;set;}
    [JsonIgnore] public bool WorkingPuzzle=>Puzzle&&Place==Site.Box;
    [JsonIgnore] public double KnobX=>!WorkingPuzzle?0:Control==0?-.34:.34;
    [JsonIgnore] public string? PuzzleName=>!WorkingPuzzle?null:Action==Act.Push?Control==0?"推钮":"拨闩":Action==Act.Inspect?"探扣":null;
    public double Slider(int handle)
    {
        if(WorkingPuzzle&&Action==Act.Push&&Control==handle)return ActiveSlide;
        if((Displaced&(1<<handle))==0)return 0;
        return (handle==0?FirstSide:SecondSide)*(Displaced==3?Math.Abs(Lid):1);
    }
}

internal static class Exploration
{
    // Input consists only of handle affordances and remembered outcomes.
    // No device order, stops, solved sequence or future payoff.
    internal static (int handle,int direction) Choose(int visible,Memory memory,Stream64 random)
    {
        Span<double> w=stackalloc double[4];double total=0;
        var p=memory.Problem;
        for(int k=0;k<4;k++)
        {
            int handle=k/2;
            if((visible&(1<<handle))!=0){w[k]=0;continue;}
            int dir=k%2==0?-1:1;
            int index=ProblemMemory.Key(handle,dir,visible!=0);
            var info=p.Actions[index];
            double count=info.Positive+info.Negative;
            double prior=handle==0?memory.Right.Probability-memory.Left.Probability:
                memory.Gate.Right.Probability-memory.Gate.Left.Probability;
            double score=5.6*(info.Probability-.5)+1.85*p.Return[index];
            if(p.Transfer)score+=2.15*dir*prior*Math.Exp(-.50*count);
            double novelty=.38/Math.Sqrt(1+count);
            if(index==p.LastAttempt)score-=.67;
            w[k]=.033+Math.Exp(score+novelty);
            total+=w[k];
        }
        double r=total*random.Unit();
        for(int i=0;i<4;i++)if((r-=w[i])<0)return(i/2,i%2==0?-1:1);
        throw new InvalidOperationException("双扣已经打开");
    }
}

public sealed partial class Habitat
{
    internal void ResetPuzzle()
    {
        S.Control=S.Displaced=S.FirstSide=S.SecondSide=0;
        S.ActiveSlide=0;
        M.Problem.First=M.Problem.Last=M.Problem.LastAttempt=-1;
    }
    private void Explore(double phase)
    {
        const double travel=.176;
        var p=M.Problem;
        if(!S.BillContact&&!S.Slipped)
        {
            S.Slipped=S.Motor.Unit()>S.Dexterity-.09*S.Alert-.08*S.Fatigue-.11*(1-S.Maturity)+M.GripCorrection;
            S.BillContact=!S.Slipped;
        }
        int handle=S.Control;
        double command=S.Direction*State.Ease(.34,.68,phase);
        // Only the physical contact layer reads the two hidden constraints.
        int first=S.BoltFirst?1:0;
        int stop=handle==0?S.Stop:S.GateStop;
        bool free=S.BillContact && (S.Displaced==0 ? handle==first : (S.Displaced&(1<<handle))==0);
        S.ActiveSlide=free?Math.Clamp(command,Math.Min(0,stop),Math.Max(0,stop)):0;
        S.BillX=S.Slipped?.028*command:travel*S.ActiveSlide;
        if(phase<.70)return;
        S.Resolved=true;S.BillContact=false;
        bool moved=Math.Abs(S.ActiveSlide)>.99;
        int key=ProblemMemory.Key(handle,S.Direction,S.Displaced!=0);
        var record=p.Actions[key];
        double before=record.Probability;
        M.RecentEfforts++;p.Attempts++;
        S.Curiosity*=.90;
        if(S.Slipped)p.Slips++;
        else
        {
            if(S.Learning)
            {
                for(int i=key&4;i<(key&4)+4;i++)
                {
                    p.Actions[i].Age(.83);p.Return[i]*=.92;
                }
                p.LastAttempt=moved?-1:key;
            }
            record.Record(moved,S.Learning);
            if(moved)
            {
                if(handle==0)S.FirstSide=S.Direction;else S.SecondSide=S.Direction;
                S.Displaced|=1<<handle;
                if(S.Displaced==3)
                {
                    p.Solved++;S.Lid=1;p.Last=key;
                }
                else
                {
                    p.Partial++;p.First=key;M.RecentEfforts=0;
                }
            }
        }
        string item=handle==0?"滑钮":"门闩";
        string outcome=S.Slipped?"滑脱":!moved?"未动":S.Displaced==3?"双扣打开":"松开一扣";
        Log(moved?(S.Displaced==3?"solve":"partial"):S.Slipped?"slip":"blocked",
            (S.Direction<0?"向左":"向右")+"推"+item+"，"+outcome,S.Direction,before,record.Probability);
        p.Latest=S.Events[^1];
        if(S.Displaced==3)p.FirstSolution??=p.Latest;
    }

    private void CreditSolution()
    {
        var p=M.Problem;
        p.Rewards++;
        if(S.Learning&&p.First>=0&&p.Last>=0)
        {
            p.Return[p.Last]+=.43*(1-p.Return[p.Last]);
            p.Return[p.First]+=.33*(1-p.Return[p.First]);
        }
        S.Digestion.Crop+=.05;
        S.Hunger=Math.Max(0,S.Hunger-.037);M.LastMeal=S.Time;
        Log("reward","从双扣盒里取到谷粒");
    }
    private static bool ValidProblem(State s)
    {
        if(s.Memory.Problem?.Valid()!=true||s.Control is <0 or >1||s.Displaced is <0 or >3||
            s.FirstSide is <-1 or >1||s.SecondSide is <-1 or >1||Math.Abs(s.ActiveSlide)>1)return false;
        if(!s.WorkingPuzzle)return s.Displaced==0;
        if(((s.Displaced&1)!=0)!=(s.FirstSide!=0)||((s.Displaced&2)!=0)!=(s.SecondSide!=0))return false;
        if(s.Lid!=0 && s.Displaced!=3 || s.Action==Act.Reward && s.Displaced!=3 ||
            s.Action==Act.Push && s.Displaced==3 && (!s.Resolved || s.Lid!=1))return false;
        if(s.Displaced==3 && s.Action is not (Act.Push or Act.Reward or Act.Look))return false;
        if(s.Action==Act.Push&&!s.Resolved&&(s.Displaced&(1<<s.Control))!=0)return false;
        return true;
    }
}

public sealed partial class Flock
{
    public bool ConfigurePuzzle(bool enabled,bool boltFirst)
    {
        if(Reserved(First.S,Site.Box)||Second!=null&&Reserved(Second.S,Site.Box))return false;
        void Fit(Habitat bird)
        {
            if(bird.S.Puzzle!=enabled)bird.S.Curiosity+=.38*(1-bird.S.Curiosity);
            bird.ResetPuzzle();bird.S.Puzzle=enabled;bird.S.BoltFirst=boltFirst;
            bird.Log("apparatus",enabled?"装上双扣食盒":"换回滑盖食盒");
        }
        Fit(First);if(Second!=null)Fit(Second);
        return true;
    }
}
