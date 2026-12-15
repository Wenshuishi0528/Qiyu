using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Qiyu.Core;

/// <summary>Approximate centre of a selected city. No IP geolocation or device location.</summary>
public sealed record WeatherCity(string Name,string Region,double Latitude,double Longitude)
{
    public bool Valid()=>WeatherService.Label(Name,64)&&WeatherService.Label(Region,96,true)&&
        Latitude is >=-90 and <=90 && Longitude is >=-180 and <=180;
}

public sealed record WeatherReading(WeatherSample Sample,long Utc,int OffsetSeconds,long? SunriseUtc,
    long? SunsetUtc,bool IsDay,string Zone)
{
    // Keep absolute instants in the save. Resolve the local offset at the instant in question,
    // since the sunrise, reading and sunset can span a daylight-saving transition.
    public DateTimeOffset LocalAt(long unixSeconds)
    {
        var utc=DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
        if(WeatherService.ZoneName(Zone)&&TimeZoneInfo.TryFindSystemTimeZoneById(Zone,out var zone))
            return TimeZoneInfo.ConvertTime(utc,zone);
        return utc.ToOffset(TimeSpan.FromSeconds(OffsetSeconds));
    }
    [JsonIgnore] public DateTimeOffset LocalTime=>LocalAt(Utc);
    [JsonIgnore] public DateTimeOffset? LocalSunrise=>SunriseUtc is long rise?LocalAt(rise):null;
    [JsonIgnore] public DateTimeOffset? LocalSunset=>SunsetUtc is long set?LocalAt(set):null;
    public bool Valid()
    {
        bool Near(long? t)=>t==null||t>=Utc-93600&&t<=Utc+93600;
        return Utc is >=946684800 and <4102444800 && Near(SunriseUtc)&&Near(SunsetUtc)&&
            OffsetSeconds is >=-43200 and <=50400 && OffsetSeconds%60==0 && WeatherService.ZoneName(Zone)&&
            Sample.Valid()&&(IsDay||Sample.Sun==0);
    }
    public bool Fresh(long now)=>Valid()&&Utc>=now-3600&&Utc<=now+300;
}

/// <summary>The UI may surface Message. Raw server responses, URLs and queries stay private.</summary>
public sealed class WeatherException(string message) : Exception(message);

/// <summary>Open-Meteo noncommercial API. No connection until explicit search or fetch.
/// See https://open-meteo.com/en/docs and https://open-meteo.com/en/docs/geocoding-api.
/// City data based on GeoNames, rounded to hundredths of degrees. Omitted districts, village
/// names and ambiguous names can still be resolved via the opt-in search.</summary>
public static class WeatherService
{
    private static readonly (WeatherCity Place,string Alias)[] Presets =
    [
        (new("北京","中国",39.91,116.40),"Beijing"),
        (new("上海","中国",31.22,121.46),"Shanghai"),
        (new("广州","广东",23.12,113.25),"Guangzhou"),
        (new("深圳","广东",22.55,114.07),"Shenzhen"),
        (new("香港","香港",22.28,114.17),"Hong Kong"),
        (new("台北","台湾",25.05,121.53),"Taipei"),
        (new("成都","四川",30.67,104.07),"Chengdu"),
        (new("重庆","中国",29.56,106.56),"Chongqing"),
        (new("杭州","浙江",30.29,120.16),"Hangzhou"),
        (new("南京","江苏",32.06,118.78),"Nanjing"),
        (new("武汉","湖北",30.58,114.27),"Wuhan"),
        (new("长沙","湖南",28.20,112.97),"Changsha"),
        (new("苏州","江苏",31.30,120.60),"Suzhou"),
        (new("福州","福建省",26.06,119.31),"Fuzhou"),
        (new("昆明","云南",25.04,102.72),"Kunming"),
        (new("大连","辽宁",38.91,121.60),"Dalian"),
        (new("青岛","山东",36.06,120.38),"Qingdao"),
        (new("天津","中国",39.14,117.18),"Tianjin"),
        (new("西安","陕西",34.26,108.93),"Xian"),
        (new("哈尔滨","黑龙江",45.75,126.65),"Harbin"),
        (new("拉萨","西藏",29.65,91.10),"Lhasa"),
        (new("郑州","河南",34.76,113.65),"Zhengzhou"),
        (new("新加坡","新加坡",1.29,103.85),"Singapore"),
        (new("东京","日本",35.69,139.69),"Tokyo"),
        (new("首尔","韩国",37.57,126.98),"Seoul"),
        (new("伦敦","英国",51.51,-0.13),"London"),
        (new("巴黎","法国",48.85,2.35),"Paris"),
        (new("柏林","德国",52.52,13.41),"Berlin"),
        (new("纽约","美国",40.71,-74.01),"New York"),
        (new("洛杉矶","美国",34.05,-118.24),"Los Angeles"),
        (new("温哥华","加拿大",49.25,-123.12),"Vancouver"),
        (new("悉尼","澳大利亚",-33.87,151.21),"Sydney"),
        (new("奥克兰","新西兰",-36.85,174.76),"Auckland"),
        (new("吉隆坡","马来西亚",3.14,101.69),"Kuala Lumpur"),
        (new("曼谷","泰国",13.75,100.50),"Bangkok"),
        (new("迪拜","阿联酋",25.08,55.31),"Dubai"),
    ];
    public static IReadOnlyList<WeatherCity> Cities {get;}=Array.AsReadOnly(Presets.Select(x=>x.Place).ToArray());

    private const string Forecast="https://api.open-meteo.com/v1/forecast?";
    private const string Geo="https://geocoding-api.open-meteo.com/v1/search?";
    private const string Fields="temperature_2m,relative_humidity_2m,wind_speed_10m,wind_direction_10m,surface_pressure,global_tilted_irradiance_instant,is_day";
    private static readonly Lazy<HttpClient> Client=new(()=>new HttpClient(new SocketsHttpHandler
    {
        AllowAutoRedirect=false,UseCookies=false,ConnectTimeout=TimeSpan.FromSeconds(5),
        AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate,
        PooledConnectionLifetime=TimeSpan.FromMinutes(5)
    })
    {
        Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=128*1024,
        DefaultRequestHeaders={ { "User-Agent","Qiyu/0.18 (personal weather simulation)" } }
    });
    internal static bool Label(string? s,int max,bool empty=false)=>s!=null&&s.Length<=max&&
        (empty||!string.IsNullOrWhiteSpace(s))&&!s.Any(char.IsControl);
    internal static bool ZoneName(string? s)=>s is {Length:>0 and <=80}&&!s.StartsWith('/')&&
        s.All(c=>char.IsAsciiLetterOrDigit(c)||c is '/' or '_' or '-' or '+');
    private static string Key(string s)=>s.Replace(" ","").Replace("'","").Replace("’","").TrimEnd('市');
    public static WeatherCity[] Local(string query)
    {
        string k=Key(query?.Trim()??"");
        if(k.Length==0)return Cities.ToArray();
        bool Has(string x)=>Key(x).Contains(k,StringComparison.OrdinalIgnoreCase);
        return Presets.Where(x=>Has(x.Place.Name)||Has(x.Alias)||Has(x.Place.Region))
            .OrderByDescending(x=>x.Place.Name==k||Key(x.Alias).Equals(k,StringComparison.OrdinalIgnoreCase))
            .Select(x=>x.Place).ToArray();
    }
    private static WeatherException Missing()=>new("气象数据不完整，请稍后重试");
    private static async Task<T> Get<T>(string url,Func<JsonElement,T> parse,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            using var r=await Client.Value.GetAsync(url,HttpCompletionOption.ResponseContentRead,ct).ConfigureAwait(false);
            if(r.StatusCode==HttpStatusCode.TooManyRequests)throw new WeatherException("天气服务繁忙，稍后再试");
            if(r.StatusCode!=HttpStatusCode.OK)throw new WeatherException("天气服务暂不可用");
            var bytes=await r.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            using var document=JsonDocument.Parse(bytes,new JsonDocumentOptions{ MaxDepth=16 });
            ct.ThrowIfCancellationRequested();
            return parse(document.RootElement);
        }
        catch(OperationCanceledException) when(!ct.IsCancellationRequested)
        {throw new WeatherException("天气服务连接超时");}
        catch(Exception e) when(e is HttpRequestException or IOException)
        {ct.ThrowIfCancellationRequested();throw new WeatherException("暂时连不上天气服务");}
        catch(Exception e) when(e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException or OverflowException)
        {throw Missing();}
    }

    public static async Task<WeatherCity[]> SearchAsync(string query,CancellationToken ct=default)
    {
        ct.ThrowIfCancellationRequested();
        query=query?.Trim()??"";
        if(query.Length==0)return Cities.ToArray();
        if(!Label(query,64))throw new WeatherException("请缩短城市名后再试");
        var local=Local(query);
        if(query.Length<2)return local;
        try
        {
            var remote=await Get(Geo+"name="+Uri.EscapeDataString(query)+"&count=10&language=zh&format=json",ReadCities,ct).ConfigureAwait(false);
            return local.Concat(remote).DistinctBy(c=>(c.Latitude,c.Longitude)).Take(12).ToArray();
        }
        catch(WeatherException) when(local.Length!=0&&!ct.IsCancellationRequested){return local;}
    }
    internal static WeatherCity[] ReadCities(JsonElement root)
    {
        if(!root.TryGetProperty("results",out var list))return [];
        if(list.ValueKind!=JsonValueKind.Array||list.GetArrayLength()>32)throw Missing();
        List<WeatherCity> result=[];
        foreach(var c in list.EnumerateArray())
        {
            if(c.ValueKind!=JsonValueKind.Object)continue;
            string Str(string key)=>c.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()!.Trim():"";
            string name=Str("name"),kind=Str("feature_code");
            if(!Label(name,64)||kind!=""&&!kind.StartsWith("PPL",StringComparison.Ordinal))continue;
            string region=string.Join(" · ",new[]{Str("admin1"),Str("country")}.Where(s=>s.Length!=0&&s!=name).Distinct());
            if(!c.TryGetProperty("latitude",out var lat)||lat.ValueKind!=JsonValueKind.Number||!lat.TryGetDouble(out double y)||
               !c.TryGetProperty("longitude",out var lon)||lon.ValueKind!=JsonValueKind.Number||!lon.TryGetDouble(out double x))continue;
            var city=new WeatherCity(name,region==""?Str("country_code"):region,Math.Round(y,2),Math.Round(x,2));
            if(city.Valid())result.Add(city);
        }
        return result.ToArray();
    }

    public static async Task<WeatherReading> FetchAsync(WeatherCity city,CancellationToken ct=default)
    {
        ct.ThrowIfCancellationRequested();
        if(city==null||!city.Valid())throw new WeatherException("请重新选择城市");
        string coord=FormattableString.Invariant($"latitude={city.Latitude:F2}&longitude={city.Longitude:F2}");
        // In Open-Meteo's panel convention 0° is south, +90° west. Read irradiance on a
        // vertical west-facing plane directly to avoid applying orientation or clouds twice.
        string url=Forecast+coord+"&current="+Fields+"&daily=sunrise,sunset&forecast_days=1"+
            "&wind_speed_unit=ms&timezone=auto&timeformat=unixtime&tilt=90&azimuth=90";
        return await Get(url,root=>Read(root,city,DateTimeOffset.UtcNow.ToUnixTimeSeconds()),ct).ConfigureAwait(false);
    }

    internal static WeatherReading Read(JsonElement root,WeatherCity city,long now)
    {
        var current=root.GetProperty("current");
        var units=root.GetProperty("current_units");
        void Unit(string name,string symbol){if(units.GetProperty(name).GetString()!=symbol)throw Missing();}
        Unit("time","unixtime");Unit("temperature_2m","°C");Unit("relative_humidity_2m","%");
        Unit("wind_speed_10m","m/s");Unit("wind_direction_10m","°");Unit("surface_pressure","hPa");
        Unit("global_tilted_irradiance_instant","W/m²");
        double lat=root.GetProperty("latitude").GetDouble(),lon=root.GetProperty("longitude").GetDouble();
        double dx=Math.IEEERemainder(lon-city.Longitude,360)*Math.Cos(city.Latitude*Math.PI/180);
        if(lat is not (>=-90 and <=90)||lon is not (>=-180 and <=180)||
           Math.Abs(lat-city.Latitude)>1.5||Math.Abs(dx)>1.5)throw Missing();

        double Value(string key)=>current.GetProperty(key).GetDouble();
        bool day=current.GetProperty("is_day").GetInt32() switch {0=>false,1=>true,_=>throw Missing()};
        double solar=Value("global_tilted_irradiance_instant");
        if(solar is not (>=0 and <=1500))throw Missing();
        var sample=new WeatherSample(Value("temperature_2m"),Value("relative_humidity_2m"),Value("wind_speed_10m"),
            day?solar:0,Value("wind_direction_10m"),Value("surface_pressure")*.1);
        long stamp=current.GetProperty("time").GetInt64();
        long? Daily(string key)
        {
            if(!root.TryGetProperty("daily",out var d)||d.ValueKind!=JsonValueKind.Object||
               !d.TryGetProperty(key,out var a)||a.ValueKind!=JsonValueKind.Array||a.GetArrayLength()==0||
               a[0].ValueKind==JsonValueKind.Null)return null;
            // No sunrise or sunset on some dates in the polar regions.
            long t=a[0].GetInt64();return t<=0?null:t;
        }
        var value=new WeatherReading(sample,stamp,root.GetProperty("utc_offset_seconds").GetInt32(),
            Daily("sunrise"),Daily("sunset"),day,root.GetProperty("timezone").GetString()??"");
        if(!value.Valid())throw Missing();
        if(!value.Fresh(now))throw new WeatherException("气象时间与当前时间相差过大");
        return value;
    }
}
