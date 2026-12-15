using System;
using System.Collections.Generic;
using Qiyu.Core;
using Godot;
using V=Godot.Vector3;
namespace Qiyu;

public partial class Aviary
{
    private sealed record Mark(Node3D Root,Node3D Wet,Node3D Curl,Trace Data);
    private readonly Dictionary<Trace,Mark> marks=new();
    private Litter? lastFloor;
    private Trace? lastDrop;
    private int spotCount=-1;
    private Mark MakeMark(Trace t)
    {
        var root=Group(this,new V(t.X,t.Y,t.Z));root.Scale=V.One*t.Scale;
        root.RotateY(t.Pattern*.75f);
        var wet=Oval(root,V.Up*.004f,V.One,Paint("ac956a",.16f));
        var g=Group(root,V.Zero);
        var coil=Group(g,V.Zero);
        coil.Scale=V.One*MathF.Cbrt(Math.Max(.001f,2*t.SolidFraction));
        var m=Paint(t.Tint<.36f?"6f5c32":t.Tint<.66f?"646337":"5b552d",.46f);
        for(int i=0;i<4;i++)
        {
            float a=(i-1.5f)*(.8f+t.Pattern*.055f);
            var part=Oval(coil,new V(.033f*MathF.Sin(a),.017f,.024f*MathF.Cos(a)),new V(.022f,.017f,.015f),m);
            part.RotateY(a);
        }
        Oval(g,new V(.015f,.021f,-.006f),new V(.024f,.018f,.022f)*MathF.Cbrt(Math.Max(.01f,4*(1-t.SolidFraction-t.Wet))),Paint("f2eedf",.37f));
        return new(root,wet,g,t);
    }
    private void UpdateFloor(State s,bool small)
    {
        var floor=s.Floor;
        var latest=floor.Spots.Count>0?floor.Spots[^1]:null;
        if(lastFloor!=floor || lastDrop!=latest || spotCount!=floor.Spots.Count)
        {
            var here=new HashSet<Trace>();
            foreach(var t in floor.Spots)
            {
                if(t.Area!=Litter.Area(Layout))continue;
                here.Add(t);
                if(!marks.ContainsKey(t))marks[t]=MakeMark(t);
            }
            foreach(var old in new List<Trace>(marks.Keys))
                if(!here.Contains(old)){marks[old].Root.QueueFree();marks.Remove(old);}
            lastFloor=floor;lastDrop=latest;spotCount=floor.Spots.Count;
        }
        foreach(var mark in marks.Values)
        {
            Trace t=mark.Data;
            bool behind=Peach&&clearLow&&t.Y>sites[1].Y&&t.Y<sites[0].Y&&Math.Abs(t.X-sites[0].X)<2.65f;
            mark.Root.Visible=!small&&!behind;
            if(!mark.Root.Visible)continue;
            float age=(floor.Clock-t.At)/60f;
            float fall=Math.Max(0,t.FromY-t.Y-49.05f*age*age);
            mark.Curl.Position=V.Up*(fall/t.Scale);
            mark.Curl.Scale=fall>0?new V(.65f,1.32f,.65f):V.One;
            mark.Wet.Visible=fall==0 && age<420;
            float width=(.043f+.071f*t.Wet)*Math.Max(.01f,1-age/420);
            mark.Wet.Scale=new V(width,.004f,width*.82f);
        }
    }
}
