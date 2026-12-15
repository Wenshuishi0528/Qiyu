using Qiyu.Core;
using System.Text.Json;
using static System.Math;

/// <summary>Fixed-step room solver checks. No network, Godot state or user storage.</summary>
public static class RoomTrials
{
    private static void Check(bool ok,string label)
    {
        if(!ok)throw new InvalidOperationException("Room: "+label);
    }

    private static RoomClimate Copy(RoomClimate room)=>
        JsonSerializer.Deserialize<RoomClimate>(JsonSerializer.Serialize(room))!;

    public static void Run()
    {
        double waterError=0,heatError=0;
        int samples=0;
        void Advance(RoomClimate c,int steps=3600,double hour=14,bool night=false,bool occupants=false)
        {
            double w0=c.Water*RoomClimate.DryKg,c0=c.Condensed,d0=c.Drain;
            double energy=0,t0=c.Temperature,s0=c.Wall;
            double v0=c.Vented,tank=c.Tank,b0=c.Biogenic,e0=c.Evaporated;
            double water=occupants?.00007:0;
            for(int j=0;j<steps;j++)
            {
                c.Step(hour,false,night,water,occupants?1.8:0);
                energy+=c.LastHeatJ;
            }
            double balance=(c.Vented-v0)+(c.Evaporated-e0)+(c.Biogenic-b0)-(c.Drain-d0)-(c.Condensed-c0);
            waterError=Max(waterError,Abs(c.Water*RoomClimate.DryKg-w0-balance));
            heatError=Max(heatError,Abs((c.Temperature-t0)*RoomClimate.DryKg*1006+
                (c.Wall-s0)*1.45e6-energy));
            Check(Abs(c.Evaporated-e0-(tank-c.Tank))<1e-7,"evaporator and tank");
            Check(Abs(c.Biogenic-b0-steps*water)<1e-7,"bird exchange counted once");
            Check(c.Valid()&&c.Humidity is >=0 and <=100,"end state");
            foreach(var spot in new[]{Site.PerchA,Site.Sill,Site.Tree,Site.Desk})
            {
                var r=c.At(spot);
                Check(double.IsFinite(r.Temperature+r.Wind+r.Lux+r.Radiant+r.Solar+r.Noise)&&
                    r.Wind>=0 && r.Noise>=0 && r.Humidity is >=0 and <=100 && r.Solar>=0 && r.Lux>=0,
                    "finite local sample");
            }
            samples++;
        }

        // Winter: the outdoor relative humidity is higher but warming that air dries the room.
        var winter=new RoomClimate
        {
            Source=RoomSource.Manual, Outdoor=new(5,80,2.4,105), Mode=RoomMode.Heat,
            Window=26, Curtain=10, Lamp=120
        };
        var closed=Copy(winter);closed.Window=0;
        var noHeat=Copy(winter);noHeat.Mode=RoomMode.Off;
        Advance(winter);Advance(closed);Advance(noHeat);
        Check(winter.Water<closed.Water-2 && winter.Humidity<closed.Humidity-10 &&
            winter.ACH>closed.ACH && winter.Vented<0,"winter ventilation");
        Check(winter.Temperature>noHeat.Temperature+2 && winter.Humidity<noHeat.Humidity,
            "sensible heater and RH");
        Check(winter.At(Site.Sill).Wind>winter.At(Site.Desk).Wind &&
            winter.At(Site.Sill).Temperature<winter.At(Site.Desk).Temperature,"cold window plume");
        Check(winter.At(Site.Sill).Noise>closed.At(Site.Sill).Noise,"wind in acoustic channel");

        var summer=new RoomClimate
        {
            Source=RoomSource.Manual, Outdoor=new(33,58,1.5,530), Mode=RoomMode.Cool,
            Setpoint=25, Curtain=12, Direction=Site.Tree
        };
        var shaded=Copy(summer);shaded.Curtain=100;
        var passive=Copy(summer);passive.Mode=RoomMode.Off;
        Advance(summer);Advance(shaded);Advance(passive);
        var sill=summer.At(Site.Sill);
        Check(summer.Temperature<passive.Temperature && summer.Drain>0 && passive.Drain==0,"wet coil");
        Check(shaded.At(Site.Sill).Solar<sill.Solar*.2 && shaded.At(Site.Sill).Lux<sill.Lux*.2 &&
            shaded.Wall<summer.Wall,"shading, thermal inertia");
        double speed=summer.At(Site.Tree).Wind;
        summer.Direction=Site.Desk;
        Check(summer.At(Site.Tree).Wind<speed*.66 &&
            summer.At(Site.Desk).Wind>summer.At(Site.Tree).Wind,"move AC jet");
        var dry=Copy(summer);
        dry.SetIndoor(30,8);dry.Outdoor=new(30,8,0,0);
        Advance(dry);
        Check(dry.Drain==0 && dry.Cooling>0,"dry coil");
        var wet=Copy(dry);wet.Mist=180;wet.Tank=23;
        var control=Copy(wet);control.Mist=0;
        Advance(wet,900);Advance(control,900);
        Check(wet.Tank==0 && Abs(wet.Evaporated-23)<1e-7 && wet.MistRate==0 &&
            wet.Water>control.Water && wet.Temperature<control.Temperature,"empty tank, evaporative cooling");
        var storm=new RoomClimate{Source=RoomSource.Manual,Outdoor=new(8,100,5,0),Window=96};
        storm.SetIndoor(29,100);
        Advance(storm,1800);
        Check(storm.Condensed>0,"latent heat returned on condensation");

        var clock=new RoomClimate();
        clock.UpdateLight(13,false,true);
        Check(clock.Daylight==0 && clock.At(Site.Desk).Lux==0,"forced dark");
        clock.Lamp=140;
        Check(Abs(clock.At(Site.Desk).Lux-140)<1e-4 && clock.Brightness>0 && clock.Daylight==0 &&
            clock.At(Site.Desk).Solar==0,"lamp without daylight");
        clock.Lamp=0;
        clock.UpdateLight(14,true,false);
        double before=clock.At(Site.Sill).Lux;
        clock.Curtain=100;
        Check(clock.At(Site.Sill).Lux<before*.2 && clock.Seconds==0,"instant shade");
        clock.UpdateLight(1,true,true);
        Check(clock.Outside.Sun==0,"night");
        foreach(var season in Enum.GetValues<RoomSeason>())
        {
            clock.Season=season;
            for(int j=0;j<24*6;j++)
            {
                clock.UpdateLight(j/6d,true,false);
                Check(clock.Outside.Valid() && (j>25 && j<129 || clock.Outside.Sun==0),"seasonal daylight");
            }
        }

        var follow=new RoomClimate();
        follow.Link(WeatherService.Cities[0],new(new(19,60,2,410),1797241500,28800,null,null,true,"Asia/Shanghai"));
        for(int i=0;i<240;i++)
        {
            follow.Step(14,true,false);
            follow.FollowIndoor(21,45,85);
        }
        var desk=follow.At(Site.Desk);
        Check(Abs(desk.Temperature-21)<.5 && Abs(desk.Humidity-45)<2 && Abs(desk.Lux-85)<20,
            "measurement fusion at desk");
        double correction=follow.SensorGrams;
        follow.ReleaseMeter();
        Check(follow.At(Site.Desk).Lux>desk.Lux && correction!=0,"sensor detach");
        var replay=Copy(follow);
        Check(replay.Valid(),"round trip");
        Advance(follow,601,occupants:true);Advance(replay,601,occupants:true);
        Check(JsonSerializer.Serialize(follow)==JsonSerializer.Serialize(replay),"exact replay");
        replay.Window=250;
        Check(!replay.Valid() && follow.Window==0,"reject damaged save and independent copy");
        replay.Window=0;replay.Outdoor=new(18,45,3,256,210,1013.25);
        Check(!replay.Valid(),"pressure unit");

        var rng=new Random(179);
        for(int n=0;n<96;n++)
        {
            double Sample(double a,double b)=>a+(b-a)*(n<24?rng.Next(2):rng.NextDouble());
            var c=new RoomClimate
            {
                Source=RoomSource.Manual,Outdoor=new(Sample(-30,46),Sample(0,100),Sample(0,20),
                    Sample(0,970),Sample(0,360),Sample(65,106)),
                Window=Sample(0,100),Curtain=Sample(0,100),Lamp=Sample(0,1000),
                Mode=(RoomMode)(n%3),Fan=Sample(0,100),Setpoint=Sample(16,30),
                Mist=Sample(0,300),Tank=Sample(0,2000)
            };
            c.SetIndoor(Sample(10,38),Sample(5,100));
            Advance(c,1200,occupants:n%2==1);
        }
        Check(waterError<1e-7 && heatError<1e-4,"balance residual");
        Console.WriteLine(FormattableString.Invariant(
            $"room n={samples}, water={waterError:E2} g heat={heatError:E2} J winter open={winter.Temperature:F2}C/{winter.Humidity:F2}% closed={closed.Temperature:F2}C/{closed.Humidity:F2}% summer coil={summer.Drain:F2}g"));
    }
}
