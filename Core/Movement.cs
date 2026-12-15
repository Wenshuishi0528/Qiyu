using System.Numerics;
using System.Text.Json.Serialization;

namespace Qiyu.Core;

public enum Passage { Flight, Walk, Hop, Ladder }
public enum Attention { Surroundings, Whistle, Knock, FoodBox, Latch, Companion }

public readonly record struct Route(Passage Mode, double Distance, double Cost);

/// Geometry in decimetres. Only visible features are available here.
public readonly partial record struct Space(int Layout, Species Kind, bool Bridge, double Offset = 0, int Seat = 0)
{
    public const float Turn = -.90f;
    private static readonly Vector3[] Sites =
    [
        new(-.72f,1.58f,0), new(1.82f,2.15f,-2.36f), new(0,.19f,1.55f),
        new(-2.03f,.19f,1.55f), new(2.03f,.19f,1.55f), new(3.71f,.24f,-.36f),
        new(-4.06f,.25f,.52f),new(-4.13f,1.30f,3.81f)
    ];
    public Vector3 At(Site site, double offset = 0)
    {
        if(Domestic)return DomesticAt(site,offset);
        if(site>=Site.Sill)return Vector3.Zero;
        if (site is not (Site.PerchA or Site.PerchB)) return Sites[(int)site];
        bool a = site == Site.PerchA, peach = Kind == Species.PeachFaced;
        Vector3 shift = Layout switch
        {
            1 => a || peach ? new(.96f,.29f,.12f) : new(-2.02f,-.55f,-.15f),
            2 => a || peach ? new(.40f,.12f,-.55f) : new(-2.64f,.38f,-.73f),
            _ => Vector3.Zero
        };
        var dx = (float)(offset + .73 * Seat);
        if (!peach) return Sites[(int)site] + shift + Vector3.UnitX * dx;
        var local = new Vector3(dx, a ? .8f : -.8f, a ? .7f : -.7f);
        return new Vector3(-.75f,2.05f,-.70f) + shift + Vector3.Transform(local,Quaternion.CreateFromAxisAngle(Vector3.UnitY,Turn));
    }
    public Route Between(Site from, Site to)
    {
        var delta = At(to)-At(from,Offset);
        double d = delta.Length();
        var (a,b) = from < to ? (from,to) : (to,from);
        if (a == Site.Box && b is Site.FoodLeft or Site.FoodRight ||
            Bridge && ((a,b)==(Site.FoodRight,Site.Water) || !Domestic && (a,b)==(Site.FoodLeft,Site.Gate)))
            return new(Passage.Walk,d,.22+.07*d);
        if (a == Site.PerchA && b == Site.PerchB && Kind == Species.PeachFaced)
            return new(Passage.Ladder,d,.51+.07*d);
        bool shortJump = d < (Kind==Species.PeachFaced ? 2.05 : 2.72) &&
            delta.Y < .86 && delta.Y > -1.72 && a!=Site.Outside && b!=Site.Outside &&
            !(Kind==Species.PeachFaced && a==Site.PerchB);
        if(shortJump)return new(Passage.Hop,d,.37+.13*d);
        if(Domestic && b>=Site.Sill)
        {
            if(a==Site.Gate || (a,b)==(Site.Sill,Site.Desk))d=TravelLength(from,to);
            return new(Passage.Flight,d,.6+.041*d+.08*Math.Max(0,delta.Y));
        }
        return new(Passage.Flight,d,.68+.18*d+.17*Math.Max(0,delta.Y));
    }
}

public sealed partial class State
{
    public Passage Mode { get; set; }
    public int Seat { get; set; }
    public int? TransitSeat { get; set; }
    public bool PausedPreen { get; set; }
    public bool BreakOff { get; set; }
    public bool Bridge { get; set; }
    [JsonIgnore] public Space Space => new(Layout, Species, Bridge, StepX, Seat);
    public Attention Focus { get; set; }
    public long Oriented { get; set; } = -600;
    public long FocusUntil { get; set; } = -600;
    [JsonIgnore] public double OrientWeight => Ease(0,15,Ticks-Oriented)*(1-Ease(0,22,22+Ticks-FocusUntil));
    public Site? LookAt { get; set; }
    public int Zone { get; set; }
    public long GroomTicks { get; set; }
    public int PassTicks { get; set; } = 115;
    public double[] Plumage { get; set; } = [.62,.57,.68,.47];
    public long LastLanding { get; set; } = -6000;
    public Site? PreviousSite { get; set; }
    public long LastDeparture { get; set; } = -6000;
    [JsonIgnore] public bool GroundTravel => Action==Act.Fly && Mode==Passage.Walk;
    [JsonIgnore] public string? MotionName => Action!=Act.Fly ? null : Climbing ? "攀行" :
        Mode==Passage.Walk ? "迈步" : Mode==Passage.Hop ? "短跃" : "飞行";
    [JsonIgnore] public double GroomWeight => Action!=Act.Preen ? 0 :
        Ease(0,27,Ticks-Started)*Ease(0,31,Length-(Ticks-Started))*(1-OrientWeight)*
        (.76+.24*Ease(0,13,GroomTicks%PassTicks)*Ease(0,14,PassTicks-GroomTicks%PassTicks));
}

public sealed partial class Memory
{
    public int[] TravelCounts { get; set; } = new int[4];
    public int[] Paths { get; set; } = new int[64];
    public int[] Groomed { get; set; } = new int[4];
    public int Resumptions { get; set; }
}

public sealed partial class Habitat
{
    private void Orient(Attention source,double intensity)
    {
        if (S.Action is not (Act.Idle or Act.Look or Act.Preen or Act.Rest) || intensity<.10) return;
        double latency = S.Sensory.Range(.11,.35)+.22*S.Fatigue+(S.Action==Act.Rest?.34:0);
        double hold = S.Sensory.Range(.7,1.9)*(.6+intensity);
        S.Focus=source;
        S.Oriented=S.Ticks+(long)(latency*60);
        S.FocusUntil=S.Oriented+(long)(hold*60);
        if (S.Action==Act.Preen)
        {
            if(S.BreakOff || S.Sensory.Unit()>.14*intensity || S.Elapsed<.5)return;
            S.BreakOff=true;
        }
        if (S.Action==Act.Rest && S.Sensory.Unit()>.36*intensity) return;
        if (S.Action==Act.Look && S.Lid!=0) return;
        Recheck(latency+hold*S.Sensory.Range(.46,1));
    }

    private void Maintain()
    {
        for(int i=0;i<4;i++)
            S.Plumage[i]+=(1-S.Plumage[i])*(S.Action==Act.Fly?.00017:.000015);
        if (S.Action!=Act.Preen) return;
        if (!S.BreakOff && S.Ticks>S.Oriented && S.Ticks<=S.FocusUntil && S.Ticks-S.Started+32<S.Length)
        {
            S.Length++;
            if(S.GroomTicks>0)S.PausedPreen=true;
            return;
        }
        if(S.GroomWeight<.64) return;
        if(S.PausedPreen){M.Resumptions++;S.PausedPreen=false;}
        S.GroomTicks++;
        S.Plumage[S.Zone]*=.9978;
        if(S.GroomTicks%S.PassTicks==0) M.Groomed[S.Zone]++;
    }

    private void PrepareBout()
    {
        S.BreakOff=S.PausedPreen=false;
        if(S.Action==Act.Preen)
        {
            double best=-1;
            for(int j=0;j<4;j++)
            {
                double rank=S.Plumage[j]*S.Timing.Range(.61,1.23);
                if(rank>best){best=rank; S.Zone=j;}
            }
            S.PassTicks=(int)S.Timing.Range(73,146);
            S.GroomTicks=0;
            S.Length=(int)(S.Length*(.52+.74*S.Plumage[S.Zone]));
        }
        if(S.Action==Act.Look)
        {
            S.LookAt=S.Place is Site.Box or Site.Gate ? S.Place :
                S.OfferSignal>.26 ? Site.Box : S.GateSignal>.26 ? Site.Gate :
                S.PeerPerch!=null && S.PeerPerch!=S.Place ? S.PeerPerch :
                S.Thirst>.48 ? Site.Water : M.FoodKnown && S.Hunger>.42 ? M.KnownFood :
                S.Timing.Unit()<.51 ? S.PreviousSite : null;
            if(S.LastLanding==S.Ticks) S.Length=(int)S.Timing.Range(65,195);
        }
    }
    private static bool ValidMovement(State s) => Enum.IsDefined(s.Mode) && Enum.IsDefined(s.Focus) &&
        s.TransitSeat is null or -1 or 0 or 1 && s.Seat is >=-1 and <=1 && s.Zone is >=0 and <4 && s.PassTicks is >=30 and <=300 &&
        s.Plumage is {Length:4} && s.Plumage.All(x=>x is >=0 and <=1) &&
        ValidSpace(s) && s.Memory.TravelCounts is {Length:4} && s.Memory.Paths is {Length:64} && s.Memory.Groomed is {Length:4} &&
        (s.LookAt==null || Enum.IsDefined(s.LookAt.Value)) && (s.PreviousSite==null||Enum.IsDefined(s.PreviousSite.Value)) &&
        (s.Mode!=Passage.Walk || s.Action==Act.Fly && s.Space.Between(s.Place,s.Destination).Mode==Passage.Walk);
}

public sealed partial class Flock
{
    public bool SetBridge(bool on)
    {
        if(First.S.GroundTravel || Second?.S.GroundTravel==true)return false;
        First.S.Bridge=on;
        if(Second!=null)Second.S.Bridge=on;
        return true;
    }
}
