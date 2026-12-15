using Godot;
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
namespace Qiyu;

public partial class Main
{
    private bool bench;
    private ulong mark,lastStamp;
    private int section;
    private readonly List<double> times=new();
    private void StartBench()
    {
        mark=lastStamp=Time.GetTicksUsec();
        bench=true;
        Measure("start");
    }
    private void Measure(string label)
    {
        var t=times.Order().ToArray();
        double P(double quantile)=>t.Length==0?0:t[(int)((t.Length-1)*quantile)];
        using var proc=Process.GetCurrentProcess();
        string output=$"{label}  size={GetWindow().Size} frames={t.Length} fps={(t.Length==0?0:1000/t.Average()):F1} median={P(.5):F2}ms p95={P(.95):F2}ms p99={P(.99):F2}ms workingSet={proc.WorkingSet64/1048576.0:F1}MiB managed={GC.GetTotalMemory(false)/1048576.0:F1}MiB sim={Live.S.Time:F2}s";
        File.AppendAllText(Path.Combine(qa,"bench.txt"),output+"\n");
        times.Clear();
    }
    private void BenchFrame(double delta)
    {
        var now=Time.GetTicksUsec();double elapsed=(now-mark)*1e-6;
        if(elapsed>4)times.Add((now-lastStamp)*.001);
        lastStamp=now;
        Engine.MaxFps=Corner?30:60;
        if(elapsed>=30)
        {
            Measure(new[]{"single","pair","corner","illustration","room"}[section]);
            switch(section)
            {
                case 0:Do("invite");View.Default();break;
                case 1:Do("corner");break;
                case 2:Do("corner");Do("style");break;
                case 3:Do("style");Do("layout4");Do("gate");break;
                case 4:Commit();GetTree().Quit();return;
            }
            mark=now;section++;
        }
        Evolve(Math.Min(delta,.35));
        if(Live.S.Time>=nextSave)Commit();
        Render(Live.S,(float)delta);
    }
}
