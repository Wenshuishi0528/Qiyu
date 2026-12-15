using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Qiyu.Core;
using Godot;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace Qiyu;

public partial class Main
{
    private CancellationTokenSource? net;
    private Task<WeatherCity[]>? lookup;
    private Task<WeatherReading>? update;
    private Task<IndoorReading>? reading;
    private IndoorReading? latest;
    private WeatherCity? candidate;
    private LineEdit? cityBox;
    private double nextWeather,nextMeter,nextCheck;
    private int failed;
    private string sensor="";
    private static long Utc=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    internal WeatherCity[] Cities=WeatherService.Local("");
    internal int Offset;
    internal string StationNote="",MeterNote="";
    internal bool Linked=>sensor!="";
    internal bool BusyWeather=>update!=null||lookup!=null;
    internal double IndoorT,IndoorRh;
    internal static string Short(string s,int length)=>s.Length<=length?s:s[..(length-1)]+"…";
    private void CancelWeather()
    {
        net?.Cancel();net?.Dispose();net=null;
        lookup=null;update=null;candidate=null;StationNote="";
    }
    private void Disconnect()
    {
        CancelWeather();EndCity(false);StopSensor();
        Cities=WeatherService.Local("");Offset=failed=0;nextWeather=nextCheck=0;
    }
    private void OpenStation()
    {
        home.UseMeter(null,0);
        if(home.Climate.City!=null&&qa=="")
        {
            long now=Utc;
            if(!home.CheckWeather(now)&&home.Climate.Cached is {} cached)
                home.SyncWeather(home.Climate.City,cached,now,false);
            else StationNote="上次的天气已过期，暂用季节天气";
        }
    }
    private void CityName()
    {
        if(cityBox!=null)return;
        cityBox=new LineEdit{MaxLength=50,PlaceholderText="城市名或拼音，按回车搜索",ContextMenuEnabled=false,
            Position=new V(ui.Size.X-404,122),Size=new V(356,47)};
        ui.AddChild(cityBox);
        cityBox.AddThemeFontOverride("font",new SystemFont{FontNames=["Microsoft YaHei UI","Microsoft YaHei","SimHei"]});
        cityBox.AddThemeFontSizeOverride("font_size",19);
        cityBox.TextSubmitted+=_=>EndCity(true);
        cityBox.FocusExited+=()=>EndCity(false);
        cityBox.GrabFocus();
    }
    private void EndCity(bool submit)
    {
        if(cityBox==null)return;
        var input=cityBox;cityBox=null;
        string q=input.Text.Trim();input.QueueFree();
        if(!submit)return;
        CancelWeather();Offset=0;
        Cities=WeatherService.Local(q);
        if(q.Length<2 || qa!="" || Cities.Length>0&&Cities[0].Name==q)
        {
            if(Cities.Length==0)StationNote="试试输入完整的城市名";return;
        }
        net=new();lookup=WeatherService.SearchAsync(q,net.Token);StationNote="正在查找城市…";
    }
    private void Connect(WeatherCity selected)
    {
        CancelWeather();
        if(qa!="")return;
        net=new();candidate=selected;
        StationNote="正在更新"+Short(selected.Name,10)+"…";
        update=WeatherService.FetchAsync(selected,net.Token);
    }
    private void StopSensor()
    {
        sensor="";reading=null;latest=null;MeterNote="";
        home.UseMeter(null,0);
    }
    private void PickMeter()
    {
        if(files!=null||qa!="")return;
        var dialog=files=new FileDialog{FileMode=FileDialog.FileModeEnum.OpenFile,Access=FileDialog.AccessEnum.Filesystem,
            Title="选择本机的温湿度读数",UseNativeDialog=true,Filters=["*.json ; JSON 读数"]};
        AddChild(dialog);
        void Close(){files=null;dialog.QueueFree();}
        dialog.Canceled+=Close;
        dialog.FileSelected+=path=>{
            Close();
            try{path=Path.GetFullPath(path);}catch(Exception){ui.Toast("请选择本机的 JSON 文件");return;}
            if(!path.EndsWith(".json",StringComparison.OrdinalIgnoreCase)||path.StartsWith(@"\\"))
            {ui.Toast("请选择本机的 JSON 文件");return;}
            StopSensor();sensor=path;nextMeter=0;MeterNote="正在读取…";
        };
        dialog.PopupCenteredRatio(.7f);
    }

    // All completions are consumed on the Godot thread. Switching homes, cancelling or
    // selecting a new source drops the pending task before it can mutate the simulation.
    private void UpdateStation(long? wallTime=null)
    {
        if(Testing||Reel.Playing||home.Layout<3)return;
        double now=Now;
        if(now<nextCheck)return;
        nextCheck=now+.25;
        long utc=wallTime??Utc;
        if(home.CheckWeather(utc))StationNote="天气已过期，暂用季节天气";
        if(lookup is {IsCompleted:true} results)
        {
            lookup=null;
            if(results.IsCompletedSuccessfully)
            {
                Cities=results.Result;Offset=0;
                StationNote=Cities.Length>0?"":"未找到城市，换个名字试试";
            }
            else StationNote=results.Exception?.GetBaseException().Message is {} msg && results.Exception.GetBaseException() is WeatherException ? msg:"暂时查不到，试试常用城市";
        }
        if(update is {IsCompleted:true} job)
        {
            update=null;
            if(job.IsCompletedSuccessfully&&candidate!=null&&home.SyncWeather(candidate,job.Result,utc,home.Climate.City!=candidate))
            {
                failed=0;nextWeather=now+900;StationNote="";
                Commit();
            }
            else
            {
                failed=Math.Min(4,failed+1);
                nextWeather=now+60*(1<<failed);
                StationNote=job.Exception?.GetBaseException() is WeatherException err?err.Message:"本次未能更新天气";
            }
            candidate=null;
        }
        if(!BusyWeather&&home.Climate.City is {} city&&now>=nextWeather)Connect(city);
        if(!Linked)return;
        if(latest!=null&&!latest.Usable(utc))
        {
            latest=null;home.UseMeter(null,0);MeterNote="读数已过期，等待文件更新";
        }
        if(reading is {IsCompleted:true} sample)
        {
            reading=null;
            if(sample.IsCompletedSuccessfully&&home.UseMeter(sample.Result,utc))
            {
                var m=latest=sample.Result;
                var stamp=DateTimeOffset.FromUnixTimeSeconds(m.Stamp).ToLocalTime();
                MeterNote=$"{stamp:HH:mm:ss}    {m.Temperature:0.0} °C    {m.Humidity:0.#}%"+(m.Lux is {} lux?$"    {lux:0} lx":"");
            }
            else
            {
                if(latest==null)home.UseMeter(null,0);
                MeterNote=latest!=null?"沿用上一次有效读数，等待更新":sample.Exception?.GetBaseException() is InvalidDataException bad ? bad.Message : "读数不可用，等待文件更新";
            }
        }
        if(reading==null&&now>=nextMeter)
        {
            nextMeter=now+5;
            var path=sensor;
            reading=Task.Run(()=>IndoorReading.Read(path,utc));
        }
    }
    private void StationCommand(string id)
    {
        if(Testing){ui.Toast("回到鸟舍后可以接入实况");return;}
        var c=home.Climate;
        switch(id)
        {
            case "wx-back":ui.Panel="room";ui.Page=3;AirPage=2;return;
            case "wx-city":ui.Panel="city";return;
            case "wx-search":CityName();return;
            case "wx-all":CancelWeather();Offset=0;Cities=WeatherService.Local("");return;
            case "wx-prev":Offset=Offset<=0?Math.Max(0,(Cities.Length-1)/5*5):Offset-5;return;
            case "wx-next":Offset=Offset+5<Cities.Length?Offset+5:0;return;
            case "wx-stop":
                CancelWeather();c.Unlink();home.RefreshClimate();Commit();ui.Toast("已停止城市同步");return;
            case "wx-sync":
                if(c.City!=null)Connect(c.City);return;
            case "wx-meter":
                ui.Panel="meter";IndoorT=Math.Clamp(Math.Round(c.Temperature*2)*.5,0,45);IndoorRh=Math.Round(c.Humidity);return;
            case "wx-open":PickMeter();return;
            case "wx-release":StopSensor();return;
            case "wx-apply":
                StopSensor();c.SetIndoor(IndoorT,IndoorRh);home.RefreshClimate();Commit();ui.Toast("已设定房间初始温湿度");return;
        }
        if(id.StartsWith("wx-id")&&int.TryParse(id[5..],out int i)&&i>=0&&i<Cities.Length)
        {Connect(Cities[i]);return;}
        IndoorT=Adjust(id,"wx-t",IndoorT,.5,0,45);
        IndoorRh=Adjust(id,"wx-h",IndoorRh,1,0,100);
    }
}

internal partial class Hud
{
    private void CityPanel()
    {
        var c=App.Family.Climate;
        Duo(100,"wx-search","搜索城市","wx-all","常用城市");
        Note(178,"按回车联网搜索，选中城市后同步天气。");
        int page=App.Offset/5+1,total=Math.Max(1,(App.Cities.Length+4)/5);
        for(int j=0;j<5&&j+App.Offset<App.Cities.Length;j++)
        {
            int n=j+App.Offset;
            var town=App.Cities[n];
            string label=Main.Short(town.Name,9)+(town.Region==town.Name||town.Region==""?"":"   ·   "+Main.Short(town.Region,8));
            Action(new R(left,top+203+j*51,356,43),"wx-id"+n,label,c.City==town,true,fs:17);
        }
        if(total>1)Duo(468,"wx-prev","‹  上一页","wx-next",$"下一页  {page} / {total}  ›");
        Rule(left,top+537,356);
        var active=c.City;
        if(active!=null&&c.Cached is {} r)
        {
            Caption(570,Main.Short(active.Name,8)+$"    {r.LocalTime:MM/dd HH:mm} 更新");
            string day=r.LocalSunrise is {} start && r.LocalSunset is {} end?$"日出  {start:HH:mm}      日落  {end:HH:mm}":r.IsDay?"白天":"夜间";
            Note(609,App.StationNote!=""?App.StationNote:day);
            Duo(643,"wx-sync","更新天气","wx-stop","停止同步");
        }
        else
        {
            Caption(570,"城市时间与室外天气");
            Note(611,App.StationNote!=""?App.StationNote:"每 15 分钟更新，室内随天气慢慢变化。");
            if(App.BusyWeather)Single(643,"wx-all","取消");
            else Note(658,"切回四季或自定天气即可停止同步。");
        }
        Note(720,"天气  Open-Meteo     地名  GeoNames");
        Single(756,"wx-back","‹  返回天气");
    }
    private void MeterPanel()
    {
        var c=App.Family.Climate;
        Caption(125,"设定房间起点");
        Dial(188,"温度","wx-t",App.IndoorT,$"{App.IndoorT:0.0} °C",0,45);
        Dial(247,"湿度","wx-h",App.IndoorRh,$"{App.IndoorRh:0}%");
        Single(291,"wx-apply",App.Linked?"断开读数并应用":"应用一次",true);
        Rule(left,top+372,356);
        Caption(413,"接入室内传感器");
        Note(456,"选择本机 JSON 文件，每 5 秒读一次。");
        Note(492,"以书桌为测点，温湿度必填，照度可选。");
        Note(528,"超过 5 分钟未更新，恢复房间自身变化。");
        if(App.Linked)Duo(560,"wx-open","更换文件","wx-release","断开读数");
        else Single(560,"wx-open","选择读数文件");
        Note(643,App.Linked?App.MeterNote:"文件只在当前鸟舍打开期间读取。");
        var local=c.At(Site.Desk);
        Txt(left,top+707,$"书桌   {local.Temperature:0.0} °C     {local.Humidity:0}%     {local.Lux:0} lx",17,green,true);
        Single(756,"wx-back","‹  返回天气");
    }
}
