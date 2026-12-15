using Qiyu.Core;
internal static partial class FieldChecks
{
    private static void SharedRoom()
    {
        var f=Flock.Adopt(Species.Cockatiel,LifeStage.Adult,7043);
        f.AutomaticLight();
        f.Climate.Window=45;f.Climate.Mode=RoomMode.Cool;f.Climate.Season=RoomSeason.Summer;
        f.Climate.Setpoint=19;f.Climate.Mist=130;
        f.RefreshClimate();
        f.Advance(2.35);Need(f.Join(),"climate join");f.Advance(23.06);
        var expected=Flock.Load(f.Save());
        f.Advance(150.45);
        for(int i=0;i<15045;i++)expected.Advance(.01);
        Need(f.Climate.Seconds==175,"room stepped twice");
        Need(f.Climate.Temperature==expected.Climate.Temperature&&f.Climate.Water==expected.Climate.Water,"climate time slicing");
        Need(f.First.S.LocalAir!=f.Second!.S.LocalAir,"one air per site");
        f.SetNight(true);Need(f.Climate.Daylight==0,"night");
        f.Climate.Lamp=160;f.RefreshClimate();
        Need(f.First.S.LocalAir.Lux>0&&f.Climate.Daylight==0,"separate lamps");
        var copy=f.Fork();copy.Climate.Window=0;
        Need(f.Climate.Window==45,"cloned own room");
        var mobile=Flock.Adopt(Species.PeachFaced,LifeStage.Adult,992);
        mobile.Rehouse(4);mobile.Climate.Window=85;
        mobile.First.Begin(new(Act.Fly,Site.Gate));mobile.Advance(.37);
        var moving=Flock.Load(mobile.Save());
        mobile.Advance(91);moving.Advance(91);
        Need(mobile.Save()==moving.Save(),"mid-flight restore");
        var old=System.Text.Json.Nodes.JsonNode.Parse(f.Save())!.AsObject();
        old.Remove("Climate");old["FlockVersion"]=2;
        Need(Flock.Load(old.ToJsonString()).Climate.Valid(),"legacy room migration");
        Console.WriteLine("PASS room clock, separated light, fork, compatibility");
    }
}
