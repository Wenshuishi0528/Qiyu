using System.Text.Json.Serialization;
using static System.Math;
namespace Qiyu.Core;

public sealed class LearnedPhrase
{
    public int Id {get;set;}
    public int Preset {get;set;}=-1;
    public Syllable[] Heard {get;set;}=[];
    public Syllable[] Gesture {get;set;}=[];
    public int Contacts {get;set;}
    public int Peers {get;set;}
    public int Practices {get;set;}
    public int Compared {get;set;}
    public int Span {get;set;}
    public double Retention {get;set;}
    public double Last {get;set;}
    public double Rehearsed {get;set;}=-600;
    public double? PitchError {get;set;}
    public double? TimeError {get;set;}
    public VoiceTake? First {get;set;}
    public VoiceTake? Latest {get;set;}
    public bool Valid(State s)=>Id>0&&Preset is >=-1 and <=2&&Contacts>0&&Peers>=0&&Peers<=Contacts&&
        Practices>=Compared&&Compared>=0&&Last<=s.Time&&Rehearsed<=s.Time&&Retention is >=0 and <=1&&
        Heard is {Length:>=2 and <=10}&&Gesture?.Length==Heard.Length&&Heard.All(VoicePath.Safe)&&Gesture.All(VoicePath.Safe)&&
        Span>=2&&Span<=Heard.Length&&(First==null||First.Valid(s))&&(Latest==null||Latest.Valid(s));

    internal static double Cents(double a,double b)=>1200*Log2(a/b);
    internal double Difference(Syllable[] obs)
    {
        if(obs.Length!=Heard.Length)return 1e6;
        double diff=0;
        for(int i=0;i<obs.Length;i++)
        {
            var a=obs[i];var b=Heard[i];
            diff+=Abs(Cents(a.Hz,b.Hz)) + 1000*Abs(a.Seconds-b.Seconds) + 800*Abs(a.Gap-b.Gap)+35*Abs(a.Glide-b.Glide);
        }
        return diff/obs.Length;
    }
    internal double Recall(double time)
    {
        // Retain well rehearsed material over a longer interval. The clock here is lived time.
        double age=Max(0,time-Max(Last,Rehearsed));
        return Retention*(.16+.84*Exp(-age/(4200+8100*Min(48,Contacts+Compared))));
    }
    internal void Store(Syllable[] sound,double now,double confidence,bool peer)
    {
        double interval=Contacts==0?1:1-Exp(-(now-Last)/8);
        double strength=Recall(now);
        Retention=Clamp(strength+(1-strength)*(.06+.33*interval)*confidence,0,1);
        Last=now;Contacts++;if(peer)Peers++;
        // Repetitions refine the percept, never the motor programme.
        double alpha=Contacts==1?1:confidence*(peer?.09:.32);
        for(int i=0;i<Heard.Length;i++)
        {
            var x=Heard[i];var u=sound[i];
            Heard[i]=new(x.Hz+(u.Hz-x.Hz)*alpha,x.Seconds+(u.Seconds-x.Seconds)*alpha,
                x.Gap+(u.Gap-x.Gap)*alpha,x.Glide+(u.Glide-x.Glide)*alpha);
        }
    }
    internal void Update(VoiceTake take,Syllable[] own,State state)
    {
        if(!state.Learning)return;
        Practices++;
        Rehearsed=state.Time;
        First??=take;Latest=take;
        if(own.Length!=Span){PitchError=TimeError=null;return;}
        int offset=Gesture.Length-Span;
        double cents=0,ms=0;
        double learn=(state.Species==Species.PeachFaced?.32:.43)+.07*(1-state.Maturity);
        for(int j=0;j<Span;j++)
        {
            int k=j+offset;
            var t=Heard[k];var heard=own[j];var move=Gesture[k];
            double error=Cents(t.Hz,heard.Hz);
            cents+=Abs(error);ms+=1000*(Abs(t.Seconds-heard.Seconds)+Abs(t.Gap-heard.Gap));
            Gesture[k]=new(Clamp(move.Hz*Pow(2,Clamp(learn*error,-156,156)/1200),475,2480),
                Clamp(move.Seconds+Clamp(learn*(t.Seconds-heard.Seconds),-.046,.046),.087,.89),
                k==Heard.Length-1?0:Clamp(move.Gap+Clamp(learn*(t.Gap-heard.Gap),-.042,.042),.052,.56),
                Clamp(move.Glide+learn*(t.Glide-heard.Glide),-8,8));
        }
        Compared++;PitchError=cents/Span;TimeError=ms/(2*Span-1);
        Retention+=.06*(1-Retention);
        // Rehearse a short suffix, then extend it as feedback improves.
        if(Span<Heard.Length&&((PitchError<185&&TimeError<90)||Compared%5==0))
            Span=Min(Heard.Length,Span+(state.Species==Species.PeachFaced?1:2));
    }
}
public sealed class SongBook
{
    public List<LearnedPhrase> Phrases {get;set;}=[];
    public int Serial {get;set;}
    public int Working {get;set;}
    public int PendingId {get;set;}
    public long NextTry {get;set;}=-1;
    public int LastTaught {get;set;}
    public int LatestId {get;set;}
    public int Unclear {get;set;}
    [JsonIgnore] public LearnedPhrase? Latest=>Phrases.Find(x=>x.Id==LatestId);
    internal bool Valid(State s)=>Phrases is {Count:<=8}&&Phrases.All(x=>x!=null&&x.Valid(s)&&x.Id<=Serial)&&
        Phrases.Select(x=>x.Id).Distinct().Count()==Phrases.Count&&
        (Working==0||s.VoiceNow!=null&&Phrases.Exists(x=>x.Id==Working))&&
        (LastTaught==0||Phrases.Exists(x=>x.Id==LastTaught))&&(LatestId==0||Latest!=null)&&(PendingId==0||Phrases.Exists(x=>x.Id==PendingId));
    internal LearnedPhrase? Keep(State s,Syllable[] obs,int key,bool peer,double quality)
    {
        if(!s.Learning||obs.Length is <2 or >10||!obs.All(VoicePath.Safe))return null;
        var item=Phrases.Where(x=>x.Preset==key).MinBy(x=>x.Difference(obs));
        if(item==null||key<0&&item.Difference(obs)>125)
        {
            if(Phrases.Count>=8)
            {
                var old=Phrases.Where(x=>x.Preset<0 && x.Id!=Working && x.Id!=PendingId && x.Id!=LastTaught).MinBy(x=>x.Recall(s.Time));
                if(old==null)return null;
                Phrases.Remove(old);
            }
            var motor=new Syllable[obs.Length];
            for(int i=0;i<motor.Length;i++)
            {
                // The initial motor pattern comes from this individual's own range.
                var baseHz=s.Species==Species.PeachFaced?1520:1260;
                motor[i]=new(baseHz*(1+.087*Sin(((int)(s.Seed%711)+i)*1.71)),.16+.033*Cos(i*3.2),i==motor.Length-1?0:.089,Sin(i*2)*1.7);
            }
            item=new(){Id=++Serial,Preset=key,Heard=(Syllable[])obs.Clone(),Gesture=motor,Span=Min(obs.Length,3)};
            Phrases.Add(item);
        }
        item.Store(obs,s.Time,quality,peer);
        LatestId=item.Id;
        if(!peer&&key<0)
        {
            LastTaught=PendingId=item.Id;
            NextTry=s.Ticks+(long)s.Vocal.Range(205,650);
        }
        return item;
    }
}
public sealed partial class State
{
    public DemoTrace? Demo {get;set;}
    public SongBook Songs {get;set;}=new();
}

public sealed record DemoTrace(Syllable[] Notes,long Due,double Confidence)
{
    public bool Valid(State s)=>Notes is {Length:<=10}&&Notes.All(VoicePath.Safe)&&Due>s.Ticks&&Due<=s.Ticks+480&&Confidence is >=0 and <=1;
}
public sealed partial class Habitat
{
    internal void Demonstration(float[] wave,double gain)
    {
        var atEar=HumanSignal(wave,gain);
        var tones=Phonation.Hear(atEar);
        if(tones.Length is <2 or >10||!tones.All(VoicePath.Safe)||S.Night||S.Action is Act.Rest or Act.Call)tones=[];
        S.Demo=new(tones,S.Ticks+Math.Clamp((wave.Length+399)/400,1,480),VoicePath.Audible(atEar,S.EarNoise));
        if(S.Action is Act.Idle or Act.Look&&!S.Night&&S.Meeting==Encounter.None&&S.Digestion.Posture==0)
        {
            Orient(Attention.Whistle,.69);
            if(S.Lid==0&&S.GateLid==0)S.Length=Max(S.Length,(int)(S.Demo.Due-S.Started)+2);
        }
    }
    private void FinishDemo()
    {
        if(S.Demo is not {} d)return;
        if(!S.SongLearning||S.Night||S.Action is Act.Call or Act.Rest){S.Demo=null;return;}
        if(S.Ticks<d.Due)return;
        S.Demo=null;
        var tones=d.Notes;
        if(tones.Length<2)
        {
            S.Songs.Unclear++;
            Log("masked","这遍没有分清音节");return;
        }
        M.Whistles++;
        S.Auditory=Max(S.Auditory,.76);
        if(S.Action is Act.Idle or Act.Look or Act.Preen)Orient(Attention.Whistle,.83);
        var phrase=S.SongLearning?S.Songs.Keep(S,tones,-1,false,d.Confidence*(S.Action==Act.Fly?.43:.91)):null;
        if(phrase==null)return;
        Log("lesson",$"听清了一段 {tones.Length} 音的口哨");
    }

    private bool TryRehearsal()
    {
        var b=S.Songs;
        if(S.Demo!=null||!S.SongLearning||b.NextTry<0||S.Ticks<b.NextTry||S.Time-M.LastCall<9||
            S.Recall||S.Night||S.Space.Domestic&&S.Thermal.Load>.74||!CanAnswer||S.Fatigue>.79||S.Mouthful!=0)return false;
        if(b.Phrases.Find(t=>t.Id==b.PendingId) is not {} p||p.Preset>=0||S.Time-p.Last>720){b.NextTry=-1;b.PendingId=0;return false;}
        double willing=.40+.36*p.Recall(S.Time)+.16*M.Life.Confidence-.24*S.Fatigue;
        if(S.Vocal.Unit()<willing){b.NextTry=-1;return true;}
        b.NextTry=S.Ticks+(int)S.Vocal.Range(320,1130);return false;
    }
    private Syllable[] SelectSong()
    {
        var book=S.Songs;
        book.Working=0;
        if(!S.SongLearning||S.Answering||S.Night||S.Mouthful>0)return [];
        LearnedPhrase? chosen=null;
        var newest=book.Phrases.Find(x=>x.Id==book.PendingId);
        if(newest is {Preset:<0}&&S.Time-newest.Last<720&&
           (book.NextTry==-1||S.Vocal.Unit()<.76))chosen=newest;
        if(chosen==null)
        {
            // The quiet contact repertoire competes with remembered songs.
            double total=.36;
            foreach(var p in book.Phrases)
            {
                double weight=p.Recall(S.Time)*(.72+2.7*Exp(-(S.Time-p.Last)/17));
                total+=weight;
                if(S.Vocal.Unit()*total<weight)chosen=p;
            }
        }
        if(chosen==null)
        {
            // Pre-0.15 supplied melodies keep their historic counts and can seed a first re-hearing.
            var old=M.Voice;
            for(int i=0;i<3;i++)
                if(old.Strength[i]>0&&!book.Phrases.Any(t=>t.Preset==i)&&S.Vocal.Unit()<old.Strength[i])
                {
                    chosen=book.Keep(S,Phonation.Hear(VoicePath.Signals[i]),i,false,old.Strength[i]);
                    break;
                }
        }
        if(chosen==null)return [];
        S.Motif=chosen.Preset;
        book.Working=chosen.Id;
        if(chosen==newest&&chosen.Preset<0)
        {
            book.NextTry=-1;
            if(S.Time-chosen.Last<590&&chosen.Compared<24)
                book.NextTry=S.Ticks+(int)S.Vocal.Range(780,2200);
            else book.PendingId=0;
        }
        return chosen.Gesture[^chosen.Span..];
    }
    private void Feedback()
    {
        var book=S.Songs;
        var p=book.Phrases.Find(x=>x.Id==book.Working);
        book.Working=0;
        if(!S.Learning||!S.SongLearning||S.VoiceNow is not {} take||p==null)return;
        var own=Phonation.Hear(Phonation.Transmit(take.Dry,.041,S.EarNoise,take.Take+1597));
        p.Update(take,own,S);
        if(p.Preset>=0)
        {
            var v=M.Voice;
            v.Practice[p.Preset]++;
            if(p.PitchError is {} dev)v.Coordination[p.Preset]=Exp(-dev/240-(p.TimeError??200)/220);
        }
    }
}

public sealed partial class Flock
{
    public void Teach(float[] wave,bool soft=false)
    {
        var gain=soft?.13:1;
        if(wave.Length is <=0 or >192000)throw new ArgumentOutOfRangeException(nameof(wave));
        First.Demonstration(wave,gain);
        Second?.Demonstration(wave,gain);
    }
}
