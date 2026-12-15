using System.Text.Json.Serialization;

namespace Qiyu.Core;

public enum Encounter { None, Invite, Consider, Receive, Groom, Decline, Withdraw }

public sealed partial class SocialMemory
{
    public ulong? Partner {get;set;}
    public double Trust {get;set;}=.30;
    public double Affinity {get;set;}=.35;
    public double RecentFriction {get;set;}
    public double CrownNeed {get;set;}=.68;
    public int Requests {get;set;}
    public int Declines {get;set;}
    public int Given {get;set;}
    public int Received {get;set;}
    public int Replies {get;set;}
    public int Interrupted {get;set;}
    public long LastEncounter {get;set;}=-6000;
    public double Guidance {get;set;}=.45;
    public double Witness {get;set;}
    public int Examples {get;set;}

    internal void Result(bool good,double scale)
    {
        Trust+=scale*((good?1:0)-Trust);
        Affinity+=scale*.70*((good?1:.09)-Affinity);
        RecentFriction=good?RecentFriction*.5:Math.Min(1,RecentFriction+scale);
    }
    internal bool ValidBond()=>CrownNeed is >=0 and <=1 && Trust is >=0 and <=1 && Affinity is >=0 and <=1 &&
        RecentFriction is >=0 and <=1 && Guidance is >=0 and <=1 &&
        Requests>=0&&Declines>=0&&Given>=0&&Received>=0&&Replies>=0;
}

public sealed partial class State
{
    public Encounter Meeting {get;set;}
    public Stream64 Relations {get;set;}=new();
    public int SharedTicks {get;set;}
    public int NextOpportunity {get;set;}
    public long ReplyUntil {get;set;}=-1;
    public long ReplyAfter {get;set;}
    public bool Answering {get;set;}
    [JsonIgnore] public bool Mutual=>Meeting is Encounter.Groom or Encounter.Receive;
    [JsonIgnore] public double Approach=>!Mutual?0:Ease(.02,.25,Progress)*(1-Ease(.74,.98,Progress));
    [JsonIgnore] public double NearShift=>-Seat*(Species==Species.PeachFaced?.336:.166)-StepOrigin;
    [JsonIgnore] public double Interaction=>!Mutual?0:Ease(.25,.37,Progress)*(1-Ease(.63,.74,Progress));
    [JsonIgnore] public string? MeetingName=>Meeting switch
    {
        Encounter.Invite=>"邀伴",Encounter.Consider=>"侧看",Encounter.Groom=>"互理",Encounter.Receive=>"低头",
        Encounter.Decline=>"退让",Encounter.Withdraw=>"收身",_=>null
    };
}

public sealed partial class Habitat
{
    internal void Recognize(ulong peer)
    {
        if(M.Social.Partner is {} old && old!=peer)M.Social=new();
        M.Social.Partner=peer;
        if(S.Relations.Value==0)S.Relations.Value=S.Seed ^ 0x97B561D72151UL;
    }

    internal bool Available=>S.Digestion.Posture==0 && S.Place is Site.PerchA or Site.PerchB && S.Action is Act.Idle or Act.Look &&
        S.Alert<.34 && !S.Night && S.Hunger<.70 && S.Thirst<.70 && S.OfferSignal<.3 && S.GateSignal<.3;

    internal double ApproachScore()
    {
        var social=M.Social;
        double history=.11+.48*social.Trust+.26*social.Affinity+.15*social.Familiarity;
        return Math.Clamp(history*(.43+.72*M.Life.Sociability)*(1-.73*social.RecentFriction)
            *(1-.67*S.Fatigue)*(1-.6*S.Alert),.015,.94);
    }
    internal void Meet(Encounter phase,int length)
    {
        S.Meeting=phase;
        S.Started=S.Ticks;S.Length=length;S.Action=Act.Idle;S.Destination=S.Place;
        S.StepDistance=0;
        S.Watching=null;S.WatchTicks=S.MotionTicks=0;
        S.ReplyUntil=-1;
        S.SharedTicks=S.NextOpportunity=0;
    }
    internal void EndMeeting(bool disrupted)
    {
        var m=M.Social;
        if(disrupted){S.StepOrigin=S.StepX;m.Interrupted++;}
        else if(S.Mutual)
        {
            if(S.Meeting==Encounter.Groom){m.Given++;Log("groom-peer","为同伴梳理头颈的羽毛");}
            else {m.Received++;m.CrownNeed*=.32;Log("receive","低下头，让同伴帮忙理羽");}
            if(S.Learning)m.Result(true,.17);
        }
        m.LastEncounter=S.Ticks;
        S.Meeting=Encounter.None;
        Begin(new(Act.Look,S.Place));
    }

    private bool CanAnswer=>S.Place is Site.PerchA or Site.PerchB or Site.Sill or Site.Tree or Site.Desk &&
        S.Digestion.Posture==0 && S.Action is Act.Idle or Act.Look && S.Alert<.34 && !S.Night &&
        S.Meeting==Encounter.None&&S.Hunger<.7&&S.Thirst<.7&&S.OfferSignal<.3&&S.GateSignal<.3;
    internal void HearPeer()
    {
        var m=M.Social;
        if(!CanAnswer||S.Time-M.LastCall<15)return;
        Orient(Attention.Companion,.32);
        if(S.Relations.Unit()>.12+.58*ApproachScore())return;
        S.ReplyAfter=S.Ticks+(int)S.Relations.Range(26,98);
        S.ReplyUntil=S.ReplyAfter+67;
        Orient(Attention.Companion,.54);
    }
    internal bool Reply()
    {
        if(S.ReplyUntil<S.Ticks||S.ReplyAfter>S.Ticks||!CanAnswer||S.Time-M.LastCall<15)return false;
        S.ReplyUntil=-1;S.Answering=true;
        M.Social.Replies++;
        if(S.Learning)M.Social.Result(true,.028);
        Log("duet","听见同伴后回应了一声");
        return true;
    }

    internal void LearnFromWitness(bool correct,int dir)
    {
        var m=M.Social;
        if(S.Learning&&Math.Abs(m.Witness)>.15)
        {
            bool reliable=(dir==Math.Sign(m.Witness))==correct;
            m.Guidance+=.19*((reliable?1:0)-m.Guidance);
        }
        m.Witness=0;
    }
}

public sealed partial class Flock
{
    private void Coordinate(Habitat second)
    {
        var x=First.S;var y=second.S;
        bool quiet=View==Exposure.Full&&x.Place==y.Place && First.Available && second.Available;
        if(x.Meeting!=Encounter.None)
        {
            bool upset=!quiet;
            bool last=x.Ticks-x.Started>=x.Length-1;
            if(!upset&&!last)return;
            if(!upset && x.Meeting is Encounter.Invite or Encounter.Consider)
            {
                var ask=x.Meeting==Encounter.Invite?First:second;
                var answer=ask==First?second:First;
                double accept=answer.ApproachScore()+.10*answer.S.Memory.Life.Sociability;
                if(answer.S.Relations.Unit()<accept)
                {
                    int n=(int)answer.S.Relations.Range(365,684);
                    ask.Meet(Encounter.Receive,n);answer.Meet(Encounter.Groom,n);
                }
                else
                {
                    answer.S.Memory.Social.Declines++;
                    if(ask.S.Learning)ask.S.Memory.Social.Result(false,.045);
                    ask.Meet(Encounter.Withdraw,69);answer.Meet(Encounter.Decline,69);
                    answer.Log("decline","侧过头，留出一点距离");
                }
                return;
            }
            First.EndMeeting(upset);second.EndMeeting(upset);
            return;
        }
        if(!quiet||x.ReplyUntil>=x.Ticks||y.ReplyUntil>=y.Ticks)
        {
            x.SharedTicks=y.SharedTicks=0;
            return;
        }
        if(x.Ticks-x.Memory.Social.LastEncounter<60*45||y.Ticks-y.Memory.Social.LastEncounter<60*45)return;
        static bool Invite(Habitat bird)
        {
            var s=bird.S;
            if(s.NextOpportunity==0)s.NextOpportunity=(int)s.Relations.Range(122,496);
            if(++s.SharedTicks<s.NextOpportunity)return false;
            s.SharedTicks=s.NextOpportunity=0;
            return s.Relations.Unit()<bird.ApproachScore()*(.28+s.Memory.Social.CrownNeed);
        }
        bool lead=Invite(First),other=Invite(second);
        if(!lead&&!other)return;
        var invite=lead&&(!other||x.Relations.Unit()<.5)?First:second;
        var peer=invite==First?second:First;
        int ticks=(int)invite.S.Relations.Range(68,132);
        invite.Meet(Encounter.Invite,ticks);peer.Meet(Encounter.Consider,ticks);
        invite.S.Memory.Social.Requests++;
        invite.Log("ask","向同伴低头，等待回应");
    }

    private static bool Compatible(State a,State? b)
    {
        if(b==null)return a.Meeting==Encounter.None;
        if(a.Meeting==Encounter.None)return b.Meeting==Encounter.None;
        return a.Place is Site.PerchA or Site.PerchB && a.Place==b.Place && a.Action==Act.Idle && b.Action==Act.Idle &&
            a.Ticks-a.Started==b.Ticks-b.Started && a.Length==b.Length &&
            (a.Meeting,b.Meeting) is (Encounter.Invite,Encounter.Consider) or (Encounter.Consider,Encounter.Invite)
            or (Encounter.Groom,Encounter.Receive) or (Encounter.Receive,Encounter.Groom)
            or (Encounter.Decline,Encounter.Withdraw) or (Encounter.Withdraw,Encounter.Decline);
    }
}
