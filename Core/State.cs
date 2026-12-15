using System.Text.Json.Serialization;

namespace Qiyu.Core;

public enum Site { PerchA, PerchB, Box, FoodLeft, FoodRight, Water, Gate, Outside, Sill, Tree, Desk }
public enum Act { Idle, Look, Preen, Rest, Step, Fly, Peck, Drink, Inspect, Push, Reward, Call }
public enum Species { Cockatiel, PeachFaced }
public enum LifeStage { Juvenile, Adult }

public sealed record Observation(long Serial, double Time, string Kind, string Text,
                                 int Direction = 0, double Before = 0, double After = 0);

/// <summary>Observer-only record. Stop never enters Sense or Memory.</summary>
public sealed record StrokeSample(long Serial, double Time, int Stop, int Direction,
    double HorizonX, bool Held, double LidX, double LeftBefore, double RightBefore,
    double GripBefore, double RightChoice, double LeftAfter, double RightAfter, double GripAfter);

/// <summary>Discounted evidence with a stationary Beta(1, 1) prior. Raw counters never decay.</summary>
public sealed class Estimate
{
    public int Success { get; set; }
    public int Blocked { get; set; }
    public double Positive { get; set; }
    public double Negative { get; set; }
    [JsonIgnore] public double Probability => (1 + Positive) / (2 + Positive + Negative);

    internal void Age(double retention)
    {
        Positive *= retention;
        Negative *= retention;
    }

    internal void Record(bool success, bool learning)
    {
        if (success) Success++;
        else Blocked++;
        if (!learning) return;
        if (success) Positive++;
        else Negative++;
    }
}

public sealed partial class Memory
{
    public GateMemory Gate { get; set; } = new();
    public SocialMemory Social { get; set; } = new();
    public VoiceMemory Voice { get; set; } = new();
    public bool FoodKnown { get; set; } = true;
    public int Climbs { get; set; }
    public double GripCorrection { get; set; }
    public Estimate Left { get; set; } = new();
    public Estimate Right { get; set; } = new();
    public Estimate Grip { get; set; } = new();
    public Estimate Yield { get; set; } = new();
    [JsonIgnore] public int Attempts => Grip.Success + Grip.Blocked;
    [JsonIgnore] public int Openings => Left.Success + Right.Success;
    [JsonIgnore] public int Slips => Grip.Blocked;
    [JsonIgnore] public int Rewards => Yield.Success;
    public int Visits { get; set; }
    public int PerchA { get; set; } = 1;
    public int PerchB { get; set; }
    public int Whistles { get; set; }
    public int Responses { get; set; }
    public double Habituation { get; set; }
    public double TouchHabituation { get; set; }
    public int RecentEfforts { get; set; }
    public double LastMeal { get; set; } = -100;
    public double LastCall { get; set; } = -100;
    public double LastVisit { get; set; } = -100;
    public Site KnownFood { get; set; } = Site.FoodLeft;
    public double LastSeenFood { get; set; }
    public Observation? FirstOpening { get; set; }
    public Observation? FirstSlip { get; set; }
    public Observation? FirstBlock { get; set; }
    public Observation? LatestStroke { get; set; }
    public Observation? LatestReversal { get; set; }
    public Observation? LatestReward { get; set; }

    // Only tactile outcomes from this individual's own completed contact are accepted here.
    internal Estimate RecordStroke(int direction, bool slipped, bool displaced, bool learning)
    {
        if (learning) Grip.Age(.93);
        Grip.Record(!slipped, learning);
        if (slipped) return Grip;
        if (learning)
        {
            Left.Age(.85);
            Right.Age(.85);
        }
        var chosen = direction < 0 ? Left : Right;
        chosen.Record(displaced, learning);
        return chosen;
    }
}

// Streams stay separate so additional observations and physical slips cannot consume choice draws.
public sealed class Stream64
{
    public ulong Value { get; set; }

    internal ulong Next()
    {
        unchecked
        {
            ulong z = Value += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    internal double Unit() => (Next() >> 11) / 9007199254740992d;
    internal double Range(double lo, double hi) => lo + Unit() * (hi - lo);
}

public sealed partial class State
{
    [JsonRequired] public int Version { get; set; } = 1;
    public ulong Seed { get; set; }
    public Species Species { get; set; }
    public LifeStage Stage { get; set; } = LifeStage.Adult;
    public long GrowthTicks { get; set; }
    public const long JuvenileDuration = 12L * 3600 * 60;
    [JsonIgnore] public double Maturity => Stage == LifeStage.Adult ? 1 : (double)GrowthTicks / JuvenileDuration;
    public bool Climbing { get; set; }
    public bool SongLearning { get; set; }
    public int Motif { get; set; } = -1;
    public double Fidelity { get; set; }
    public Stream64 Vocal { get; set; } = new();
    public int Layout { get; set; }
    public int Toy { get; set; }
    public int[] ToyStops {get;set;}=[0,0,0];
    public int[] ToyTries {get;set;}=[0,0,0];
    public Site? PeerPerch { get; set; }
    public bool Learning { get; set; }
    public bool Night { get; set; }
    public int Stop { get; set; }
    [JsonRequired] public Memory Memory { get; set; } = new();
    [JsonRequired] public List<Observation> Events { get; set; } = [];
    public List<StrokeSample> RecentStrokes { get; set; } = [];
    public long Serial { get; set; }
    [JsonRequired] public Stream64 Choice { get; set; } = new();
    [JsonRequired] public Stream64 Timing { get; set; } = new();
    [JsonRequired] public Stream64 Motor { get; set; } = new();
    [JsonRequired] public Stream64 Sensory { get; set; } = new();
    [JsonRequired] public Stream64 Stroke { get; set; } = new();

    public long Ticks { get; set; }
    public double Remainder { get; set; }
    public long Started { get; set; }
    public int Length { get; set; }
    [JsonIgnore] public double Time => Ticks / 60.0;
    [JsonIgnore] public double Elapsed => (Ticks - Started) / 60.0;
    [JsonIgnore] public double Duration => Length / 60.0;
    [JsonIgnore] public double Progress => (double)(Ticks - Started) / Length;
    public Act Action { get; set; }
    public Site Place { get; set; } = Site.PerchA;
    public Site Destination { get; set; } = Site.PerchA;
    public Site Food { get; set; } = Site.FoodLeft;
    public double StepOrigin { get; set; }
    public double StepDistance { get; set; }
    [JsonIgnore] public double StepProgress => Action == Act.Step ? Ease(.08, .92, Progress) : 0;
    [JsonIgnore] public double StepX => StepOrigin + StepDistance * StepProgress + NearShift * Approach;
    public int Direction { get; set; }
    public double Lid { get; set; }
    public bool GateEnabled { get; set; }
    public int GateStop { get; set; } = 1;
    public double GateLid { get; set; }
    public double GateSignal { get; set; }
    public Site? Watching { get; set; }
    public int WatchTicks { get; set; }
    public int MotionTicks { get; set; }
    public double FirstVisibleX { get; set; }
    public double BillX { get; set; }
    public bool BillContact { get; set; }
    public bool Slipped { get; set; }
    public bool Resolved { get; set; }
    public double Reach { get; set; }

    public double Hunger { get; set; }
    public double Thirst { get; set; }
    public double Fatigue { get; set; }
    public double Curiosity { get; set; }
    public double Alert { get; set; }
    public double Auditory { get; set; }
    public double OfferSignal { get; set; }
    public double Boldness { get; set; }
    public double PerchBias { get; set; }
    public double Dexterity { get; set; }

    internal long ElapsedTicks(double seconds)
    {
        double scaled=seconds*60;
        long whole=checked((long)Math.Floor(scaled));
        double fraction=Remainder+(scaled-whole);
        long carry=(long)Math.Floor(fraction+1e-10);
        Remainder=Math.Max(0,fraction-carry);
        return checked(whole+carry);
    }

    internal static double Ease(double a, double b, double t)
    {
        double x = Math.Clamp((t - a) / (b - a), 0, 1);
        return x * x * (3 - 2 * x);
    }
}
