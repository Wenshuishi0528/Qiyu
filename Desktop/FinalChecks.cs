using Godot;
using Qiyu.Core;
using System;
using System.IO;
namespace Qiyu;
public partial class Main
{
    partial void FinalChecks()
    {
        Run("studio",()=>{Until(s=>s.Place==Site.PerchA&&s.Action==Act.Idle,7200);View.Default();View.Snap();},12);
        void CheckOpaque(string mode)
        {
            Require(!ProjectSettings.GetSetting("display/window/per_pixel_transparency/allowed").AsBool()
                &&!GetWindow().Transparent&&!GetWindow().TransparentBg,"opaque "+mode);
        }
        Run("settings",()=>{CheckOpaque("startup");Click("help");},9);
        Run("blur",()=>{
            Require(ui.CenterOf("transparent")==Vector2.Zero,"no transparency toggle");
            Click("blurOn");
            Require(View.BackgroundBlur&&Library.Read(dir).BackgroundBlur,"background blur on and saved");
        },12);
        Run("sharp",()=>{
            Click("blurOff");
            Require(!View.BackgroundBlur&&!Library.Read(dir).BackgroundBlur,"background blur off and saved");
        },12);
        Run("",()=>{Click("close");Do("far");View.Snap();},9);
        Run("cartoon",()=>{beforeTest=Family.Save();Click("style");},16);
        Run("corner",()=>{Require(Family.Save()==beforeTest,"style preserves identity");Click("corner");},20);
        Run("floating",()=>{CheckOpaque("corner");Require(!View.Wide,"corner follows bird");ui.Toast("",0);},27);
        Run("back",()=>
        {
            using var b=new InputEventMouseButton{ButtonIndex=MouseButton.Left,Position=new Vector2(238,155)};
            b.Pressed=true;_Input(b);b.Pressed=false;_Input(b);
            b.DoubleClick=true;b.Pressed=true;_Input(b);b.Pressed=false;_Input(b);
            Do("style");CheckOpaque("restored");
            Require(View.Wide,"restore panoramic view");
            Require(!Corner&&!Lib.Cartoon&&Family.Save()==beforeTest,"double-click restores window without extra whistle");
        },14);
        Run("focusB",()=>{Do("two");Do("journal");});
        Run("",()=>Click("lab"));
        Run("",()=>{var seed=Live.S.Seed;Click("start");Require(Other&&Live.S.Seed==seed&&ControlBird!.S.Seed==seed,"test subject B retained");});
        Run("",()=>{Click("exit");Do("one");});
        Run("",()=>Do("homes"));
        Run("",()=>Click("home-1"));
        Run("peachcartoon",()=>{View.Default();Do("style");});
        Run("",()=>{Do("style");Do("homes");});
        Run("last",()=>{Click("home-0");Require(View.Wide,"open home in wide view");View.Snap();});
        HomeChecks();FieldChecks();
        Run("",()=>Click("help"),9);
        Run("",()=>Click("blurOn"));
    }
}
