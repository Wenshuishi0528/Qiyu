using static System.Math;
using Qiyu.Core;

public static class BodyTrials
{
    private static void Check(bool condition,string name)
    {
        if(!condition)throw new InvalidOperationException("body: "+name);
        Console.WriteLine("PASS "+name);
    }
    private static State At(Species species,RoomSpot a,Site site=Site.Sill,bool learn=true,int hour=15)
    {
        var s=new State{Seed=413,Species=species,Thirst=.28,Learning=learn,Layout=4,Action=Act.Idle,Place=site,Destination=site,
            LocalAir=a,ClockTicks=hour*216000, LastLanding=0};
        return s;
    }
    private static void Step(State s,int seconds,Act act=Act.Idle)
    {
        s.Action=act;if(act==Act.Fly)s.Mode=Passage.Flight;
        for(int i=0;i<seconds;i++)
        {
            for(int j=0;j<60;j++){s.Ticks++;s.Thermal.TrackActivity(s);}
            s.Thermal.Advance(s,0,s.Species==Species.PeachFaced?1.14:1);
        }
    }
    private static int Sill(State s,int hour)
    {
        var atDoor=new Sense(Site.Gate,Act.Look,false,s.Time,false,false,false,.31,.23,.12,.62,.01,0,0,.55,.03,
            true,false,.36,null,s.Space,Settled:52,Hour:hour,Body:new(0,0,.8,0,0,true));
        var choose=new Stream64{Value=911};var grip=new Stream64{Value=287};
        int count=0;
        for(int i=0;i<1600;i++)if(Policy.Choose(atDoor,s.Memory,choose,grip).Site==Site.Sill)count++;
        return count;
    }
    private static void Physiology(Species species)
    {
        var air=new RoomSpot(23,50,.05,400,0,23,.002);
        var normal=At(species,air);
        var cool=At(species,air with{Temperature=14,Radiant=14,Wind=.61});
        var hot=At(species,air with{Temperature=35,Humidity=25,Radiant=35});
        var humid=At(species,hot.LocalAir with{Humidity=95});
        var draft=At(species,hot.LocalAir with{Wind=1.1});
        var bright=At(species,air with{Temperature=30,Radiant=30,Solar=125,Lux=13100});
        var frozen=At(species,bright.LocalAir,learn:false);
        foreach(var s in new[]{normal,cool,hot,humid,draft,bright,frozen})Step(s,420);
        Check(cool.Thermal.Fluff>normal.Thermal.Fluff+.18 && hot.Thermal.WingLift>normal.Thermal.WingLift+.24 &&
            cool.Thermal.Heat<normal.Thermal.Heat && hot.Thermal.Heat>normal.Thermal.Heat && hot.Thermal.Breath>.19,
            species+" cold and hot posture");
        Check(draft.Thermal.Heat<hot.Thermal.Heat&&hot.Thermal.FluxGrams>humid.Thermal.FluxGrams &&
            hot.Thirst>humid.Thirst&&humid.Thermal.Heat>hot.Thermal.Heat,"heat exchange, humidity and thirst");
        var oldHeat=hot.Thermal.Heat;
        hot.LocalAir=air;
        Step(hot,1);Check(hot.Thermal.Heat>.75*oldHeat,"gradual thermal inertia");
        Step(hot,600);Check(Abs(hot.Thermal.Heat)<.15,"thermal recovery");
        Check(frozen.Memory.Shelter.Samples.All(i=>i==0) &&
            bright.Memory.Shelter.Estimate(Site.Sill,15,bright.Time)<-.14 &&
            bright.Memory.Shelter.Estimate(Site.Tree,15,bright.Time)==0 &&
            bright.Memory.Shelter.Estimate(Site.Sill,8,bright.Time)==0,"individual local history and frozen control");
        int early=Sill(bright,8), late=Sill(bright,15), control=Sill(frozen,15);
        Check(early==control&&early>late+45,$"afternoon visits {late}, morning {early}, frozen {control} of 1600");
        bright.LocalAir=air;Step(bright,1200);
        Check(Sill(bright,15)>late+45,"relearning after shelter");
        var lowLight=At(species,air with{Lux=0},hour:22);
        var nightLamp=At(species,air with{Lux=460},hour:22);
        lowLight.Night=nightLamp.Night=true;
        Step(lowLight,240,Act.Rest);Step(nightLamp,240,Act.Rest);
        Check(lowLight.Thermal.Drowsy>nightLamp.Thermal.Drowsy+.32&&Abs(lowLight.Thermal.Phase-nightLamp.Thermal.Phase)<.02,"night lamp and independent clock");
        Step(normal,2,Act.Fly);
        double immediate=normal.Thermal.Recovery;
        Step(normal,60);
        Check(immediate>.5&&normal.Thermal.Recovery<.14,"flight recovery");
        var sip=At(species,air);
        var v=sip.Thermal;var d=sip.Digestion;
        Step(sip,1);
        double stock=v.Reserve,initial=stock+d.Water+d.Liquid,drive=sip.Thirst;
        v.TakeFlux();
        d.Water+=.082;v.AfterSip(sip);
        Check(v.Reserve==stock&&sip.Thirst<drive,"swallow before absorption");
        Step(sip,40);
        var flow=v.TakeFlux();
        double residual=Abs(initial+.082+.000019*40-(d.Water+d.Liquid+v.Reserve+flow.Grams/(species==Species.PeachFaced?.68:1)));
        Check(v.Reserve>stock&&residual<1e-10&&v.TakeFlux()==(0d,0d),$"water conservation {residual:E3}, one flux drain");
        var room=new RoomClimate();
        room.Step(15,true,false,flow.Grams/40,flow.Watts/40);
        Check(Abs(room.Biogenic-flow.Grams/40)<1e-11,"body to room vapour transfer");
    }

    private static void Night(Species species,double c)
    {
        var f=Flock.Adopt(species,LifeStage.Adult,4143);
        var s=f.First.S;
        f.SetNight(true);f.Climate.SetIndoor(c,50);
        f.Climate.Source=RoomSource.Manual;f.Climate.Outdoor=new(c,50,0,0);
        int visits=0,rest=0,longest=0;bool here=false;
        for(int i=0;i<43200;i++)
        {
            f.Advance(1);
            if(s.Place==Site.Water&&!here)visits++;
            here=s.Place==Site.Water;
            rest=s.Action==Act.Rest?rest+1:0;longest=Max(longest,rest);
        }
        string title=$"{species} {c}C night, 12h visits={visits} sips={s.Memory.Sips} longest rest={longest}s shift={s.Thermal.CoreShift:F2}";
        Check(visits<=(c<25?3:5) && s.Memory.Sips<=(c<25?13:22) && longest>900 && Abs(s.Thermal.CoreShift)<1.6,title);
    }
    public static void Run()
    {
        foreach(var species in Enum.GetValues<Species>())
        {
            Physiology(species);
            Night(species,23);Night(species,30);
        }
        var a=Flock.Adopt(Species.Cockatiel,LifeStage.Adult,1678);
        var animal=a.First;
        Check(animal.S.AutoLight&&a.Climate.DarkAt(19)&&!a.Climate.DarkAt(10),"automatic daylight at adoption");
        a.Climate.Season=RoomSeason.Summer;
        Check(!a.Climate.DarkAt(19)&&a.Climate.DarkAt(3),"seasonal day length");
        a.Rehouse(4);
        animal.S.Place=animal.S.Destination=Site.Sill;animal.Whistle();a.Advance(.1);
        Check(animal.S.VisitAlarm==0,"whistles do not penalize place memory");
        animal.Tap();Check(animal.S.VisitAlarm>.36,"startle suppresses site learning");
        var f=Flock.Adopt(Species.Cockatiel,LifeStage.Adult,94331);
        f.Join(73611);f.Advance(57.38);var b=Flock.Load(f.Save());
        f.Advance(68.77);b.Advance(68.77);
        Check(f.Save()==b.Save(),"paired partial-second physiological checkpoint");
    }
}
