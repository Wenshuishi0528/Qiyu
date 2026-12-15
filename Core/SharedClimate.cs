using System.Text.Json.Serialization;
using System.Numerics;
namespace Qiyu.Core;
public sealed partial class State
{
    [JsonIgnore] public RoomSpot LocalAir {get;set;}=new(23,50,.05,400,0,23,.0018);
    internal RoomClimate? Sky;
    internal Site SampledSite=(Site)999;
    internal void SenseAir(RoomClimate room)
    {
        Sky=room;SampledSite=Place;
        if(Layout<3){LocalAir=new(23,50,.05,400,0,23,.0016);EarNoise=.0016;return;}
        LocalAir=room.At(EarPosition);
        EarNoise=LocalAir.Noise;
    }
}
public sealed partial class Flock
{
    public RoomClimate Climate {get;private set;}=new();
    public void RefreshClimate()
    {
        var a=First.S;
        if(a.AutoLight && Layout>=3)
        {
            bool dark=Climate.DarkAt(a.Hour);
            First.SetNight(dark);Second?.SetNight(dark);
        }
        Climate.UpdateLight(a.Hour,a.AutoLight,a.Night);
        RefreshAir();
    }
    private void RefreshAir()
    {
        First.S.SenseAir(Climate);
        Second?.S.SenseAir(Climate);
    }
    private void BeforeStep()
    {
        var s=First.S;
        if(Layout<3)return;
        if(s.Ticks%60==59)
        {
            var a=s.Thermal.TakeFlux();
            var other=Second?.S.Thermal.TakeFlux()??default;
            Climate.Step((s.ClockTicks+1)%5184000/216000d,s.AutoLight,s.Night,a.Grams+other.Grams,a.Watts+other.Watts);
            BlendMeter();RefreshAir();
        }
        else
        {
            if(s.Place!=s.SampledSite||s.Action is Act.Fly or Act.Step||s.Meeting!=Encounter.None||s.Elapsed==0)s.SenseAir(Climate);
            if(Second?.S is {} b&&(b.Place!=b.SampledSite||b.Action is Act.Fly or Act.Step||b.Meeting!=Encounter.None||b.Elapsed==0))b.SenseAir(Climate);
        }
    }
}
