using Godot;
using System;
using System.IO;
using System.Collections.Generic;
using Qiyu.Core;
namespace Qiyu;

public partial class Main
{
    private readonly List<string> checks=new();
    private readonly Queue<(string Title, Action Action, int Frames)> suite=new();
    private int wait;
    private string shot="",waiting="",fatal="";
    private float maxContact;
    private int contacts;
    private bool existing;
    private string beforeTest="";
    private void Require(bool ok,string text)
    {
        if(ok){checks.Add("PASS "+text);return;}
        fatal=text;checks.Add("FAIL "+text);
        throw new InvalidOperationException(text);
    }
    private void Click(string id)
    {
        var pos=ui.CenterOf(id);
        Require(pos.Length()>0&&ui.Hit(pos)==id,"hit "+id);
        using var b=new InputEventMouseButton{ButtonIndex=MouseButton.Left,Position=pos,Pressed=true};
        _Input(b);b.Pressed=false;_Input(b);
    }
    private void Until(Func<State,bool> ok,int timeout,string cue="")
    {
        if(cue!="")Do(cue);
        var s=Live.S;
        var start=s.Time;
        while(!ok(s)&&s.Time-start<timeout)
        {
            Evolve(1d/30);
            if(cue!=""&&((s.Ticks-(long)(start*60))%1440)<2)Do(cue);
        }
        Require(ok(s),$"reached {s.Action} at {s.Place}, t={s.Time:f2}");
        View.Snap();ui.Toast("",0);
    }
    private void Run(string title,Action act,int hold=5)=>suite.Enqueue((title,act,hold));
    private void BeginChecks()
    {
        Directory.CreateDirectory(qa);
        using (var mark=GD.Load<Texture2D>("res://Mark.svg").GetImage())mark.SavePng(Path.Combine(qa,"Mark.png"));
        checks.Add($"Read archive={Storage.Restored} ticks={Live.S.Ticks} shots={Reel.HasReel}");
        existing=Storage.Restored;
        if(Array.IndexOf(OS.GetCmdlineUserArgs(),"--legacy-check")>=0)
        {
            Run("imported",()=>{
                Require(existing&&Family.Second!=null&&Family.First.S.Ticks>300000&&Lib.Places.Count==4&&Reel.HasReel,"v0.13 paired checkpoint");
                Require(Family.Climate.Valid()&&Live.S.Digestion!=null,"v0.13 climate and body");
                Evolve(10);Commit();Require(Storage.CanWrite,"v0.18 saves after migration");
                Require(SetHome(Lib.Places[1])&&Family.First.S.Species==Species.PeachFaced,"v0.13 lovebird migrated");
                Require(SetHome(Lib.Places[0])&&Family.Second!=null,"reopen upgraded home");
            },12);
            return;
        }
        if(Array.IndexOf(OS.GetCmdlineUserArgs(),"--field-ui")>=0){FieldChecks();return;}
        if(existing)
        {
            Run("recovered",()=>{Require(View.Wide&&View.BackgroundBlur,"wide with saved blur on restart");Require(Reel.HasReel,"replay restored");Require(Family.Second!=null,"second restored");Do("replay");},40);
            Run("reopened",()=>{Do("stop");Do("journal");},8);
            return;
        }
        Run("firstCage",()=>Require(Live.S.Layout==3,"new home starts in cage"),12);
        Run("",()=>{Do("layout0");Require(Live.S.Layout==0,"legacy layout retained");ui.Toast("",0);});
        Run("start",()=>{Require(View.Wide&&!View.BackgroundBlur,"wide and clear by default");Evolve(1.42);},15);
        Run("",()=>{Click("wide");Require(!View.Wide,"switch to follow");View.Snap();});
        Run("step",()=>Until(s=>s.Action==Act.Step&&s.Progress>.37,3600));
        Run("rest",()=>Until(s=>s.Action==Act.Rest&&s.Progress>.4,3600));
        Run("preen",()=>Until(s=>s.Action==Act.Preen&&s.Progress>.38,3600));
        Run("fly",()=>Until(s=>s.Action==Act.Fly&&s.Mode==Passage.Flight&&s.Progress>.53,3600));
        Run("husk",()=>Until(s=>s.Action==Act.Peck&&s.Progress>.71,3600));
        Run("drink",()=>Until(s=>s.Action==Act.Drink&&s.Reach==1,3600));
        Run("stroke",()=>Until(s=>s.Action==Act.Push&&s.Place==Site.Box&&s.BillContact&&s.Progress>.47,240,"offer"));
        Run("open",()=>Until(s=>s.Action==Act.Push&&s.Lid!=0&&s.Progress>.68,240,"offer"));
        Run("reward",()=>Until(s=>s.Action==Act.Reward&&s.Reach==1,240,"offer"));
        Run("journal",()=>{Evolve(3.2);Click("journal");},10);
        Run("biography",()=>{Click("past");Require(Live.S.Memory.Life.EarlyMinutes==720,"early life");});
        Run("",()=>Click("profile"));
        Run("replay",()=>Click("replay"),58);
        Run("",()=>Click("stop"));
        Run("",()=>Click("lab"));
        Run("",()=>{beforeTest=Family.Save();Click("forget");});
        Run("",()=>Click("speed12"));
        Run("lab",()=>Evolve(3));
        Run("",()=>{Click("exit");Require(!Testing&&Speed==1&&Family.Save()==beforeTest,"lab isolation and return");});
        Run("room",()=>{Click("room");Do("far");View.Snap();},9);
        Run("sunlight",()=>{Click("auto");Require(Live.S.AutoLight,"automatic light");});
        Run("night",()=>{Click("night");Do("close");Do("near");View.Snap();},12);
        Run("head",()=>{Do("day");Do("portrait");View.Snap();},10);
        Run("",()=>{Do("near");Do("birds");});
        Run("pair",()=>{Click("invite");Do("close");View.Snap();},10);
        Run("mutual",()=>{
            var s=Live.S;
            double start=s.Time;
            while((!s.Mutual||s.Interaction<.98)&&s.Time-start<10800)Family.Advance(.15);
            Require(s.Mutual && s.Interaction>.97,"voluntary paired grooming");
            Require(Flock.Load(Family.Save()).Save()==Family.Save(),"mid-encounter roundtrip");
            ui.Toast("",0);View.Default();View.Orbit(new Vector2(154,36));View.Snap();
        },9);
        Run("gate",()=>{Do("near");Until(s=>s.Place==Site.Gate&&s.BillContact&&s.Progress>.63,420,"gate");});
        Run("outside",()=>Until(s=>s.Place==Site.Outside&&s.Action!=Act.Fly,960,"gate"));
        Run("peer",()=>{Click("two");Require(Other,"tracking second");});
        Run("social",()=>{Click("journal");},8);
        Run("social2",()=>Click("social"));
        Run("help",()=>{Do("one");Do("help");},8);
        Run("",()=>{Click("close");Click("photo");});
        Run("full",()=>{Do("whistle");Do("tap");Do("offer");Do("right");Do("reverse");Do("sound");});
        MoreChecks();
    }
    partial void MoreChecks();
    private void CheckFrame()
    {
        try
        {
            if(shot!="")
            {
                using var im=GetViewport().GetTexture().GetImage();
                im.SavePng(Path.Combine(qa,shot+".png"));shot="";
            }
            if(wait<=0)
            {
                if(suite.Count==0){EndChecks();return;}
                var cmd=suite.Dequeue();waiting=cmd.Title;wait=cmd.Frames;
                cmd.Action();
            }
            var s=Reel.Playing?Reel.Play(.06f):Live.S;
            Render(s,.09f);
            if(s.Interaction>.98&&s.Mutual && waiting is "mutual" or "peachmutual"&&wait==1)
            {
                var actor=s.Meeting==Encounter.Groom?View.Bird:View.Peer;
                var receiving=s.Meeting==Encounter.Receive?View.Bird:View.Peer;
                var error=actor.ToGlobal(actor.BeakTip).DistanceTo(receiving.ToGlobal(receiving.Crown));
                Require(error<.082f,$"Mutual contact distance {error:F4} dm");
            }
            if(s.BillContact||s.Reach>=.999&&s.Action is Act.Reward or Act.Drink or Act.Peck)
            {
                contacts++;
                maxContact=Math.Max(maxContact,View.Bird.ToGlobal(View.Bird.BeakTip).DistanceTo(View.Room.Contact(s)));
            }
            if(--wait==0&&waiting!="")
            {
                shot=waiting;checks.Add($"{shot} {s.Time:f2} {s.Action} {s.Place}");
            }
        }
        catch(Exception ex){checks.Add("FAIL "+ex);GD.PushError(ex.ToString());EndChecks();}
    }
    private void EndChecks()
    {
        checks.Add($"Contact samples={contacts} peak error={maxContact:G4} dm, attempts={home.First.S.Memory.Attempts} rewards={home.First.S.Memory.Rewards} replay={Reel.HasReel}");
        if(Array.IndexOf(OS.GetCmdlineUserArgs(),"--field-ui")<0&&!existing&&(contacts==0||maxContact>.008||!Reel.HasReel))checks.Add("FAIL pose or replay");
        Commit();
        checks.Add(Storage.Status);
        File.WriteAllLines(Path.Combine(qa,existing?"reloaded.log":"result.log"),checks);
        GetTree().Quit(checks.Exists(x=>x.StartsWith("FAIL"))?2:0);
    }
}