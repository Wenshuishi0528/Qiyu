using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Qiyu.Core;

namespace Qiyu;

// Windows 10/11 system SQLite. No connection to an external database service.
internal sealed class Archive : IDisposable
{
    const string Lib = "winsqlite3.dll";
    const CallingConvention C = CallingConvention.Cdecl;
    [DllImport(Lib, CallingConvention=C)] static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)]string path,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Lib, CallingConvention=C)] static extern int sqlite3_close_v2(IntPtr db);
    [DllImport(Lib, CallingConvention=C)] static extern IntPtr sqlite3_errmsg(IntPtr db);
    [DllImport(Lib, CallingConvention=C)] static extern int sqlite3_exec(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)]string sql,IntPtr cb,IntPtr data,IntPtr errmsg);
    [DllImport(Lib, CallingConvention=C)] static extern int sqlite3_prepare_v2(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)]string sql,int n,out IntPtr st,IntPtr tail);
    [DllImport(Lib, CallingConvention=C)] static extern int sqlite3_finalize(IntPtr s);
    [DllImport(Lib, CallingConvention=C)] static extern int sqlite3_step(IntPtr s);
    [DllImport(Lib, CallingConvention=C)] static extern IntPtr sqlite3_column_text(IntPtr s,int column);
    [DllImport(Lib, CallingConvention=C)] static extern int sqlite3_bind_text(IntPtr s,int i,[MarshalAs(UnmanagedType.LPUTF8Str)]string text,int n,IntPtr destroy);

    [DllImport(Lib, CallingConvention=C)] static extern IntPtr sqlite3_backup_init(IntPtr target,string dst,IntPtr source,string src);
    [DllImport(Lib, CallingConvention=C)] static extern int sqlite3_backup_step(IntPtr backup,int pages);
    [DllImport(Lib, CallingConvention=C)] static extern int sqlite3_backup_finish(IntPtr backup);

    // Keep v0.13's last four snapshots intact. Copy through SQLite so committed WAL pages
    // are included. An interrupted copy never becomes the live database.
    private static string Current(string dir)
    {
        string file=Path.Combine(dir,"home-v3.sqlite3"),prior=Path.Combine(dir,"home.sqlite3");
        if(File.Exists(file)||!File.Exists(prior))return file;
        string stage=file+"."+Guid.NewGuid().ToString("N")+".import";
        IntPtr old=0,next=0;
        try
        {
            if(sqlite3_open_v2(prior,out old,1,0)!=0||sqlite3_open_v2(stage,out next,6,0)!=0)
                throw new IOException("无法准备旧版鸟舍副本");
            var op=sqlite3_backup_init(next,"main",old,"main");
            if(op==0)throw new IOException("无法读取旧版鸟舍");
            int status=sqlite3_backup_step(op,-1);
            if(sqlite3_backup_finish(op)!=0||status!=101)throw new IOException("旧版鸟舍正在使用");
        }
        finally{if(old!=0)sqlite3_close_v2(old);if(next!=0)sqlite3_close_v2(next);}
        File.Move(stage,file);
        return file;
    }

    private IntPtr db;
    private string? lastState;private bool lastMute;
    private Mutex? guard;
    private bool owned;
    public string Status {get; private set;} = "本机自动保存";
    public bool CanWrite {get; private set;}
    public Footage Reel { get; }=new();
    public Footage PeerReel { get; }=new();
    public bool Muted { get; set; }
    public bool Restored {get; private set;}
    public bool LegacySpace {get; private set;}

    private void Check(int v, int expected=0)
    {
        if(v!=expected) throw new IOException($"SQLite {v} "+Marshal.PtrToStringUTF8(sqlite3_errmsg(db)));
    }
    private void Exec(string command)=>Check(sqlite3_exec(db,command,0,0,0));
    private IntPtr Prepare(string command)
    {
        Check(sqlite3_prepare_v2(db,command,-1,out var st,0));
        return st;
    }

    public Flock Open(string dir, bool isolated)
    {
        try
        {
            Directory.CreateDirectory(dir);
            if(!isolated)
            {
                guard=new Mutex(false,@"Local\Qiyu_Archive_v1");
                try{owned=guard.WaitOne(0);}catch(AbandonedMutexException){owned=true;}
                if(!owned){ Status="另一个窗口正在使用存档 · 本次不保存"; return new Flock(); }
            }
            var code=sqlite3_open_v2(Current(dir),out db,6,0);
            Check(code);
            Exec("PRAGMA busy_timeout=750; PRAGMA synchronous=FULL; "+
                 "CREATE TABLE IF NOT EXISTS history(id INTEGER PRIMARY KEY, stamp TEXT, state TEXT NOT NULL, silent TEXT, replay TEXT);");
            var q=Prepare("SELECT state,silent,replay FROM history ORDER BY id DESC LIMIT 4;");
            try
            {
                int result;
                bool bad=false;
                while((result=sqlite3_step(q))==100)
                {
                    try
                    {
                        var json=Marshal.PtrToStringUTF8(sqlite3_column_text(q,0))!;
                        var h=Flock.Load(json);
                        LegacySpace=h.Layout<3&&!json.Contains("\"Digestion\"");
                        if(!h.First.S.Learning) throw new InvalidDataException();
                        Muted=Marshal.PtrToStringUTF8(sqlite3_column_text(q,1))=="1";
                        var reels=(Marshal.PtrToStringUTF8(sqlite3_column_text(q,2))??"").Split('|');
                        Reel.Restore(reels[0],h.First.S);
                        if(reels.Length>1&&h.Stored!=null)PeerReel.Restore(reels[1],h.Stored.S);
                        lastState=json;lastMute=Muted;Restored=CanWrite=true;
                        if(bad) Status="已从上一个有效快照恢复";
                        return h;
                    }
                    catch(Exception e){Godot.GD.PushWarning(e.Message); bad=true;}
                }
                Check(result,101);
                if(bad) throw new InvalidDataException("No valid checkpoint");
            } finally {sqlite3_finalize(q);}
            CanWrite=true;
        }
        catch(Exception ex)
        {
            Godot.GD.PushWarning(ex.ToString());
            CanWrite=false;
            Status="存档不可用 · 临时体验，不会覆盖原档";
        }
        return Flock.Adopt(Species.Cockatiel,LifeStage.Adult,37);
    }

    public void Write(Flock h)
    {
        if(!CanWrite||!h.First.S.Learning)return;
        try
        {
            var encoded=h.Save();
            if(encoded==lastState&&Muted==lastMute)return;
            Exec("BEGIN IMMEDIATE;");
            var p=Prepare("INSERT INTO history(stamp,state,silent,replay) VALUES(datetime('now'),?,?,?);");
            try
            {
                Check(sqlite3_bind_text(p,1,encoded,-1,-1));
                Check(sqlite3_bind_text(p,2,Muted?"1":"0",-1,-1));
                Check(sqlite3_bind_text(p,3,Reel.Pack()+"|"+PeerReel.Pack(),-1,-1));
                Check(sqlite3_step(p),101);
            } finally{sqlite3_finalize(p);}
            Exec("DELETE FROM history WHERE id NOT IN (SELECT id FROM history ORDER BY id DESC LIMIT 4); COMMIT;");
            lastState=encoded;lastMute=Muted;Status="已保存在本机";
        }
        catch(Exception ex)
        {
            sqlite3_exec(db,"ROLLBACK;",0,0,0);
            Godot.GD.PushWarning(ex.ToString());
            Status="写入失败 · 检查磁盘空间和目录权限";
        }
    }
    public void Dispose()
    {
        if(db!=0){sqlite3_close_v2(db);db=0;}
        if(owned){guard!.ReleaseMutex();owned=false;}
        guard?.Dispose();
    }
}
