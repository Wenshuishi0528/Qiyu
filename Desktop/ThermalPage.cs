using Godot;
using Qiyu.Core;
using R=Godot.Rect2;
using V=Godot.Vector2;
namespace Qiyu;
internal partial class Hud
{
    private void ThermalPage(State s)
    {
        var b=s.Thermal;var a=s.LocalAir;
        Caption(195,"此刻的体感");
        Action(new R(left+214,top+174,142,40),"body","回到身体",false,true,fs:16);
        Tile(new R(left,top+238,356,130),tint,17);
        Txt(left+18,top+268,$"{a.Temperature:0.0} °C     湿度 {a.Humidity:0}%     {a.Lux:0} lx",17,ink,true);
        Txt(left+18,top+306,$"风速  {a.Wind:0.00} m/s    日照负荷  {a.Solar:0} W/m²",16,tone);
        var feel=b.Heat switch{<-.45=>"偏冷",<-.15=>"稍凉",>.45=>"偏热",>.15=>"稍暖",_=>"平稳"};
        var what=b.Recovery>.26?"活动后恢复中":b.Fluff>.29?"体羽逐渐蓬松":b.WingLift>.22?"翅膀稍稍离开体侧":b.Breath>.28?"呼吸加快":b.Drowsy>.60?"有些困倦":"呼吸平缓";
        Txt(left+18,top+340,$"{feel}    ·    {what}",16,green,true);
        Meter(407,"缺水",b.WaterDebt);
        Meter(451,"困意",b.Drowsy);
        Meter(495,"余热",b.Recovery);
        Rule(left,top+533,356);
        Caption(572,"栖位经验");
        int band=s.Hour is >=5 and <12?0:s.Hour is >=12 and <19?1:2;
        Txt(left+248,top+572,new[]{"清晨与上午","午后","夜间"}[band],16,tone);
        var places=new[]{Site.PerchA,Site.PerchB,Site.Sill,Site.Tree,Site.Desk};
        for(int i=0;i<5;i++){
            var m=s.Memory.Shelter;
            int n=m.Samples[band*5+i];float y=top+618+i*39;
            float value=(float)m.Estimate(places[i],s.Hour,s.Time);
            Txt(left,y,i==0?"高栖木":i==1?"低栖木":SiteLabel(places[i]),16,ink);
            float x=left+89;
            DrawLine(new V(x,y),new V(x+145,y),line,4);
            if(n>0)DrawCircle(new V(x+72.5f+value*72.5f,y),6,value<-.22f?gold:green);
            Txt(left+255,y,n==0?"还没体验":value<-.24f?"体感不佳":value>.08?"体感舒适":"逐渐熟悉",15,n==0?tone:green);
        }
    }
}
