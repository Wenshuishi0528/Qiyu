using System.Numerics;
using System.Text.Json.Serialization;
namespace Qiyu.Core;

// Domestic layouts share the same metric map. Only the front opening changes.
public readonly partial record struct Space
{
    public bool Domestic=>Layout>=3;
    public const float HalfWidth=7.6f,HalfDepth=4.3f,Top=10.5f;
    public const int Count=11;
    public static bool Outer(Site p)=>p>=Site.Sill;
    public bool Accessible(Site p)=>Layout switch
    {
        3=>p<Site.Gate,
        4=>p!=Site.Outside,
        _=>p<=Site.Outside
    };
    public bool Connected(Site from,Site to)=>Accessible(from)&&Accessible(to)&&
        (!Domestic || Outer(from)==Outer(to) || from==Site.Gate || to==Site.Gate);
    private Vector3 DomesticAt(Site p,double offset)
    {
        float dx=(float)(offset+.73*Seat);
        if(Kind==Species.PeachFaced && p is Site.PerchA or Site.PerchB)
        {
            var dir=p==Site.PerchA?1:-1;
            return new Vector3(-2.78f,5.79f,-1.3f)+Vector3.Transform(new Vector3(dx,.8f*dir,.7f*dir),
                Quaternion.CreateFromAxisAngle(Vector3.UnitY,Turn));
        }
        return p switch
        {
            Site.PerchA=>new(-3.33f+dx,6.48f,-1.03f),
            Site.PerchB=>new(3.47f+dx,5.45f,-1.28f),
            Site.Box=>new(0,1.09f,.72f),
            Site.FoodLeft=>new(-2.03f,1.09f,.72f),
            Site.FoodRight=>new(2.03f,1.09f,.72f),
            Site.Water=>new(4.79f,1.09f,.72f),
            Site.Gate=>new(0,3.20f,HalfDepth),
            Site.Sill=>new(23.2f,5.4f,-4.9f),
            Site.Tree=>new(19.8f,8.05f,13.8f),
            Site.Desk=>new(-3.6f,2.35f,17.3f),
            _=>Vector3.Zero
        };
    }
    // The final approach to the door is perpendicular to the front wall.
    public Vector3 Air(Site from,Site to,Vector3 start,Vector3 end,float progress)
    {
        bool reverse=from>to;
        var (a,b,p,q,t)=reverse?(to,from,end,start,1-progress):(from,to,start,end,progress);
        float u=t*t*(3-2*t);
        var foot=Vector3.Lerp(p,q,u);
        float loft=MathF.Sin(t*MathF.PI);
        if(b>=Site.Sill)
        {
            if(a==Site.Gate || (a,b)==(Site.Sill,Site.Desk))
            {
                var c1=a==Site.Sill?new Vector3(22,7,10):
                    new Vector3(0,4,b==Site.Sill?16.7f:10.2f);
                var c2=a==Site.Sill?new Vector3(7,6,17):b==Site.Sill?new Vector3(20,6,13.9f):
                    new Vector3(q.X*.68f,q.Y,q.Z);
                float v=1-u;
                foot=p*(v*v*v)+3*c1*(v*v*u)+3*c2*(v*u*u)+q*(u*u*u);
            }
            foot.Y+=loft*(2.75f+.28f*Math.Abs(p.Y-q.Y));
            // This crossing shares its horizontal position with the sill-to-desk route.
            if(a==Site.Gate && b==Site.Tree)foot.Y+=2.6f*loft*loft;
        }
        else
        {
            foot.Y+=loft*(.63f+.35f*Math.Abs(p.Y-q.Y)+.061f*(q-p).Length());
            if(b!=Site.Gate)foot.Z+=loft*.35f;
            if(Kind==Species.PeachFaced&&a==Site.PerchB)
                foot+=Vector3.Transform(new Vector3(0,.85f,-1.13f),Quaternion.CreateFromAxisAngle(Vector3.UnitY,Turn))*loft*(1.45f-.85f*t);
        }
        if(b<Site.Sill)foot.Y=Math.Min(Top-2.35f,foot.Y);
        return foot;
    }
    private double TravelLength(Site from,Site to)
    {
        var a=At(from,Offset);var b=At(to);var last=a;double d=0;
        for(int i=1;i<=16;i++)
        {
            var x=Air(from,to,a,b,i/16f);
            d+=(x-last).Length();
            last=x;
        }
        return d;
    }
}

public sealed partial class State
{
    public double VisitAlarm {get;set;}
    [JsonIgnore] public bool Recall {get;set;}
    [JsonIgnore] public bool Inside=>Place<Site.Gate&&Destination<Site.Gate;
}

public sealed partial class Memory
{
    public int[] HomePaths {get;set;}=new int[Space.Count*Space.Count];
    public int Outings {get;set;}
    // Learned per bird. This is the outcome of previous visits, never a property of the furniture.
    public double[] Comfort {get;set;}=[.5,.5,.5];
    internal double Appeal(Site p)=>Math.Exp(1.42*(Comfort[(int)p-(int)Site.Sill]-.5));
    public double DoorTime {get;set;}=-400;
    internal ref int Path(Site from,Site to,bool domestic)
    {
        if(domestic)return ref HomePaths[(int)from*Space.Count+(int)to];
        return ref Paths[8*(int)from+(int)to];
    }
    public int Arrivals(Site target)
    {
        int n=0;
        for(int i=0;i<Space.Count;i++)n+=Path((Site)i,target,true);
        return n;
    }
}

public sealed partial class Habitat
{
    private static bool ValidSpace(State s)=>s.Space.Connected(s.Place,s.Destination) &&
        s.VisitAlarm is >=0 and <=1 && s.Memory.Comfort is {Length:3} && s.Memory.Comfort.All(v=>v is >=0 and <=1) &&
        s.Memory.HomePaths?.Length==Space.Count*Space.Count && s.Memory.Outings>=0 &&
        (!s.Space.Domestic || s.GateLid==0 && !(s.Place==Site.Gate && s.Action is Act.Push or Act.Inspect));
    internal void RememberVisit()
    {
        double duration=Math.Max(0,(S.Ticks-S.LastLanding)/60d);
        if(S.Learning && duration>=1.5 && !S.Recall && !S.Night)
        {
            // Calm stays provide gradual evidence. A salient disturbance weighs more than a brief pause.
            double quiet=1-Math.Exp(-duration/52);
            double experience=(.48+.48*quiet)*(1-S.VisitAlarm);
            ref double value=ref M.Comfort[(int)S.Place-(int)Site.Sill];
            value+=Math.Max(.26*quiet,.52*S.VisitAlarm)*(experience-value);
        }
        S.VisitAlarm=0;
    }
    internal void SwitchDoor(int layout)
    {
        S.Layout=layout;S.Recall=false;S.GateSignal=0;
        Log("door",layout==4?"笼门打开了":"笼门合上了");
    }
    internal void ComeHome(bool yes)
    {
        S.Recall=yes;
        if(yes && S.Layout==4 && !S.Inside) Recheck(1.8);
    }
}
public sealed partial class Flock
{
    public bool Inside=>First.S.Inside && Second?.S.Inside!=false;
    public int PendingLayout {get;private set;}=-1;
    public void RequestLayout(int layout)
    {
        if(layout is <-1 or >4)throw new ArgumentOutOfRangeException(nameof(layout));
        PendingLayout=layout==Layout?-1:layout;
        First.ComeHome(PendingLayout>=0);Second?.ComeHome(PendingLayout>=0);
    }
    private void RestoreLayoutRequest(int? request)
    {
        PendingLayout=request??-1;
        First.S.Recall=PendingLayout>=0;
        if(Second!=null)Second.S.Recall=First.S.Recall;
    }
}
internal static partial class Policy
{
    private static Intention Outing(in Sense p,Memory m,Stream64 choice)
    {
        var options=new Pool(p,m,stackalloc Candidate[12]);
        bool door=p.Here==Site.Gate;
        bool returning=p.From>=Site.Sill;
        // Sustained heat and thirst can bring an outing to a close before the next long bout.
        bool cooling=p.Body.Active&&p.Settled>45&&p.Body.Load>.55&&p.Thirst>.47;
        bool due=cooling||p.Recall || p.Night || p.Hunger>.62 || p.Thirst>.65 || p.Fatigue>.76;
        if(door && (due||returning))
            return new(Act.Fly,choice.Unit()<.5+.26*p.PerchBias?Site.PerchA:Site.PerchB);
        if(!door && due)return new(Act.Fly,Site.Gate);
        if(p.Last==Act.Fly)return new(Act.Look,p.Here);
        double interest=(.32+.68*p.Boldness)*(1-.65*p.Alert);
        if(door)
        {
            options.Stay(Act.Look,.33);
            options.Fly(Site.PerchA,.21+.52*p.Alert);
            options.Fly(Site.PerchB,.21+.52*p.Alert);
            interest*=4+6*p.GateSignal;
        }
        else
        {
            // Settle in one spot. A new location becomes interesting gradually.
            options.Stay(Act.Look,.65+4*p.Sound);
            options.Stay(Act.Idle,3.72*m.Appeal(p.Here));
            options.Stay(Act.Preen,.37+1.74*p.FeatherNeed);
            options.Stay(Act.Rest,.12+2.7*p.Fatigue*p.Fatigue);
            if(p.Time-m.LastCall>12)options.Stay(Act.Call,ContactDrive(p,m)+2.2*p.Sound);
            double settled=Math.Clamp(p.Settled/65,.04,1);
            options.Fly(Site.Gate,.3+settled*(.75+2.8*Math.Max(p.Thirst,p.Hunger))+3*p.Offer);
            interest*=settled*1.26;
        }
        options.Fly(Site.Sill,interest*(1.1+.46*p.PerchBias)*m.Appeal(Site.Sill));
        options.Fly(Site.Tree,interest*(1.36-.36*p.PerchBias)*m.Appeal(Site.Tree));
        options.Fly(Site.Desk,interest*(.65+.6*p.Interest)*m.Appeal(Site.Desk));
        return options.Draw(choice);
    }
}
