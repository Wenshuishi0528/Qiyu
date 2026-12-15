using Godot;
using Qiyu.Core;
using System;
namespace Qiyu;

public partial class Main
{
    internal bool Corner;
    private Vector2I oldPos,oldSize,oldScale;
    private Window.ModeEnum oldMode;
    private void SetCorner(bool enabled)
    {
        if(Corner==enabled)return;
        var w=GetWindow();
        if(enabled)
        {
            if(Testing)EndLab();
            Reel.Stop();ui.Clean=false;ui.Panel="";
            oldMode=w.Mode;oldSize=w.Size;oldPos=w.Position;oldScale=w.ContentScaleSize;
            w.Mode=Window.ModeEnum.Windowed;
            w.MinSize=new Vector2I(320,260);
            w.ContentScaleSize=new Vector2I(576,480);
            w.Borderless=true;w.AlwaysOnTop=true;
            w.Unresizable=true;
            Vector2I wh=DisplayServer.ScreenGetSize(w.CurrentScreen);
            int width=Math.Clamp((int)(wh.X*.18),432,720);
            w.Size=new Vector2I(width,width*5/6);
            var rect=DisplayServer.ScreenGetUsableRect(w.CurrentScreen);
            w.Position=rect.End-w.Size-new Vector2I(16,16);
            ui.Wake();
        }
        else
        {
            w.AlwaysOnTop=false;w.Borderless=false;w.Unresizable=false;
            w.ContentScaleSize=oldScale;
            w.MinSize=new Vector2I(860,540);w.Size=oldSize;w.Position=oldPos;
            w.Mode=oldMode;ui.Toast("",0);
        }
        Corner=enabled;
        View.SetCorner(enabled);
        drag=false;moved=false;press="";
    }
}

