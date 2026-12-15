using System;
using System.IO;
using System.Linq;
using Godot;
using Qiyu.Core;
using V=Godot.Vector2;
using R=Godot.Rect2;
namespace Qiyu;

public partial class Main
{
    private static readonly int[] Notes=[12,10,9,7,5,3,2,0];
    internal int[] Tune=[6,4,2,3,5,4];
    internal bool Gentle;
    private double deleteUntil;
    private int deleting;
    private ulong owner;
    internal bool Confirming=>deleteUntil>Now&&owner==Live.S.Seed&&deleting==SelectedPhrase?.Id;
    internal LearnedPhrase? SelectedPhrase=>Live.S.Songs.Phrases.Find(x=>x.Id==(lessonId>0?lessonId:Live.S.Songs.LastTaught))??Live.S.Songs.Latest;
    private int lessonId;
    internal Syllable[]? Imported;
    private float[]? original;
    private FileDialog? files;
    private Microphone? recorder;
    private ulong micStart;
    internal bool Recording=>recorder!=null;
    internal double MicTime=>(Time.GetTicksMsec()-micStart)*.001;
    internal double Now=>Time.GetTicksMsec()*.001;
    private Syllable[] Compose()=>Tune.Select((p,i)=>new Syllable(880*Math.Pow(2,Notes[p]/12d),i is 2 or 5?.27:.173,i==5?0:i==2?.166:.085,(i%3-1)*.63)).ToArray();
    private float[] Source()=>original??Phonation.Guide(Compose());
    private void ListenBack(float[] wave)
    {
        if(Storage.Muted){ui.Toast("已静音，按 M 可以打开声音");return;}
        if(qa==""&&Speed==1)audio.PlayPhrase(wave);
    }
    private void ResetLesson()
    {
        EndMic(false);
        audio.ClearDemo();
        if(ready)Pair(f=>{f.First.S.Demo=null;if(f.Second!=null)f.Second.S.Demo=null;});
        original=null;Imported=null;lessonId=0;deleteUntil=0;
    }
    private void EndMic(bool keep)
    {
        if(recorder==null)return;
        using var input=recorder; recorder=null;
        if(keep)SetSource(input.Finish());
    }
    private void SetSource(float[] wave)
    {
        var detected=Phonation.Hear(wave);
        if(detected.Length is <2 or >10 || detected.Any(n=>n.Hz is <500 or >2480||n.Seconds is <.067 or >.94||n.Gap>1.15))
        {ui.Toast("请吹 2 至 10 个清晰的短音，音间稍作停顿",4);return;}
        original=wave;Imported=detected;ui.Toast($"辨出 {detected.Length} 个音，点「教它」开始");
    }
    private void OpenWhistle()
    {
        if(files!=null)return;
        var dialog=files=new FileDialog{FileMode=FileDialog.FileModeEnum.OpenFile,Access=FileDialog.AccessEnum.Filesystem,
            Title="选择 8 秒内的口哨",UseNativeDialog=true,Filters=["*.wav ; WAV 音频"]};
        AddChild(dialog);
        void Close(){files=null;dialog.QueueFree();}
        dialog.Canceled+=Close;
        dialog.FileSelected+=path=>{
            Close();
            try{
                if(new FileInfo(path).Length>WhistleFile.MaxBytes){ui.Toast("请选择 8 MB 以内的 WAV");return;}
                SetSource(WhistleFile.Decode(File.ReadAllBytes(path)));
            }catch(Exception){ui.Toast("打开失败，请选本机的 WAV 文件");}
        };
        dialog.PopupCenteredRatio(.7f);
    }
    private void LessonCommand(string key)
    {
        if(Recording&&key!="teach-mic"){EndMic(false);return;}
        if(Live.S.Demo!=null && key is "teach-preview" or "teach-mic" or "teach-latest" or "teach-first" or "teach-known"){ui.Toast("先听完这一遍");return;}
        var book=Live.S.Songs;
        if(key.StartsWith("teach-key"))
        {
            Tune[key[^2]-'0']=key[^1]-'0';
            return;
        }
        switch(key)
        {
            case "teach-open":ui.Panel="lesson";lessonId=0;deleteUntil=0;break;
            case "teach-back":ResetLesson();ui.Panel="room";ui.Page=2;break;
            case "teach-pad":Imported=null;original=null;break;
            case "teach-wav":OpenWhistle();break;
            case "teach-mic":
                if(Recording){EndMic(true);break;}
                if(qa!="")break;
                audio.Hush();
                recorder=new();
                try{if(recorder.Begin()){micStart=Time.GetTicksMsec();return;}}catch(Exception){}
                EndMic(false);ui.Toast("麦克风不可用，也可以选择 WAV 文件");break;
            case "teach-soft":Gentle=!Gentle;break;
            case "teach-preview":ListenBack(Source());break;
            case "teach-play":
                deleteUntil=0;
                var dry=Source();
                if(Family.First.S.Demo!=null||Family.Second?.S.Demo!=null){ui.Toast("先听完这一遍");break;}
                Pair(f=>{f.SongLearning=true;f.Teach(dry,Gentle);});
                if(!Storage.Muted&&Speed==1&&qa=="")audio.PlayPhrase(Gentle?Array.ConvertAll(dry,x=>x*.13f):dry);
                lessonId=0;
                ui.Toast(Live.S.Night||Live.S.Action==Act.Rest?"等它清醒再试":"正在示范  ·  让它自己听一遍",1.6f);
                if(!Testing)Commit();break;
            case "teach-next":
                if(book.Phrases.Count>0){lessonId=book.Phrases[(book.Phrases.IndexOf(SelectedPhrase!)+1)%book.Phrases.Count].Id;deleteUntil=0;}
                break;
            case "teach-first":if(SelectedPhrase?.First is {} first)ListenBack(first.Dry);break;
            case "teach-latest":if(SelectedPhrase?.Latest is {} last)ListenBack(last.Dry);break;
            case "teach-known":if(SelectedPhrase is {} saved){Imported=saved.Heard.ToArray();original=Phonation.Guide(Imported);ListenBack(original);}break;
            case "teach-delete":
                if(SelectedPhrase is not {} phrase||Testing)break;
                if(!Confirming){owner=Live.S.Seed;deleting=lessonId=phrase.Id;deleteUntil=Now+4;return;}
                if(book.Working==phrase.Id){ui.Toast("等它唱完这一句");break;}
                if(book.PendingId==phrase.Id){book.NextTry=-1;book.PendingId=0;}
                if(book.LastTaught==phrase.Id)book.LastTaught=0;
                if(book.LatestId==phrase.Id){book.LatestId=book.Phrases.LastOrDefault(p=>p!=phrase)?.Id??0;}
                if(phrase.Preset>=0){var v=Live.S.Memory.Voice;int k=phrase.Preset;v.Strength[k]=v.Coordination[k]=0;v.Practice[k]=v.FromPeer[k]=v.Exposures[k]=0;v.LastHeard[k]=-600;}
                book.Phrases.Remove(phrase);ResetLesson();Commit();ui.Toast("已移除这只鸟的曲调记忆");break;
        }
    }
}
internal partial class Hud
{
    private void Lesson(State s)
    {
        Action(new R(left,top+100,115,41),"teach-back","‹  口哨",false,true);
        Action(new R(left+125,top+100,110,41),"teach-wav","导入 WAV",false,true);
        Action(new R(left+245,top+100,111,41),"teach-mic",App.Recording?"停止录音":"录音  8 秒",App.Recording,true);
        if(App.Recording)
        {
            Tile(new R(left,top+159,356,200),tint);
            DrawCircle(new V(left+108,top+243),7,new Color("cd6040"));
            Txt(left+127,top+243,$"录音中   {App.MicTime:F1} s",18,ink,true);
            Note(291,"      吹一段短口哨，按 Esc 放弃录音");
            return;
        }
        if(App.Imported is {} clip)
        {
            Tile(new R(left,top+161,356,195),tint);
            Txt(left+18,top+189,$"听到 {clip.Length} 个音",17,ink,true);
            Action(new R(left+224,top+174,115,34),"teach-pad","回到音格",false,true);
            float cx=left+16,unit=324f/(float)clip.Sum(n=>n.Seconds+n.Gap);
            foreach(var syll in clip)
            {
                float y=top+319-83*Mathf.Clamp((float)Math.Log2(syll.Hz/545)/2.2f,0,1);
                float dy=(float)syll.Glide*1.55f;
                DrawLine(new V(cx,y+dy),new V(cx+(float)syll.Seconds*unit,y-dy),green,6,true);
                cx+=(float)(syll.Seconds+syll.Gap)*unit;
            }
        }
        else
        {
            for(int j=0;j<8;j++)
            {
                float y=top+157+j*25;
                Txt(left,y+10,new[]{"高","7","6","5","4","3","2","1"}[j],14,tone);
                for(int i=0;i<6;i++)
                {
                    R r=new(left+27+i*55,y,52,21);
                    bool hot=Hot(r,$"teach-key{i}{j}"),on=App.Tune[i]==j;
                    Tile(r,on?green:hot?new Color("c1dacd"):tint,6);
                    if(on)DrawCircle(r.GetCenter(),3.4f,accent);
                }
            }
        }
        Note(383,"音间稍停。录音只在本机提取音调和节奏。");
        Action(new R(left,top+405,107,46),"teach-soft",App.Gentle?"轻声":"正常音量",App.Gentle,true);
        Action(new R(left+117,top+405,104,46),"teach-preview","试听",false,true);
        Action(new R(left+231,top+405,125,46),"teach-play","教它",true,true);
        Rule(left,top+478,356);
        var book=s.Songs;
        Caption(512,App.Given+"的练习");
        if(s.Demo!=null){Note(560,"正在听这段口哨…");return;}
        if(book.Phrases.Count>1)Action(new R(left+222,top+491,134,41),"teach-next",$"{book.Phrases.IndexOf(App.SelectedPhrase!)+1} / {book.Phrases.Count}   下一段",false,true);
        if(App.SelectedPhrase is not {} p)
        {
            Note(571,"每列点一个音，再点「教它」。");
            Note(609,"它会在清醒、放松时自己尝试。");return;
        }
        string source=p.Preset>=0?new[]{"双音","三连音","上行回落"}[p.Preset]:p.Peers==p.Contacts?"同伴的旋律":"学来的短句";
        Note(560,$"{source}   ·   {p.Heard.Length} 音     听过 {p.Contacts} 次    试唱 {p.Practices} 次");
        if(p.Latest is {} latest)
        {
            Note(600,p.PitchError is {} dev?$"最近唱了 {latest.Notes.Length} 音    平均音高差 {dev:F0} 音分":"最近一次没有辨清全部音节");
            Duo(630,"teach-first","初次试唱","teach-latest","最近一次");
        }
        else Note(606,s.Night?"它在休息，天亮后再听听看。":"等它自己开口，练过就能在这里回听。");
        Single(691,"teach-known","取出这段音调试听");
        if(!App.Testing)Single(750,"teach-delete",App.Confirming?"再次点击，删除这段记忆":"移除这段记忆");
    }
}
