using System;
using Qiyu.Core;
namespace Qiyu;
public partial class Main
{
    partial void MoreChecks()
    {
        Run("",()=>{Do("birds");});
        Run("",()=>Click("new"));
        Run("adoption",()=>Click("peach"));
        Run("",()=>Click("adopt"),10);
        Run("peach",()=>{Evolve(1.72);Require(Live.S.Species==Species.PeachFaced,"adopted peach-faced");},10);
        Run("peachclose",()=>{View.Closeup();View.Snap();},7);
        Run("peachclimb",()=>{View.Default();Until(s=>s.Climbing&&s.Progress>=.48,7200);});
        Run("peachlow",()=>Until(s=>s.Place==Site.PerchB&&s.Action!=Act.Fly,3600));
        Run("peachbox",()=>Until(s=>s.Action==Act.Push&&s.Place==Site.Box&&s.BillContact&&s.Progress>.54,360,"offer"));
        Run("peachdrink",()=>Until(s=>s.Action==Act.Drink&&s.Reach>=1,3600));
        Run("peachpair",()=>{Do("join");Evolve(2);ui.Toast("",0);View.Snap();});
        Run("peachmutual",()=>{
            var s=Live.S;double start=s.Time;
            while((!s.Mutual||s.Interaction<.98)&&s.Time-start<10800)Family.Advance(.15);
            Require(s.Mutual&&s.Interaction>.97,"peach paired grooming");View.Default();View.Orbit(new Godot.Vector2(264,43));View.Snap();
        },9);
        Run("",()=>{Do("backup");Require(HasBackup,"backup");});
        Run("homes",()=>{Do("homes");},9);
        Run("",()=>{Click("home-0");Require(Live.S.Species==Species.Cockatiel&&Family.Second!=null&&Reel.HasReel,"reopened pair");});
        Run("returned",()=>{View.Default();View.Snap();});
        LaterChecks();
    }
    partial void LaterChecks();
}
