using System.Text.Json;

namespace Qiyu.Core;

/// <summary>One world clock, up to two independent minds. Advance only this owner while paired.</summary>
public sealed partial class Flock
{
    public Habitat First { get; private set; }
    public Habitat? Stored { get; private set; }
    public Habitat? Second => _active ? Stored : null;
    private bool _active, _secondPriority;
    public Exposure View { get; set; } = Exposure.Full;
    public double Lid => First.S.Lid != 0 ? First.S.Lid : Second?.S.Lid ?? 0;
    public double GateLid => First.S.GateLid != 0 ? First.S.GateLid : Second?.S.GateLid ?? 0;
    public bool GateOpen => Math.Abs(GateLid) >= .99;

    public Flock(Habitat? primary = null)
    {
        First = primary ?? new();
        First.S.GateEnabled = true;
        _secondPriority = (First.S.Seed & 1) == 0;
        // A restored bird may have a different sunset from the default seasonal sky.
        // Wire sensory inputs here, without changing the action or the saved light mode.
        Climate.UpdateLight(First.S.Hour,First.S.AutoLight,First.S.Night);
        RefreshAir();
    }

    public bool Join(ulong seed = 73, LifeStage stage = LifeStage.Adult,bool upbringing=false)
    {
        if (_active || First.S.Digestion.Posture>0) return false;
        var a = First.S;
        if (Stored == null)
        {
            Stored = new(seed == a.Seed ? seed ^ 0xDC4BC1FUL : seed, a.Learning, a.Stop);
            Stored.SetProfile(a.Species,stage);
            if(upbringing)Stored.Childhood();
            if(a.Food!=Site.FoodLeft){Stored.S.Memory.FoodKnown=false;Stored.S.Memory.LastSeenFood=-1;}
        }
        var b = Stored.S;
        if (b.Layout!=a.Layout) Stored.ChangeLayout(a.Layout,a.Food);
        First.Recognize(b.Seed);Stored.Recognize(a.Seed);
        b.Toy = a.Toy;b.Puzzle=a.Puzzle;b.BoltFirst=a.BoltFirst;Stored.ResetPuzzle();
        b.AutoLight=a.AutoLight;b.ClockTicks=a.ClockTicks;b.Night=a.Night;
        a.GrainBed.CopyTo(b.GrainBed,0);
        Stored.Identify(a.Cover);
        b.Bridge=a.Bridge;b.Floor=a.Floor;b.Recall=a.Recall;
        if(a.Action==Act.Fly)a.TransitSeat??=a.Seat;
        a.Seat=-1;b.Seat=1;
        a.CanHearSince=a.Ticks+(a.Action==Act.Call?1:0);b.CanHearSince=b.Ticks;
        a.ToyStops.CopyTo(b.ToyStops,0);
        b.SongLearning = a.SongLearning;
        b.Food = a.Food;
        b.Stop = a.Stop;
        b.GateStop = a.GateStop;
        b.GateEnabled = true;
        b.Night = a.Night;
        Stored.Relocate(Site.PerchB);
        _active = true;
        RefreshAir();
        First.Log("join", "同伴来到另一处栖位");
        Stored.Log("join", "来到共享鸟舍");
        return true;
    }

    public bool Leave()
    {
        if (First.S.Digestion.Posture>0 || Second?.S.Digestion.Posture>0 || Second?.S.Displaced>0 || First.S.Meeting!=Encounter.None || Second is not Habitat bird || bird.S.Action is Act.Push or Act.Fly or Act.Peck or Act.Drink or Act.Reward ||
            bird.S.Place >= Site.Outside || bird.S.Space.Domestic && bird.S.Place==Site.Gate || bird.S.GateLid != 0 || bird.S.Lid != 0) return false;
        _active = false;
        if(First.S.Action==Act.Fly)First.S.TransitSeat??=First.S.Seat;
        First.S.Seat=bird.S.Seat=0;
        bird.S.Floor=new();
        First.S.ReplyUntil=bird.S.ReplyUntil=-1;
        First.S.SharedTicks=bird.S.SharedTicks=0;
        First.Observe(default, Exposure.None);
        bird.Observe(default, Exposure.None);
        RefreshAir();
        First.Log("leave-peer", "同伴暂时离开");
        bird.Log("leave-peer", "暂时离开共享鸟舍");
        return true;
    }

    public void Advance(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
        if (Second is not Habitat other)
        {
            First.S.PeerDistance=double.PositiveInfinity;
            if(Layout<3)First.Advance(seconds);
            else
            {
                long count=First.S.ElapsedTicks(seconds);
                for(long i=0;i<count;i++){BeforeStep();if(First.Propose() is Intention next)First.Begin(next);}
            }
            return;
        }
        long ticks=First.S.ElapsedTicks(seconds);
        other.S.Remainder=First.S.Remainder;
        for (long i=0; i<ticks; ++i)
        {
            BeforeStep();
            // Determine both proposals before either acquires a new landing place.
            var a = First.Propose();
            int grains=other.S.Memory.Grains;
            var b = other.Propose();
            if(grains!=other.S.Memory.Grains) other.S.GrainBed.CopyTo(First.S.GrainBed,0);
            else First.S.GrainBed.CopyTo(other.S.GrainBed,0);
            bool waitA = a is {Act:Act.Fly} && Reserved(other.S, a.Value.Site);
            bool waitB = b is {Act:Act.Fly} && Reserved(First.S, b.Value.Site);
            if (!waitA && !waitB && a is {Act:Act.Fly} && b is {Act:Act.Fly} &&
                SamePlatform(a.Value.Site, b.Value.Site))
            {
                waitA = _secondPriority;
                waitB = !_secondPriority;
                _secondPriority = !_secondPriority;
            }
            if (a is {Act:Act.Call}||b is {Act:Act.Call})
                First.S.PeerDistance=other.S.PeerDistance=View is Exposure.Full or Exposure.Presence ?
                    System.Numerics.Vector3.Distance(First.S.EarPosition,other.S.EarPosition)*.1 : double.PositiveInfinity;
            if (waitA) First.YieldPlace();
            else if (a is Intention myself) First.Begin(myself);
            if (waitB) other.YieldPlace();
            else if (b is Intention peer) other.Begin(peer);
            PublicCue cueA = PublicCue.Read(First.S), cueB = PublicCue.Read(other.S);
            First.Observe(cueB, View);
            other.Observe(cueA, View);
            PassVoice(First.S,other,View);
            PassVoice(other.S,First,View);
            Coordinate(other);
        }
    }

    // A door and its outside perch form a single lane. A flying bird holds both endpoints.
    private static bool SamePlatform(Site x, Site y) =>
        x is not (Site.PerchA or Site.PerchB) &&
        (x == y || x is Site.Gate or Site.Outside && y is Site.Gate or Site.Outside);
    internal static bool Reserved(State s, Site p) => SamePlatform(s.Place,p) || SamePlatform(s.Destination,p);
    private static bool AtBowl(State s) => s.Place is Site.FoodLeft or Site.FoodRight ||
                                         s.Destination is Site.FoodLeft or Site.FoodRight;
    public bool MoveFood()
    {
        if (AtBowl(First.S) || Second != null && AtBowl(Second.S)) return false;
        First.MoveFood();
        Second?.MoveFood();
        return true;
    }

    public bool Reverse()
    {
        if (First.S.Displaced!=0||Second?.S.Displaced>0||Lid != 0 || First.S.Action is Act.Push or Act.Reward ||
            Second?.S.Action is Act.Push or Act.Reward) return false;
        First.Reverse();
        Second?.Reverse();
        return true;
    }

    public bool ReverseGate()
    {
        if (First.S.Puzzle && (Reserved(First.S,Site.Box)||Second!=null&&Reserved(Second.S,Site.Box)))return false;
        if (GateLid != 0 || First.S.Action == Act.Push && First.S.Place == Site.Gate ||
            Second?.S.Action == Act.Push && Second.S.Place == Site.Gate) return false;
        static void Flip(Habitat bird)
        {
            bird.S.GateStop *= -1;
            bird.Log("gate-reverse", "更换门闩内侧的限位");
        }
        Flip(First);
        if (Second != null) Flip(Second);
        return true;
    }

    public void Whistle() => Whistle(0);
    public void Whistle(int motif) { First.Whistle(motif); Second?.Whistle(motif); }
    public void Tap() { First.Tap(); Second?.Tap(); }
    public void SetNight(bool night) { First.LightMode(false,night); Second?.LightMode(false,night);RefreshClimate(); }
    public void Offer() { First.Offer(); Second?.Offer(); }
    public void OfferGate() { First.OfferGate(); Second?.OfferGate(); }

    private sealed record Checkpoint(int FlockVersion, State First, State? Stored,
        bool Active, bool SecondPriority, Exposure View,int? PendingLayout=null,RoomClimate? Climate=null);
    public string Save() => JsonSerializer.Serialize(new Checkpoint(3, First.S, Stored?.S,
        _active, _secondPriority, View,PendingLayout<0?null:PendingLayout,Climate));

    public static Flock Load(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("FlockVersion", out _)) return new(Habitat.Load(json));
        var cp = doc.RootElement.Deserialize<Checkpoint>() ?? throw new InvalidDataException("缺少鸟舍存档");
        if (cp.PendingLayout is <0 or >4 || cp.FlockVersion is not (2 or 3) || cp.FlockVersion==3 && cp.Climate?.Valid()!=true || !Enum.IsDefined(cp.View) || cp.Active && cp.Stored == null)
            throw new InvalidDataException("鸟舍存档版本或同伴状态无效");
        var loaded = new Flock(Habitat.FromState(cp.First))
        {
            Stored = cp.Stored == null ? null : Habitat.FromState(cp.Stored),
            _active = cp.Active, _secondPriority = cp.SecondPriority, View = cp.View
        };
        if(cp.FlockVersion==3)loaded.Climate=cp.Climate!;
        else loaded.RefreshClimate();
        loaded.RefreshAir();
        if(cp.PendingLayout==loaded.Layout)throw new InvalidDataException("待切换的空间与当前相同");
        loaded.RestoreLayoutRequest(cp.PendingLayout);
        if (loaded.Stored is Habitat stored && stored.S.Species != cp.First.Species)
            throw new InvalidDataException("只支持同种个体共享鸟舍");
        if (loaded.Second is Habitat other && (!other.S.GateEnabled || other.S.Food != cp.First.Food ||
            other.S.Puzzle!=cp.First.Puzzle||other.S.BoltFirst!=cp.First.BoltFirst||other.S.Cover!=cp.First.Cover || other.S.ClockTicks!=cp.First.ClockTicks || other.S.AutoLight!=cp.First.AutoLight ||
            other.S.Floor.Clock!=cp.First.Floor.Clock || !other.S.Floor.SinceClean.SequenceEqual(cp.First.Floor.SinceClean) ||
            !other.S.Floor.Spots.SequenceEqual(cp.First.Floor.Spots) || !other.S.GrainBed.SequenceEqual(cp.First.GrainBed) || other.S.Bridge != cp.First.Bridge || other.S.Layout != cp.First.Layout || other.S.Toy != cp.First.Toy ||
            other.S.SongLearning != cp.First.SongLearning ||
            other.S.Stop != cp.First.Stop || other.S.GateStop != cp.First.GateStop ||
            other.S.Night != cp.First.Night || Reserved(other.S, cp.First.Place) ||
            Reserved(other.S, cp.First.Destination)))
            throw new InvalidDataException("双鸟世界状态冲突");
        if((!loaded._active && loaded.Stored?.S.Meeting is not (null or Encounter.None))|| !Compatible(loaded.First.S,loaded.Second?.S))throw new InvalidDataException("同伴姿态不一致");
        if(loaded.Second!=null)
        {
            loaded.Second.S.Floor=loaded.First.S.Floor;
            loaded.First.S.Seat=-1;loaded.Second.S.Seat=1;
            loaded.First.Recognize(loaded.Second.S.Seed);loaded.Second.Recognize(loaded.First.S.Seed);
        }
        return loaded;
    }

    public Flock Fork(bool learning = true, bool forget = false)
    {
        var copy = Load(Save());
        copy.First = copy.First.Fork(learning, forget);
        copy.Stored = copy.Stored?.Fork(learning, forget);
        if(copy.Second!=null)copy.Second.S.Floor=copy.First.S.Floor;
        copy.RefreshAir();
        copy.RestoreLayoutRequest(null);
        return copy;
    }
}
