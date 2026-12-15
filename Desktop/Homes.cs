using Godot;
using System;
using System.Text.Json;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Qiyu.Core;

namespace Qiyu;

internal sealed record Nest(string Id,string Bird,string Friend,Species Species,bool FromBackup=false);
internal sealed class Library
{
    public List<Nest> Places{get;set;}=new(){new Nest("home","阿栗","青豆",Species.Cockatiel)};
    public string Active{get;set;}="home";
    public bool Cartoon{get;set;}
    public bool BackgroundBlur{get;set;}
    public bool Silent{get;set;}
    public int Motif{get;set;}
    public int CornerSize{get;set;}=1;
    public static Library Read(string dir)
    {
        string file=Path.Combine(dir,"index.json");
        if(!File.Exists(file)&&!File.Exists(file+".bak"))return new();
        foreach(var path in new[]{file,file+".bak"})
        {
            try{
                var lib=JsonSerializer.Deserialize<Library>(File.ReadAllText(path));
                if(lib==null||lib.Places==null||!lib.Places.Any(p=>p.Id==lib.Active)||
                   lib.Places.Any(p=>p.Id!="home"&&!Guid.TryParseExact(p.Id,"N",out _)))continue;
                lib.Motif=Math.Clamp(lib.Motif,0,2);
                return lib;
            }catch(Exception){}
        }
        return new();
    }
    public static void Atomic(string path,string text)
    {
        File.WriteAllText(path+".tmp",text);
        if(File.Exists(path))File.Replace(path+".tmp",path,path+".bak",true);
        else File.Move(path+".tmp",path);
    }
}
internal sealed record Snapshot(string Json,string Reel,string PeerReel,Nest Entry);

public partial class Main
{
    internal Library Lib=new();
    internal Nest Current=>Lib.Places.First(x=>x.Id==Lib.Active);
    internal string Given=>Other?Current.Friend:Current.Bird;
    internal int ListOffset;
    internal bool Young,Peach;
    private int testMotif;
    internal int ToneChoice=>Testing?testMotif:Lib.Motif;
    private LineEdit? naming;
    private string RootOf(string id)=>id=="home"?dir:Path.Combine(dir,"鸟舍",id);
    private string BackupPath=>Path.Combine(RootOf(Lib.Active),"手动备份.json");
    internal bool HasBackup=>File.Exists(BackupPath);
    private bool SaveIndex()
    {
        if(!Storage.CanWrite)return false;
        try{
            Lib.Silent=Storage.Muted;
            Library.Atomic(Path.Combine(dir,"index.json"),JsonSerializer.Serialize(Lib));
            return true;
        }catch(Exception e){GD.PushWarning(e.Message);ui.Toast("目录写入失败，请检查磁盘空间");return false;}
    }
    private void Rename()
    {
        if(Testing||!Storage.CanWrite)return;
        if(naming!=null)return;
        naming=new LineEdit{Text=Given,MaxLength=5,Size=new Vector2(353,51),PlaceholderText="给它起个名字",ContextMenuEnabled=false};
        ui.AddChild(naming);
        naming.Position=new Vector2(ui.Size.X-402,120);
        naming.AddThemeFontOverride("font",new SystemFont{FontNames=["Microsoft YaHei UI","Microsoft YaHei","SimHei"]});
        naming.AddThemeFontSizeOverride("font_size",21);
        naming.TextSubmitted+=s=>FinishName(true);
        naming.FocusExited+=()=>FinishName(true);
        naming.GrabFocus();naming.SelectAll();
    }
    private void FinishName(bool accept)
    {
        if(naming==null)return;
        var input=naming;naming=null;
        string word=input.Text.Trim();
        input.QueueFree();
        if(!accept||word.Length==0||word==Given)return;
        int i=Lib.Places.IndexOf(Current);
        Lib.Places[i]=Other?Current with {Friend=word}:Current with {Bird=word};
        SaveIndex();
    }
    private void Adopt(Snapshot? copy=null)
    {
        if(Testing||!Storage.CanWrite)return;
        string id=Guid.NewGuid().ToString("N");
        var kind=Peach?Species.PeachFaced:Species.Cockatiel;
        var candidate=new Nest(id,Peach?"桃桃":"小麦",Peach?"糯米":"云朵",kind);
        try{
            var flock=copy==null?Flock.Adopt(kind,Young?LifeStage.Juvenile:LifeStage.Adult,
                qa!=""?37UL:(ulong)Random.Shared.NextInt64(101,2147483647)):Flock.Load(copy.Json);
            if(copy!=null)candidate=copy.Entry with {Id=id,FromBackup=true};
            Lib.Places.Add(candidate);
            if(!SetHome(candidate,flock,copy))Lib.Places.Remove(candidate);
            else ui.Toast(copy==null?candidate.Bird+"入住了":"已从备份新建鸟舍");
        }catch(Exception ex){GD.PushWarning(ex.Message);ui.Toast("读取失败，保留原来的鸟舍");}
    }
    private bool SetHome(Nest next,Flock? fresh=null,Snapshot? backup=null)
    {
        if(Testing||!Storage.CanWrite)return false;
        Commit();
        if(Storage.Status.StartsWith("写入"))return false;
        var storage=new Archive();
        var data=storage.Open(RootOf(next.Id),qa!="");
        if(!storage.CanWrite||fresh==null&&!storage.Restored)
        {storage.Dispose();ui.Toast("这份档案暂时打不开");return false;}
        if(fresh!=null)data=fresh;
        if(backup!=null)
        {
            storage.Reel.Restore(backup.Reel,data.First.S);
            if(data.Stored!=null)storage.PeerReel.Restore(backup.PeerReel,data.Stored.S);
        }
        storage.Muted=Storage.Muted;storage.Write(data);
        if(storage.Status.StartsWith("写入")){storage.Dispose();ui.Toast(storage.Status);return false;}
        string previous=Lib.Active;Lib.Active=next.Id;
        if(!SaveIndex()){Lib.Active=previous;storage.Dispose();return false;}
        Disconnect();Storage.Dispose();Storage=storage;
        home=Family=data;Other=false;OpenStation();
        audio.Hush();Observing();ObservePeer();
        View.Default(true);ui.Panel="";ui.Page=0;
        return true;
    }
    private void Homes(string id)
    {
        if(Testing){ui.Toast("先结束测试，再更换鸟舍");return;}
        if(!Storage.CanWrite){ui.Toast(Storage.Status);return;}
        if(id.StartsWith("home-"))
        {
            if(int.TryParse(id[5..],out int n)&&n>=0&&n<Lib.Places.Count)
            {
                if(Lib.Active==Lib.Places[n].Id)ui.Panel="";
                else SetHome(Lib.Places[n]);
            }
            return;
        }
        switch(id)
        {
            case "rename":Rename();break;
            case "homes":ui.Toggle("homes");ListOffset=0;break;
            case "prev":ListOffset=Math.Max(0,ListOffset-5);break;
            case "next":if(ListOffset+5<Lib.Places.Count)ListOffset+=5;break;
            case "new":ui.Toggle("new");break;
            case "peach":Peach=true;break;
            case "grey":Peach=false;break;
            case "young":Young=true;break;
            case "adult":Young=false;break;
            case "adopt":Adopt();break;
            case "backup":
                try
                {
                    Library.Atomic(BackupPath,JsonSerializer.Serialize(new Snapshot(home.Save(),Storage.Reel.Pack(),Storage.PeerReel.Pack(),Current)));
                    ui.Toast("已保存当前鸟舍的备份");
                }catch(Exception e){GD.PushWarning(e.Message);ui.Toast("备份写入失败");}
                break;
            case "restore":
                try{
                    var cp=JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(BackupPath));
                    if(cp!=null)Adopt(cp);
                }catch(Exception e){GD.PushWarning(e.Message);ui.Toast("备份无法读取");}
                break;
        }
    }
}
