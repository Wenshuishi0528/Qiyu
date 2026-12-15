namespace Qiyu.Core;

// Perception boundary. In particular no State, stop, actual bowl site, hit test, or event log.
internal readonly record struct Sense(
    Site Here, Act Last, bool Night, double Time, bool BowlHere, bool Open, bool Slip,
    double Hunger, double Thirst, double Fatigue, double Interest, double Alert,
    double Sound, double Offer, double Boldness, double PerchBias,
    bool GateEnabled, bool GateOpen, double GateSignal, Site? PeerPerch, Space Room=default, Site? From=null, double Settled=600, double FeatherNeed=.7, int Mouthful=0,double SleepDebt=0,double Hour=8,bool Puzzle=false,int Displaced=0,bool Recall=false,BodySense Body=default);

internal readonly record struct Intention(Act Act, Site Site, int Direction = 0,int Handle=0);

internal static partial class Policy
{
    // Decision points occur at variable holding times, on arrival and on salient disturbances.
    // Weights are engineering hypotheses. They are independent of render frame counts.
    private static double ContactDrive(Sense p,Memory m)
    {
        if(!p.Room.Domestic)return .13;
        double calm=Math.Clamp((p.Time-m.LastCall-12)/84,.06,1);
        double peak=.81+.36*Math.Cos((p.Hour-7.4)*Math.PI/6);
        return (.33+.67*m.Life.Sociability)*peak*calm*(1-.78*p.Fatigue)*(1-.58*p.Alert);
    }

    internal static Intention Choose(in Sense p, Memory m, Stream64 choice, Stream64 stroke)
    {
        var options = new Pool(p, m, stackalloc Candidate[22]);
        bool perched = p.Here is Site.PerchA or Site.PerchB;
        double day = p.Night ? .015 : 1;
        double arousal = Math.Max(p.Sound, p.Alert);
        double mealTime=1+.31*Math.Cos((p.Hour-7.5)*Math.PI/6);
        double hungry = Math.Max(0, p.Hunger - .31);
        double thirsty = Math.Max(0, p.Thirst - .37);

        if (p.Room.Domestic && p.Here>=Site.Gate)return Outing(p,m,choice);
        if(p.Recall&&!p.Open)
            return perched ? new(Act.Idle,p.Here) : new(Act.Fly,p.PerchBias<0?Site.PerchB:Site.PerchA);

        if (p.Here == Site.Gate && p.GateOpen)
        {
            if (p.Last == Act.Push) return new(Act.Look, Site.Gate);
            options.Fly(Site.Outside, day * (3 + 7 * p.Boldness) * Math.Max(.08, 1 - arousal));
            options.Fly(Site.PerchA, .63 + p.Fatigue + arousal);
            options.Fly(Site.PerchB, .63 + p.Fatigue + arousal);
            return options.Draw(choice);
        }
        if (p.Here == Site.Outside)
        {
            options.Stay(Act.Look, day * (p.Last == Act.Fly ? 8 : 1));
            options.Stay(Act.Idle, 1.2 * day);
            options.Stay(Act.Preen, .25 * day);
            options.Fly(Site.PerchA, .8 + hungry + thirsty);
            options.Fly(Site.PerchB, .8 + hungry + thirsty);
            return options.Draw(choice);
        }
        if (p.Open)
        {
            // A visible kernel is available, but a sudden disturbance can lead to withdrawal.
            options.Stay(Act.Reward, 7 + 12 * p.Hunger);
            options.Stay(Act.Look, .045 + arousal * .9);
            return options.Draw(choice);
        }

        double expMove = Math.Max(m.Left.Probability, m.Right.Probability) * m.Grip.Probability;
        double value = expMove * m.Yield.Probability * (.4 + p.Hunger);
        double recent = Math.Clamp((p.Time - m.LastVisit) / 68, .035, 1);
        double ready = Math.Max(.05, 1 - p.Fatigue) * Math.Max(.12, 1 - .85 * arousal);
        double novelty = (.02 + .55*Math.Exp(-.6*m.Visits) + p.Interest * .28 + value * .31) * (.62 + p.Boldness);
        double quiet = Math.Max(.12, 1 - arousal);
        double locationA = 1 + .50 * p.PerchBias + .24 * (1 - Math.Exp(-m.PerchA * .24));
        double locationB = 1 - .50 * p.PerchBias + .24 * (1 - Math.Exp(-m.PerchB * .24));
        double company=.21+.73*m.Life.Sociability+1.12*m.Social.Affinity+1.48*m.Social.Trust-
            1.4*m.Social.RecentFriction;
        if(p.PeerPerch==Site.PerchA)locationA*=Math.Clamp(company,.16,3.5);
        if(p.PeerPerch==Site.PerchB)locationB*=Math.Clamp(company,.16,3.5);

        if (perched)
        {
            if (p.Last==Act.Fly && arousal<.4 && choice.Unit()<.72)
                return new Intention(Act.Look,p.Here);
            options.Stay(Act.Idle, (p.Last == Act.Idle ? 2.75 : 3.15) * quiet);
            options.Stay(Act.Look, .86 * day + 8 * arousal);
            options.Stay(Act.Preen, (.18+2.7*p.FeatherNeed) * day * quiet);
            options.Stay(Act.Rest, quiet * (p.Night ? 42 : .14 + Math.Pow(p.Fatigue+.26*p.SleepDebt, 3) * 13));
            options.Stay(Act.Step, day * .72 * ready);
            if (p.Time - m.LastCall > 12)
                options.Stay(Act.Call,day*(ContactDrive(p,m)+4.5*p.Sound));
            options.Fly(Site.PerchA, day * ready * locationA * .36);
            options.Fly(Site.PerchB, day * ready * locationB * .36);
        }
        else
        {
            double leave = (p.Night ? 12 : .50) + p.Fatigue * .95 + arousal * 1.2;
            if(p.Last==Act.Fly)leave*=.18;
            if(p.Last==Act.Reward)leave+=.8;
            if(p.Last==Act.Look||m.RecentEfforts>=3)leave+=1.84;
            if(p.BowlHere||p.Here==Site.Water)leave*=.69;
            // A thirsty bird completes a drinking bout before returning to roost.
            // The urge already discounts water waiting to be absorbed.
            if(p.Night && p.Body.Active && p.Here==Site.Water && p.Thirst>.46)leave*=.035;
            if(!p.Night) options.Stay(Act.Idle,(p.Last==Act.Idle?.067:.55)*quiet);
            if(p.Here==Site.Box && !p.Night)options.Stay(Act.Inspect,.83/(1+m.RecentEfforts));
            options.Fly(Site.PerchA, locationA * leave);
            options.Fly(Site.PerchB, locationB * leave);
            options.Stay(Act.Look, .34 + arousal * 3);
        }

        if (p.Here == Site.Gate)
        {
            double investigate = (.85 + p.Boldness + p.Interest + p.GateSignal * 3) * ready;
            if (p.Last == Act.Fly)
                options.Stay(Act.Inspect, day * (9 + investigate * 6));
            else
            {
                double persistence = p.Last == Act.Inspect ? 7 : p.Slip ? 1.5 : .64;
                options.Stay(Act.Push, day * investigate * persistence * (.64+.74*m.Life.Persistence) / (1 + .95 * m.RecentEfforts));
            }
        }
        else if(p.Room.Domestic)
        {
            if(p.Room.Layout==4 && !p.Night && perched)
            {
                double fresh=Math.Clamp((p.Time-m.DoorTime)/170,.015,1);
                options.Fly(Site.Gate,ready*(fresh*(.37+.46*p.Interest)*(.62+p.Boldness)+20*p.GateSignal*p.GateSignal));
            }
        }
        else if (p.GateEnabled)
        {
            double recentGate = Math.Clamp((p.Time - m.Gate.LastVisit) / 95, .03, 1);
            options.Fly(Site.Gate, day * ready * (recentGate * (.035 + p.Interest * .13) +
                16 * p.GateSignal * p.GateSignal + m.Social.GateInterest));
        }

        if (p.Here == Site.Box)
        {
            // Approach does not guarantee contact. Recent unproductive efforts reduce persistence.
            double investigate = (.75 + p.Boldness + p.Interest + 1.5 * value + p.Offer * 3) * ready;
            if (p.Last == Act.Fly)
                options.Stay(Act.Inspect, day * (9 + investigate * 6));
            else
            {
                double persistence = p.Last == Act.Inspect ? 6 : p.Slip ? 1.5 : .63;
                if (p.Last == Act.Reward) persistence *= .12;
                if (p.Puzzle && p.Displaced!=0) persistence*=2.8;
                if (p.Puzzle && p.Last==Act.Push) options.Stay(Act.Inspect,day*(p.Displaced!=0?2.9:1.63));
                options.Stay(Act.Push, day * investigate * persistence * (.64+.74*m.Life.Persistence) / (1 + .90 * m.RecentEfforts));
                if (p.Last == Act.Push) options.Stay(Act.Inspect, .17 * day);
            }
        }
        else
        {
            options.Fly(Site.Box, day * ready * (recent * novelty + 16 * p.Offer * p.Offer +
                m.Social.BoxInterest));
        }

        if (p.BowlHere)
            options.Stay(Act.Peck, day * mealTime * (p.Last == Act.Fly ? 9 :
                (.95+Math.Max(0,p.Hunger-.19)*34)*Math.Exp(-.087*p.Mouthful))*quiet);
        else if (m.FoodKnown)
            options.Fly(m.KnownFood, day * mealTime * (.007 + hungry * hungry * 57) * quiet);
        else
        {
            double search = .5 * day * (.14 + hungry * hungry * 43) * quiet;
            options.Fly(Site.FoodLeft, search);
            options.Fly(Site.FoodRight, search);
        }

        // Prolonged deficits can wake a bird for a short visit to its familiar water dish.
        bool deficit=p.Room.Domestic && p.Night && p.Body.Active && p.Thirst>(p.Here==Site.Water?.46:.92);
        if (p.Here == Site.Water)
            options.Stay(Act.Drink,(deficit?2.5:day) * (p.Last == Act.Fly ? 10 : .19 + Math.Max(0,p.Thirst-.24) * 25));
        else
            options.Fly(Site.Water,(deficit?1.75:day) * (.005 + thirsty * thirsty * 55) * quiet);

        Intention response = options.Draw(choice);
        if (response.Act != Act.Push) return response;
        if(p.Puzzle&&p.Here==Site.Box)
        {
            var pick=Exploration.Choose(p.Displaced,m,stroke);
            return response with { Direction=pick.direction,Handle=pick.handle };
        }
        // Conditional on making contact. No access to the mechanism until the stroke is applied.
        return response with { Direction = stroke.Unit() < RightChoice(m, p.Here == Site.Gate) ? 1 : -1 };
    }

    internal static double RightChoice(Memory m, bool gate = false)
    {
        double box = m.Right.Probability - m.Left.Probability;
        double score = 8 * box + 2.8 * m.Social.BoxBias;
        if (gate)
        {
            var g = m.Gate;
            // A visually similar slider suggests an action. Direct latch experience displaces this prior.
            double evidence = g.Left.Positive + g.Left.Negative + g.Right.Positive + g.Right.Negative;
            double prior = .62 * box * Math.Exp(-.72 * evidence);
            score = 8 * (g.Right.Probability - g.Left.Probability + prior) + 2.8 * m.Social.GateBias;
        }
        return .045 + .91 / (1 + Math.Exp(-score));
    }

    internal static double Duration(Act action, bool night, Stream64 rng)
    {
        (double min, double max, double shape) = action switch
        {
            Act.Idle => (5, 48, 1.49),
            Act.Look => (1.1, 4.5, 1.35),
            Act.Preen => (6.2, 32, 1.35),
            Act.Rest when night => (24, 184, 1.1),
            Act.Rest => (15, 86, 1.58),
            Act.Step => (.55, .95, 1),
            Act.Fly => (1.1, 1.5, 1),
            Act.Call => (.54, 1.14, 1),
            Act.Inspect => (1.55, 4.25, 1.25),
            Act.Push => (1.63, 2.18, 1),
            Act.Reward => (1.62, 2.12, 1),
            Act.Drink => (1.9, 3.4, 1.2),
            _ => (1.64, 3.65, 1.12)
        };
        return min + (max - min) * Math.Pow(rng.Unit(), shape);
    }

    private readonly record struct Candidate(Act Act, Site Site, double End);

    private ref struct Pool(Sense sense, Memory memory, Span<Candidate> choices)
    {
        private int _count;
        private double _total;
        private readonly Site _here = sense.Here;
        private readonly Span<Candidate> _choices = choices;

        internal void Stay(Act act, double weight)
        {
            if(sense.Room.Domestic && sense.Body.Active)
            {
                var body=sense.Body;
                weight*=act switch {
                    Act.Call=>(1-.80*body.Breath)*(1-.60*body.Drowsy),
                    Act.Rest when sense.Night=>1-.81*body.Brightness,
                    Act.Rest=>(1+2.7*body.Drowsy+body.Recovery)*(1-.66*body.Load),
                    Act.Idle=>1-.45*body.Load,
                    Act.Look=>1+.88*body.Load,
                    Act.Step=>1+1.35*body.Load,
                    Act.Preen=>1-.35*body.Breath,
                    _=>1
                };
            }
            Add(act,_here,weight);
        }
        internal void Fly(Site target, double weight)
        {
            if (_here==target) return;
            var route=sense.Room.Between(_here,target);
            double practice=1-Math.Exp(-.24*memory.Path(_here,target,sense.Room.Domestic));
            double cost=route.Cost*(.39+.54*sense.Fatigue)*(1-.16*practice);
            double recent=1-Math.Exp(-sense.Settled/(target==sense.From ? 24 : 7));
            double urgency=Math.Max(sense.Hunger,sense.Thirst);
            double stay=_here is Site.PerchA or Site.PerchB ? .06 : .44;
            double settle=Math.Clamp(stay+recent+Math.Max(0,urgency-.56),.06,1);
            if(sense.Room.Domestic&&sense.Body.Active)
            {
                // Revisit experienced shelter. A brief gust does not trigger continuous shuttling.
                var body=sense.Body;
                bool shelter=target is Site.PerchA or Site.PerchB or Site.Sill or Site.Tree or Site.Desk;
                if(shelter)
                {
                    double remembered=memory.Shelter.Estimate(target,sense.Hour,sense.Time);
                    double here=memory.Shelter.Estimate(_here,sense.Hour,sense.Time);
                    double change=Math.Clamp((sense.Settled-13)/37,0,1)*body.Load;
                    weight*=Math.Exp(1.56*remembered+.75*change*Math.Max(0,remembered-here));
                    weight*=1+.54*change;
                    // A bird can remember a familiar landing without knowing whether
                    // the next unexplored branch is any cooler.
                    if(target>=Site.Sill)
                        weight*=1+(1.6+1.1*sense.Interest)*Math.Exp(-1.55*memory.Arrivals(target));
                }
                if(route.Mode==Passage.Flight && urgency<.64 && !sense.Recall)
                    weight*=(1-.50*body.Recovery)*(1-.28*body.Breath)*(1-.55*body.Drowsy);
            }
            Add(Act.Fly,target,weight*Math.Exp(-cost)*settle);
        }

        private void Add(Act act, Site site, double weight)
        {
            if (weight > 0) _choices[_count++] = new(act, site, _total += weight);
        }

        internal Intention Draw(Stream64 rng)
        {
            double x = rng.Unit() * _total;
            int i = 0;
            while (i < _count - 1 && x >= _choices[i].End) i++;
            return new(_choices[i].Act, _choices[i].Site);
        }
    }
}
