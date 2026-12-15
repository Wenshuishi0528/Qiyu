using System.Text.Json;
using System.Text.Json.Serialization;
namespace Qiyu.Core;

/// <summary>One local observation at the desk. The file path belongs to the desktop session only.</summary>
public sealed record IndoorReading(double Temperature,double Humidity,double? Lux,long Stamp)
{
    public bool Usable(long now)=>Temperature is >=-40 and <=60 && Humidity is >=0 and <=100 &&
        (Lux==null||Lux is >=0 and <=200000) && Stamp>=now-300 && Stamp<=now+30;
    public static IndoorReading Read(string path,long now)
    {
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        long length=file.Length;
        if(length is <2 or >16384)throw new InvalidDataException("请选择 16 KB 以内的测量文件");
        long modified=new DateTimeOffset(File.GetLastWriteTimeUtc(file.SafeFileHandle)).ToUnixTimeSeconds();
        byte[] bytes=new byte[length];
        file.ReadExactly(bytes);
        if(file.Length!=length||new DateTimeOffset(File.GetLastWriteTimeUtc(file.SafeFileHandle)).ToUnixTimeSeconds()!=modified)
            throw new IOException("文件更新中");
        int start=bytes.AsSpan().StartsWith("\uFEFF"u8)?3:0;
        using var doc=JsonDocument.Parse(bytes.AsMemory(start),new(){MaxDepth=4});
        var root=doc.RootElement;
        double Value(string k)=>root.GetProperty(k).GetDouble();
        var v=new IndoorReading(Value("temperature"),Value("humidity"),
            root.TryGetProperty("lux",out var lx)&&lx.ValueKind!=JsonValueKind.Null?lx.GetDouble():null,modified);
        if(!v.Usable(now))throw new InvalidDataException("请检查数值，使用五分钟内的读数");
        return v;
    }
}

public sealed partial class RoomClimate
{
    [JsonInclude] public WeatherCity? City {get;private set;}
    [JsonInclude] public WeatherReading? Cached {get;private set;}
    private bool ValidSource()=>City==null ? Cached==null&&Source!=RoomSource.City :
        City.Valid()&&Cached?.Valid()==true&&Source!=RoomSource.Manual;
    [JsonInclude] public double PressureGrams {get;private set;}
    // Switching to a distant city changes the reference pressure, not the temperature or
    // relative humidity of the room. Account separately for the mixing-ratio conversion.
    private void AdjustPressure(double from)
    {
        double to=Outside.Pressure;
        if(to==from)return;
        double old=Water;
        Water=Ratio(Temperature,Relative(Temperature,Water,from),to);
        PressureGrams+=(Water-old)*DryKg;
    }
    internal void UseSeason()
    {
        double pressure=Outside.Pressure;
        Source=RoomSource.Seasonal;
        AdjustPressure(pressure);
    }
    public void UseManual()
    {
        if(Source==RoomSource.Manual)return;
        var current=Outside;
        double daylight=Night?(Source==RoomSource.City && Outdoor.Sun>0?Outdoor.Sun:240):current.Sun;
        City=null;Cached=null;Source=RoomSource.Manual;
        Outdoor=current with {Sun=daylight};
    }
    public void Unlink()
    {
        UseSeason();City=null;Cached=null;Outdoor=new(21,55,1.6,240);
    }
    internal void Link(WeatherCity choice,WeatherReading reading)
    {
        double pressure=Outside.Pressure;
        City=choice;Cached=reading;
        // The meteorological wind is measured at 10 m. Approximate attenuation at a sheltered facade.
        Outdoor=reading.Sample with{Wind=reading.Sample.Wind*.45};
        Source=RoomSource.City;
        AdjustPressure(pressure);
    }
    private bool CityDark(double hour)
    {
        var value=Cached!;
        if(value.LocalSunrise is not {} rise || value.LocalSunset is not {} set)return !value.IsDay;
        double start=rise.TimeOfDay.TotalHours,end=set.TimeOfDay.TotalHours;
        return start==end?!value.IsDay:start<end?hour<start||hour>=end:hour>=end&&hour<start;
    }
}

public sealed partial class Flock
{
    // Only explicit commands cross the boundary from real time to simulation time.
    // Browser requests, file access and wall clocks never run during a simulation step.
    public bool SyncWeather(WeatherCity city,WeatherReading reading,long now,bool activate=true)
    {
        if(!city.Valid()||!reading.Fresh(now))return false;
        Climate.Link(city,reading);
        long local=(long)(reading.LocalAt(now).TimeOfDay.TotalSeconds*60)%5184000;
        First.S.ClockTicks=local;
        if(Second!=null)Second.S.ClockTicks=local;
        if(activate||First.S.AutoLight)AutomaticLight();else RefreshClimate();
        return true;
    }
    public bool CheckWeather(long now)
    {
        if(Climate.Source!=RoomSource.City||Climate.Cached?.Fresh(now)==true)return false;
        Climate.UseSeason();
        RefreshClimate();return true;
    }
    private IndoorReading? meter;
    private long remaining;
    public bool UseMeter(IndoorReading? sample,long now)
    {
        if(sample==null||!sample.Usable(now))
        {
            meter=null;remaining=0;Climate.ReleaseMeter();RefreshAir();return false;
        }
        if(sample.Lux==null)Climate.ReleaseMeter();
        meter=sample;
        remaining=Math.Clamp(301+sample.Stamp-now,1,301);
        return true;
    }
    private void BlendMeter()
    {
        if(meter==null)return;
        if(remaining--<=0){UseMeter(null,0);return;}
        Climate.FollowIndoor(meter.Temperature,meter.Humidity,meter.Lux);
    }
}
