using System.Numerics;
using System.Text.Json.Serialization;
namespace Qiyu.Core;

// Capacities, flows and thresholds are normalized simulation values, not clinical units.
public sealed class Digestion
{
    public double Crop {get;set;}=.18;
    public double Gut {get;set;}=.17;
    public double Water {get;set;}=.085;
    public double Solids {get;set;}=.18;
    public double Urates {get;set;}=.07;
    public double Liquid {get;set;}=.05;
    public double Threshold {get;set;}
    public long Last {get;set;}=-1;
    public int Count {get;set;}
    public int Posture {get;set;}
    public Stream64 Rhythm {get;set;}=new();
    [JsonIgnore] public double Pressure=>Solids+Urates+Liquid;
    [JsonIgnore] public double Crouch=>State.Ease(1,22,Posture)*(1-State.Ease(34,66,Posture));
    internal bool Valid(long now)=>Crop>=0 && Gut>=0 && Water>=0 && Solids>=0 && Urates>=0 && Liquid>=0 &&
        Threshold is >=0 and <=1.6 && Last>=-1 && Last<=now && Count>=0 && Posture is >=0 and <67 && Rhythm!=null;
}

public sealed record Trace(long At,int Area,float X,float Y,float Z,float FromY,float Scale,float Wet,float Tint,int Pattern,float SolidFraction=.5f);
public sealed class Litter
{
    public long Clock {get;set;}
    public List<Trace> Spots {get;set;}=[];
    public int[] SinceClean {get;set;}=new int[4];
    internal bool Valid()=>Clock>=0 && SinceClean is {Length:4} && SinceClean.All(n=>n>=0) &&
        Spots is {Count:<=96} && Spots.All(x=>x!=null&&x.Area is >=0 and <4&&x.At>=0&&x.At<=Clock&&
            x.Scale is >=.4f and <=2 && x.Wet is >=0 and <=1 && x.Tint is >=0 and <=1 &&
            x.SolidFraction is >=0 and <=1 && x.Y<=x.FromY && Math.Abs(x.X)<50 && Math.Abs(x.Z)<50 && x.Y>=-20 && x.FromY<30);
    public static int Area(int layout)=>Math.Min(3,layout);
    public int Count(int layout)=>SinceClean[Area(layout)];
    internal void Clear(int layout)
    {
        int area=Area(layout);
        Spots.RemoveAll(t=>t.Area==area);SinceClean[area]=0;
    }
}
public sealed partial class State
{
    public Digestion Digestion {get;set;}=new();
    public Litter Floor {get;set;}=new();
}

public sealed partial class Habitat
{
    private static bool ValidBody(State s)=>s.Digestion?.Valid(s.Ticks)==true && s.Floor?.Valid()==true &&
        s.Thermal?.Valid(s.Ticks)==true && s.Memory.Shelter?.Valid(s.Time)==true &&
        (s.Digestion.Posture==0 || s.Meeting==Encounter.None && s.Action is Act.Idle or Act.Look or Act.Rest &&
            s.Length-(s.Ticks-s.Started)>=67-s.Digestion.Posture);
    private void ProcessMeal()
    {
        var d=S.Digestion;
        if(S.Seat<=0) S.Floor.Clock++;
        if(d.Threshold==0)
        {
            d.Rhythm.Value=S.Seed^0xACA0179F28A51UL;
            d.Threshold=d.Rhythm.Range(.82,1.13);
        }
        // Update transport at 1 Hz, posture at 60 Hz. A meal never goes straight to the tray.
        if(S.Ticks%60==0)
        {
            double pace=(S.Night?.52:1)*(S.Action==Act.Rest?.86:1)*(S.Species==Species.PeachFaced?1.14:1);
            double passage=d.Crop*.0031*pace;
            double absorbed=d.Gut*.00182*pace;
            d.Crop-=passage;d.Gut+=passage-absorbed;
            d.Solids+=.78*absorbed;
            d.Urates+=.22*absorbed+.000139*pace;
            if(S.Space.Domestic)
            {
                if(S.Thermal.Advance(S,absorbed,pace))Recheck(1.75);
            }
            else
            {
                double filtered=d.Water*.0057*pace;
                d.Water-=filtered;
                d.Liquid+=filtered+.000047*pace;
            }
        }
        if(d.Posture==0)
        {
            double threshold=d.Threshold*(S.Species==Species.PeachFaced?.86:1);
            if(S.Night && S.Action==Act.Rest)threshold*=1.22;
            if(d.Pressure<threshold || S.Meeting!=Encounter.None || S.Lid!=0 || S.GateLid!=0 ||
                S.Action is not (Act.Idle or Act.Look or Act.Rest) || S.Elapsed<.5 ||
                S.Length-(S.Ticks-S.Started)<70 || S.Watching!=null) return;
        }
        if(++d.Posture==28)
        {
            Deposit(d);
            d.Last=S.Ticks;d.Count++;
            d.Solids=d.Urates=d.Liquid=0;
            d.Threshold=d.Rhythm.Range(.79,1.19);
            Log("void","短暂屈腿、抬尾，排泄了一次");
        }
        if(d.Posture>=67)d.Posture=0;
    }

    private void Deposit(Digestion d)
    {
        var room=S.Space;
        var feet=room.At(S.Place,S.StepOrigin);
        float size=S.Species==Species.PeachFaced?.69f:1;
        var vent=new Vector3((float)d.Rhythm.Range(-.045,.045),.365f,-.38f)*size;
        if(S.Place is Site.PerchA or Site.PerchB && S.Species==Species.PeachFaced)
            vent=Vector3.Transform(vent,Quaternion.CreateFromAxisAngle(Vector3.UnitY,Space.Turn));
        var at=feet+vent;
        float y=room.SurfaceBelow(at);
        float amount=(float)Math.Clamp(.97*size*Math.Cbrt(d.Pressure),.48,1.7);
        var floor=S.Floor;
        if(floor.Spots.Count>=96)floor.Spots.RemoveAt(0);
        var area=Litter.Area(S.Layout);
        floor.SinceClean[area]++;
        floor.Spots.Add(new(floor.Clock,area,at.X,y,at.Z,at.Y,amount,
            (float)Math.Clamp(d.Liquid/d.Pressure,0,1),(float)d.Rhythm.Unit(),(int)(d.Rhythm.Next()%8),(float)Math.Clamp(d.Solids/d.Pressure,0,1)));
    }
}

public readonly partial record struct Space
{
    public float SurfaceBelow(Vector3 at)
    {
        float floor=-.925f;
        if(Domestic)
        {
            floor=0;
            if(at.Z>HalfDepth || at.Z< -HalfDepth || Math.Abs(at.X)>HalfWidth)
            {
                if(at.Z< -3.68f && at.X>14)return 3.46f;
                if(at.Z>13.4f && at.X<4)return .45f;
                if(at.Z>10 && at.X>16)return -6.57f;
                return -7;
            }
        }
        if(Kind==Species.PeachFaced)
        {
            var center=(At(Site.PerchA,-.73*Seat)+At(Site.PerchB,-.73*Seat))*.5f;
            var local=Vector3.Transform(at-center,Quaternion.CreateFromAxisAngle(Vector3.UnitY,-Turn));
            if(Math.Abs(local.X)<1.56f)
            {
                for(int j=1;j<10;j++)
                {
                    var dz=local.Z-(-.7f+j*.14f);
                    if(Math.Abs(dz)>.06f)continue;
                    float rail=center.Y-.8f+.16f*j-.06f+MathF.Sqrt(.0036f-dz*dz);
                    if(rail<at.Y)floor=Math.Max(floor,rail);
                }
            }
        }
        foreach(Site p in new[]{Site.Box,Site.FoodLeft,Site.FoodRight,Site.Water,Site.Gate})
        {
            var plate=At(p);
            if(Domestic && p==Site.Gate && at.Z>HalfDepth-.72f && at.Y>plate.Y && Math.Abs(at.X)<1.8f)floor=plate.Y;
            if(at.Y>plate.Y&&Math.Abs(at.X-plate.X)<.94f && at.Z-plate.Z is >-.315f and <1.255f)
                floor=Math.Max(floor,plate.Y);
        }
        return floor;
    }
}

public sealed partial class Flock
{
    public void Clean()
    {
        First.S.Floor.Clear(Layout);
        First.Log("clean","清扫了鸟舍");Second?.Log("clean","清扫了鸟舍");
    }
}
