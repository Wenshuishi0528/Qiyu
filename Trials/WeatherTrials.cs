using System.Text.Json;
using Qiyu.Core;

public static class WeatherTrials
{
    public static void Run()
    {
        static void Check(bool b,string what){if(!b)throw new InvalidOperationException("weather "+what);}
        static void Reject(Action attempt,string what)
        {
            try{attempt();}
            catch(WeatherException){return;}
            throw new InvalidOperationException("accepted "+what);
        }
        var city=WeatherService.Local("北京")[0];
        Check(WeatherService.Cities.All(c=>c.Valid())&&WeatherService.Cities.Count>=12,"preset data");
        Check(WeatherService.Local("beijing").First()==city&&WeatherService.Local("Xi'an").First().Name=="西安","aliases");
        Check(WeatherService.Local("苏州").First().Region=="江苏","Suzhou");
        Check(!new WeatherCity("A","",double.NaN,0).Valid(),"bad city");
        using var d=JsonDocument.Parse("""
          {"results":[{"name":"阿姆斯特丹","admin1":"北荷兰省","country":"荷兰","feature_code":"PPLC","latitude":52.37403,"longitude":4.88969},
            {"name":"bad","latitude":500,"longitude":10},{"name":"filter","feature_code":"PARK","latitude":1,"longitude":2}]}
          """);
        var remote=WeatherService.ReadCities(d.RootElement);
        Check(remote.Length==1&&remote[0].Longitude==4.89&&remote[0].Region.Contains("荷兰"),"geocode");
        const long time=1797241500;
        const string sample="""
          {"latitude":39.89,"longitude":116.36,"utc_offset_seconds":28800,"timezone":"Asia/Shanghai",
           "current_units":{"time":"unixtime","temperature_2m":"°C","relative_humidity_2m":"%","wind_speed_10m":"m/s",
             "wind_direction_10m":"°","surface_pressure":"hPa","global_tilted_irradiance_instant":"W/m²"},
           "current":{"time":1797241500,"temperature_2m":-5.8,"relative_humidity_2m":34,"wind_speed_10m":1.47,
             "wind_direction_10m":10,"surface_pressure":1034.2,"global_tilted_irradiance_instant":50.0,"is_day":0},
           "daily":{"sunrise":[1797204466],"sunset":[1797238207]}}
          """;
        WeatherReading Parse(string json,long now=time)
        {
            using var doc=JsonDocument.Parse(json);
            return WeatherService.Read(doc.RootElement,city,now);
        }
        var obs=Parse(sample);
        Check(obs.Valid()&&obs.Sample.Sun==0&&obs.LocalTime.Hour==17&&obs.LocalTime.Minute==45,"night and UTC");
        Check(obs.LocalSunrise?.Hour==7&&obs.LocalSunset?.Hour==16,"sunrise/sunset");
        Check(obs.Sample.Wind==1.47&&Math.Abs(obs.Sample.Pressure-103.42)<1e-7,"units");
        Check(JsonSerializer.Deserialize<WeatherReading>(JsonSerializer.Serialize(obs))==obs,"cached observation roundtrip");
        Check(Parse(sample.Replace("is_day\":0","is_day\":1")).Sample.Sun==50,"west plane");
        Check(Parse(sample.Replace("1797204466","null")).LocalSunrise==null,"polar event");
        Reject(()=>Parse(sample,time+3601),"stale UTC");
        Reject(()=>Parse(sample,time-301),"future UTC");
        Reject(()=>Parse(sample.Replace("m/s","km/h")),"wind units");
        Reject(()=>Parse(sample.Replace("1034.2","103.42")),"pressure range");
        Reject(()=>Parse(sample.Replace("39.89","-22")),"wrong location");
        Check(!(obs with {OffsetSeconds=31001}).Valid(),"invalid offset");
        if(TimeZoneInfo.TryFindSystemTimeZoneById("America/New_York",out _))
        {
            var ny=obs with {Zone="America/New_York",OffsetSeconds=-18000};
            long summer=new DateTimeOffset(2026,7,1,12,0,0,TimeSpan.Zero).ToUnixTimeSeconds();
            Check(ny.LocalTime.Offset.TotalHours==-5&&ny.LocalAt(summer).Offset.TotalHours==-4,"DST");
        }
        try
        {
            WeatherService.FetchAsync(city,new CancellationToken(true)).GetAwaiter().GetResult();
            throw new InvalidOperationException("ignored cancellation");
        }
        catch(OperationCanceledException){}
        Console.WriteLine($"Weather OK: {WeatherService.Cities.Count} local cities, units, UTC/DST, solar, geocoding, cache, bad responses and cancellation (offline)");
    }
}
