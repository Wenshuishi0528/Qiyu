using System.Text.Json.Serialization;
using static System.Math;

namespace Qiyu.Core;

// Only quantities experienced by this bird reach Policy. No room map or remote temperatures.
internal readonly record struct BodySense(double Load,double Drowsy,double Brightness,
    double Breath,double Recovery,bool Active);

public sealed partial class State
{
    public ThermalBody Thermal {get;set;}=new();
}

public sealed partial class Memory
{
    public PerchExperience Shelter {get;set;}=new();
}

/// <summary>Independent learned outcomes for five places and three periods of the lived day.
/// A poor afternoon visit need not extinguish a morning preference. No update on overflight.</summary>
public sealed class PerchExperience
{
    public double[] Values {get;set;}=new double[15];
    public double[] When {get;set;}=new double[15];
    public int[] Samples {get;set;}=new int[15];
    internal bool Valid(double now)=>Values is {Length:15}&&Values.All(x=>x is >=-1 and <=1)&&
        When is {Length:15}&&When.All(x=>x>=0&&x<=now)&&Samples is {Length:15}&&Samples.All(x=>x>=0);
    private static int Index(Site site,double hour)
    {
        int j=site switch {Site.PerchA=>0,Site.PerchB=>1,Site.Sill=>2,Site.Tree=>3,Site.Desk=>4,_=>-1};
        return j<0?-1:j+5*(hour is >=5 and <12?0:hour is >=12 and <19?1:2);
    }
    public double Estimate(Site site,double hour,double now)
    {
        int i=Index(site,hour);
        if(i<0||Samples[i]==0)return 0;
        // Old visits decay over lived days, including while experience updates are frozen.
        return Values[i]*Exp(-Max(0,now-When[i])/(86400*(1+Min(5,Samples[i]*.09))));
    }
    internal void Observe(State s,double burden,double relief)
    {
        int i=Index(s.Place,s.Hour);
        if(i<0||!s.Learning||s.Recall||s.Action is Act.Fly or Act.Call||s.Ticks-s.LastLanding<480||
            s.Meeting!=Encounter.None||s.Alert>.24||s.VisitAlarm>.36||s.Ticks%600!=0)return;
        double predicted=Estimate(s.Place,s.Hour,s.Time);
        double outcome=Clamp(.16-1.21*burden+.24*relief,-1,.34);
        Values[i]=predicted+(outcome-predicted)*(outcome<predicted?.167:.107);
        Samples[i]=(int)Min(Samples[i]+1L,1_000_000L);
        When[i]=s.Time;
    }
}

/// <summary>Reduced heat and water balance. Coefficients are simulation assumptions.
/// Display dimensionless signals only. Effective conductances and capacities are not clinical data.</summary>
public sealed class ThermalBody
{
    public double Heat {get;set;}                 // signed load, not a thermometer
    public double Load {get;set;}
    public double Fluff {get;set;}
    public double WingLift {get;set;}
    public double Breath {get;set;}
    public double Recovery {get;set;}
    public double FluffDemand {get;set;}
    public double WingDemand {get;set;}
    public double BreathDemand {get;set;}
    public double Brightness {get;set;}=.8;
    public double Drowsy {get;set;}
    public double Phase {get;set;}              // gradual phase bias in hours
    public double WaterDebt {get;set;}
    public double Reserve {get;set;}            // units shared with Digestion.Water
    public double CoreShift {get;set;}
    public double Surface {get;set;}=30.8;
    public double FluxGrams {get;set;}
    public double FluxJ {get;set;}
    public bool Tracking {get;set;}
    public double LastLight {get;set;}=-1;
    public long Reconsidered {get;set;}=-1800;
    public int FlyTicks {get;set;}
    public int RestTicks {get;set;}
    public int ActiveTicks {get;set;}
    public double LocalStrain {get;set;}
    public double Arrival {get;set;}
    public long Landing {get;set;}=-1;
    [JsonIgnore] internal BodySense Sensation=>new(Load,Drowsy,Brightness,Breath,Recovery,Tracking);
    internal bool Valid(long ticks)=>Heat is >=-1 and <=1&&Load is >=0 and <=1&&Fluff is >=0 and <=1&&
        FluffDemand is >=0 and <=1&&WingDemand is >=0 and <=1&&BreathDemand is >=0 and <=1&&
        WingLift is >=0 and <=1&&Breath is >=0 and <=1&&Recovery is >=0 and <=1&&Brightness is >=0 and <=1&&
        Drowsy is >=0 and <=1&&Phase is >=-2 and <=2&&WaterDebt is >=0 and <=1&&
        Reserve is >=0 and <=20&&CoreShift is >=-4 and <=4&&Surface is >=-100 and <=160&&
        LastLight is >=-1 and <=1&&Reconsidered<=ticks&&FlyTicks is >=0 and <=60&&
        RestTicks is >=0 and <=60&&ActiveTicks is >=0 and <=60&&LocalStrain is >=0 and <=1&&
        Arrival is >=0 and <=1&&Landing<=ticks&&FluxGrams is >=0 and <1e9&&Abs(FluxJ)<1e13;
    public (double Grams,double Watts) TakeFlux()
    {
        var result=(FluxGrams,FluxJ);FluxGrams=FluxJ=0;
        return result;
    }
    internal void TrackActivity(State s)
    {
        // Smooth postural and respiratory drives at 60 Hz between thermal steps.
        Fluff+=(FluffDemand-Fluff)*.00181;
        WingLift+=(WingDemand-WingLift)*.00310;
        Breath+=(BreathDemand-Breath)*.00501;
        // Accumulate fractions rather than sampling a rapid flight only on whole seconds.
        if(s.Action==Act.Fly && s.Mode==Passage.Flight)FlyTicks++;
        else if(s.Action==Act.Rest)RestTicks++;
        else if(s.Action is Act.Fly or Act.Call or Act.Push or Act.Preen or Act.Step)ActiveTicks++;
    }
    internal void Release()
    {
        Tracking=false;FlyTicks=RestTicks=ActiveTicks=0;LastLight=-1;
        FluxGrams=FluxJ=0;
    }
    private const double Stock=8, Scale=.76;
    private static double Unit(double x)=>Clamp(x,0,1);
    private void Initialise(State s,double pending)
    {
        if(Tracking)return;
        // Old saves contain an urge and an intestinal pool, but no tissue reservoir.
        Reserve=Max(0,Stock-s.Thirst*Scale-.84*pending);
        WaterDebt=Unit((Stock-Reserve)/Scale);
        Tracking=true;
    }
    public void AfterSip(State s)
    {
        Initialise(s,Max(0,s.Digestion.Water-.082));
        // A sip satiates in anticipation of absorption. Do not credit it to tissue yet.
        s.Thirst=Unit((Stock-Reserve-.84*s.Digestion.Water)/Scale);
    }
    private static double Saturation(double t)=>.6112*Exp(17.62*t/(243.12+t));
    private bool Light(State s,double lux,double rest)
    {
        double light=Unit(Log(1+Max(0,lux)/3)/Log(201));
        bool shift=LastLight>=0&&Abs(light-LastLight)>.38&&s.Ticks-Reconsidered>1620;
        if(LastLight<0)Brightness=light;
        Brightness+=(light-Brightness)*(light>Brightness?.19:.068);
        LastLight=light;
        // A short lamp pulse can interrupt rest, without advancing the flock clock.
        double phase=(s.Hour+Phase)*PI/12;
        double dawn=Sin(phase);
        Phase=Clamp(Phase+(.43*Brightness-.14)*dawn*(1-.66*rest)/7200-Phase/172800,-2,2);
        double night=Unit(.45+.76*Cos(phase));
        double sleep=Unit(.42*night+.52*(1-Brightness)+.17*s.SleepDebt+(s.Night?.12:0));
        Drowsy+=(sleep-Drowsy)*.027;
        return shift;
    }
    // Integrate a second. Heat is positive into the body. Evaporation is positive into the room.
    internal bool Advance(State s,double food,double pace)
    {
        var d=s.Digestion;var a=s.LocalAir;
        Initialise(s,d.Water);
        double flying=FlyTicks/60d,rest=RestTicks/60d,active=ActiveTicks/60d;
        FlyTicks=RestTicks=ActiveTicks=0;
        bool flash=Light(s,a.Lux,rest);
        Recovery=Unit(.945*Recovery+.48*flying+.015*active);
        double size=s.Species==Species.PeachFaced?.68:1;
        double margin=((s.Seed%229)/228d-.5)*.92;
        double cold=Max(0,-Heat),warm=Max(0,Heat);
        FluffDemand=Unit(.14*rest+.96*cold-.15*warm);
        WingDemand=Unit((warm-.14)*1.38+Recovery*.26)*(1-flying);
        BreathDemand=Unit(.69*Recovery+.78*warm+.22*flying);

        // Two stores coupled through the feather layer. Air movement helps only while
        // the surface is warmer than air. Solar and longwave exchange remain separate.
        double core=40.5+CoreShift+margin;
        double velocity=Min(15,Max(0,a.Wind))+4*flying;
        double coupling=.095*(1-.39*Fluff+1.02*WingLift+1.2*flying);
        double inner=coupling*(core-Surface);
        double area=1+.52*WingLift+.62*flying;
        double convective=(.060+.083*Sqrt(velocity))*(Surface-a.Temperature)*area;
        double radiation=.046*(Surface-a.Radiant)*area;
        double conduction=.005*(Surface-a.Temperature)*(1-flying);
        double dry=convective+radiation+conduction;
        double sun=.0047*a.Solar;
        double nightRest=s.Night?rest:0;
        double production=1.095+.89*cold-.13*warm-.09*rest-.13*nightRest+.18*active+6.4*flying+.14*Recovery;
        // Vapour-pressure deficit limits evaporative heat loss. Insensible loss is
        // buffered near rest; high humidity can make an active animal warmer.
        double vapour=Saturation(a.Temperature)*a.Humidity*.01;
        double gradient=Clamp((Saturation(35+.4*CoreShift)-vapour)/4.23,0,1.45);
        // Mild skin warming at rest recruits dry heat loss first. Escalate when
        // the core warms too, or activity produces a short burst of excess heat.
        double cooling=Unit(Max(warm-.23-.18*nightRest,.36*(CoreShift-.5)));
        double demand=(.000073*(.82+.18*gradient)*(1-.28*rest)*(1-.61*nightRest)+
            .000265*(cooling+.27*Recovery+.65*flying)*Sqrt(gradient))*Min(1,gradient*6);
        double water=d.Water*.023*(s.Night?.8:1);
        d.Water-=water;
        double generated=.046*food+.000019*(1+.5*active+flying-.27*rest);
        Reserve+=water+generated;
        double evap=Min(Reserve,demand);
        Reserve-=evap;
        WaterDebt=Unit((Stock-Reserve)/Scale);
        double renal=.000254*pace*(1-.63*WaterDebt)*(1-.23*rest)*(1-.94*nightRest);
        double filtered=Min(Reserve,renal+.032*Max(0,Reserve-Stock));
        Reserve-=filtered;
        d.Liquid+=filtered;
        WaterDebt=Unit((Stock-Reserve)/Scale);
        s.Thirst=Unit((Stock-Reserve-.84*d.Water)/Scale);
        FluxGrams+=evap*size;
        // The room has already budgeted incoming solar radiation. Redirect the fraction
        // intercepted by this body, then return its sensible heat exchange.
        FluxJ+=(dry-sun)*size;
        Surface=Clamp(Surface+(sun+inner-dry)/8,-100,160);
        CoreShift=Clamp(CoreShift+(production-inner-2450*evap)/145,-4,4);
        double skin=Clamp((Surface-30.8-margin)*.071,-.82,.82);
        double drive=Clamp(.43*CoreShift+skin,-1,1);
        Heat+=(drive-Heat)*.125;
        double draught=Unit((a.Wind-.23)*.94)*(1-.70*warm);
        double strain=Unit(.83*Abs(skin)+.32*draught+.0019*a.Solar+.18*Unit((a.Lux-11000)/17000));
        LocalStrain+=(strain-LocalStrain)*.115;
        Load=Unit(.54*LocalStrain+.54*Abs(Heat)+.14*draught);
        if(s.LastLanding!=Landing){Landing=s.LastLanding;Arrival=Load;}
        s.Memory.Shelter.Observe(s,LocalStrain,Arrival-Load);
        if((flash || Load>.58&&s.Ticks-s.LastLanding>=900)&&s.Ticks-Reconsidered>1620&&
           s.Action is Act.Rest or Act.Idle or Act.Look && s.Meeting==Encounter.None&&
           s.Digestion.Posture==0&&s.Lid==0&&s.GateLid==0)
        {
            Reconsidered=s.Ticks;return true;
        }
        return false;
    }
}
