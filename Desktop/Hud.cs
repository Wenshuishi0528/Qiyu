using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using Qiyu.Core;
using V=Godot.Vector2;
using R=Godot.Rect2;

namespace Qiyu;

// Immediate drawing keeps the visual and hit-test positions identical under DPI/stretch and drawer travel.
internal partial class Hud:Control
{
    public Main App=null!;
    private readonly List<(R Area,string Key)> hits=new();
    private Font regular=null!,bold=null!;
    private Texture2D logo=null!;
    private readonly Dictionary<(Color,int,bool),StyleBoxFlat> styles=new();
    private static readonly Color ink=new("193e37"),tone=new("536d63"),green=new("226856"),paper=new("fffef8"),
        accent=new("f6c665"),tint=new("e7efe7"),line=new("d5e0d5"),dark=new("163c35ef"),white=new("fffff9"),gold=new("a96623");
    private float remaining,slide,awake;
    public void Wake()=>awake=3.5f;
    private string message="",hint="";
    private R hintBox;
    public string Panel="";
    public bool Clean;
    public int Page;
    private const float Width=408;
    public float Shift=>Clean||App.Corner?0:slide*(Width+28);
    private float left,top;
    public override void _Ready()
    {
        regular=new SystemFont{FontNames=["Microsoft YaHei UI","Microsoft YaHei","SimHei","Segoe UI"],FontWeight=400};
        bold=new SystemFont{FontNames=["Microsoft YaHei UI","Microsoft YaHei","SimHei","Segoe UI"],FontWeight=700};
        logo=GD.Load<Texture2D>("res://Mark.svg");
        MouseFilter=MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }
    public void Toggle(string menu){Panel=Panel==menu?"":menu;Page=0;Clean=false;}
    public void Toast(string text,float seconds=2.5f){message=text;remaining=seconds;}
    public void Animate(float dt)
    {
        remaining-=dt;awake-=dt;
        slide=Mathf.Lerp(slide,Panel==""||Clean?0:1,1-Mathf.Exp(-dt*17f));
        if(slide>.999f)slide=1;if(slide<.001f)slide=0;
        QueueRedraw();
    }
    public string Hit(V p)
    {
        if(Clean)return "";
        for(int i=hits.Count-1;i>=0;--i)if(hits[i].Area.HasPoint(p))return hits[i].Key;
        return "";
    }
    public V CenterOf(string id)=>hits.Find(t=>t.Key==id).Area.GetCenter();
    private void Tile(R r,Color color,int radius=15,bool shadow=false)
    {
        var k=(color,radius,shadow);
        if(!styles.TryGetValue(k,out var st))
        {
            st=new StyleBoxFlat{BgColor=color,AntiAliasing=true};
            st.SetCornerRadiusAll(radius);
            if(shadow){st.ShadowColor=new Color("1726192d");st.ShadowSize=14;st.ShadowOffset=new V(0,4);}
            styles[k]=st;
        }
        DrawStyleBox(st,r);
    }
    private void Txt(float x,float y,string s,int fs=18,Color? c=null,bool heavy=false,float w=-1,HorizontalAlignment alignment=HorizontalAlignment.Left)
    {
        var f=heavy?bold:regular;
        DrawString(f,new V(Mathf.Round(x),Mathf.Round(y+(f.GetAscent(fs)-f.GetDescent(fs))*.5f)),s,alignment,w,fs,c??ink);
    }
    private void Ctr(R r,string s,int fs,Color c,bool heavy=false)=>Txt(r.Position.X,r.GetCenter().Y,s,fs,c,heavy,r.Size.X,HorizontalAlignment.Center);
    private void Rule(float x,float y,float w)=>DrawLine(new V(x,y),new V(x+w,y),line,1.2f,true);
    private bool Hot(R r,string id,string tip="")
    {
        hits.Add((r,id));if(!r.HasPoint(GetLocalMousePosition()))return false;
        if(tip!=""){hint=tip;hintBox=r;}return true;
    }
    private void Icon(string key,V o,Color color)
    {
        void Path(params float[] xy)
        {
            V[] pts=new V[xy.Length/2];
            for(int i=0;i<pts.Length;i++)pts[i]=o+new V(xy[i*2],xy[i*2+1]);
            DrawPolyline(pts,color,2,true);
        }
        void Arc(float x,float y,float r,float a=0,float b=6.29f)=>DrawArc(o+new V(x,y),r,a,b,32,color,2,true);
        switch(key)
        {
            case "sound": case "mute":
                Path(-10,-4,-6,-4,0,-9,0,9,-6,4,-10,4,-10,-4);
                if(key=="mute"){Path(5,-4,12,4);Path(12,-4,5,4);}else{Arc(0,0,6,-.77f,.77f);Arc(0,0,11,-.84f,.84f);}break;
            case "wide":
                Path(-10,-4,-10,-9,-4,-9);Path(4,-9,10,-9,10,-4);Path(-10,4,-10,9,-4,9);Path(4,9,10,9,10,4);Arc(0,0,4);break;
            case "help":
                Arc(0,0,3);Arc(0,0,8);
                for(int k=0;k<8;k++){var v=V.Right.Rotated(k*Mathf.Pi/4);DrawLine(o+v*7,o+v*11,color,3.1f,true);}
                break;
            case "hide":Path(-12,0,-8,-5,-3,-7,3,-7,8,-5,12,0,8,5,3,7,-3,7,-8,5,-12,0);Arc(0,0,3.3f);break;
            case "whistle":Path(-4,5,-4,-8,8,-10,8,3);Arc(-7,6,3.2f);Arc(5,4,3.2f);Path(-4,-4,8,-6);break;
            case "tap":Path(-8,1,-4,3,-4,-6,-1,-7,0,1,3,-1,9,2,8,7,5,10,-2,10,-9,4,-8,1);
                Arc(-2,-5,6,3.32f,4.35f);Arc(-2,-5,6,5.15f,6.2f);break;
            case "offer":Path(-10,-4,10,-4,9,5,6,8,-6,8,-9,5,-10,-4);Path(-10,0,10,0);Path(-3,-4,-3,-8,3,-8,3,-4);break;
            case "room":
                Path(-10,-6,-5,-6);Path(1,-6,10,-6);Arc(-2,-6,3);
                Path(-10,5,1,5);Path(7,5,10,5);Arc(4,5,3);break;
            case "journal":Path(-7,-10,8,-10,8,9,-7,9,-9,7,-9,-8,-7,-10);Path(-5,-10,-5,9);Path(-1,-4,5,-4);Path(-1,0,4,0);break;
            case "x":Path(-6,-6,6,6);Path(-6,6,6,-6);break;
            case "bird":Arc(-1,-3,6,2.44f,6.38f);Path(-6,0,-10,9,-3,8,3,5,5,0,10,-2,5,-4);DrawCircle(o+new V(1,-4),1.2f,color);break;
            case "style":Arc(0,0,10);Path(0,-10,0,10);DrawArc(o,5,-1.57f,1.57f,18,color,9,true);break;
            case "corner":Path(-11,-8,11,-8,11,8,-11,8,-11,-8);Path(-1,8,-1,0,11,0);break;
            case "photo":Path(-10,-6,-5,-6,-3,-9,3,-9,5,-6,10,-6,10,8,-10,8,-10,-6);Arc(0,1,4);break;
        }
    }
    private void Action(R r,string id,string label,bool selected=false,bool fill=false,string tip="",int fs=17)
    {
        bool over=Hot(r,id,tip);
        if(over||selected||fill) Tile(r,selected?(over?green:ink):over?new Color("d4e6dc"):tint,13);
        Ctr(r,label,fs,selected?white:ink,true);
    }
    private void TopButton(float x,float y,string id,string icon,string tip,bool on=false)
    {
        R r=new(x,y,44,44);bool over=Hot(r,id,tip);
        if(on||over)Tile(r,on?green:tint,17);
        Icon(icon,r.GetCenter(),on?white:ink);
    }
    private void Dock(float mid,float h)
    {
        float y=h-102;float x=mid-317;
        R tray=new(x,y,634,74);Tile(tray,paper,28,true);Hot(tray,"block");
        void Button(int offset,int width,string id,string label,string tip)
        {
            var rect=new R(x+offset,y+9,width,56);
            bool over=Hot(rect,id,tip),active=Panel==id;
            if(over||active)Tile(rect,active?ink:tint,19);
            var pos=rect.GetCenter();var col=active?white:ink;
            Icon(id,pos-new V(label.Length*9+8,1),col);
            Txt(pos.X-label.Length*9+14,pos.Y,label,18,col,true);
        }
        Button(9,111,"whistle","口哨","吹一声短哨   W");
        Button(121,110,"tap","轻敲","在栖木边轻敲   T");
        Button(232,154,"offer","展示食盒","让它看见觅食盒   E");
        DrawLine(new V(x+393,y+23),new V(x+393,y+51),line,1.5f);
        Button(401,111,"room","布置","调整鸟舍和光线   B");
        Button(514,111,"journal","档案","看经历与回放   A");
    }
    public static string Clock(double seconds)=>$"{(int)(seconds/3600):00}:{(int)(seconds/60)%60:00}:{(int)seconds%60:00}";
    private static string ActName(Act a)=>a switch
    {
        Act.Idle=>"停歇",Act.Look=>"张望",Act.Preen=>"理羽",Act.Rest=>"小憩",Act.Step=>"挪步",Act.Fly=>"飞行",
        Act.Peck=>"啄食",Act.Drink=>"饮水",Act.Inspect=>"端详",Act.Push=>"推盖",Act.Reward=>"取食",Act.Call=>"鸣叫",_=>""
    };
    public override void _Draw()
    {
        hits.Clear();hint="";
        if(Clean||App==null)return;
        if(App.Corner)
        {
            if(awake<=0)return;
            float cornerX=(Size.X-384)*.5f;
            var cornerBox=new R(cornerX,Size.Y-68,384,58);
            Tile(cornerBox,paper,22,true);Hot(cornerBox,"block");
            Action(new R(cornerX+7,Size.Y-61,128,44),"corner","回到鸟舍",true,true);
            Action(new R(cornerX+142,Size.Y-61,113,44),"whistle","吹口哨");
            Action(new R(cornerX+268,Size.Y-61,109,44),"sound",App.Storage.Muted?"开声音":"静音");
            return;
        }
        var s=App.Live.S;
        float h=Size.Y,w=Size.X-Shift;
        float mid=w*.5f;
        Tile(new R(28,26,243,65),paper,23,true);
        Hot(new R(28,26,243,65),"birds","看看鸟舍里的居民");
        DrawTextureRect(logo,new R(38,36,45,45),false);
        Txt(95,58,"栖羽",24,ink,true);
        DrawLine(new V(160,46),new V(160,71),line,1.5f);
        DrawCircle(new V(181,58),4.5f,(App.Shown??s).Night?new Color("8895bc"):new Color("64a37c"));
        Txt(196,58,(App.Shown??s).Digestion.Posture>0?"排泄":(App.Shown??s).PuzzleName??(App.Shown??s).MeetingName??(App.Shown??s).MotionName??(App.Shown??s).FeedingName??ActName((App.Shown??s).Action),17,tone,true);
        if(!App.Testing)
        {
            bool pair=App.Family.Second!=null;
            var r=new R(28,104,pair?293:251,46);Tile(r,paper,17,true);
            if(pair)
            {
                Action(new R(33,109,111,36),"one",App.Current.Bird,!App.Other,false,"跟随"+App.Current.Bird,16);
                Action(new R(148,109,111,36),"two",App.Current.Friend,App.Other,false,"跟随"+App.Current.Friend,16);
                TopButton(271,105,"birds","bird","居民和同伴",Panel=="birds");
            }else{
                Hot(r,"birds","认识同伴");
                Icon("bird",new V(55,127),green);
                Txt(77,127,App.Given,16,ink,true);
                Action(new R(173,109,101,36),"new","＋ 领养",true,false,"领养一只鹦鹉",16);
            }
        }
        float x=w-362;
        Tile(new R(x,29,335,56),paper,22,true);
        Hot(new R(x,29,335,56),"block");
        TopButton(x+7,35,"wide","wide",App.View.Wide?"回到身边   C":"看全景   C",App.View.Wide);
        TopButton(x+53,35,"sound",App.Storage.Muted?"mute":"sound",App.Storage.Muted?"打开声音   M":"静音   M");
        TopButton(x+99,35,"photo","photo","拍一张照片   P");
        TopButton(x+145,35,"hide","hide","隐藏界面，按 H 或单击恢复");
        TopButton(x+191,35,"style","style",App.Lib.Cartoon?"写实画风   V":"卡通画风   V",App.Lib.Cartoon);
        TopButton(x+237,35,"corner","corner","放到桌面一角   F8");
        TopButton(x+283,35,"help","help","设置与指南   F1",Panel=="help");
        if(App.Reel.Playing)
        {
            Tile(new R(mid-192,h-102,384,66),dark,22,true);
            Txt(mid-171,h-72,"慢放   0.6 ×",17,white,true);
            Tile(new R(mid-57,h-73,120,6),tone,3);
            Tile(new R(mid-57,h-73,120*Mathf.Clamp(App.Reel.Fraction,0,1),6),accent,3);
            Action(new R(mid+80,h-93,101,46),"stop","回到现在",false,true);
        }else Dock(mid,h);
        if(App.Testing)
        {
            R r=new(mid-119,34,238,45);Tile(r,dark,18,true);
            Hot(r,"exit");Ctr(r,$"测试副本    {App.Speed} ×     结束体验  ›",16,white,true);
        }
        if(Panel!="")Drawer(s,h);
        if(remaining>0)
        {
            float width=regular.GetStringSize(message,fontSize:17).X+46;
            var r=new R(mid-width*.5f,h-169,width,46);Tile(r,dark,18,true);Ctr(r,message,17,white);
        }
        if(hint!=""&&remaining<=0)
        {
            float size=regular.GetStringSize(hint,fontSize:15).X+32;
            R r=new(Mathf.Clamp(hintBox.GetCenter().X-size*.5f,14,Size.X-size-14),
                hintBox.Position.Y<155?hintBox.End.Y+15:hintBox.Position.Y-52,size,40);
            Tile(r,dark,13,true);Ctr(r,hint,15,white);
        }
        MouseDefaultCursorShape=Hit(GetLocalMousePosition()) is "" or "block"?CursorShape.Arrow:CursorShape.PointingHand;
    }

    private static string Kind(Species k)=>k==Species.PeachFaced?"桃脸牡丹":"原色玄凤";
    private void Caption(float y,string s)=>Txt(left,top+y,s,19,ink,true);
    private void Note(float y,string s)=>Txt(left,top+y,s,16,tone);
    private void Duo(float y,string key,string title,string other,string title2,int current=-1)
    {
        Action(new R(left,top+y,172,46),key,title,current==0,true);
        Action(new R(left+184,top+y,172,46),other,title2,current==1,true);
    }
    private void Single(float y,string id,string text,bool active=false)=>Action(new R(left,top+y,356,46),id,text,active,true);
    private void Drawer(State s,float h)
    {
        top=22;left=Size.X-Shift+32;
        R rect=new(left-26,top,Width,h-top*2);
        Hot(rect,"block");Tile(rect,new Color("fbfcf7"),27,true);
        Txt(left,top+45,Panel switch{"homes"=>"我的鸟舍","new"=>"领养一只鹦鹉","birds"=>"鸟舍居民","room"=>"布置鸟舍","city"=>"跟随城市","meter"=>"室内实测","lesson"=>"教一段口哨","lab"=>"学习对照","help"=>"设置与指南",_=>App.Given+"的档案"},25,ink,true);
        if(Panel=="help")Txt(left+148,top+47,"v"+ProjectSettings.GetSetting("application/config/version").AsString(),16,tone);
        TopButton(left+317,top+22,"close","x","关闭   Esc");
        Rule(left,top+83,356);
        if(Panel=="lesson"){Lesson(s);return;}
        if(Panel=="city"){CityPanel();return;}
        if(Panel=="meter"){MeterPanel();return;}
        if(Panel=="homes")
        {
            Caption(124,"选择一处鸟舍");
            var homes=App.Lib.Places;
            for(int i=0;i<5&&i+App.ListOffset<homes.Count;i++)
            {
                int idx=i+App.ListOffset;
                var entry=homes[idx];
                Single(164+i*58,"home-"+idx,$"{idx+1:00}    {entry.Bird}   /   {Kind(entry.Species)}"+(entry.FromBackup?"   ·   备份":""),entry.Id==App.Lib.Active);
            }
            if(homes.Count>5)Duo(465,"prev","上一页","next","下一页");
            Single(542,"new","＋  新建鸟舍",true);
            Caption(649,"当前鸟舍");
            Single(688,"backup","制作备份");
            if(App.HasBackup)Single(750,"restore","从备份另建一处鸟舍");
        }
        else if(Panel=="new")
        {
            Caption(127,"选择物种");
            Duo(172,"grey","原色玄凤","peach","桃脸牡丹",App.Peach?1:0);
            Note(261,App.Peach?"短尾、绿背、蓝腰，沿着横梯攀爬。":"灰身、长尾，冠羽会随姿态起伏。");
            Caption(328,"领养阶段");
            Duo(367,"adult","成鸟","young","独立进食幼鸟",App.Young?1:0);
            Note(464,App.Young?"从能自己吃饭开始，慢慢长大。":"带着幼年的觅食经验和偏好入住。");
            Note(501,"入舍后，可再邀请一只同种伙伴。");
            Single(605,"adopt","入住新鸟舍",true);Single(667,"homes","返回我的鸟舍");
        }
        else if(Panel=="birds")
        {
            Caption(121,Kind(s.Species));
            Note(162,App.Current.Bird+"    ·    "+Clock(App.Family.First.S.Time));
            if(App.Family.Second is {} friend)
            {
                Note(200,App.Current.Friend+"    ·    "+Clock(friend.S.Time));
                Duo(248,"one",App.Current.Bird,"two",App.Current.Friend,App.Other?1:0);
                Note(347,"同伴在场时，点击一只鸟就能跟随它。");
                Single(387,"leave","让同伴回自己的鸟舍");
            }
            else if(App.Family.Stored==null)
            {
                Caption(255,"邀请一只同种伙伴");Duo(310,"invite","成鸟","little","独立进食幼鸟");
            }
            else Single(232,"join","接同伴回来",true);
            Duo(460,"journal","打开个体档案","rename","给它改名");
            Rule(left,top+566,356);
            Single(611,"new","新建鸟舍",true);
            Single(674,"homes","我的鸟舍与备份");
        }
        else if(Panel=="room")
        {
            string[] tabs=["daily","decor","voices","climate"],labels=["日常","空间","口哨","环境"];
            for(int i=0;i<4;i++)Action(new R(left+91*i,top+102,83,45),tabs[i],labels[i],Page==i,true);
            if(Page==0)
            {
                Caption(190,$"光线     {(int)s.Hour:00}  时  {(int)(s.Hour*60)%60:00}  分");
                Action(new R(left,top+219,112,46),"auto","自动",s.AutoLight,true);
                Action(new R(left+122,top+219,112,46),"day","日间",!s.AutoLight&&!s.Night,true);
                Action(new R(left+244,top+219,112,46),"night","夜间",!s.AutoLight&&s.Night,true);
                Caption(307,"食盘");Duo(334,"left","左侧","right","右侧",s.Food==Site.FoodLeft?0:1);
                Caption(426,s.Puzzle?"双扣盒":"觅食盒");Txt(left+106,top+426,s.Puzzle?"滑钮和门闩各有一扣":s.Stop<0?"向左推可以打开":"向右推可以打开",16,tone);
                Single(455,"reverse",s.Puzzle?"调换滑钮方向":"调换开盖方向");
                if(s.Layout>=3)
                {
                    Caption(543,s.Layout==4?"房间  ·  笼门已打开":"笼内");
                    if(s.Layout==3)Single(572,"layout4","打开笼门");
                    else Duo(572,"gate","示意出笼","layout3",App.pendingLayout==3?"等候回笼":"回笼关门");
                }
                else {Caption(543,"活动区");Duo(572,"gate","展示门闩","flipgate","调换方向");}
                Caption(667,"观察位置");Duo(696,"near","跟随","far","全景",App.View.Wide?1:0);
                Duo(756,"portrait","拉近看羽毛","clean",$"清扫  ·  {s.Floor.Count(s.Layout)} 次");
            }
            else if(Page==1)Decor(s);
            else if(Page==2)Voices(s);
            else AirControls(s);
        }
        else if(Panel=="help")
        {
            Caption(119,"背景虚化");
            Duo(148,"blurOff","关闭","blurOn","开启",App.View.BackgroundBlur?1:0);
            Note(231,"按住空白处拖动，滚轮拉近或拉远。");
            Note(263,"双击空白处回到全景。");
            Caption(320,"快捷键");
            string[] keys={"W     口哨","T     轻敲","E     展示食盒","M     静音","C      全景 / 跟随","P     拍照","H      隐藏界面","F11    全屏","V      画风","F8      桌角陪伴"};
            for(int i=0;i<keys.Length;i++)
                Txt(left+(i%2)*183,top+369+i/2*43,keys[i],17,tone);
            Single(600,"photos","打开照片文件夹"); Single(662,"full","切换全屏");
            Caption(734,"桌角陪伴");
            Note(778,"拖动小窗可移动，双击或按 Esc 返回。");
        }
        else if(Panel=="lab")
        {
            if(App.Testing)Lab(s);
            else
            {
                Caption(124,"从同一时刻开始");
                Note(168,"A 会根据推盖的结果调整选择。");
                Note(201,"B 保留起点的推盖、门闩和声型经验。");
                Note(234,"两份副本共享起点，各自生活。");
                Note(267,"结束后回到原来的这一刻。");
                Single(332,"start","带着现在的经验开始",true);
                Single(397,"forget","清空两份副本的食盒经验");
            }
        }
        else Journal(s,h);
    }
    private void Tabs(string first,string title1,string second,string title2,string third,string title3)
    {
        Action(new R(left,top+103,110,46),first,title1,Page==0,true);
        Action(new R(left+122,top+103,110,46),second,title2,Page==1,true);
        Action(new R(left+244,top+103,112,46),third,title3,Page==2,true);
    }
    private void Decor(State s)
    {
        Caption(182,"生活空间");
        Duo(203,"layout3",App.pendingLayout==3?"等待回笼":"笼内","layout4",App.pendingLayout==4?"等待归位":"房间",s.Layout>=3?s.Layout-3:-1);
        Caption(288,"实验区");
        for(int i=0;i<3;i++)
        {
            string[] names={"日光房","胡桃木鸟舍","竹影鸟舍"};
            string[] detail={"开阔窗景","平顶细栏","斜顶木格"};
            string[] colors={"d4a56a","83604b","c78351"};
            R r=new(left,top+307+i*47,356,42);
            var on=s.Layout==i;
            bool hot=Hot(r,"layout"+i);
            Tile(r,on?ink:hot?new Color("d7e6de"):tint,16);
            DrawCircle(r.Position+new V(29,21),9,new Color(colors[i]));
            Txt(left+57,r.GetCenter().Y,names[i],17,on?white:ink,true);
            Txt(left+206,r.GetCenter().Y,App.pendingLayout==i?"等待回到栖木":detail[i],15,on?white:tone);
        }
        Caption(471,"觅食玩具");
        Duo(501,"single","滑盖盒","double","双扣盒",s.Puzzle?1:0);
        if(!s.Puzzle)
        {
        for(int i=0;i<3;i++)
        {
            string[] toys={"黄铜滑钮","藤编扣","三色珠"};
            Action(new R(left+i*122,top+565,112,45),"toy"+i,toys[i],i==s.Toy,true,"",16);
        }
        }
        else Single(565,"order","交换双扣的开启顺序");
        Action(new R(left,top+650,356,50),"bridge",s.Layout>=3?(s.Bridge?"收起水碗旁的木桥":"接通水碗旁的木桥"):s.Bridge?"收起两侧木桥":"架设两侧木桥",s.Bridge,true);
        Single(733,"homes","切换鸟舍或查看备份");
    }
    private void Voices(State s)
    {
        Caption(199,"模仿口哨");
        Action(new R(left+240,top+178,116,43),"learn",s.SongLearning?"已开启":"已关闭",s.SongLearning,true);
        Single(245,"teach-open","＋   教一段新旋律    ·    听它试唱",true);
        Note(321,"点选后吹一遍。下次按 W 会吹这一段。");
        for(int i=0;i<3;i++)
        {
            float y=top+353+109*i;
            R r=new(left,y,356,91);
            bool on=App.ToneChoice==i;
            bool over=Hot(r,"song"+i);
            Tile(r,on?ink:over?new Color("d1e3d7"):tint,17);
            var col=on?white:ink;
            Icon("whistle",new V(left+27,y+30),col);
            Txt(left+52,y+29,new[]{"双音","三连音","上行回落"}[i],18,col,true);
            Txt(left+18,y+64,$"听到 {s.Memory.Ear.Heard[i]} 次     练习 {s.Memory.Voice.Practice[i]} 次",16,on?tint:tone);
            for(int j=0;j<23;j++)
            {
                float v=i==0?(j<10?1:2):i==1?(j<15?2:1):(1.5f-MathF.Cos(j*.27f));
                float high=(4+MathF.Abs(MathF.Sin(j*.9f))*v*6);
                float x=left+241+j*4;
                DrawLine(new V(x,y+43-high),new V(x,y+43+high),on?accent:green,2,true);
            }
        }
        Note(732,$"从同伴那里听到  {s.Memory.Voice.FromPeer[0]+s.Memory.Voice.FromPeer[1]+s.Memory.Voice.FromPeer[2]}  次");
    }
    private void Journal(State s,float h)
    {
        var m=s.Memory;
        Action(new R(left,top+103,66,46),"profile","食盒",Page==0,true);
        Action(new R(left+72,top+103,66,46),"past","经历",Page==3,true);
        Action(new R(left+144,top+103,66,46),"social","同伴",Page==2,true);
        Action(new R(left+288,top+103,68,46),"log","记录",Page==1,true);
        Action(new R(left+216,top+103,66,46),"body","身体",Page is 4 or 5,true);
        if(Page==0)
        {
            Caption(187,Kind(s.Species)+"    ·    "+(s.Stage==LifeStage.Adult?"成年":"独立进食幼鸟"));
            Note(222,$"相处了  {Clock(s.Time)}"+(s.Stage==LifeStage.Juvenile?$"      成长 {s.Maturity:P0}":""));
            Rule(left,top+251,356);
            if(s.Puzzle)
            {
                var q=m.Problem;
                Caption(291,"双扣盒");
                Txt(left+98,top+291,$"试推 {q.Attempts}    打开 {q.Solved}    取食 {q.Rewards}",16,tone);
                Tile(new R(left,top+329,356,133),new Color("f6edd8"),17);
                Txt(left+16,top+359,"最近一次尝试",16,gold,true);
                Txt(left+16,top+397,q.Latest?.Text??"等它自己探索两枚扣件",19,ink,true);
                Txt(left+16,top+431,q.FirstSolution is {} first?"第一次解开    "+Clock(first.Time):"已经松开过 "+q.Partial+" 次首扣",16,tone);
                if(!App.Testing&&q.Latest is {} latest&&App.Reel.Matches(latest.Time))Single(484,"replay",App.Reel.Playing?"回到现在":"回放这次动作",true);
                else Single(484,"offer","展示食盒",true);
                Note(577,"它有多大把握先松开这一扣");
                Meter(614,"滑钮",Math.Max(q.Actions[0].Probability,q.Actions[1].Probability));
                Meter(657,"门闩",Math.Max(q.Actions[2].Probability,q.Actions[3].Probability));
            }
            else
            {
            Caption(291,new[]{"黄铜钮","藤编扣","三色珠","暗处"}[(int)(m.Recognized??Surface.Occluded)]);
            Txt(left+92,top+291,$"尝试 {m.Attempts}    开盖 {m.Openings}    取食 {m.Rewards}",16,tone);
            if(m.LatestStroke is {} last)
            {
                var r=new R(left,top+329,356,133);
                Tile(r,new Color("f6edd8"),17);
                Txt(left+16,top+356,$"最近一次    {Clock(last.Time)}",15,gold,true);
                Txt(left+16,top+392,last.Text,20,ink,true);
                string what=last.Kind=="slip"?"握稳":last.Direction<0?"左推滑开":"右推滑开";
                Txt(left+16,top+431,$"{what}的预期    {last.Before:P0}  →  {last.After:P0}",16,tone);
            }
            else
            {
                Note(367,"还没有推过盒盖。");
                Note(404,"可以等它靠近，或展示食盒。");
            }
            if(App.Reel.HasReel&&!App.Testing&&m.LatestStroke!=null&&App.Reel.Matches(m.LatestStroke.Time))Single(484,"replay",App.Reel.Playing?"回到现在":"回放这次动作",true);
            else Single(484,"offer","展示食盒",true);
            Note(577,"握稳以后，推开盒盖的预期");
            Meter(614,"左推",m.Left.Probability);Meter(657,"右推",m.Right.Probability);
            }
            Single(703,"lab",App.Testing?"查看测试副本":"打开学习对照");
        }
        else if(Page==5)ThermalPage(s);
        else if(Page==4)
        {
            var d=s.Digestion;
            if(s.Layout>=3)Action(new R(left+210,top+171,146,41),"thermal","看体感变化  ›",false,true,fs:16);
            Caption(191,"日常需要");
            Meter(240,"饥饿",s.Hunger);
            Meter(283,"口渴",s.Thirst);
            Meter(326,"疲劳",s.Fatigue);
            Rule(left,top+361,356);
            Caption(403,"消化与排泄");
            Meter(449,"嗉囊",Math.Min(1,d.Crop));
            Meter(491,"肠道",Math.Min(1,d.Gut));
            Note(539,d.Last<0?"还没有排泄记录":"上次排泄距今  "+Clock((s.Ticks-d.Last)/60d));
            Note(580,$"共排泄  {d.Count}  次");
            Rule(left,top+620,356);
            Caption(664,"环境清洁");
            Single(697,"clean",$"清扫  ·  上次清扫后 {s.Floor.Count(s.Layout)} 次",true);
        }
        else if(Page==3)
        {
            var bio=m.Life;
            Caption(191,Kind(s.Species)+"    ·    "+bio.Trait);
            Note(235,bio.EarlyMinutes>0?$"入舍前   觅食 {bio.EarlyMeals} 回    试推 {bio.EarlyAttempts} 次":
                s.Stage==LifeStage.Juvenile?$"独立进食幼鸟    成长 {s.Maturity:P0}":"成年    相处了 "+Clock(s.Time));
            Note(272,$"在这里吃过 {m.Grains} 粒谷物，饮水 {m.Sips} 次。");
            Rule(left,top+307,356);
            Caption(347,"听到口哨后的预期");
            for(int j=0;j<3;j++)
            {
                double box=m.Ear.Box[j],gate=m.Ear.Door[j];
                string target=Math.Max(box,gate)<.2?"尚在熟悉":box>gate?"看向食盒":"看向门闩";
                Note(390+j*37,new[]{"双音","三连音","上行回落"}[j]);
                Txt(left+112,top+390+j*37,$"听过 {m.Ear.Heard[j]} 次",16,tone);
                Txt(left+249,top+390+j*37,target,16,green,true);
            }
            Rule(left,top+505,356);
            Caption(544,"成长足迹");
            int row=0;
            foreach(var ev in bio.Milestones.AsEnumerable().Reverse().Take(5))
            {
                float y=top+583+row++*37;
                Txt(left,y,Clock(ev.Time),15,tone);Txt(left+95,y,ev.Text,16,ink,false,260);
            }
            if(row==0)Note(599,"在这里留下新的经历。");
        }
        else if(Page==2)
        {
            Caption(183,"一起生活");
            Note(221,$"帮它理羽 {m.Social.Given} 次    接受理羽 {m.Social.Received} 次");
            Note(255,$"回鸣 {m.Social.Replies} 次    让位 {m.Social.Yields} 次    婉拒 {m.Social.Declines} 次");
            Note(289,$"观察到物件滑动 {m.Social.Sightings} 次");
            if(m.Social.LastSeen is {} e)Note(322,Clock(e.Time)+"    "+e.Text);
            if(!App.Testing)Single(351,"birds","管理同伴");
            if(s.Layout>=3)
            {
                Caption(455,"房间探索");
                Note(501,$"走出笼门  {m.Outings}  次");
                Note(552,$"到窗边  {m.Arrivals(Site.Sill)}  次     攀爬树  {m.Arrivals(Site.Tree)}  次");
                Note(600,$"到书桌  {m.Arrivals(Site.Desk)}  次");
                var comfort=m.Comfort;
                double best=Math.Max(comfort[0],Math.Max(comfort[1],comfort[2]));
                Note(650,best<.58?"还在熟悉各处栖位":"相处下来，偏爱"+new[]{"窗边","攀爬树","书桌"}[Array.IndexOf(comfort,best)]);
                Single(710,"gate",s.Layout==3?"打开笼门":"示意出笼",true);
                return;
            }
            Caption(455,"通往活动区的门");
            Note(501,$"尝试 {m.Gate.Attempts}     推开 {m.Gate.Openings}     外出 {m.Gate.Exits}");
            Meter(554,"左推",m.Gate.Left.Probability);
            Meter(603,"右推",m.Gate.Right.Probability);
            if(m.Gate.LatestStroke is {} last)Note(664,last.Text);
            Single(710,"gate","展示门闩",true);
        }
        else
        {
            Caption(190,"最近的活动");
            int row=0;
            for(int i=s.Events.Count-1;i>=0&&237+row*44<h-107;i--,row++)
            {
                var evt=s.Events[i];
                float y=top+237+44*row;
                Txt(left,y,Clock(evt.Time),15,tone);
                DrawCircle(new V(left+91,y),4,evt.Direction!=0?gold:green);
                Txt(left+107,y,evt.Text,16,ink,false,252);
            }
        }
        Txt(left,h-65,App.Testing?"副本运行中":App.Storage.Status,15,tone);
    }
    private void Meter(float y,string title,double value)
    {
        Txt(left,top+y,title,16,ink,true);
        Tile(new R(left+57,top+y-5,218,10),tint,5);
        Tile(new R(left+57,top+y-5,218*(float)value,10),green,5);
        Txt(left+295,top+y,$"{value:P0}",17,green,true);
    }
    private void Lab(State s)
    {
        Caption(124,$"同一份起点    ·    已过 {Clock(s.Time-App.LabStart)}");
        var m=s.Memory;var b=App.ControlBird!.S.Memory;
        Note(171,"画面跟随 A。记录从进入副本时起算。");
        for(int i=0;i<2;i++)
        {
            var bird=i==0?m:b;float y=top+208+i*113;
            Tile(new R(left,y,356,101),i==0?tint:new Color("f0eee7"),18);
            Txt(left+18,y+29,i==0?"A    继续学习":"B    冻结经验更新",18,ink,true);
            Txt(left+18,y+68,$"尝试 {bird.TotalAttempts-App.BaseAttempts}      取食 {bird.TotalRewards-App.BaseRewards}",17,tone);
        }
        Caption(466,"时间速度");
        for(int i=0;i<3;i++)
        {
            int n=i==0?1:i==1?4:12;
            Action(new R(left+122*i,top+498,112,46),"speed"+n,n+" ×",App.Speed==n,true);
        }
        Duo(579,"offer","展示食盒","reverse","反转方向");
        Single(643,"restart","从同一起点重跑");
        Single(727,"exit","结束测试，回到鸟舍",true);
    }
}
