using System.Numerics;
using System.Text.Json.Serialization;
using static System.Math;

namespace Qiyu.Core;

public enum RoomSource { Seasonal, Manual, City }
public enum RoomMode { Off, Cool, Heat }
public enum RoomSeason { Spring, Summer, Autumn, Winter }

/// <summary>Site conditions outside the screened opening. °C, %RH, m/s, W/m² on the
/// exterior window plane, wind bearing in degrees and surface pressure in kPa.</summary>
public readonly record struct WeatherSample(double Temperature, double Humidity, double Wind,
    double Sun, double Bearing=270, double Pressure=101.325)
{
    public bool Valid() => Temperature is >=-65 and <=60 && Humidity is >=0 and <=100 &&
        Wind is >=0 and <=80 && Sun is >=0 and <=1500 && Bearing is >=0 and <=360 &&
        Pressure is >=45 and <=110;
}

/// <summary>Temperature and longwave radiant temperature (°C), %RH, air speed (m/s),
/// illuminance (lux), shortwave load (W/m²), digital background amplitude.</summary>
public readonly record struct RoomSpot(double Temperature, double Humidity, double Wind,
    double Lux, double Solar, double Radiant, double Noise);

/// <summary>
/// One air volume and one lumped thermal mass shared across both domestic layouts.
/// One-second fixed steps. Local estimates are samples, never extra mass reservoirs.
/// Coefficients describe one illustrative room, not measurements of a user's home.
/// </summary>
public sealed partial class RoomClimate
{
    public const double Volume=4.6*3.6*2.8, DryKg=1.18*Volume;
    private const double Cp=1006, AirCapacity=Cp*DryKg, FabricCapacity=1.45e6;
    private const double Latent=2450; // Joules per gram of water
    private static readonly Space Racks=new(4,Species.Cockatiel,false);

    public RoomSource Source { get; set; }
    public RoomSeason Season { get; set; }
    public WeatherSample Outdoor { get; set; }=new(21,55,1.6,240);
    public double Window { get; set; }           // opening, %
    public double Curtain { get; set; }          // occluded fraction, %
    public double Lamp { get; set; }             // lx at the desk
    public RoomMode Mode { get; set; }
    public double Setpoint { get; set; }=23;
    public double Fan { get; set; }=55;
    public Site Direction { get; set; }=Site.Tree;
    public double Mist { get; set; }             // rated evaporative output, g/h
    public double Tank { get; set; }=2000;       // remaining grams of water

    [JsonInclude] public double Temperature { get; private set; }=23;
    [JsonInclude] public double Wall { get; private set; }=23;
    [JsonInclude] public double Water { get; private set; }=Ratio(23,50,101.325); // g/kg dry air
    [JsonInclude] public double Heating { get; private set; }
    [JsonInclude] public double Cooling { get; private set; } // sensible W
    [JsonInclude] public double Drain { get; private set; }   // cumulative condensate, g
    [JsonInclude] public double Condensed { get; private set; } // non-coil condensation, g
    [JsonInclude] public double Evaporated { get; private set; }
    [JsonInclude] public double Vented { get; private set; }   // signed net vapour input, g
    [JsonInclude] public double Biogenic { get; private set; }
    [JsonInclude] public double SensorGrams { get; private set; }
    [JsonInclude] public double LuxOffset { get; private set; }
    [JsonInclude] public double LuxGain { get; private set; }=1;
    [JsonInclude] public long Seconds { get; private set; }
    [JsonInclude] public double Hour { get; private set; }=8;
    [JsonInclude] public bool Automatic { get; private set; }=true;
    [JsonInclude] public bool Night { get; private set; }
    [JsonIgnore] public double LastHeatJ { get; private set; } // net heat into both nodes for last step

    // A manual daylight override holds the seasonal sun even when the clock crosses midnight.
    private double SolarHour => Automatic?Hour:Night?0:13;
    [JsonIgnore] public WeatherSample Outside
    {
        get
        {
            if(Source==RoomSource.Seasonal)return Seasonal();
            if(Source==RoomSource.City&&!Automatic&&!Night)return Outdoor with {Sun=Seasonal().Sun};
            if(Night && (!Automatic||Source==RoomSource.City) || Automatic && Source==RoomSource.Manual && DarkAt(Hour))
                return Outdoor with { Sun=0 };
            return Outdoor;
        }
    }
    [JsonIgnore] public double Humidity => Relative(Temperature,Water,Outside.Pressure);
    [JsonIgnore] public double Daylight => Clamp(Sqrt(LuxGain*Outside.Sun*(1-.0093*Curtain)/170),0,1);
    [JsonIgnore] public double Brightness => Min(1,Sqrt(Daylight*Daylight+.00115*(LuxGain*Lamp+LuxOffset)));
    [JsonIgnore] public double ACH => Flow(Outside)*3600/DryKg;
    [JsonIgnore] public double MistRate => Evaporation(Humidity)*3600;

    public void UpdateLight(double hour,bool automatic,bool night)
    {
        if(!double.IsFinite(hour))throw new ArgumentOutOfRangeException(nameof(hour));
        Hour=hour%24;
        if(Hour<0)Hour+=24;
        Automatic=automatic;
        Night=night;
    }

    public bool DarkAt(double hour)
    {
        if(Source==RoomSource.City && Cached!=null)return CityDark(hour);
        double span=Source==RoomSource.Seasonal ? DayLength : 13;
        return Abs(hour-(Source==RoomSource.Seasonal?12.5:13))>=span*.5;
    }
    private double DayLength=>Season switch { RoomSeason.Summer=>14.3,RoomSeason.Autumn=>11.6,RoomSeason.Winter=>9.8,_=>12.6 };
    private WeatherSample Seasonal()
    {
        // Illustrative temperate weather, continuous across midnight and reproducible on replay.
        var (mean,amplitude,meanRh,sunPeak)=Season switch
        {
            RoomSeason.Summer => (28.0,5.2,67.0,565.0),
            RoomSeason.Autumn => (17.0,4.8,59.0,345.0),
            RoomSeason.Winter => (6.0,3.9,70.0,210.0),
            _                 => (20.0,3.0,58.0,270.0)
        };
        double day=Seconds/86400d,length=DayLength;
        double cycle=Cos((Hour-15)*PI/12);
        double front=Sin(2*PI*day/4.7);
        double cloud=Clamp(.29+.24*Sin(2*PI*day/1.85)+.18*Sin(2*PI*day/.26),0,1);
        double t=mean+amplitude*cycle+(Season==RoomSeason.Spring?.95:2.1)*front;
        double rh=Clamp(meanRh-12*cycle-4*front+9*(cloud-.3),15,99);
        double sky=Max(0,Cos(PI*(SolarHour-12.5)/length));
        // Clamp the day interval too: cosine has a second positive lobe on short winter days.
        if(Abs(SolarHour-12.5)>=length*.5)sky=0;
        double sun=sunPeak*sky*(.46+.54*Clamp((SolarHour-10)/5,0,1))*(1-.72*cloud);
        double wind=1.5+.65*Cos(2*PI*day/2.39)+.48*Sin(2*PI*day/.041)+.26*cycle;
        return new(t,rh,wind,sun,230+110*Sin(2*PI*day/2.53));
    }

    // Magnus coefficients over water and over ice (WMO No. 8, ch. 4, annex 4.B).
    // Outside the calibration range use a smooth extrapolation for numerical continuity.
    private static double Saturation(double c)=>.6112*Exp(c>=0?17.62*c/(243.12+c):22.46*c/(272.62+c));
    private static double Ratio(double c,double rh,double p)
    {
        double vapour=Min(.98*p,rh*.01*Saturation(c));
        return 621.945*vapour/(p-vapour);
    }
    private static double Relative(double c,double w,double p)=>
        Clamp(100*p*w/((621.945+w)*Saturation(c)),0,100);

    private static double Incident(WeatherSample air)
    {
        // West-facing window. Oblique flow and leeward suction still contribute.
        double normal=Cos((air.Bearing-270)*PI/180);
        return air.Wind*(.32+.68*Max(0,normal)+.22*Max(0,-normal));
    }

    private double Flow(WeatherSample air)
    {
        // Wind and stack combined in quadrature. .23 m² effective free area behind the screen.
        double wind=.19*Incident(air);
        double stack=.52*.52*2*9.81*.54*Abs(Temperature-air.Temperature)/(273.15+Temperature);
        return DryKg*.23/3600+1.18*Window*.0023*Sqrt(wind*wind+stack);
    }
    private double Evaporation(double rh) =>
        Min(Tank,Mist/3600*Clamp((94-rh)/5,0,1)*Clamp(Temperature/3,0,1));

    /// <summary>Establish new initial air and surface conditions without moving the clock.</summary>
    public void SetIndoor(double temperature,double humidity)
    {
        CheckMeasurement(temperature,humidity);
        Wall=Temperature=temperature;
        Water=Ratio(temperature,humidity,Outside.Pressure);
        Heating=Cooling=Drain=Condensed=Evaporated=Vented=Biogenic=SensorGrams=PressureGrams=LuxOffset=LastHeatJ=0;
        LuxGain=1;
    }

    /// <summary>Advance exactly once per simulated second. Pass combined vapour (g)
    /// and sensible heat (W) from occupants. Only ventilation exchanges outdoor water.</summary>
    public void Step(double hour,bool automatic,bool night,double waterGrams=0,double watts=0)
    {
        if(!(waterGrams is >=0 and <=1) || !(watts is >=-200 and <=200))
            throw new ArgumentOutOfRangeException(nameof(waterGrams));
        UpdateLight(hour,automatic,night);
        Seconds++;
        var air=Outside;
        double flow=Flow(air);
        double solar=air.Sun*2.24*.49*(1-.0072*Curtain);
        double wantHeat=Mode==RoomMode.Heat?Clamp(540*(Setpoint-Temperature),0,1800):0;
        double wantCool=Mode==RoomMode.Cool?Clamp(460*(Temperature-Setpoint),0,1450)*(.65+.0035*Fan):0;
        Heating+=(wantHeat-Heating)*.018;
        Cooling=Mode==RoomMode.Cool?Cooling+.05*(wantCool-Cooling):0;
        if(Heating<.0001)Heating=0;
        if(Cooling<.0001)Cooling=0;
        // Separate sensible and latent coil power. No drainage below the coil dew point.
        double dewExcess=Max(0,Water-Ratio(11,100,air.Pressure));
        double drain=Min(.29*Cooling/Latent,.075*Cooling/1450*dewExcess);
        double add=Evaporation(Relative(Temperature,Water,air.Pressure));
        double vent=flow*(Ratio(air.Temperature,air.Humidity,air.Pressure)-Water);
        double fromWall=125*(Wall-Temperature);
        double room=(flow*Cp+9)*(air.Temperature-Temperature)+.22*solar+.8*Heating-Cooling+
            30+.053*Lamp+watts-Latent*add;
        double fabric=32*(air.Temperature-Wall)+.78*solar+.2*Heating;
        Temperature+=(room+fromWall)/AirCapacity;
        Wall+=(fabric-fromWall)/FabricCapacity;
        LastHeatJ=room+fabric;
        Water+=(vent+add+waterGrams-drain)/DryKg;
        Vented+=vent;
        Evaporated+=add;
        Tank-=add;
        Drain+=drain;
        Biogenic+=waterGrams;
        Saturate(air.Pressure);
        LuxOffset*=.998;
        LuxGain+=(1-LuxGain)*.002;
    }

    private void Saturate(double pressure)
    {
        // Solve jointly for water removed and heat returned. No unaccounted RH clamp.
        double vapour=pressure*Water/(621.945+Water);
        if(vapour<=Saturation(Temperature))return;
        double low=0,high=Water;
        for(int i=0;i<36;i++)
        {
            double mid=(low+high)*.5;
            if(pressure*(Water-mid)/(621.945+Water-mid)>Saturation(Temperature+Latent*mid/Cp))
                low=mid;
            else high=mid;
        }
        Temperature+=Latent*high/Cp;
        Water-=high;
        Condensed+=high*DryKg;
        LastHeatJ+=Latent*high*DryKg;
    }

    /// <summary>Sample at the standard domestic perch or a precise world-space point in
    /// decimetres. This call is read-only, including during flight or a close-up.</summary>
    public RoomSpot At(Site site)=>At(Racks.At(site));
    public RoomSpot At(Vector3 position)
    {
        var air=Outside;
        var window=new Vector3(20.7f,10.5f,-8);
        double depth=Max(0,(position.Z-window.Z)*.1);
        double dx=(position.X-window.X)*.1;
        double dy=(position.Y-window.Y)*.1;
        double r2=dx*dx+dy*dy+depth*depth;
        double sky=.011+.221/(1+1.7*r2);
        double exposure=1/(1+1.65*dx*dx+.6*dy*dy+1.16*depth*depth);
        double wind=Incident(air);
        double opening=Window*.01*exposure*(1-.004*Curtain);
        double mix=Min(.4,opening*(.2+.06*wind));

        // West-facing sunlight. Project this point back to the glazed aperture.
        // Partial penumbra avoids discontinuities while crossing the curtain edge.
        double along=dx+depth*Clamp((15-SolarHour)*.29,-1.1,1.6);
        double above=dy+depth*Clamp(1.24-.22*Abs(SolarHour-12.5),.14,1.24);
        double crossing=Clamp((1.17-Abs(along))/.14,0,1)*Clamp((.82-Abs(above))/.16,0,1);
        double clear=Clamp((1.17-Abs(along)-1.17*Curtain*.01)/.14,0,1);
        double beam=crossing*(.042+.958*clear)*Clamp((SolarHour-10.5)/3.5,0,1);
        double diffuse=sky*(1-.0093*Curtain);
        double solar=air.Sun*(.17*beam+.21*diffuse);
        double lux=LuxGain*100*air.Sun*(diffuse+.106*beam)+(Lamp*LuxGain+LuxOffset)*LampWeight(position);

        // A variable-speed jet from the high wall unit. Neither the camera nor the
        // selected bird affects the geometric weights.
        double fan=Mode==RoomMode.Cool?.23+.0077*Fan:0;
        double jet=0;
        if(fan>0)
        {
            var origin=new Vector3(33,17,5);
            var axis=Vector3.Normalize(Racks.At(Direction)-origin);
            var to=(position-origin)*.1f;
            double distance=Vector3.Dot(to,axis);
            double radial2=Max(0,to.LengthSquared()-distance*distance);
            double spread=.19+.145*Max(0,distance);
            if(distance>0)jet=Exp(-radial2/(2*spread*spread))/(1+.18*distance);
        }
        double radiator=1/(1+Vector3.DistanceSquared(position,new(-11,-3,12))*.009);
        double humidifier=1/(1+Vector3.DistanceSquared(position,new(-7,1,19))*.055);
        double mist=Evaporation(Relative(Temperature,Water,air.Pressure))*12;
        double heat=radiator*Heating/1800;
        double cool=(.10+.9*jet)*Cooling/1450;
        double speed=.045+opening*(.031+.46*wind)+fan*(.065+jet*1.21)+.055*heat+.06*mist*humidifier;
        double layer=(position.Y-7)*.1*Clamp(.12+.00025*Heating-.00019*Cooling,-.25,.55);
        double ta=Temperature+mix*(air.Temperature-Temperature)+.006*solar+
            1.56*heat-2.6*cool+layer-.55*mist*humidifier;
        double localW=Water+mix*(Ratio(air.Temperature,air.Humidity,air.Pressure)-Water)+
            .6*mist*humidifier-.16*cool*Clamp((Water-Ratio(11,100,air.Pressure))*.33,0,1);
        double radiant=Wall+.17*exposure*(air.Temperature-Wall)+5.4*heat;
        double noise=.0018+.009*Max(0,speed-.06)+.003*mist*(.35+.65*humidifier)+
            .005*fan+.0012*Heating/1800;
        return new(ta,Relative(ta,localW,air.Pressure),speed,lux,solar,radiant,Min(.085,noise));
    }

    public static readonly Vector3 LampPosition=new(-7.29f,3.53f,15.44f);
    private static double LampWeight(Vector3 p)
    {
        var lamp=LampPosition;
        return (340+Vector3.DistanceSquared(Racks.At(Site.Desk),lamp))/
            (340+Vector3.DistanceSquared(p,lamp));
    }

    private static void CheckMeasurement(double temperature,double humidity)
    {
        if(!(temperature is >=-40 and <=60))throw new ArgumentOutOfRangeException(nameof(temperature));
        if(!(humidity is >=0 and <=100))throw new ArgumentOutOfRangeException(nameof(humidity));
    }

    /// <summary>Optionally blend one fresh indoor observation after Step. Model offsets
    /// live at the designated measurement point. Never drives a physical device.</summary>
    public void FollowIndoor(double temperature,double humidity,double? lux=null,Site site=Site.Desk)
    {
        CheckMeasurement(temperature,humidity);
        if(lux!=null && !(lux is >=0 and <=200000))throw new ArgumentOutOfRangeException(nameof(lux));
        if(!Enum.IsDefined(site))throw new ArgumentOutOfRangeException(nameof(site));
        var sensed=At(site);
        var pressure=Outside.Pressure;
        double t0=Temperature,w0=Water;
        Temperature=Clamp(t0+.035*(temperature-sensed.Temperature),-65,100);
        Water=Max(0,w0+.035*(Ratio(temperature,humidity,pressure)-Ratio(sensed.Temperature,sensed.Humidity,pressure)));
        SensorGrams+=(Water-w0)*DryKg;
        LastHeatJ+=(Temperature-t0)*AirCapacity;
        Saturate(pressure);
        if(lux is double reading)
        {
            double weight=LampWeight(Racks.At(site));
            double baseLux=(sensed.Lux-LuxOffset*weight)/Max(.00001,LuxGain);
            double shade=baseLux>.1?Min(1,reading/baseLux):1;
            LuxGain+=(shade-LuxGain)*.16;
            LuxOffset+=.16*(Clamp((reading-baseLux)/weight,0,500000)-LuxOffset);
        }
    }

    public void ReleaseMeter() { LuxOffset=0; LuxGain=1; }

    public bool Valid()=>ValidSource() && Enum.IsDefined(Source) && Enum.IsDefined(Season) && Enum.IsDefined(Mode) &&
        Direction is Site.Tree or Site.Sill or Site.Desk or Site.PerchA &&
        Outdoor.Valid() && Window is >=0 and <=100 && Curtain is >=0 and <=100 &&
        Lamp is >=0 and <=1000 && Setpoint is >=16 and <=30 && Fan is >=0 and <=100 &&
        Mist is >=0 and <=300 && Tank is >=0 and <=2000 && Seconds is >=0 and <long.MaxValue &&
        Hour is >=0 and <24 && Temperature is >=-80 and <=125 && Wall is >=-80 and <=125 &&
        Water is >=0 and <=550 && Heating is >=0 and <=1800 && Cooling is >=0 and <=1450 &&
        Drain is >=0 and <1e15 && Condensed is >=0 and <1e15 && Evaporated is >=0 and <1e15 &&
        Abs(Vented)<1e15 && Biogenic is >=0 and <1e15 && Abs(SensorGrams)<1e15 && Abs(PressureGrams)<1e15 &&
        LuxGain is >=0 and <=1 && LuxOffset is >=0 and <=500000;
}
