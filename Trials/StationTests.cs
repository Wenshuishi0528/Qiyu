using Qiyu.Core;

internal static class StationTests
{
    internal static void Run(string dir)
    {
        void Check(bool ok,string what)
        {
            if(!ok)throw new InvalidOperationException(what);
            Console.WriteLine("PASS "+what);
        }
        var f=Flock.Adopt(Species.PeachFaced,LifeStage.Adult,7468);
        f.Join(6699);
        var city=WeatherService.Local("北京")[0];
        const long now=1797241500;
        var reading=new WeatherReading(new(-5.8,34,4,0,12,102),now,28800,1797204466,1797238207,false,"Asia/Shanghai");
        double t0=f.Climate.Temperature;
        Check(f.SyncWeather(city,reading,now) && f.Second!.S.Night && f.First.S.Hour==17.75 &&
            f.Climate.Outside.Temperature==-5.8 && f.Climate.Temperature==t0 &&
            f.Second.S.Ticks==0 && f.Second.S.ClockTicks==f.First.S.ClockTicks,"city clock, sunset, outdoor boundary and no aging");
        f.Advance(20.42);var clone=Flock.Load(f.Save());
        clone.Advance(60);f.Advance(60);
        Check(f.Save()==clone.Save()&&f.Climate.Temperature<t0&&f.Climate.City==city,"conditional cache and room inertia");
        f.SetNight(false);
        Check(f.Climate.Outside.Sun>0 && f.Climate.Outside.Temperature==-5.8&&!f.Second!.S.Night,"explicit day during city night");
        f=Flock.Load(f.Save());f.AutomaticLight();
        Check(f.Climate.Outside.Sun==0&&f.First.S.Night&&f.Second!.S.Night,"return to synchronized city sunset");
        Check(!f.CheckWeather(now+3599)&&f.CheckWeather(now+3601)&&f.Climate.Source==RoomSource.Seasonal &&
            !f.SyncWeather(city,reading,now+3601),"one-hour weather expiry");
        f.Climate.Unlink();Check(Flock.Load(f.Save()).Climate.City==null,"stop sync");
        f.Climate.SetIndoor(23,90);
        var high=reading with {Sample=reading.Sample with {Pressure=65}};
        Check(f.SyncWeather(city,high,now)&&Math.Abs(f.Climate.Humidity-90)<.0001,"altitude switch stable humidity");
        f.CheckWeather(now+3601);
        f.Advance(1);
        Check(Math.Abs(f.Climate.Temperature-23)<.1&&Math.Abs(f.Climate.Humidity-90)<1&&Math.Abs(f.Climate.PressureGrams)<1e-7,"altitude fallback stable and accounted");
        f.Climate.Unlink();
        string file=Path.Combine(dir,"readings.json");
        File.WriteAllText(file,"{\"temperature\":26.8,\"humidity\":66.5,\"lux\":320}");
        File.SetLastWriteTimeUtc(file,DateTimeOffset.FromUnixTimeSeconds(now).UtcDateTime);
        var obs=IndoorReading.Read(file,now);
        Check(obs.Lux==320&&!obs.Usable(now+301)&&f.UseMeter(obs,now),"sensor timestamp and JSON");
        f.Advance(145);
        var desk=f.Climate.At(Site.Desk);
        Check(Math.Abs(desk.Temperature-26.8)<.5 && Math.Abs(desk.Humidity-66.5)<2 && Math.Abs(desk.Lux-320)<3,"indoor convergence");
        f.Advance(165);
        Check(f.Climate.LuxOffset==0 && f.Climate.LuxGain==1,"stale sensor releases local light");
        void Reject(string data)
        {
            File.WriteAllText(file,data);File.SetLastWriteTimeUtc(file,DateTimeOffset.FromUnixTimeSeconds(now).UtcDateTime);
            try{IndoorReading.Read(file,now);}
            catch(Exception ex)when(ex is System.Text.Json.JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException){return;}
            throw new InvalidOperationException("accepted invalid meter");
        }
        Reject("{}");Reject("{\"temperature\":25,\"humidity\":111}");Reject(new string('0',16385));Reject("{");
        Console.WriteLine("PASS bad indoor samples rejected");
    }
}
