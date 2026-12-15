using Godot;
using Qiyu.Core;
using System;
using System.Collections.Generic;
using static System.Math;

namespace Qiyu;

internal partial class Soundscape:Node
{
    private readonly AudioStreamPlayer demoPlayer=new();
    internal void ClearDemo(){demoPlayer.Stop();demoPlayer.Stream=null;}
    private readonly List<AudioStreamPlayer> players=new();
    private readonly Dictionary<string,AudioStreamWav> bank=new();
    private readonly Random rnd=new(137);
    private int index;
    private const int Hz=44100;
    private static double Env(double t,double d)=>t<0||t>=d?0:Min(1,Min(t*65,(d-t)*21));
    private static double Tone(double t,double len,double h,double sweep,double vibrato,double stretch)
    {
        double f=t/len;
        double phase=2*PI*(h*t+.5*sweep*t*f+vibrato*Sin(t*44)+stretch*(1-Cos(PI*f)));
        return Env(t,len)*(.74+.26*Sin(PI*f))*(Sin(phase)+.092*Sin(2.01*phase)+.042*Sin(3*phase));
    }
    private void Make(string key,double sec,Func<double,double> signal)
    {
        var data=new byte[(int)(Hz*sec)*2];
        for(int i=0;i<data.Length/2;i++)
        {
            double s=signal(i/(double)Hz);
            short v=(short)(Clamp(s,-1,1)*28000);
            data[2*i]=(byte)v;data[2*i+1]=(byte)(v>>8);
        }
        bank[key]=new AudioStreamWav{MixRate=Hz,Format=AudioStreamWav.FormatEnum.Format16Bits,Stereo=false,Data=data};
    }
    public void Setup()
    {
        AddChild(demoPlayer);
        RoomSound();
        demoPlayer.Finished+=ClearDemo;
        for(int i=0;i<4;i++){var p=new AudioStreamPlayer();AddChild(p);players.Add(p);}
        for(int i=0;i<3;i++)bank["song"+i]=Clip(Phonation.Guide(Phonation.Motif(i)));
        for(int i=0;i<2;i++)
        {
            speech[i]=new AudioStreamPlayer3D{UnitSize=1.4f,AttenuationModel=AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
                MaxDb=0,AttenuationFilterCutoffHz=14500,AttenuationFilterDb=-4,DopplerTracking=AudioStreamPlayer3D.DopplerTrackingEnum.Disabled};
            AddChild(speech[i]);
        }
        double last=0;
        double Noise()=>last=.82*last+.18*(rnd.NextDouble()*2-1);
        Make("flap",1,t=>Noise()*Env(t,.98)*.30*Pow(.52+.48*Sin(t*53),3));
        Make("rustle",.52,t=>.27*Noise()*Env(t,.51)*(.52+.43*Sin(t*25)));
        Make("click",.116,t=>Exp(-t*59)*(.12*Sin(t*4260)+.14*Sin(t*7768)+.21*Noise()));
        Make("open",.34,t=>.11*Noise()*Env(t,.22)+.06*Tone(t-.13,.145,728,-66,0,.1));
        Make("tap",.26,t=>Exp(-t*25)*(.24*Sin(t*3280)+.11*Sin(t*11302)+.17*Noise()));
        Make("drink",.22,t=>.056*Tone(t,.16,705,380,0,-4));
    }
    public void Sound(string key,float volume=0)
    {
        if(!bank.TryGetValue(key,out var stream))return;
        var player=players[(index++)%players.Count];
        player.Stream=stream;
        player.VolumeDb=volume-3;
        player.PitchScale=key.StartsWith("song")||key.Contains('-')||key is "call" or "peep"?1f:.94f+(float)rnd.NextDouble()*.12f;
        player.Play();
    }
    private readonly AudioStreamPlayer[] air=new AudioStreamPlayer[2];
    private void RoomSound()
    {
        var flow=new Random(781);
        for(int j=0;j<2;j++)
        {
            double low=0,fast=0;
            var pcm=new float[Phonation.Rate*7];
            for(int i=0;i<pcm.Length;i++)
            {
                double t=(double)i/Phonation.Rate;
                double w=flow.NextDouble()*2-1;
                low+=.026*(w-low);fast+=.16*(w-fast);
                double sound=j==0?(low+.19*fast)*(.7+.23*Sin(2*PI*t*2/7)+.07*Cos(2*PI*t*5/7)):
                    .33*low+.43*fast+.045*Sin(2*PI*116*t)+.025*Sin(2*PI*231*t);
                pcm[i]=(float)(sound*Min(1,Min(t,7-t)*40));
            }
            var stream=Clip(pcm);stream.LoopEnd=pcm.Length;stream.LoopMode=AudioStreamWav.LoopModeEnum.Forward;
            air[j]=new AudioStreamPlayer{Stream=stream,VolumeDb=-65};AddChild(air[j]);
        }
    }
    internal float FanDb=>air[1].VolumeDb;
    public void Ambience(RoomClimate? room,double dt)
    {
        for(int i=0;i<2;i++)
        {
            var p=air[i];
            double w=room==null?0:i==0?room.Window*.01*(.065+Min(.9,room.Outside.Wind/7)):
                (room.Mode==RoomMode.Cool?.18+.50*room.Fan*.01+.13*room.Cooling/1450:0)+.19*room.MistRate/300;
            if(w>0&&!p.Playing){p.VolumeDb=-65;p.Play();}
            p.VolumeDb=Mathf.Lerp(p.VolumeDb,w<=0?-69f:(float)(-21+20*Log10(w)),1-Mathf.Exp((float)(-dt*3.6)));
            if(w<=0&&p.VolumeDb< -63&&p.Playing)p.Stop();
        }
    }
    private readonly AudioStreamPlayer3D[] speech=new AudioStreamPlayer3D[2];
    internal static AudioStreamWav Clip(float[] signal)
    {
        var data=new byte[signal.Length*2];
        for(int i=0;i<signal.Length;i++)
        {
            int sample=(int)(Clamp(signal[i],-1f,1f)*30400);
            data[2*i]=(byte)sample;data[2*i+1]=(byte)(sample>>8);
        }
        return new AudioStreamWav{MixRate=Phonation.Rate,Format=AudioStreamWav.FormatEnum.Format16Bits,Stereo=false,Data=data};
    }
    public void PlayPhrase(float[] pcm)
    {
        var p=demoPlayer;
        p.Stream=Clip(pcm);p.VolumeDb=-4;p.PitchScale=1;p.Play();
    }
    private readonly VoiceTake?[] active=new VoiceTake?[2];
    public void Follow(State first,State? second)
    {
        Sync(first,0);Sync(second,1);
    }
    private void Sync(State? s,int slot)
    {
        var voice=speech[slot];
        if(ReferenceEquals(active[slot],s?.VoiceNow))return;
        if(voice.Playing)voice.Stop();
        active[slot]=s?.VoiceNow;
        if(s?.VoiceNow is not {} v)return;
        voice.Stream=Clip(Phonation.Transmit(v.Dry,0,0,v.Take));
        voice.VolumeDb=v.Near?-3f:-1f;
        if(s.Elapsed<v.Dry.Length/(double)Phonation.Rate)voice.Play((float)s.Elapsed);
    }
    public void PositionVoices(Stage stage,State first,State? second)
    {
        if(speech[0].Playing)speech[0].GlobalPosition=stage.SoundPoint(first);
        if(second!=null&&speech[1].Playing)speech[1].GlobalPosition=stage.SoundPoint(second);
    }
    public void Hush()
    {
        foreach(var p in players)p.Stop();
        foreach(var p in speech)p.Stop();
        foreach(var p in air)p.Stop();
        Array.Clear(active);ClearDemo();
    }
}
