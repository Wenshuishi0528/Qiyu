using Qiyu.Core;
using System;
using System.IO;
using System.Threading.Tasks;
namespace Qiyu;
public partial class Main
{
    private void FieldChecks()
    {
        if(Array.IndexOf(Godot.OS.GetCmdlineUserArgs(),"--station-live")>=0)
        {
            Run("",()=>{Do("climate");Do("air-page2");Do("wx-city");},10);
            Run("live",()=>{
                candidate=WeatherService.Cities[0];
                update=WeatherService.FetchAsync(candidate);update.GetAwaiter().GetResult();
                nextCheck=0;UpdateStation();
                Require(home.Climate.City==WeatherService.Cities[0]&&home.Climate.Cached is {} r&&r.Fresh(Utc),"live public city in exported runtime");
                checks.Add($"Open-Meteo {home.Climate.City?.Name} {home.Climate.Cached?.LocalTime:yyyy-MM-dd HH:mm zzz}  {home.Climate.Outdoor.Temperature:0.0} C");
            },14);
            Run("liveoutside",()=>Click("wx-back"));
            Run("",()=>{Do("wx-stop");Require(home.Climate.City==null,"explicit opt out");});
            return;
        }
        Run("",()=>{Do("close");Do("day");Do("room");},10);
        Run("",()=>Click("voices"));
        Run("score",()=>Click("teach-open"));
        Run("teaching",()=>{Click("teach-key00");Click("teach-play");Require(Live.S.Songs.Phrases.Count==0,"no early knowledge");Evolve(2.4);Require(Live.S.Songs.Latest?.Heard.Length==6,"hand-made tune heard");});
        Run("practice",()=>{
            Until(s=>s.Songs.Phrases.Exists(p=>p.Practices>=2&&p.Heard.Length==6),700);
            ui.Toast("",0);
        });
        Run("",()=>{Click("teach-first");Click("teach-latest");Require(SelectedPhrase?.Heard.Length==6,"stable selection while a peer sings");});
        Run("",()=>{Click("teach-delete");Require(Confirming,"confirm before removal");});
        Run("",()=>{var id=SelectedPhrase!.Id;Click("teach-delete");Require(!Live.S.Songs.Phrases.Exists(x=>x.Id==id),"remove one tune");Click("teach-back");});
        Run("",()=>Click("climate"),10);
        Run("air",()=>{Click("air-open+");Click("air-shade+");Click("air-lamp+");Require(Family.Climate.Lamp>0&&Family.Climate.Window>0,"lighting and ventilation");});
        Run("curtains",()=>{Do("air-open@80");Do("air-shade@40");Click("air-view1");},16);
        Run("",()=>Click("air-page1"));
        Run("",()=>Click("air-cool"));
        Run("cool",()=>{Click("air-flow");Click("air-view2");audio.Ambience(Family.Climate,.7);Require(audio.FanDb> -60,"audible fan");audio.Hush();},18);
        Run("heater",()=>{Click("air-heat");Do("air-view3");},13);
        Run("water",()=>{Do("air-mist@50");Click("air-view4");},12);
        Run("places",()=>{Click("air-page3");Do("air-view5");},12);
        Run("weather",()=>{Click("air-page2");Do("air-manual");});
        Run("towns",()=>Click("wx-city"));
        Run("",()=>Click("wx-next"));
        Run("",()=>{Click("wx-prev");Click("wx-search");});
        Run("townsearch",()=>{cityBox!.Text="北京";EndCity(true);Require(Cities.Length==1,"search based on typed city");});
        Run("town",()=>{
            Click("wx-id0");
            candidate=Cities[0];
            update=Task.FromResult(new WeatherReading(new(-5.8,34,4,0,12,102),1797241500,28800,1797204466,1797238207,false,"Asia/Shanghai"));
            nextCheck=0;UpdateStation(1797241500);
            Require(Family.Climate.City==Cities[0]&&Live.S.Night,"city sync and sunset");
        });
        Run("linked",()=>Click("wx-back"));
        Run("",()=>Click("wx-city"));
        Run("",()=>{Click("wx-stop");Click("wx-back");Require(Family.Climate.City==null,"city off");});
        Run("meter",()=>Click("wx-meter"));
        Run("",()=>{Click("wx-t+");Click("wx-h-");Click("wx-apply");Require(Family.Climate.Temperature==IndoorT,"one shot calibration");});
        Run("reading",()=>{
            sensor=Path.Combine(qa,"模拟读数.json");
            File.WriteAllText(sensor,"""{"temperature":23.1,"humidity":48,"lux":560}""");
            reading=Task.FromResult(IndoorReading.Read(sensor,Utc));nextCheck=0;nextMeter=Now+60;
            UpdateStation();Evolve(37);Require(MeterNote.Contains("560"),"JSON desk meter");ui.Toast("",0);
        });
        Run("",()=>{Click("wx-release");Click("wx-back");Require(!Linked,"disconnect");Do("day");});
        Run("",()=>{Do("air-season0");Do("air-off");Do("air-mist@0");Do("air-shade@0");Do("air-open@0");Do("air-lamp@0");Do("close");});
        Run("",()=>Do("journal"),9);
        Run("",()=>Click("body"));
        Run("sensation",()=>{Click("thermal");Require(Live.S.Thermal.Tracking,"local heat and water");});
        Run("",()=>Do("close"));
    }
}
