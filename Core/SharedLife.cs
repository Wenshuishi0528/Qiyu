namespace Qiyu.Core;

public sealed class GateMemory
{
    public Estimate Left { get; set; } = new();
    public Estimate Right { get; set; } = new();
    public Estimate Grip { get; set; } = new();
    public int Attempts => Grip.Success + Grip.Blocked;
    public int Openings => Left.Success + Right.Success;
    public int Exits { get; set; }
    public int Retreats { get; set; }
    public int Visits { get; set; }
    public double LastVisit { get; set; } = -100;
    public Observation? LatestStroke { get; set; }
    public Observation? FirstExit { get; set; }

    internal Estimate Record(int direction, bool slipped, bool moved, bool learning)
    {
        if (learning) Grip.Age(.93);
        Grip.Record(!slipped, learning);
        if (slipped) return Grip;
        var estimate = direction < 0 ? Left : Right;
        if (learning) { Left.Age(.85); Right.Age(.85); }
        estimate.Record(moved, learning);
        return estimate;
    }
}

public sealed partial class SocialMemory
{
    public double Familiarity { get; set; }
    public int Sightings { get; set; }
    public int Calls { get; set; }
    public int Sounds { get; set; }
    public int Yields { get; set; }
    public double BoxBias { get; set; }
    public double GateBias { get; set; }
    public double BoxInterest { get; set; }
    public double GateInterest { get; set; }
    public Observation? LastSeen { get; set; }
    public int LastDurationTicks { get; set; }
    public Site? LastObserverSite { get; set; }
    public double LastVisibleDisplacement { get; set; }

    internal void Fade()
    {
        CrownNeed+=(1-CrownNeed)*.000019;
        RecentFriction*=.99988;
        Witness*=.99994;
        BoxBias *= .99995;
        GateBias *= .99995;
        BoxInterest *= .9986;
        GateInterest *= .9986;
    }
}

public enum Exposure { None, Presence, Object, Sound, Full }

// Measurable features only. No direction label, motor plan, end stop, reward or private memory.
internal readonly record struct PublicCue(Site? Target, bool Operating, bool Sound, double X, Site? Perch)
{
    internal static PublicCue Read(State s)
    {
        bool operation = s.Action == Act.Push && !s.WorkingPuzzle;
        bool visible = operation || s.Action == Act.Inspect;
        bool release = operation && s.Resolved && s.Ticks - s.Started == (s.Length * 7 + 9) / 10;
        return new(visible ? s.Place : null, operation && (!s.Resolved || release), release,
            s.Place == Site.Box ? s.Lid : s.GateLid,
            s.Action != Act.Fly && s.Place is Site.PerchA or Site.PerchB ? s.Place : null);
    }
}

public sealed partial class Habitat
{
    internal void Observe(PublicCue cue, Exposure exposure)
    {
        var social = M.Social;
        if (exposure is Exposure.Sound or Exposure.Full)
        {
            if (cue.Sound && !S.Night)
            {
                social.Sounds++;
                S.Alert = Math.Max(S.Alert, .14);
            }
        }
        bool ready = S.Digestion.Posture==0 && S.Meeting==Encounter.None && !S.Night && S.Place is Site.PerchA or Site.PerchB &&
            S.Action is Act.Look or Act.Idle;
        S.PeerPerch = ready && exposure is Exposure.Full or Exposure.Presence ? cue.Perch : null;
        if (S.Learning && S.PeerPerch == S.Place && S.Alert < .3)
            social.Familiarity += .000008 * (1-social.Familiarity);
        bool visible = exposure is Exposure.Full or Exposure.Presence ||
                       exposure == Exposure.Object && cue.Operating;
        Site? target = ready && visible ? cue.Target : null;
        if (S.Watching != target || target == null)
        {
            S.Watching = target;
            S.WatchTicks = S.MotionTicks = 0;
        }
        if (target == null) return;
        // Orient the head first. Merely sharing the room does not reveal a movement.
        if (++S.WatchTicks < 14) return;
        if (target == Site.Box) social.BoxInterest = .62;
        else social.GateInterest = .62;
        if (!cue.Operating || exposure == Exposure.Presence)
        {
            S.MotionTicks = 0;
            return;
        }
        if (S.MotionTicks++ == 0) S.FirstVisibleX = cue.X;
        double displacement = cue.X - S.FirstVisibleX;
        if (!cue.Sound || S.MotionTicks < 12 || Math.Abs(displacement) < .48) return;
        int side = Math.Sign(displacement);
        social.Sightings++;
        social.LastObserverSite = S.Place;
        social.LastVisibleDisplacement = displacement * Travel;
        social.LastDurationTicks = S.MotionTicks;
        bool box = target == Site.Box;
        double old = box ? social.BoxBias : social.GateBias;
        double credibility=exposure==Exposure.Full?.64+.72*social.Guidance+.42*social.Trust:.53;
        if(exposure==Exposure.Full && box && S.Learning){social.Witness=side;social.Examples++;}
        double next = S.Learning ? Math.Clamp(old * .65 + side * .32*credibility, -.56, .56) : old;
        if (box) social.BoxBias = next;
        else social.GateBias = next;
        Log("observe", $"看见{(box ? "盒盖" : "门闩")}向{(side < 0 ? "左" : "右")}滑动", side, old, next);
        social.LastSeen = S.Events[^1];
    }

    internal void OfferGate()
    {
        if(S.Layout==3)return;
        if(!S.Space.Domestic)ResolveSound(Site.Gate);
        S.GateSignal = 1;
        if (!S.Night && S.Sensory.Unit() > .08 + S.Fatigue * .33) Orient(Attention.Latch,1);
        Log("gate-offer", S.Space.Domestic?"在敞开的笼门前示意":"展示活动区的门闩");
    }

    private void ResolveLatch(bool opened)
    {
        int side = S.Direction;
        var g = M.Gate;
        double before = (S.Slipped ? g.Grip : side < 0 ? g.Left : g.Right).Probability;
        var updated = g.Record(side, S.Slipped, opened, S.Learning);
        if (!S.Slipped && S.Learning) M.Social.GateBias *= .38;
        M.RecentEfforts++;
        S.Curiosity *= .86;
        string kind = S.Slipped ? "gate-slip" : opened ? "gate-open" : "gate-blocked";
        string result = S.Slipped ? "喙滑脱了" : opened ? "门闩滑开" : "门闩没有动";
        Log(kind, $"向{(side < 0 ? "左" : "右")}推门闩，{result}", side, before, updated.Probability);
        g.LatestStroke = S.Events[^1];
    }

    internal void Relocate(Site perch)
    {
        S.Place = S.Destination = perch;
        S.StepOrigin = 0;
        S.Watching = null;
        Begin(new(Act.Look, perch));
    }

    internal void YieldPlace()
    {
        M.Social.Yields++;
        if (S.Learning){M.Social.Familiarity *= .997;M.Social.Result(false,.028);}
        Begin(new(Act.Look, S.Place));
        Log("yield", "落点暂被占用，停下张望");
    }
}
