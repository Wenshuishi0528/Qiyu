using Godot;
using System;
using Qiyu.Core;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace Qiyu;
public partial class Main
{
    internal int AirPage;
    private static double Adjust(string id,string key,double value,double step,double min=0,double max=100)
    {
        if(id.StartsWith(key+"@"))
        {
            int pct=int.Parse(id[(key.Length+1)..]);
            return Math.Clamp(Math.Round((min+(max-min)*pct/100)/step)*step,min,max);
        }
        if(id!=key+"+"&&id!=key+"-")return value;
        return Math.Clamp(value+(id==key+"+"?step:-step),min,max);
    }
    private void RoomButton(string id)
    {
        if(id=="climate"){ui.Panel="room";ui.Page=3;AirPage=0;return;}
        if(id.StartsWith("air-page")){AirPage=id[^1]-'0';View.InspectRoom(0);return;}
        if(id.StartsWith("air-view")){int target=id[^1]-'0';View.InspectRoom(target==View.Inspection?0:target);return;}
        if(Family.Layout<3){ui.Toast("在「空间」中回到笼内或房间");return;}
        if(!Testing&&(id.StartsWith("air-season")||id=="air-manual"))CancelWeather();
        void Change(Flock f)
        {
            var c=f.Climate;
            switch(id)
            {
                case "air-off":c.Mode=RoomMode.Off;break;
                case "air-cool":c.Mode=RoomMode.Cool;break;
                case "air-heat":c.Mode=RoomMode.Heat;break;
                case "air-add":c.Tank=2000;break;
                case "air-flow":
                    c.Direction=c.Direction switch{Site.Tree=>Site.Desk,Site.Desk=>Site.Sill,Site.Sill=>Site.PerchA,_=>Site.Tree};
                    break;
                case "air-manual":
                    c.UseManual();
                    break;
                default:
                    if(id.StartsWith("air-season"))
                    {c.Unlink();c.Season=(RoomSeason)(id[^1]-'0');}
                    else{
                        c.Setpoint=Adjust(id,"air-set",c.Setpoint,1,16,30);
                        c.Window=Adjust(id,"air-open",c.Window,5);
                        c.Curtain=Adjust(id,"air-shade",c.Curtain,5);
                        c.Lamp=Adjust(id,"air-lamp",c.Lamp,25,0,1000);
                        c.Fan=Adjust(id,"air-fan",c.Fan,5);
                        c.Mist=Adjust(id,"air-mist",c.Mist,25,0,300);
                        if(c.Source==RoomSource.Manual)
                        {
                            var w=c.Outdoor;
                            c.Outdoor=w with{
                                Temperature=Adjust(id,"air-out",w.Temperature,1,-30,48),
                                Humidity=Adjust(id,"air-rh",w.Humidity,5),
                                Wind=Adjust(id,"air-wind",w.Wind,.5,0,14),
                                Sun=Adjust(id,"air-sun",w.Sun,25,0,950),
                                Bearing=Adjust(id,"air-angle",w.Bearing,15,0,360)};
                        }
                    }
                    break;
            }
            f.RefreshClimate();
        }
        Pair(Change);
        if(!Testing)Commit();
    }
}
internal partial class Hud
{
    private void Dial(int y,string title,string key,double value,string label,double from=0,double to=100)
    {
        float x=left,cy=top+y;
        Txt(x,cy,title,16,ink,true);
        Txt(x+78,cy,label,16,green,true);
        Action(new R(x+173,cy-18,35,36),key+"-","−",false,true);
        Action(new R(x+321,cy-18,35,36),key+"+","＋",false,true,fs:16);
        float t=(float)Math.Clamp((value-from)/(to-from),0,1);
        Tile(new R(x+220,cy-3,88,6),line,3);
        if(t>0)Tile(new R(x+220,cy-3,t*88,6),green,3);
        DrawCircle(new V(x+220+t*88,cy),6,green);
        for(int j=0;j<=10;j++)Hot(new R(x+215+j*9,cy-18,9,36),key+"@"+j*10,"点按横条快速调整");
    }
    private void AirControls(State s)
    {
        if(s.Layout<3)
        {
            Caption(205,"实验区使用固定环境");
            Note(250,"回到家中，就可以调整空气和日照。");
            Duo(283,"layout3","回到笼内","layout4","回到房间");return;
        }
        var c=App.Family.Climate;
        string[] names=["起居","温控","天气","栖位"];
        for(int j=0;j<4;j++)Action(new R(left+j*90,top+167,85,38),"air-page"+j,names[j],App.AirPage==j,true,fs:16);
        // The slab belongs to the room. All other readings below are per site.
        Tile(new R(left,top+225,356,97),ink,18);
        for(int i=0;i<3;i++)
        {
            var x=left+18+i*116;
            Txt(x,top+253,i==0?"室内气温":i==1?"相对湿度":"当前照度",14,tint);
            Txt(x,top+290,i==0?$"{c.Temperature:0.0} °C":i==1?$"{c.Humidity:0.0}%":$"{s.LocalAir.Lux:0} lx",i==2?19:21,white,true);
        }
        void Watch(int y,int index,string label)
        {
            Action(new R(left,top+y,356,45),"air-view"+index,App.View.Inspection==index?"回到小鸟身边":label,App.View.Inspection==index,true);
        }
        if(App.AirPage==0)
        {
            Caption(365,"窗户与照明");
            Txt(left+224,top+365,$"换气 {c.ACH:0.0} 次/时",15,tone);
            Dial(415,"开窗","air-open",c.Window,$"{c.Window:0}%");
            Dial(472,"拉帘","air-shade",c.Curtain,$"{c.Curtain:0}%");
            Dial(529,"室内灯","air-lamp",c.Lamp,$"{c.Lamp:0} lx",0,1000);
            Rule(left,top+568,356);
            Caption(609,"光线");Txt(left+104,top+609,$"鸟舍时间    {(int)s.Hour:00} : {(int)(s.Hour*60)%60:00}",16,tone);
            Action(new R(left,top+642,112,43),"auto","自动",s.AutoLight,true);
            Action(new R(left+122,top+642,112,43),"day","日间",!s.AutoLight&&!s.Night,true);
            Action(new R(left+244,top+642,112,43),"night","夜间",!s.AutoLight&&s.Night,true);
            Note(721,"开窗时保留防护网，笼门可以独立开关。");
            Watch(756,1,"看窗边   ›");
        }
        else if(App.AirPage==1)
        {
            Action(new R(left,top+349,112,43),"air-off","关闭",c.Mode==RoomMode.Off,true);
            Action(new R(left+122,top+349,112,43),"air-cool","制冷",c.Mode==RoomMode.Cool,true);
            Action(new R(left+244,top+349,112,43),"air-heat","暖气",c.Mode==RoomMode.Heat,true);
            Dial(428,"目标温度","air-set",c.Setpoint,$"{c.Setpoint:0} °C",16,30);
            if(c.Mode==RoomMode.Cool){
                Dial(481,"送风","air-fan",c.Fan,$"{c.Fan:0}%");
                Action(new R(left,top+516,171,42),"air-flow","风向  ·  "+SiteLabel(c.Direction)+" ›",false,true,fs:16);
                Txt(left+194,top+537,$"排水 {c.Drain:0} g",15,tone);
            }else{
                Note(484,c.Mode==RoomMode.Heat?$"当前供暖  {c.Heating:0} W":"温控关闭，温度随室内外热量交换变化。");
                Note(535,$"空气含湿量  {c.Water:0.00} g/kg");
            }
            Rule(left,top+579,356);
            Caption(613,"蒸发式加湿器");
            Dial(663,"加湿量","air-mist",c.Mist,$"{c.Mist:0} g/h",0,300);
            Txt(left,top+713,$"余水 {c.Tank:0} mL",16,c.Tank<1?gold:tone);
            Action(new R(left+229,top+695,127,38),"air-add","添满水",false,true,fs:16);
            var warm=c.Mode==RoomMode.Heat;
            int idx=warm?3:2;
            Duo(758,"air-view"+idx,App.View.Inspection==idx?"回到小鸟":warm?"看暖气":"看空调","air-view4",App.View.Inspection==4?"回到小鸟":"看加湿器");
        }
        else if(App.AirPage==2)OutsidePanel(c);
        else
        {
            Caption(367,App.Given+"身边的空气");
            Note(408,$"{s.LocalAir.Temperature:0.0} °C    {s.LocalAir.Humidity:0}%    风速 {s.LocalAir.Wind:0.00} m/s");
            Rule(left,top+444,356);
            Site[] sites=[Site.PerchA,Site.Sill,Site.Tree,Site.Desk];
            string[] heads=["栖位","°C","湿度","m/s","lx"];
            int[] xx=[0,95,157,230,292];
            for(int i=0;i<5;i++)Txt(left+xx[i],top+477,heads[i],15,tone,true);
            for(int i=0;i<4;i++)
            {
                int y=524+47*i;
                var a=c.At(sites[i]);
                if(s.Place==sites[i]||i==0&&s.Place<Site.Sill)Tile(new R(left-6,top+y-20,369,40),tint,10);
                string[] v=[SiteLabel(sites[i]),a.Temperature.ToString("0.0"),a.Humidity.ToString("0")+"%",a.Wind.ToString("0.00"),a.Lux.ToString("0")];
                for(int j=0;j<5;j++)Txt(left+xx[j],top+y,v[j],16,ink,j==0);
            }
            Note(722,"各行取栖木中心。鸟身边会随位置变化。");
            Watch(756,5,"看整个房间   ›");
        }
    }
    private static string SiteLabel(Site site)=>site switch{Site.Tree=>"攀爬树",Site.Sill=>"窗边",Site.Desk=>"书桌",_=>"笼内"};
    private void OutsidePanel(RoomClimate c)
    {
        int selected=c.Source==RoomSource.Seasonal?(int)c.Season:c.Source==RoomSource.Manual?4:-1;
        string[] seasons=["春","夏","秋","冬","自定"];
        for(int i=0;i<5;i++)Action(new R(left+i*72,top+347,67,41),i==4?"air-manual":"air-season"+i,seasons[i],i==selected,true,fs:16);
        if(c.Source==RoomSource.Manual)
        {
            var w=c.Outdoor;
            Dial(436,"室外温度","air-out",w.Temperature,$"{w.Temperature:0.0} °C",-30,48);
            Dial(493,"相对湿度","air-rh",w.Humidity,$"{w.Humidity:0}%");
            Dial(550,"风速","air-wind",w.Wind,$"{w.Wind:0.0} m/s",0,14);
            Dial(607,"来风角度","air-angle",w.Bearing,$"{w.Bearing:0}°",0,360);
            Dial(664,"窗面日照","air-sun",w.Sun,$"{w.Sun:0} W/m²",0,950);
        }
        else
        {
            var w=c.Outside;
            Caption(450,c.Source==RoomSource.City&&c.City is {} city?Main.Short(city.Name,9)+"  ·  窗外":"窗外");
            Note(506,$"气温   {w.Temperature:0.0} °C       相对湿度   {w.Humidity:0}%");
            Note(554,$"风速   {w.Wind:0.0} m/s      风向   {w.Bearing:0}°");
            Note(602,$"窗面日照    {w.Sun:0} W/m²");
            Note(660,c.Source==RoomSource.City&&c.Cached is {} weather?$"当地  {weather.LocalTime:HH:mm} 更新    ·    Open-Meteo":
                c.City!=null?"城市天气已过期，暂用季节天气。":"季节和时刻会改变气温、湿度、风与日照。");
        }
        Note(722,c.City!=null&&!c.Automatic?"模拟光照 · 选择「自动」恢复当地昼夜。":"窗户朝西，270° 的来风正对窗面。");
        Duo(756,"wx-city","跟随城市","wx-meter","室内实测",c.City!=null?0:App.Linked?1:-1);
    }
}
