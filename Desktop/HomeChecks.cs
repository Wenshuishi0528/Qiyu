using Qiyu.Core;
namespace Qiyu;
public partial class Main
{
    private void HomeChecks()
    {
        Run("relief",()=>{
            Do("near");
            var s=Live.S;
            var limit=s.Time+4800;
            while(s.Digestion.Posture is <28 or >34 && s.Time<limit)Family.Advance(.1);
            Require(s.Digestion.Posture is >=28 and <=34 && s.Floor.Count(s.Layout)>0,"visible elimination");
            ui.Toast("",0);View.Snap();
        },8);
        Run("",()=>Do("journal"));
        Run("body",()=>Click("body"));
        Run("cleared",()=>{Click("clean");Require(Live.S.Floor.Count(Live.S.Layout)==0,"clean floor");});
        Run("",()=>{Do("close");Do("far");Do("room");});
        Run("spaces",()=>Click("decor"));
        Run("cagePanel",()=>{Click("layout3");Until(x=>x.Layout==3,430);});
        Run("cage",()=>{Do("close");View.Default(true);View.Snap();},10);
        Run("cageFollow",()=>{View.Default();View.Snap();},8);
        Run("",()=>Do("room"));
        Run("roomPanel",()=>Click("layout4"),12);
        Run("lounge",()=>{Do("close");View.Default(true);View.Snap();ui.Toast("",0);},10);
        Run("threshold",()=>{Do("day");Do("near");Until(x=>x.Place==Site.Gate && x.Action==Act.Look,3600,"gate");},9);
        Run("soar",()=>Until(x=>x.Place==Site.Gate&&x.Destination>=Site.Sill&&x.Progress is >.43 and <.64,1200,"gate"));
        Run("free",()=>Until(x=>x.Place>=Site.Sill && x.Action!=Act.Fly,200));
        Run("window",()=>Until(x=>x.Place==Site.Sill && x.Action!=Act.Fly && x.Elapsed>.57,10800));
        Run("backWall",()=>{View.Default(true);View.Orbit(new Godot.Vector2(520,0));View.Snap();});
        Run("moon",()=>{View.Default(true);Do("night");View.Snap();ui.Toast("",0);},12);
        Run("",()=>{Do("day");View.Default();View.Snap();});
        Run("stand",()=>Until(x=>x.Place==Site.Tree && x.Action!=Act.Fly && x.Elapsed>.79,10800));
        Run("writing",()=>Until(x=>x.Place==Site.Desk && x.Action!=Act.Fly && x.Elapsed>.65,10800));
        Run("homeAgain",()=>{Do("layout3");Require(pendingLayout==3,"wait until clear before closing");
            Until(x=>x.Layout==3,240);Require(Family.Inside,"both birds back inside");},10);
        Run("locked",()=>{Do("far");ui.Toast("",0);View.Snap();});
    }
}
