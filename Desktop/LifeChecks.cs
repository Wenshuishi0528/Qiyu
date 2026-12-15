using System;
using Qiyu.Core;
namespace Qiyu;
public partial class Main
{
    partial void LaterChecks()
    {
        Run("",()=>{Do("new");});
        Run("",()=>Click("young"));
        Run("young",()=>{Click("adopt");Evolve(1.42);Require(Live.S.Stage==LifeStage.Juvenile,"juvenile adoption");});
        Run("",()=>Click("room"));Run("",()=>Click("voices"));
        Run("",()=>{Click("learn");Require(Family.SongLearning,"voice switch");});
        Run("voices",()=>{Click("song1");Require(Live.S.Memory.Voice.Exposures[1]>0,"heard motif");});
        Run("",()=>Click("decor"));
        Run("walnut",()=>{Click("layout1");Until(s=>s.Layout==1,320);});
        Run("bridges",()=>{Click("bridge");Require(Family.First.S.Bridge,"linked decks");});
        Run("bead",()=>{Click("toy2");Require(Family.Toy==2,"toy swap");});
        Run("bead2",()=>{Do("close");View.Default();Until(s=>s.Place==Site.Box&&s.Action==Act.Push&&s.BillContact,350,"offer");});
        Run("cornerLayout",()=>{
            Do("layout2");Require(pendingLayout==2,"layout queued at food box");
            Do("corner");Until(s=>s.Layout==2,350);
            Require(Corner&&!View.Wide,"queued layout keeps corner tracking");
        },16);
        Run("",()=>{Do("corner");Require(!View.Wide,"restore follow view");Do("room");},10);
        Run("",()=>Click("decor"));
        Run("bamboo",()=>{Do("far");View.Snap();Require(Live.S.Layout==2,"bamboo layout retained");});
        Run("braid",()=>Click("toy1"));
        Run("apparatus",()=>{Click("double");Require(Live.S.Puzzle,"double puzzle installed");});
        Run("twist",()=>{Click("order");Require(Live.S.BoltFirst,"switch first lock");});
        Run("handle",()=>{Do("close");View.Closeup();Until(s=>s.WorkingPuzzle&&s.BillContact&&s.Progress>.50,1800,"offer");});
        Run("onefree",()=>Until(s=>s.Displaced is 1 or 2&&s.Action!=Act.Push,1800,"offer"));
        Run("unlocked",()=>Until(s=>s.Displaced==3&&s.Action==Act.Reward&&s.Reach>.999,2100,"offer"));
        Run("resultbook",()=>{Do("journal");Require(Live.S.Memory.Problem.Rewards>0,"reward attributed once");},10);
        Run("comboreplay",()=>{Click("replay");Require(Reel.Playing,"combination reel started");},40);
        Run("",()=>{Do("stop");Do("close");Do("homes");});
        Run("",()=>{Click("home-1");Require(HasBackup,"snapshot available");Do("homes");},9);
        Run("backup",()=>{int n=Lib.Places.Count;Click("restore");Require(Lib.Places.Count==n+1&&Live.S.Species==Species.PeachFaced,"backup as new home");});
        Run("",()=>Do("homes"));
        Run("",()=>Click("home-0"));
        FinalChecks();
    }
    partial void FinalChecks();
}
