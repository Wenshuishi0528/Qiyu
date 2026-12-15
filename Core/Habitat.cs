using System.Text.Json;
using static Qiyu.Core.State;

namespace Qiyu.Core;

/// <summary>One bird, time in seconds, geometry in dm. All mutable state lives in S.</summary>
public sealed partial class Habitat
{
    public const double Travel = .27;
    public State S { get; }
    private Memory M => S.Memory;

    public Habitat(ulong seed = 37, bool learning = true, int stop = 0)
    {
        if (stop is < -1 or > 1) throw new ArgumentOutOfRangeException(nameof(stop));
        var source = new Stream64 { Value = seed };
        int initialStop = source.Unit() < .5 ? -1 : 1;
        S = new()
        {
            Seed = seed, Learning = learning, Stop = stop == 0 ? initialStop : stop,
            GateStop = stop == 0 ? initialStop : stop,
            Choice = new() { Value = source.Next() }, Timing = new() { Value = source.Next() },
            Motor = new() { Value = source.Next() }, Sensory = new() { Value = source.Next() },
            Stroke = new() { Value = source.Next() },
            Boldness = source.Range(.23, .84), Dexterity = source.Range(.80, .95),
            PerchBias = source.Range(-.85, .85), Hunger = source.Range(.32, .48),
            Thirst = source.Range(.17, .36), Fatigue = source.Range(.04, .18),
            Curiosity = source.Range(.7, .99), Vocal = new() { Value=source.Next() }
        };
        Identity();
        M.Recognized=Surface.Brass;
        Begin(new(Act.Look, Site.PerchA));
        Log("start", "落在栖木上，开始观察周围");
    }

    private Habitat(State state) => S = state;
    public string Save() => JsonSerializer.Serialize(S);

    public static Habitat Load(string json)
    {
        var s = JsonSerializer.Deserialize<State>(json) ?? throw new InvalidDataException("空存档");
        if(s.Meeting!=Encounter.None)throw new InvalidDataException("缺少互动同伴");
        return FromState(s);
    }

    internal static Habitat FromState(State s)
    {
        if (s == null || s.Version != 1 || s.Stop is not (-1 or 1) || s.Memory == null ||
            s.Ticks < 0 || s.Started < 0 || s.Started > s.Ticks || s.Ticks - s.Started >= s.Length ||
            !Enum.IsDefined(s.Place) || !Enum.IsDefined(s.Destination) || !Enum.IsDefined(s.Action) ||
            s.Food is not (Site.FoodLeft or Site.FoodRight) || Math.Abs(s.Lid) > 1 ||
            s.GateStop is not (-1 or 1) || Math.Abs(s.GateLid)>1 ||
            s.Action == Act.Push && (s.Direction is not (-1 or 1) || s.Place is not (Site.Box or Site.Gate)) ||
            s.Remainder is < 0 or >= 1 || s.Events is null or {Count: 0 or > 96} ||
            s.RecentStrokes is null or {Count: > 32} ||
            s.Memory.KnownFood is not (Site.FoodLeft or Site.FoodRight) ||
            s.Choice == null || s.Timing == null || s.Motor == null || s.Sensory == null || s.Stroke == null ||
            s.Memory.Left == null || s.Memory.Right == null || s.Memory.Grip == null || s.Memory.Yield == null ||
            s.Memory.Gate == null || s.Memory.Social == null || s.Memory.Gate.Left == null ||
            s.Memory.Gate.Right == null || s.Memory.Gate.Grip == null)
            throw new InvalidDataException("存档版本或个体状态无效");
        if (s.ToyStops?.Length!=3 || s.ToyTries?.Length!=3 || s.ToyStops.Any(n=>Math.Abs((long)n)>1) ||
            s.ToyTries.Any(n=>n<0) || !Enum.IsDefined(s.Species) || !Enum.IsDefined(s.Stage) ||
            s.GrowthTicks is <0 or >State.JuvenileDuration || s.Layout is <0 or >4 || s.Toy is <0 or >2 ||
            s.Demo!=null&&!s.Demo.Valid(s)||s.Songs==null||!s.Songs.Valid(s)||s.VoiceNow is {} plan && (s.Action!=Act.Call || !plan.Valid(s)) || s.Motif is <-1 or >2 || s.Motif>=0 && s.Action!=Act.Call || s.Fidelity is <0 or >1 ||
            s.Memory.GripCorrection is <0 or >.08 || s.GrowthTicks>s.Ticks ||
            s.Stage==LifeStage.Juvenile && s.GrowthTicks>=State.JuvenileDuration ||
            s.Climbing && s.Place==s.Destination || s.Vocal==null || s.Memory.Voice==null || !s.Memory.Voice.Valid() ||
            s.Memory.Voice.LastHeard.Any(x=>x>s.Time) || s.Memory.Social.Familiarity is <0 or >1 ||
            s.Climbing && (s.Action!=Act.Fly || s.Species!=Species.PeachFaced ||
            s.Place is not (Site.PerchA or Site.PerchB) || s.Destination is not (Site.PerchA or Site.PerchB)) ||
            !Enum.IsDefined(s.Meeting)||s.Relations==null||!s.Memory.Social.ValidBond()||!ValidBody(s)||!ValidIdentity(s)||!ValidProblem(s) || !ValidDaily(s) || !ValidMovement(s) || !Consistent(s)) throw new InvalidDataException("存档中的动作、经验或事件序号不一致");
        if(s.Climbing)s.Mode=Passage.Ladder;
        if(s.Vocal.Value==0)s.Vocal.Value=new Stream64{Value=s.Seed ^ 0x9E3779B97F4A7C15UL}.Next();
        var habitat=new Habitat(s);
        habitat.Identity();return habitat;
    }

    private static bool Consistent(State s)
    {
        static bool Unit(double x) => x is >= 0 and <= 1;
        static bool Valid(Estimate p) => p.Success >= 0 && p.Blocked >= 0 &&
            p.Positive >= 0 && p.Negative >= 0 && p.Positive <= p.Success && p.Negative <= p.Blocked;
        var m = s.Memory;
        if (!Unit(s.Hunger) || !Unit(s.Thirst) || !Unit(s.Fatigue) || !Unit(s.Curiosity) ||
            !Unit(s.Alert) || !Unit(s.Reach) || !Unit(s.Dexterity) || !Unit(m.Habituation) ||
            !Valid(m.Left) || !Valid(m.Right) || !Valid(m.Grip) || !Valid(m.Yield) ||
            !Valid(m.Gate.Left) || !Valid(m.Gate.Right) || !Valid(m.Gate.Grip) ||
            m.Gate.Openings + m.Gate.Left.Blocked + m.Gate.Right.Blocked != m.Gate.Grip.Success ||
            m.Gate.Exits + m.Gate.Retreats > m.Gate.Openings ||
            s.Destination == Site.Outside && Math.Abs(s.GateLid)<.99 ||
            s.Action==Act.Fly && s.Destination==Site.Outside && s.Place!=Site.Gate ||
            Math.Abs(m.Social.BoxBias)>.56 || Math.Abs(m.Social.GateBias)>.56 ||
            m.Openings + m.Left.Blocked + m.Right.Blocked != m.Grip.Success ||
            m.Openings < m.Rewards + m.Yield.Blocked) return false;
        if (s.Action != Act.Fly && s.Place != s.Destination ||
            s.Action == Act.Peck && s.Place != s.Food ||
            s.Action == Act.Drink && s.Place != Site.Water ||
            s.Action == Act.Step && s.Place is not (Site.PerchA or Site.PerchB) ||
            s.Action == Act.Reward && s.Place != Site.Box ||
            (s.Action is Act.Reward or Act.Peck or Act.Drink) && s.Resolved != (s.Progress >= .36) ||
            s.Action == Act.Push && s.Resolved != (s.Progress >= .70) ||
            s.BillContact && (s.Action != Act.Push || s.Slipped || s.Resolved ||
                s.Reach != 1 || (s.WorkingPuzzle?s.ActiveSlide*.176:(s.Place == Site.Gate ? s.GateLid : s.Lid) * Travel) != s.BillX)) return false;
        long serial = s.Serial - s.Events.Count;
        foreach (var e in s.Events)
            if (e == null || e.Serial != ++serial || e.Time > s.Time || e.Time < 0 ||
                e.Text == null || string.IsNullOrEmpty(e.Kind)) return false;
        return true;
    }

    public Habitat Fork(bool learning = true, bool forget = false)
    {
        var copy = FromState(JsonSerializer.Deserialize<State>(Save())!);
        copy.S.Learning = learning;
        if (forget)
        {
            foreach(var box in copy.M.Boxes)box?.Forget();
            copy.M.LegacyMixed?.Forget();
            copy.M.Left.Age(0);
            copy.M.Right.Age(0);
            copy.M.Grip.Age(0);
            copy.M.Yield.Age(0);
            copy.M.Social.BoxBias = copy.M.Social.Witness = 0;
            copy.M.GripCorrection=0;
            copy.M.Problem.Clear();

        }
        return copy;
    }

    public void Advance(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
        long ticks=S.ElapsedTicks(seconds);
        for (long i = 0; i < ticks; i++)
            if (Propose() is Intention next) Begin(next);
    }

    public void Whistle() => Whistle(0);

    public void Whistle(int motif)
    {
        if (motif is <0 or >2) throw new ArgumentOutOfRangeException(nameof(motif));
        var received=HumanSignal(VoicePath.Signals[motif]);
        var heard=Phonation.Hear(received);
        var match=VoicePath.Recognise(heard);
        M.Whistles++;
        if(match.key<0){Log("sound","听见一段模糊的声音");return;}
        if(S.Action!=Act.Call)
        {
            HearMotif(match.key,match.fit,false);
            if(S.SongLearning&&!S.Night&&S.Action!=Act.Rest)S.Songs.Keep(S,heard,match.key,false,match.fit);
        }
        double strength=Listen(match.key);
        Log("whistle", "响起口哨声");
        if (S.Sensory.Unit() >= strength * (.92 - S.Fatigue * .39)) return;
        M.Responses++;
        S.Auditory = Math.Max(S.Auditory, strength);
        S.Alert = Math.Max(S.Alert, strength * .63);
        if(M.Ear.LastPrediction!=S.Ticks) Orient(Attention.Whistle,strength);
    }

    public void Tap()
    {
        double strength = .92 * (1 - M.TouchHabituation);
        M.TouchHabituation += .33 * (1 - M.TouchHabituation);
        S.Alert = Math.Max(S.Alert, Math.Min(1,strength*(.83+.34*M.Life.Vigilance)));
        if(S.Place>=Site.Sill && S.Action!=Act.Fly)S.VisitAlarm=Math.Max(S.VisitAlarm,Math.Min(1,strength*(.83+.34*M.Life.Vigilance)));
        if(S.Learning&&strength>.4){M.Life.Disruptions++;M.Life.Confidence*=.965;}
        if (strength > .16) Orient(Attention.Knock,strength);
        Log("tap", "附近传来轻敲声");
    }

    public void Offer()
    {
        ResolveSound(Site.Box);
        S.OfferSignal = 1;
        if (!S.Night && S.Sensory.Unit() > .08 + S.Fatigue * .33) Orient(Attention.FoodBox,1);
        Log("offer", "展示觅食盒");
    }

    public void SetNight(bool night)
    {
        if (night == S.Night) return;
        S.Night = night;
        Recheck(1.1);
        Log("night", night ? "光线渐暗" : "光线变亮");
    }

    public bool MoveFood()
    {
        if (S.Place is Site.FoodLeft or Site.FoodRight || S.Destination is Site.FoodLeft or Site.FoodRight)
            return false;
        S.Food = S.Food == Site.FoodLeft ? Site.FoodRight : Site.FoodLeft;
        Log("food", S.Food == Site.FoodLeft ? "食盘移到左侧" : "食盘移到右侧");
        if (!S.Night && S.Action is Act.Look or Act.Idle && S.Sensory.Unit() < .63)
            NoticeFood();
        return true;
    }

    public bool Reverse()
    {
        if (S.Action is Act.Push or Act.Reward || S.Lid != 0 || S.Displaced!=0) return false;
        S.Stop = -S.Stop;
        S.ToyStops[S.Toy]=S.Stop;
        Log("reverse", "更换盒盖内侧的限位");
        return true;
    }

    private void NoticeFood()
    {
        if (!M.FoodKnown || M.KnownFood != S.Food)
            Log("notice", S.Food == Site.FoodLeft ? "看见左侧的食盘" : "看见右侧的食盘");
        M.KnownFood = S.Food;
        M.FoodKnown = true;
        M.LastSeenFood = S.Time;
    }

    internal void Log(string kind, string text, int direction = 0, double before = 0, double after = 0)
    {
        if (S.Events.Count == 96) S.Events.RemoveAt(0);
        S.Events.Add(new(++S.Serial, S.Time, kind, text, direction, before, after));
        Milestone(S.Events[^1]);
    }

    private void Recheck(double seconds)
    {
        if (S.Digestion.Posture==0 && S.Meeting==Encounter.None && S.Action is Act.Idle or Act.Look or Act.Preen or Act.Rest)
            S.Length = Math.Min(S.Length, (int)(S.Ticks - S.Started + Math.Ceiling(60 * seconds)));
    }

    internal Intention? Propose()
    {
        S.Ticks++;
        ListenTick();
        FinishDemo();
        Maintain();
        bool resting = S.Action == Act.Rest;
        Metabolism(resting);
        ProcessMeal();
        Grow(resting);
        S.Curiosity += (1 - S.Curiosity) * .000096;
        S.Alert *= .9908;
        S.Auditory *= .9936;
        S.OfferSignal *= .9983;
        S.GateSignal *= .9983;
        M.Social.Fade();
        M.Habituation *= .99983;
        M.TouchHabituation *= .99976;

        switch (S.Action)
        {
            case Act.Fly when (S.Place == Site.Gate || S.Place == Site.Outside) &&
                              S.Destination != Site.Outside && S.GateLid != 0:
                S.GateLid = Math.Sign(S.GateLid) * (1 - Ease(.68, .95, S.Progress));
                break;
            case Act.Push: Slide(S.Progress); break;
            case Act.Peck:
            case Act.Drink:
            case Act.Reward: Consume(S.Progress); break;
            case Act.Look when S.Lid != 0:
                S.Lid = Math.Sign(S.Lid) * (1 - Ease(.01, .32, S.Progress));
                break;
        }
        if(S.Meeting!=Encounter.None)return null;
        if(Reply()||TryRehearsal())return new Intention(Act.Call,S.Place);
        if (S.Ticks - S.Started < S.Length) return null;
        Finish();
        Sense perception = new(S.Place, S.Action, S.Night, S.Time, S.Place == S.Food,
            Math.Abs(S.Lid) >= .99, S.Slipped, S.Hunger, S.Thirst, S.Fatigue, S.Curiosity,
            S.Alert, S.Auditory, Math.Max(S.OfferSignal,M.Ear.Expected==Site.Box?.21:0),
            Math.Clamp(S.Boldness+.26*(M.Life.Confidence-.5),.10,.96), S.PerchBias*.71+.45*M.Life.Preference, S.GateEnabled,
            Math.Abs(S.GateLid) >= .99, Math.Max(S.GateSignal,M.Ear.Expected==Site.Gate?.21:0), S.PeerPerch, S.Space, S.PreviousSite, (S.Ticks-S.LastLanding)/60d, S.Plumage.Max(), S.Mouthful, S.SleepDebt, S.Hour,S.Puzzle,S.Displaced,S.Recall,S.Thermal.Sensation);
        return Policy.Choose(perception, M, S.Choice, S.Stroke);
    }

    private void Finish()
    {
        if(S.Action==Act.Call)Feedback();
        Experience();
        if(S.WorkingPuzzle && S.Displaced==3 && S.Action is Act.Reward or Act.Look) ResetPuzzle();
        if (S.Action == Act.Step) { S.StepOrigin = S.StepX; S.StepDistance=0; }
        if (S.Action == Act.Fly)
        {
            if (S.Climbing) M.Climbs++;
            M.TravelCounts[(int)S.Mode]++;
            if(S.Learning)M.Path(S.Place,S.Destination,S.Space.Domestic)++;
            S.PreviousSite=S.Place;
            S.LastLanding=S.Ticks;
            S.StepOrigin = 0;
            S.Place = S.Destination;
            switch (S.Place)
            {
                case Site.PerchA: M.PerchA++; Log("move", "落在第一根栖木上"); break;
                case Site.PerchB: M.PerchB++; Log("move", "落在第二根栖木上"); break;
                case Site.Gate when S.Space.Domestic:
                    Log("threshold", S.PreviousSite>=Site.Sill?"回到笼门前":"落在笼门的踏板上");
                    break;
                case >= Site.Sill:
                    if(S.PreviousSite==Site.Gate)M.Outings++;
                    Log("explore", S.Place==Site.Sill?"飞到窗边的木架上":S.Place==Site.Tree?"落到攀爬树上":"停在书桌的栖木上");
                    break;
                case Site.Gate:
                    M.Gate.Visits++;
                    M.RecentEfforts = 0;
                    Log("gate-approach", "来到门闩旁");
                    break;
                case Site.Outside:
                    M.Gate.Exits++;
                    Log("exit", "穿过打开的门，落在活动区栖木上");
                    M.Gate.FirstExit ??= S.Events[^1];
                    break;
                case Site.Box:
                    M.Visits++;
                    M.RecentEfforts = 0;
                    Log("approach", "来到觅食盒旁");
                    break;
                case Site.Water: Log("move", "落在饮水处"); break;
                default:
                    bool here = S.Place == S.Food;
                    Log("move", here ? "来到食盘旁" : "回到原来的食盘位置");
                    if (here || !S.Night) NoticeFood();
                    break;
            }
        }
        if (S.Action == Act.Look && !S.Night && S.Sensory.Unit() < .45) NoticeFood();
    }

    internal void Begin(Intention next)
    {
        S.TransitSeat=null;
        if(next.Act!=Act.Call)S.Answering=false;
        S.Started = S.Ticks;
        S.Action = next.Act;
        S.Destination = next.Site;
        S.Direction = next.Direction;
        if(S.WorkingPuzzle)
        {
            S.Control=next.Act==Act.Push?next.Handle:S.Displaced==1?1:S.Displaced==2?0:1-S.Control;
            S.ActiveSlide=0;
        }
        S.Length = (int)Math.Round(60 * Policy.Duration(S.Action, S.Night, S.Timing));
        SetLocomotion();
        PrepareBout();
        Forage();
        S.Motif=-1;
        S.Fidelity=0;
        S.VoiceNow=null;
        S.Songs.Working=0;
        S.Slipped = S.Resolved = S.BillContact = false;
        S.StepDistance = S.BillX = S.Reach = 0;
        switch (S.Action)
        {
            case Act.Look when S.Place == Site.Gate && S.GateLid != 0:
                Log("peek", "向门外张望");
                break;
            case Act.Fly when S.Place>=Site.Sill:
                RememberVisit();
                break;
            case Act.Fly when S.Place == Site.Gate && S.Space.Domestic:
                S.GateSignal=0;
                M.DoorTime=S.Time;
                break;
            case Act.Fly when S.Place == Site.Gate:
                if (S.GateLid != 0 && next.Site != Site.Outside)
                {
                    M.Gate.Retreats++;
                    Log("retreat", "没有出去，转身飞回栖木");
                }
                M.Gate.LastVisit = S.Time;
                S.GateSignal *= .04;
                M.RecentEfforts = 0;
                break;
            case Act.Fly when S.Place == Site.Outside:
                Log("return", "从活动区飞回");
                break;
            case Act.Fly when S.Place == Site.Box:
                ResetPuzzle();
                S.OfferSignal *= .04;
                S.Curiosity *= .62;
                M.LastVisit = S.Time;
                M.RecentEfforts = 0;
                Log("leave", "离开觅食盒");
                break;
            case Act.Step:
                double aim=S.OfferSignal>.3 ? -S.StepOrigin : S.PerchBias*.31-S.StepOrigin;
                double step = S.Timing.Range(.16, .23) * (S.Choice.Unit() < .5-.51*aim ? -1 : 1);
                if (S.Species==Species.PeachFaced) step*=.86;
                double edge=S.Seat==0?.56:.35;
                if(Math.Abs(S.StepOrigin+step)>edge)step=-Math.Sign(S.StepOrigin)*Math.Abs(step);
                S.StepDistance=step;
                break;
            case Act.Call:
                PrepareVoice();
                if(S.Songs.Working!=0&&!M.Life.Milestones.Any(e=>e.Kind=="practice"))Log("practice","第一次试着模仿口哨");
                Log("call", S.Motif>=0 ? $"尝试第 {S.Motif+1} 种口哨节奏" :
                    S.Songs.Working!=0 ? $"自己试唱了 {S.VoiceNow!.Notes.Length} 个音" : S.Answering ? "回应同伴" : S.VoiceNow!.Near ? "在近处轻声鸣叫" : "发出一声联络鸣叫");
                S.Auditory = 0;
                M.LastCall = S.Time;
                break;
            case Act.Look when S.Lid != 0:
                if(S.WorkingPuzzle){Log("withdraw","双扣松开后退了一步");break;}
                if (S.Learning) M.Yield.Age(.93);
                M.Yield.Record(false, S.Learning);
                Log("withdraw", "盖子滑开，收喙后没有取食");
                break;
        }
    }

    private void Slide(double phase)
    {
        S.Reach = Ease(.025, .30, phase) * (1 - Ease(.73, .945, phase));
        bool gate = S.Place == Site.Gate;
        if ((!gate && S.Place != Site.Box) || S.Resolved || S.Reach < 1) return;
        if(S.WorkingPuzzle){ Explore(phase);return; }
        double offset = gate ? S.GateLid : S.Lid;
        if (!S.BillContact && !S.Slipped)
        {
            // Contact acquired at the knob. Motor noise is independent of the hidden end stop.
            if (Math.Abs(S.BillX - Travel * offset) > .012) return;
            double held = S.Dexterity - .11 * S.Alert - .05 * S.Fatigue - (gate ? .04 : 0);
            S.Slipped = S.Motor.Unit() > held - .13*(1-S.Maturity) + M.GripCorrection;
            S.BillContact = !S.Slipped;
        }
        double command = S.Direction * Ease(.34, .68, phase);
        if (S.BillContact)
        {
            // Project the constrained pair onto the one-dimensional physical rail.
            int stop = gate ? S.GateStop : S.Stop;
            offset = Math.Clamp(command, Math.Min(0, stop), Math.Max(0, stop));
            if (gate) S.GateLid = offset;
            else S.Lid = offset;
            S.BillX = offset * Travel;
        }
        else S.BillX = .037 * command;
        if (phase < .70) return;
        S.Resolved = true;
        S.BillContact = false;
        if(S.Learning)M.Life.Confidence+=.04*((S.Slipped?0:1)-M.Life.Confidence);
        if (S.Learning)
            M.GripCorrection = S.Slipped ? Math.Min(.08, M.GripCorrection + .012) : M.GripCorrection*.94;
        bool opened = Math.Abs(offset) >= .99;
        if (gate)
        {
            ResolveLatch(opened);
            return;
        }
        int dir = S.Direction;
        double left = M.Left.Probability, right = M.Right.Probability, grip = M.Grip.Probability;
        double rightChoice = Policy.RightChoice(M);
        double before = S.Slipped ? grip : dir < 0 ? left : right;
        S.ToyTries[S.Toy]++;
        var estimate = M.RecordStroke(dir, S.Slipped, opened, S.Learning);
        if(!S.Slipped) LearnFromWitness(opened,dir);
        if (!S.Slipped && S.Learning) M.Social.BoxBias *= .38;
        M.RecentEfforts++;
        S.Curiosity *= .78;
        string side = dir < 0 ? "左" : "右";
        string kind = S.Slipped ? "slip" : opened ? "open" : "blocked";
        string result = S.Slipped ? "喙滑脱了" : opened ? "盖子滑开" : "盖子没有动";
        Log(kind, $"向{side}推，{result}", dir, before, estimate.Probability);
        M.LatestStroke = S.Events[^1];
        if (S.Slipped) M.FirstSlip ??= M.LatestStroke;
        else if (!opened) M.FirstBlock ??= M.LatestStroke;
        else
        {
            var previous = M.LatestReversal ?? M.FirstOpening;
            if (previous != null && previous.Direction != dir) M.LatestReversal = M.LatestStroke;
            M.FirstOpening ??= M.LatestStroke;
        }
        if (S.RecentStrokes.Count == 32) S.RecentStrokes.RemoveAt(0);
        S.RecentStrokes.Add(new(S.Serial, S.Time, S.Stop, dir, command * Travel, !S.Slipped,
            S.Lid * Travel, left, right, grip, rightChoice,
            M.Left.Probability, M.Right.Probability, M.Grip.Probability));
    }

    private void Consume(double phase)
    {
        S.Reach = Ease(.035, .36, phase) * (1 - Ease(.53, .82, phase));
        if (S.Action == Act.Reward && phase > .83)
            S.Lid = Math.Sign(S.Lid) * (1 - Ease(.83, .98, phase));
        if (S.Resolved || S.Reach != 1) return;
        S.Resolved = true;
        switch (S.Action)
        {
            case Act.Reward when S.Place == Site.Box && Math.Abs(S.Lid) >= .99:
                if(S.WorkingPuzzle){CreditSolution();break;}
                if (S.Learning) M.Yield.Age(.93);
                M.Yield.Record(true, S.Learning);
                S.Digestion.Crop+=.044;
                S.Hunger = Math.Max(0, S.Hunger - .027);
                M.LastMeal = S.Time;
                Log("reward", "从盒中啄取了一颗谷粒", Math.Sign(S.Lid));
                M.LatestReward = S.Events[^1];
                break;
            case Act.Peck when S.Place == S.Food:
                EatSeed();
                break;
            case Act.Drink when S.Place == Site.Water:
                S.Digestion.Water+=.082;
                M.LastDrink=S.Time;M.Sips++;
                if(S.Space.Domestic)S.Thermal.AfterSip(S);
                else S.Thirst = Math.Max(0, S.Thirst - .095);
                Log("drink", "低头饮水");
                break;
        }
    }
}
