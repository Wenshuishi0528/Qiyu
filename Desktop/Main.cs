using Godot;
using System;
using System.Linq;
using System.IO;
using Qiyu.Core;
using System.Collections.Generic;
using V=Godot.Vector2;

namespace Qiyu;

public partial class Main:Node3D
{
    internal readonly Stage View=new();
    internal Archive Storage=new();
    private readonly Soundscape audio=new();
    private readonly Hud ui=new();
    private readonly Ink outline=new();
    private Flock home=null!;
    internal Flock Family=null!;
    private Flock? parallel;
    internal bool Other;
    internal Habitat Live=>Other&&Family.Second!=null?Family.Second:Family.First;
    
    internal Habitat? ControlBird=>Other?parallel?.Second:parallel?.First;
    internal Footage Reel=>Other?Storage.PeerReel:Storage.Reel;
    internal bool Testing=>ControlBird!=null;
    internal int BaseAttempts,BaseRewards,Speed=1;
    internal double LabStart;
    private bool labForget,ready,drag,moved,photo,foreground=true;
    private string press="",dir="",qa="";
    private V down;
    private double nextSave;
    private long observed;
    private Act sounding;
    private string Photos=>Path.Combine(dir,"照片");

    public override void _Ready()
    {
        GetWindow().MinSize=new Vector2I(860,540);
        foreach(string arg in OS.GetCmdlineUserArgs())
            if(arg.StartsWith("--qa="))qa=arg.Substring(5);
        dir=qa!=""?Path.Combine(qa,"isolated"):OS.GetUserDataDir();
        Lib=Library.Read(dir);
        home=Family=Storage.Open(RootOf(Lib.Active),qa!="");
        OpenStation();
        if(Lib.Places.Count>1)Storage.Muted=Lib.Silent;
        AddChild(View);View.Build();View.BackgroundBlur=Lib.BackgroundBlur;
        AddChild(audio);audio.Setup();
        View.VoiceDelay=Math.Clamp(AudioServer.GetOutputLatency(),0,.075);
        AddChild(outline);outline.Visible=Lib.Cartoon;
        var canvas=new CanvasLayer();
        AddChild(canvas);ui.App=this;canvas.AddChild(ui);
        if(!Storage.CanWrite)ui.Toast(Storage.Status,12);
        else if(pendingLayout>=0)ui.Toast(pendingLayout==3?"等鸟儿进笼后关门":"回到栖木后切换空间",5);
        else if(Storage.LegacySpace)ui.Toast("在「布置 → 空间」选择笼内或房间",8);
        Observing();
        ObservePeer();ready=true;
        if(qa!="")
        {
            if(OS.GetCmdlineUserArgs().Contains("--soak"))StartBench();
            else BeginChecks();
        }
    }
    private void Observing()
    {
        observed=Live.S.Serial;sounding=Live.S.Action;
        nextSave=Family.First.S.Time+12;View.Snap();
    }
    public override void _Notification(int what)
    {
        if(!ready)return;
        if(what==NotificationApplicationFocusOut){EndMic(false);foreground=false;drag=false;press="";}
        if(what==NotificationApplicationFocusIn)foreground=true;
        
    }
    public override void _ExitTree()
    {
        EndMic(false);
        if(ready)Disconnect();
        if(ready){Commit();SaveIndex();}Storage.Dispose();
    }
    private void Commit()
    {
        Storage.Write(home);
        nextSave=home.First.S.Time+12;
        if(Storage.Status.StartsWith("写入"))ui.Toast(Storage.Status,8);
    }
    private void StartLab(bool clear)
    {
        labForget=clear;
        testMotif=Lib.Motif;
        audio.Hush();Family=home.Fork(true,clear);parallel=home.Fork(false,clear);
        LabStart=Live.S.Time;BaseAttempts=Live.S.Memory.TotalAttempts;BaseRewards=Live.S.Memory.TotalRewards;
        Speed=1;Observing();ObservePeer();ui.Panel="lab";
    }
    private void EndLab()
    {
        audio.Hush();Family=home;parallel=null;Speed=1;Observing();ObservePeer();ui.Panel="";ui.Toast("已回到鸟舍");
    }
    private void Pair(Action<Flock> alter)
    {
        alter(Family);if(parallel!=null)alter(parallel);
    }
    private void Sound(string id,float gain=0)
    {
        if(!Recording&&!Storage.Muted&&!Reel.Playing&&Speed==1&&qa=="")audio.Sound(id,gain);
    }
    private void Do(string key)
    {
        if(key is "" or "block")return;
        if(Recording&&key!="teach-mic"){EndMic(false);return;}
        if(ui.Panel=="lesson"&&!key.StartsWith("teach-")&&key is not ("sound" or "photo" or "wide"))ResetLesson();
        if(Corner&&key is "esc" or "full"){SetCorner(false);return;}
        if(Corner&&key is not ("corner" or "sound" or "tap" or "whistle" or "photo" or "style" or "offer"))return;
        if(Reel.Playing && key is not ("sound" or "photo" or "hide" or "wide" or "full"))
        {
            Reel.Stop();View.Snap();if(key is "stop" or "esc" or "replay")return;
        }
        if(key=="climate"||key.StartsWith("air-")){RoomButton(key);return;}
        if(key.StartsWith("wx-")){StationCommand(key);return;}
        if(key.StartsWith("teach-")){LessonCommand(key);return;}
        switch(key)
        {
            case "close":ui.Panel="";break;
            case "esc":
                if(ui.Clean)ui.Clean=false;
                else if(ui.Panel!="")ui.Panel="";
                else if(Testing)EndLab();
                else if(GetWindow().Mode==Window.ModeEnum.Fullscreen)GetWindow().Mode=Window.ModeEnum.Windowed;
                else View.Default(true);
                break;
            case "room":case "birds":case "journal":case "lab":case "help":ui.Toggle(Testing&&key=="birds"?"lab":key);break;
            case "profile":ui.Page=0;break;
            case "past":ui.Page=3;break;
            case "body":ui.Page=4;break;
            case "thermal":ui.Page=5;break;
            case "clean":Pair(h=>h.Clean());if(!Testing)Commit();ui.Toast("已清扫干净");break;
            case "log":ui.Page=1;break;
            case "social":ui.Page=2;break;
            case "wide":View.Default(!View.Wide);break;
            case "corner":SetCorner(!Corner);break;
            case "blurOff":case "blurOn":
                bool blur=key=="blurOn";
                if(blur==Lib.BackgroundBlur)break;
                Lib.BackgroundBlur=blur;
                if(!SaveIndex())Lib.BackgroundBlur=View.BackgroundBlur;
                View.BackgroundBlur=Lib.BackgroundBlur;
                break;
            case "style":Lib.Cartoon=!Lib.Cartoon;SaveIndex();break;
            case "far":View.Default(true);break;
            case "near":View.Default();break;
            case "portrait":View.Closeup();ui.Panel="";break;
            case "hide":ui.Clean=!ui.Clean;break;
            case "photo":if(!photo){photo=true;ui.Visible=false;RenderingServer.FramePostDraw+=TakePhoto;}break;
            case "photos":Directory.CreateDirectory(Photos);OS.ShellOpen(Photos);break;
            case "sound":
                Storage.Muted=!Storage.Muted;if(Storage.Muted)audio.Hush();Commit();SaveIndex();
                ui.Toast(Storage.Muted?"已静音":"已打开声音");break;
            case "full":GetWindow().Mode=GetWindow().Mode==Window.ModeEnum.Fullscreen?Window.ModeEnum.Windowed:Window.ModeEnum.Fullscreen;break;
            case "whistle":Pair(h=>h.Whistle(ToneChoice));Sound("song"+ToneChoice);ui.Toast(Storage.Muted?"已吹口哨 · 当前静音":"吹了一声口哨",1.5f);break;
            case "tap":Pair(h=>h.Tap());Sound("tap");ui.Toast("轻敲栖木",1.4f);break;
            case "offer":Pair(h=>h.Offer());Sound("rustle");ui.Toast("展示了觅食盒",1.9f);break;
            case "gate":
                if(Family.Layout==3){Do("layout4");break;}
                if(Family.Layout==4&&pendingLayout>=0)Do("layout4");
                Pair(h=>h.OfferGate());Sound("click");ui.Toast(Family.Layout==4?"在笼门前示意":"晃了晃门闩");break;
            case "flipgate":if(Testing)ui.Toast("结束测试后可调换门闩方向");else if(!Family.ReverseGate())ui.Toast("等门合上再换方向");else ui.Toast("已调换门闩方向");break;
            case "invite":Young=false;Do("join");break;
            case "little":Young=true;Do("join");break;
            case "join":
                if(Testing)break;
                if(Family.Join((Family.First.S.Seed^0x6CUL),Young?LifeStage.Juvenile:LifeStage.Adult,true)){View.Default(true);ObservePeer();Commit();ui.Toast("同伴来到栖木上");}
                else ui.Toast("稍等片刻再邀请同伴");
                break;
            case "leave":
                if(Testing)break;
                if(!Family.Leave()){ui.Toast("等它回到栖木再分开");break;}
                audio.Hush();Other=false;View.Default();Observing();Commit();ui.Toast("同伴回到自己的鸟舍");break;
            case "one":case "two":
                if(Testing)break;
                Other=key=="two"&&Family.Second!=null;
                Observing();ObservePeer();View.Default();break;
            case "auto":Pair(h=>h.AutomaticLight());break;
            case "day":case "night":
                if(!Testing&&BusyWeather)CancelWeather();
                Pair(h=>h.SetNight(key=="night"));
                if(Family.Climate.City!=null)ui.Toast("已切换模拟光照，选择「自动」恢复城市昼夜");
                break;
            case "left":case "right":
                if((key=="left")==(Live.S.Food==Site.FoodLeft))break;
                if(Testing&&(FoodLocked(Family)||FoodLocked(parallel!))||!Family.MoveFood())ui.Toast("等它离开食盘再移动");
                else{parallel?.MoveFood();Sound("click");ui.Toast("食盘已移到"+(key=="left"?"左侧":"右侧"));}
                break;
            case "reverse":
                if(Testing&&(BoxLocked(Family)||BoxLocked(parallel!))||!Family.Reverse())ui.Toast("等盒盖合上再换方向");
                else{parallel?.Reverse();Sound("click");ui.Toast("已调换开盖方向");}
                break;
            case "replay":if(!Testing&&Reel.Start()){audio.Hush();View.Default();View.Snap();}break;
            case "start":case "forget":case "restart":StartLab(key=="forget"||key=="restart"&&labForget);break;
            case "exit":EndLab();break;
            case "speed1":case "speed4":case "speed12":if(Testing){audio.Hush();Speed=int.Parse(key[5..]);}break;
            case "daily":ui.Page=0;break;
            case "decor":ui.Page=1;break;
            case "voices":ui.Page=2;break;
            case "song0":case "song1":case "song2":
                if(Testing)testMotif=key[^1]-'0';else{Lib.Motif=key[^1]-'0';SaveIndex();}
                Do("whistle");break;
            case "learn":Pair(x=>x.SongLearning=!x.SongLearning);break;
            case "layout0":case "layout1":case "layout2":case "layout3":case "layout4":
                if(!Testing)
                {
                    int index=key[^1]-'0';
                    bool cancelled=index==Family.Layout && pendingLayout>=0;
                    Family.RequestLayout(index);
                    if(cancelled){Commit();ui.Toast("继续留在这里");}
                    TryLayout();
                    if(pendingLayout!=-1){Commit();ui.Toast(index==3&&Family.Layout==4?"等鸟儿进笼后关门":"回到栖木后切换空间");}
                }else ui.Toast("结束测试后可以更换鸟舍");
                break;
            case "double":case "single":case "order":
                if(Testing){ui.Toast("回到鸟舍后可换食盒");break;}
                if(key!="order" && Family.First.S.Puzzle==(key=="double"))break;
                if(!Family.ConfigurePuzzle(key!="single",key=="order"?!Family.First.S.BoltFirst:Family.First.S.BoltFirst))
                {ui.Toast("等它离开食盒再调整");break;}
                Commit();View.Default(true);ui.Toast(key=="single"?"换回滑盖食盒":key=="order"?"已交换双扣顺序":"已装上双扣食盒");
                break;
            case "bridge":
                if(!Testing && Family.SetBridge(!Family.First.S.Bridge)){Commit();View.Default(true);}
                else ui.Toast(Testing?"结束测试后可布置木桥":"等它走到平台再调整");
                break;
            case "toy0":case "toy1":case "toy2":
                if(Testing){ui.Toast("结束测试后可以换玩具");break;}
                if(Family.Toy==key[^1]-'0')break;
                if(!Family.SetToy(key[^1]-'0'))ui.Toast("等它离开食盒再换");
                else{View.Default(true);Commit();ui.Toast("已换好玩具");}
                break;
            default:Homes(key);break;
        }
    }
    private static bool FoodLocked(Flock f)=>BusyFood(f.First.S)||f.Second is {} b&&BusyFood(b.S);
    private static bool BoxLocked(Flock f)=>BusyBox(f.First.S)||f.Second is {} b&&BusyBox(b.S);
    private static bool BusyFood(State s)=>s.Place is Site.FoodLeft or Site.FoodRight||s.Destination is Site.FoodLeft or Site.FoodRight;
    private static bool BusyBox(State s)=>s.Action is Act.Push or Act.Reward||s.Lid!=0||s.Displaced!=0;
    private void TakePhoto()
    {
        RenderingServer.FramePostDraw-=TakePhoto;
        ui.Visible=true;photo=false;
        try{
            Directory.CreateDirectory(Photos);
            var file=Path.Combine(Photos,"栖羽 "+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff")+".png");
            using var pic=GetViewport().GetTexture().GetImage();
            if(pic.SavePng(file)!=Error.Ok)throw new IOException();
            ui.Toast("照片已保存，可从操作指南打开");
        }catch(Exception){ui.Toast("照片保存失败，请检查可用空间");}
    }
    public override void _Input(InputEvent e)
    {
        if(!ready)return;
        if(files!=null)return;
        if(cityBox!=null){if(e is InputEventKey {Keycode:Key.Escape,Pressed:true})EndCity(false);return;}
        if(naming!=null){if(e is InputEventKey {Keycode:Key.Escape,Pressed:true})FinishName(false);return;}
        if(e is InputEventKey key && key.Pressed&&!key.Echo)
        {
            Do(key.Keycode switch{Key.Escape=>"esc",Key.F8=>"corner",Key.V=>"style",Key.C=>"wide",Key.H=>"hide",Key.F1=>"help",Key.F11=>"full",
                Key.P=>"photo",Key.M=>"sound",Key.B=>"room",Key.A=>"journal",Key.W=>"whistle",Key.E=>"offer",Key.T=>"tap",_=>""});
        }
        if(Corner&&e is InputEventMouseMotion)ui.Wake();
        if(e is InputEventMouseButton mb)
        {
            var pos=mb.Position;
            if(mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                if(!Corner&&mb.Pressed&&ui.Hit(pos)=="")View.Zoom(mb.ButtonIndex==MouseButton.WheelUp?1:-1);
                return;
            }
            if(mb.ButtonIndex is not (MouseButton.Left or MouseButton.Right))return;
            if(mb.Pressed)
            {
                down=pos;moved=false;press=ui.Hit(pos);drag=press=="";
                if(mb.DoubleClick&&drag){if(Corner)SetCorner(false);else View.Default(true);moved=true;}
            }
            else
            {
                if(!moved&&mb.ButtonIndex==MouseButton.Left)
                {
                    if(press!=""&&ui.Hit(pos)==press)Do(press);
                    else if(drag&&Corner)ui.Wake();
                    else if(drag&&ui.Clean)ui.Clean=false;
                    else if(drag&&ui.Panel!="")ui.Panel="";
                    else if(drag&&Family.Second!=null&&!Testing&&View.Pick(pos) is int index&&index!=0)Do(index==2?"two":"one");
                }
                drag=false;press="";
            }
        }
        if(e is InputEventMouseMotion motion&&drag)
        {
            if(motion.Position.DistanceTo(down)>3)moved=true;
            if(moved&&Corner){drag=false;GetWindow().StartDrag();}
            else if(moved)View.Orbit(motion.Relative);
        }
    }
    private long nearby;
    private void ObservePeer()=>nearby=(Other?Family.First:Family.Second)?.S.Serial??0;
    internal int pendingLayout=>Family.PendingLayout;
    private void TryLayout()
    {
        if(pendingLayout>=0&&!Testing&&Family.Rehouse(pendingLayout))
        {
            if(!Corner)View.Default(true);
            View.Snap();Commit();ui.Toast(Family.Layout==4?"笼门已打开":Family.Layout==3?"已在笼内":"已进入实验区");
        }
    }
    private void Evolve(double dt)
    {
        double frameSeconds=dt;
        if(Testing){Family.Advance(dt*Speed);parallel!.Advance(dt*Speed);}
        else
        {
            while(dt>1e-10){
                double tick=Math.Min(dt,1d/60);
                Family.Advance(tick);dt-=tick;Storage.Reel.Record(Family.First.S);
                if(Family.Second is {} peer)Storage.PeerReel.Record(peer.S);
            }
        }
        var s=Live.S;
        if(s.Action!=sounding)
        {
            sounding=s.Action;
            if(sounding==Act.Fly&&s.Mode==Passage.Flight&&!s.Climbing)Sound("flap");
            if(sounding==Act.Preen)Sound("rustle",-6);
        }
        if(observed!=s.Serial)
        {
            foreach(var ev in s.Events)
            {
                if(ev.Serial<=observed)continue;
                switch(ev.Kind)
                {
                    case "partial":Sound("click");break;
                    case "solve":case "open":Sound("open");break;
                    case "eat":case "reward":case "blocked":Sound("click",-5);break;
                    case "drink":Sound("drink");break;
                }
            }
            observed=s.Serial;
            if(!Testing&&s.Memory.LatestStroke?.Serial==observed)nextSave=Math.Min(nextSave,Family.First.S.Time+2.9);
        }
        if((Other?Family.First:Family.Second) is {} neighbour && nearby!=neighbour.S.Serial)
        {
            nearby=neighbour.S.Serial;
        }
        if(!Recording&&!Storage.Muted&&Speed==1&&qa=="")audio.Follow(Family.First.S,Family.Second?.S);
        if(!Recording&&!Storage.Muted&&Speed==1&&qa=="")audio.Ambience(Family.Layout>=3?Family.Climate:null,frameSeconds);
        if(!Testing&&pendingLayout>=0)TryLayout();
        if(qa==""&&!Testing&&Family.First.S.Time>=nextSave)Commit();
    }
    public override void _Process(double delta)
    {
        if(!ready)return;
        if(qa!=""){if(bench)BenchFrame(delta);else CheckFrame();return;}
        UpdateStation();
        if(Recording&&MicTime>=8)EndMic(true);
        bool mini=GetWindow().Mode==Window.ModeEnum.Minimized;
        Engine.MaxFps=mini?10:Corner?30:foreground?60:30;
        float dt=(float)Math.Min(delta,.35);
        State show;
        if(Reel.Playing)
        {
            show=Reel.Play(dt);
            if(!Reel.Playing)View.Snap();
        }
        else{Evolve(dt);show=Live.S;}
        if(!mini)Render(show,dt);
    }
    internal State Shown=null!;
    private void Render(State s,float dt)
    {
        Shown=s;ui.Animate(dt);
        View.Stylized=Lib.Cartoon;
        outline.Visible=Lib.Cartoon;
        V wh=GetViewport().GetVisibleRect().Size;
        if(ui.Panel!="room"||ui.Page!=3||s.Layout<3)View.InspectRoom(0);
        View.ShowState(s,dt,ui.Shift/wh.X,wh.X/wh.Y,Reel.Playing||Family.Second==null?null:Other?Family.First.S:Family.Second.S,Other);
        View.Room.ShowClimate(Reel.Playing?null:Family.Climate);
        audio.PositionVoices(View,Family.First.S,Family.Second?.S);
    }
}