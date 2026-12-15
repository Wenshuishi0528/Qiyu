using static System.Math;

namespace Qiyu.Core;

/// <summary>Centre pitch, audible duration, following silence and end-to-end glide in semitones.</summary>
public readonly record struct Syllable(double Hz, double Seconds, double Gap, double Glide = 0);

/// <summary>
/// Dry mono source in physical time. A low-dimensional pressure-controlled oscillator
/// feeds a moving resonator. Registers, contours and filters are synthesis parameters,
/// not measurements of an individual syrinx. No bird's audio is sampled or stored here.
/// </summary>
public static partial class Phonation
{
    public const int Rate = 24000;
    private const int Block = 16;
    private const int MaxNotes = 16;
    private const int MaxSamples = 16 * Rate;

    private struct Noise
    {
        private ulong state;
        public Noise(ulong seed)
        {
            // Mix adjacent bird IDs before generating the first value.
            unchecked
            {
                seed += 0x9E3779B97F4A7C15UL;
                seed = (seed ^ (seed >> 30)) * 0xBF58476D1CE4E5B9UL;
                seed = (seed ^ (seed >> 27)) * 0x94D049BB133111EBUL;
                state = (seed ^ (seed >> 31)) | 1UL;
            }
        }
        public double Signed()
        {
            ulong x = state;
            x ^= x >> 12;
            x ^= x << 25;
            state = x ^ (x >> 27);
            return (unchecked(state * 2685821657736338717UL) >> 32) * (1.0 / 2147483648) - 1;
        }
        public double Around(double mean, double span) => mean + span * Signed();
        public bool Below(double probability) => Signed() < 2 * probability - 1;
    }

    // Private tables are read-only after type initialization. Linear interpolation
    // keeps pitch continuous between control blocks and avoids trigonometry per sample.
    private static readonly double[] Wave = Enumerable.Range(0,4097).Select(i => Sin(Tau*i/4096)).ToArray();
    private static double Osc(double phase)
    {
        double x = phase * 4096;
        int b = (int)x, k = b & 4095;
        return Wave[k] + (x - b) * (Wave[k+1] - Wave[k]);
    }
    private static double Unit(double x) => Clamp(x,0,1);
    private static double Ease(double x)
    {
        double u = Unit(x);
        return u * u * (3 - 2*u);
    }
    private static double Ratio(double semitones) => Exp(.0577622650466621 * semitones);
    private static double Air(double breath) => double.IsFinite(breath) ? Clamp(breath,.5,1) : .8;

    private readonly record struct Voice(bool Peach, double Register, double Mouth, double Grain,
        double Speed, double Bend, double Undulation)
    {
        public static Voice From(Species species,ulong identity)
        {
            Noise id = new(identity);
            return new(species == Species.PeachFaced, id.Around(1,.061), id.Around(1,.070),
                id.Around(1,.39), id.Around(1,.115), id.Signed(), id.Around(1,.23));
        }
    }

    // Keep the three former signals recognisable, including the double knock in #2.
    public static Syllable[] Motif(int id) => id switch
    {
        0 => [new(1244,.210,.068,2.33), new(1428,.283,0,-.87)],
        1 => [new(1379,.116,.060,-.72), new(1400,.110,.073,-.62), new(1090,.228,0,-3.59)],
        2 => [new(1387,.228,.064,6.29), new(1420,.245,0,-5.55)],
        _ => []
    };

    public static float[] Guide(Syllable[] notes) => Sing(notes, default, 1, 1, true);

    public static float[] Perform(Syllable[] notes, Species species, ulong identity, ulong take, double breath)
        => Sing(notes, Voice.From(species,identity), take, Air(breath), false);

    private static float[] Sing(Syllable[] notes, Voice voice, ulong take, double breath, bool guide)
    {
        if (notes is not {Length: >0 and <=MaxNotes}) return [];
        // The same motor command produces different results with less air and a
        // different tract. An imitator must hear that difference to compensate.
        Noise motor = new(take);
        Noise turbulence = new(take ^ 0x9368e53c2dUL);
        Span<Pulse> pulses = stackalloc Pulse[notes.Length];
        int cursor = (int)(Rate*.055);
        double air = breath;
        for (int i = 0; i < notes.Length; i++)
        {
            var (hz,duration,gap,glide) = notes[i];
            if (hz is not (>=380 and <=3200) || duration is not (>=.048 and <=1.6) ||
                gap is not (>=0 and <=3) || glide is not (>=-16 and <=16)) return [];
            if (!guide)
            {
                double offset = (voice.Peach?.93:.52) + (voice.Register-1)*7;
                hz *= Ratio(offset + .46*(air-.84) + motor.Around(0,.15) - .34*Log2(hz/1080));
                glide += motor.Around(.24*voice.Bend,.19);
                duration *= 1 + .26*(voice.Speed-1) - .05*(1-air) + motor.Around(0,.025);
                gap += motor.Around(.012*(1-air),.006);
            }
            int count = (int)Round(Rate*duration);
            pulses[i] = new(cursor,count,hz,glide,air,motor.Signed(),guide ? Kind.Human : Kind.Learned);
            cursor += count;
            if (i+1 < notes.Length)
            {
                gap = Max(.035,gap);
                cursor += (int)Round(gap*Rate);
                air = Clamp(air-.65*duration + gap*.97 + (gap>.14?.18:0),.43,breath);
            }
        }
        return Render(pulses, cursor, voice, ref turbulence);
    }

    public static float[] Call(Species species,ulong identity,ulong take,bool near,bool reply,double breath)
    {
        var voice = Voice.From(species,identity);
        var motor = new Noise(take ^ identity * 0x6f21UL);
        var turbulence = new Noise(take ^ 0x145bd1e611UL);
        double air = Air(breath);
        bool peach = voice.Peach;
        // A quiet murmur and a distant contact note have different registers and
        // gestures. A short answering inflection can end after its first syllable.
        int n = 1;
        if (motor.Below((reply?.20:peach?.66:.45)*air)) n++;
        if (n==2 && peach && !reply && motor.Below(.27*air)) n++;
        Span<Pulse> pulses = stackalloc Pulse[n];
        int cursor = (int)(Rate*.063);
        bool brisk = reply || motor.Below(peach?.58:.31);
        // Short answers tend to close downward. The principal register still
        // belongs to this individual, including during a sequence of replies.
        double centre = (near ? (peach?1860:1660) : (peach?2220:2910)) * voice.Register;
        double pitch = motor.Around(centre,(near?.091:.044)*centre);
        for (int i=0; i<n; i++)
        {
            double effort = Clamp(air * (1 - .067*i) * motor.Around(1,.074), .45, 1);
            bool shortNote = brisk || (n>1 && i==0);
            double seconds = (near ? (peach?.101:.148) :
                peach ? (shortNote?.127:.167) : (shortNote?.156:.333));
            seconds *= voice.Speed * (.74+.26*effort) * motor.Around(1,.16);
            int length = (int)Round(seconds*Rate);
            var kind = near ? Kind.Soft : shortNote ? Kind.Contact : Kind.Long;
            double direction = (reply ? -1.16 : i>0 ? .79 : .21) + motor.Around(0,1.09);
            double hz = pitch * Ratio((i>0 ? motor.Around(-.36,.92) : 0)+.8*(effort-.80));
            pulses[i] = new(cursor,length,hz,direction,effort,motor.Signed(),kind);
            cursor += length;
            if (i+1 < n) cursor += (int)(Rate*(peach?motor.Around(.076,.027):motor.Around(.132,.04)));
        }
        return Render(pulses,cursor,voice,ref turbulence);
    }

    private enum Kind { Human, Learned, Soft, Contact, Long }
    private readonly record struct Pulse(int First,int Count,double Hz,double Tilt,double Air,double Variation,Kind Type);
    private readonly record struct Frame(double Frequency,double Pressure,double Resonance,double Level,double Rough);
    private static float[] Render(ReadOnlySpan<Pulse> pulses,int end,Voice voice,ref Noise source)
    {
        int length = end + (int)(.073*Rate);
        if (length>MaxSamples) return [];
        var buffer = new float[length];
        foreach (var pulse in pulses)
            RenderPulse(buffer.AsSpan(pulse.First,pulse.Count),pulse,voice,ref source);
        return buffer;
    }

    private static Frame Control(Pulse note, Voice voice, int frame)
    {
        double t = frame/(double)Rate, tail = (note.Count-frame)/(double)Rate;
        double u = (double)frame/note.Count, turn = note.Variation;
        bool learner = note.Type == Kind.Learned;
        bool human = note.Type == Kind.Human;
        bool soft = note.Type == Kind.Soft;
        bool peach = voice.Peach;
        double flutter = Sin(t*Tau*(human?5.6:7.3*voice.Undulation)+turn*3);
        double pitch, pressure, envelope, resonance, roughness, level;
        if (learner || human)
        {
            envelope = Ease(Min(t/(human?.016:.017+.010*(1-note.Air)),tail/(human?.022:.033)));
            pressure = note.Air * (.86 + .14*Sin(PI*u)) * envelope;
            double bend = human ? .048*flutter + .036*Sin(Tau*u) :
                .105*flutter + .21*Sin(5.4*u+.4*turn) + .075*Sin(t*147+turn)
                -2.25*Exp(-t/.010)-2.70*Exp(-tail/.011);
            pitch = note.Hz * Ratio(note.Tilt*(u-.5)+bend);
            resonance = human ? 2340 : voice.Mouth*((peach?3890:3010) + 552*Sin(PI*u+.32));
            roughness = human ? .004 : (.015+.016*(1-pressure))*voice.Grain;
            level = (human?.29:.255) * (.94+.06*flutter);
        }
        else
        {
            double ripple = Sin(Tau*t*(peach?62:38)*voice.Undulation + 5*turn);
            double tremor = Sin(Tau*t*(peach?103:67) + 3*u);
            double trill = (.012*ripple + .005*tremor)*voice.Grain;
            envelope = Ease(Min(t/(peach?.013:.021),tail/(peach?.024:.047)));
            pressure = envelope * (.53+.61*note.Air) * (1-.19*u+.077*ripple+.028*tremor);
            double contour;
            // Irregular bursts at the edge of voicing add a small catch in the
            // air stream. They follow pressure rather than an independent LFO.
            double fall=(u-.37-.13*turn)*12;
            double stumble = Ease((turn+.12)*1.8)*Exp(-fall*fall);
            double chirr = .5+.5*Sin(2*PI*(26*t+11*t*u+turn)+Sin(11*u));
            pressure *= (1-.39*stumble) * (1-.16*chirr);
            double voiceDip = .86+.14*Ease(u/.36)-.21*stumble;
            if (soft)
            {
                double inflection = .35+.13*voice.Bend+.11*turn;
                double peep = .77 + .31*Ease(u/inflection) - (.19+.09*turn)*Ease((u-inflection)/(1.05-inflection));
                double roll = .94 + .088*Sin(7*u+.17) - .11*Ease(u/.78) + .2*Ease((u-.45)/.39);
                contour = peep + (roll-peep)*Ease(turn+.5) + .036*Sin(14*u+turn) + trill;
            }
            else if (peach)
            {
                // Sharp, compact chatter with a bright moving second partial.
                contour = .82 + .224*Ease(u/.245) - .106*Ease((u-.36)/.4) +
                    .058*Sin((10+turn*3)*u + 1.5*turn) + trill*1.9 + .12*turn*Ease((u-.4)/.5);
            }
            else if (note.Type==Kind.Long)
            {
                // Rising attack, plateau and an individual fall at release.
                contour = .625 + .42*Ease((u-.063)/(.29+.074*voice.Bend+.049*turn)) -
                    (.147+.115*turn)*Ease((u-.56-.11*turn)/.39) + .024*flutter + .014*Sin((29+4*turn)*u) + trill*.68;
            }
            else
                contour = .89 + .156*Ease(u/.26) - (.186+.156*turn)*Ease((u-.39)/.61) + .019*flutter + trill*.85;
            pitch = note.Hz * contour * Ratio(note.Tilt*(u-.5)-.56*stumble+.29*Sin(14*u+turn));
            double mouth = .18 + .62*pressure + .17*Sin(u*7+turn*.61);
            resonance = voice.Mouth*((peach?3750:2510) + (peach?1140:842)*mouth);
            roughness = ((soft?.147:peach?.255:.111)+.17*stumble)*voice.Grain + .098*(1-envelope);
            level = (soft?.15:peach?.19:.211)*(.67+.33*note.Air)*(.94+.062*flutter)*voiceDip;
        }
        return new(Clamp(pitch,340,3720)/Rate,pressure,2*.853*Cos(Tau*resonance/Rate),level*envelope,roughness);
    }

    private static void RenderPulse(Span<float> dst,Pulse note,Voice voice,ref Noise source)
    {
        bool human = note.Type==Kind.Human, song = note.Type==Kind.Learned;
        bool peach = voice.Peach && !song;
        double h2 = human?.052:song?(voice.Peach?.246:.168):peach?.87:.18;
        double h3 = human?.007:song?.083:peach?.31:.092;
        double h4 = human?0:song?.044:peach?.14:.055;
        double direct = human?1:song?.96:peach?.61:.81;
        double filter = human?.025:song?.32:peach?.94:.61;
        double phase=.5+.5*source.Signed(), amp=.024;
        double r0=0,r1=0,lp=0;
        // In subdued calls an intermittently unstable pulse can produce a
        // weak subharmonic. Track its phase through adjacent source cycles.
        bool soft=note.Type==Kind.Soft;
        double irregular=soft?.17+.27*Ease(.5+note.Variation):0;
        double slow=.5*phase;
        var a = Control(note,voice,0);
        for (int k=0;k<dst.Length;k+=Block)
        {
            int n = Min(Block,dst.Length-k);
            var b = Control(note,voice,k+n);
            double step=1.0/n;
            double freq=a.Frequency, pressure=a.Pressure, pole=a.Resonance, gain=a.Level;
            double df=(b.Frequency-freq)*step, dp=(b.Pressure-pressure)*step;
            double dr=(b.Resonance-pole)*step, dg=(b.Level-gain)*step;
            // Only include the upper harmonics below Nyquist, with a soft transition.
            double subGain = soft ? irregular*(.62+.38*Sin(.006*k+note.Variation)) : 0;
            double third = h3 * Unit((.498-3*freq)*20);
            double fourth = h4 * Unit((.493-4*freq)*16);
            for (int j=0;j<n;j++)
            {
                double noise=source.Signed();
                lp += .38*(noise-lp);
                // Pressure gates a self-excited amplitude with a finite attack.
                amp += (.033*(pressure-.18-amp*amp)*amp + .000067);
                phase += freq * (1+.036*a.Rough*lp);
                if (phase>=1) phase--;
                double s=Osc(phase), c=Osc(phase+.25);
                double sin2=2*s*c;
                double partials=s + h2*sin2*(.71+.3*pressure)
                    + third*s*(3-4*s*s) + fourth*(2*sin2*(1-2*s*s));
                if(soft)
                {
                    slow+=.5*freq*(1+.057*lp);
                    if(slow>=1)slow--;
                    partials+=subGain*Osc(slow)*(1-.57*s);
                }
                double flow = amp*partials + a.Rough*(noise-.74*lp);
                double tract = .147*flow + pole*r1 - (.853*.853)*r0;
                r0=r1;
                r1=tract;
                dst[k+j] = (float)Clamp(gain*(direct*flow + filter*tract),-.93,.93);
                freq+=df;
                pressure+=dp;
                pole+=dr;
                gain+=dg;
            }
            a=b;
        }
    }

    // Gape anticipates voiced onset by a few milliseconds. The chest uses a slower
    // window to approximate inspiration before the call, then drops on exhalation.
    public static double Gape(float[] pcm,double seconds)
    {
        if (!Inside(pcm,seconds)) return 0;
        int at = (int)(seconds*Rate);
        double early = Level(pcm,at-240,at+366), next = Level(pcm,at+366,at+815);
        return Unit(5.7*early+1.9*next);
    }
    public static double Chest(float[] pcm,double seconds)
    {
        if (!Inside(pcm,seconds)) return 0;
        int at=(int)(seconds*Rate);
        double now=Level(pcm,at-1230,at+360), ahead=Level(pcm,at+360,at+2530);
        return Unit(5.1*ahead + 1.6*now);
    }
    private static bool Inside(float[] pcm,double seconds) =>
        pcm is {Length:>0} && seconds>=0 && seconds*Rate<pcm.Length;
    private static double Level(float[] pcm,int begin,int end)
    {
        double power=0;
        int last=Min(end,pcm.Length);
        for(int i=Max(0,begin);i<last;i+=3)power+=(double)pcm[i]*pcm[i];
        return Sqrt(3*power/(end-begin));
    }
}
