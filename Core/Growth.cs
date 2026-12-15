namespace Qiyu.Core;

/// <summary>Historical counts for the three original contours. See SongBook for the learned gestures.</summary>
public sealed class VoiceMemory
{
    public int[] Exposures { get; set; } = new int[3];
    public int[] FromPeer { get; set; } = new int[3];
    public int[] Practice { get; set; } = new int[3];
    public double[] Strength { get; set; } = new double[3];
    public double[] Coordination { get; set; } = new double[3];
    public double[] LastHeard { get; set; } = [-600,-600,-600];

    internal bool Valid() => Exposures?.Length==3 && FromPeer?.Length==3 && Practice?.Length==3 &&
        Strength?.Length==3 && Coordination?.Length==3 && LastHeard?.Length==3 &&
        Exposures.All(x=>x>=0) && Practice.All(x=>x>=0) && FromPeer.All(x=>x>=0) &&
        Strength.All(x=>x is >=0 and <=1) && Coordination.All(x=>x is >=0 and <=1) &&
        Enumerable.Range(0,3).All(i=>FromPeer[i]<=Exposures[i]&&(Exposures[i]>0||Strength[i]==0));
}

public sealed partial class Habitat
{
    internal void SetProfile(Species species, LifeStage stage)
    {
        if (!Enum.IsDefined(species) || !Enum.IsDefined(stage)) throw new ArgumentOutOfRangeException();
        S.Species = species;
        S.Stage = stage;
        S.GrowthTicks = 0;
    }

    private void Grow(bool resting)
    {
        if (S.Stage != LifeStage.Juvenile) return;
        if (++S.GrowthTicks >= State.JuvenileDuration)
        {
            S.Stage = LifeStage.Adult;
            Log("adult", "进入成年阶段，保留此前经历");
            return;
        }
        double need = (1 - S.Maturity)*(S.Night?.095:1);
        S.Hunger = Math.Min(1, S.Hunger + need * (resting ? .0000003 : .0000020));
        S.Fatigue = Math.Min(1, S.Fatigue + need * (S.Action==Act.Fly ? .000056 : resting ? 0 : .0000025));
    }

    private void SetLocomotion()
    {
        S.Climbing=false;
        S.Mode=Passage.Flight;
        if(S.Action==Act.Fly)
        {
            var route=S.Space.Between(S.Place,S.Destination);
            S.Mode=route.Mode;
            S.LastDeparture=S.Ticks;
            double seconds=S.Mode switch
            {
                Passage.Walk=>.38+route.Distance*(S.Species==Species.PeachFaced?1.26:1.04),
                Passage.Ladder=>2.98,
                Passage.Hop=>.43+.06*route.Distance,
                _ when S.Space.Domestic && (S.Place>=Site.Sill || S.Destination>=Site.Sill)=>.54+.038*route.Distance,
                _=>Math.Clamp(.43+.102*route.Distance,.66,1.35)
            };
            S.Length=(int)Math.Round(seconds*60*S.Timing.Range(.93,1.08));
        }
        if (S.Mode==Passage.Ladder)
        {
            S.Climbing=true;
            
            Log("climb","沿连接杆攀向另一处栖位");
        }
        else if (S.Species==Species.PeachFaced)
        {
            double scale = S.Action switch
            {
                Act.Call=>.79, Act.Step=>.93, Act.Inspect=>.88,
                Act.Peck=>.91, Act.Preen=>.94, _=>1
            };
            S.Length=(int)Math.Round(S.Length * scale);
        }
    }

    private void HearMotif(int motif, double fidelity, bool peer)
    {
        if (!S.SongLearning || S.Night || S.Action==Act.Rest) return;
        var v=M.Voice;
        v.Exposures[motif]++;
        if (peer) v.FromPeer[motif]++;
        if (!S.Learning) return;
        double spacing = 1 - Math.Exp(-(S.Time - v.LastHeard[motif])/9);
        double quality = S.Action is Act.Fly or Act.Push ? .42 : 1;
        double gain = (.26 + .06*(1-S.Maturity)) * spacing * quality * fidelity;
        v.Strength[motif] += (1 - v.Strength[motif]) * gain;
        v.LastHeard[motif]=S.Time;
    }

    internal bool AtHome => S.Digestion.Posture==0 && S.Meeting==Encounter.None && S.Place is Site.PerchA or Site.PerchB &&
        S.Action is Act.Idle or Act.Look or Act.Rest or Act.Preen or Act.Call;

    internal void ChangeLayout(int layout, Site food)
    {
        S.Layout=layout;
        M.Paths=new int[64];S.PreviousSite=null;
        S.LookAt=null;S.Recall=false;
        S.Food=food;
        M.FoodKnown=false;
        M.LastSeenFood=-1;
        M.PerchA=S.Place==Site.PerchA ? 1 : 0;
        M.PerchB=S.Place==Site.PerchB ? 1 : 0;
        M.LastVisit=M.Gate.LastVisit=-100;
        S.OfferSignal=S.GateSignal=M.Social.BoxInterest=M.Social.GateInterest=0;
        S.Watching=S.PeerPerch=null;
        S.WatchTicks=S.MotionTicks=0;
        Log("layout","布置有变，食盘位置待重新确认");
    }

    internal void ChangeToy(int toy)
    {
        S.ToyStops[S.Toy]=S.Stop;
        int pass=S.ToyStops[toy];
        S.Toy=toy;
        Identify((Surface)toy);
        if(pass!=0)S.Stop=pass;
        S.ToyStops[toy]=S.Stop;
        if (!S.Night && S.Action is Act.Look or Act.Idle) S.Curiosity += .32*(1-S.Curiosity);
        Log("toy","换上"+new[]{"黄铜滑钮","藤编扣","三色珠"}[toy]);
    }
}

public sealed partial class Flock
{
    public Flock(Species species, LifeStage stage=LifeStage.Adult, ulong seed=37) : this(new Habitat(seed))
        => First.SetProfile(species,stage);
    public int Layout => First.S.Layout;
    public int Toy => First.S.Toy;
    public bool SongLearning
    {
        get => First.S.SongLearning;
        set
        {
            First.S.SongLearning=value;
            if (Second != null) Second.S.SongLearning=value;
        }
    }

    public bool Rehouse(int layout)
    {
        if (layout is <0 or >4 || layout==Layout)return false;
        if(Layout>=3 && layout>=3)
        {
            if(layout==3 && !Inside)return false;
            First.SwitchDoor(layout);Second?.SwitchDoor(layout);RefreshClimate();
            PendingLayout=-1;
            return true;
        }
        if(!First.AtHome || Second?.AtHome==false) return false;
        Site food=layout>=3 || Layout>=3 ? First.S.Food : First.S.Food==Site.FoodLeft ? Site.FoodRight : Site.FoodLeft;
        First.ChangeLayout(layout,food);
        Second?.ChangeLayout(layout,food);
        RefreshClimate();
        PendingLayout=-1;
        return true;
    }

    public bool SetToy(int toy)
    {
        if (toy is <0 or >2 || Toy==toy || Reserved(First.S,Site.Box) ||
            Second!=null && Reserved(Second.S,Site.Box)) return false;
        First.ChangeToy(toy);
        if (Second!=null)
        {
            Second.ChangeToy(toy);
            Second.S.Stop=First.S.Stop;
            First.S.ToyStops.CopyTo(Second.S.ToyStops,0);
        }
        return true;
    }
}
