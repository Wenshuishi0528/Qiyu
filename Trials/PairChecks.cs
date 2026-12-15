using System.Text;
using Qiyu.Core;

internal static class PairChecks
{
    const double Frame = 1d/60;
    static void Require(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }
    public static void Run(string? dir)
    {
        StringBuilder report = new();
        void Print(string line) { Console.WriteLine(line); report.AppendLine(line); }
        Print("# 双鸟、可见观察与门闩迁移");
        Print("");
        Print("复核方法见 [试验方案](双鸟与门试验方案.md)。只在内核运行，不读取三维渲染或麦克风。");
        Print("");
        PairLife(Print);
        var seen = Social(Print);
        var gate = Transfer(Print);
        if (dir == null) return;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"双鸟与门验收.md"),report.ToString(),new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir,"social.csv"),seen,new UTF8Encoding(true));
        File.WriteAllText(Path.Combine(dir,"gate.csv"),gate,new UTF8Encoding(true));
    }

    static void PairLife(Action<string> print)
    {
        int observations=0, yields=0, attemptsA=0, attemptsB=0, gates=0, exits=0, retreats=0;
        int reloads=0, locks=0;
        for (int i=0;i<16;i++)
        {
            var legacy = new Habitat((ulong)(38001+i));
            legacy.Advance(2.4);
            var f = Flock.Load(legacy.Save());
            Require(f.First.S.Ticks==legacy.S.Ticks && f.First.S.Memory.Attempts==0,"单鸟档未完整保留");
            Require(f.Join((ulong)(91001+i)) && !f.Join(),"同伴加入错误");
            var other = f.Second!;
            var a = f.First.S;
            var b = other.S;
            Require(!ReferenceEquals(a.Memory,b.Memory) && !ReferenceEquals(a.Memory.Left,b.Memory.Left),"共享了个体记忆");
            for (int tick=0;tick<30*60*60;tick++)
            {
                if (tick%7200==0) f.Offer();
                if (tick%7200==3600) f.OfferGate();
                if (tick%9311==0) f.Whistle();
                if (tick%7701==0) f.MoveFood();
                if (tick%19121==0) f.ReverseGate();
                if (tick%22011==0) f.Reverse();
                if (tick%8641==0) f.Tap();
                double prior = f.GateLid, box = f.Lid;
                f.Advance(Frame);
                Require(a.Night==b.Night && a.Stop==b.Stop && a.GateStop==b.GateStop && a.Food==b.Food,"共享物体不同步");
                Require(!Flock.Reserved(a,b.Destination) && !Flock.Reserved(a,b.Place),"飞行或落点冲突");
                Require(a.GateLid*b.GateLid==0 && a.Lid*b.Lid==0,"同一滑块被同时控制");
                if (Math.Abs(f.GateLid)>Math.Abs(prior))
                {
                    State operatorBird = a.GateLid!=0 ? a : b;
                    Require(operatorBird.BillContact && operatorBird.Place==Site.Gate &&
                        operatorBird.BillX==Habitat.Travel*f.GateLid,"门闩接触异常");
                    if (operatorBird.Progress > .45 && operatorBird.Progress < .48 && locks<64)
                    {
                        Require(!f.ReverseGate(),"正在推动时换挡");
                        var captured = Flock.Load(f.Save());
                        Require(f.Save()==captured.Save(),"门闩保存失败");
                        locks++;
                    }
                }
                if (Math.Abs(f.Lid)>Math.Abs(box))
                {
                    var op = a.Lid!=0 ? a : b;
                    Require(op.BillContact && op.Place==Site.Box && op.BillX==Habitat.Travel*f.Lid,"盒盖接触异常");
                }
                if (a.Destination==Site.Outside || b.Destination==Site.Outside)
                    Require(f.GateOpen,"未开门就外出");
                if (tick%12000==433)
                {
                    var one = Flock.Load(f.Save());
                    var two = f.Fork();
                    one.Advance(8);
                    for(int j=0;j<480;j++) two.Advance(Frame);
                    Require(one.Save()==two.Save(),"双鸟重演不一致");
                    reloads++;
                }
            }
            attemptsA+=a.Memory.Attempts;
            attemptsB+=b.Memory.Attempts;
            foreach(var m in new[]{a.Memory,b.Memory})
            {
                gates+=m.Gate.Openings;
                exits+=m.Gate.Exits;
                retreats+=m.Gate.Retreats;
                observations+=m.Social.Sightings;
                yields+=m.Social.Yields;
            }
            for (int n=0;n<18000 && f.Second!=null;n++)
                if (!f.Leave()) f.Advance(Frame);
            Require(f.Second==null,"同伴无法离场");
            var saved = f.Stored!.Save();
            f.Advance(300);
            f = Flock.Load(f.Save());
            Require(f.Stored!.Save()==saved && f.Join() && f.Second!.S.Seed==b.Seed &&
                f.Second.S.Memory.Attempts==b.Memory.Attempts,"离场经历丢失");
        }
        Require(observations>0 && attemptsA>0 && attemptsB>0 && exits>0 && retreats>0,"缺少双鸟行为");
        print("## 实时双鸟");
        print("");
        print($"16 对共享鸟舍各运行 30 分钟。第一只共推盒 {attemptsA} 次，第二只 {attemptsB} 次。注视到同伴引发的可见位移 {observations} 次，因落点占用暂停 {yields} 次。门闩滑开 {gates} 次，完成外出 {exits} 次，开门后退回 {retreats} 次。观察结束时可能仍在探头或途中。");
        print("");
        print($"逐帧检查通过。门闩接触时保存并拒绝换挡 {locks} 次，双鸟整秒与逐帧重演一致 {reloads} 次。检查单鸟档迁入、同伴离场期间保留自己的历史和回归。");
        print("");
    }

    static List<PublicCue> Demonstration(int side)
    {
        var bird = new Habitat(46191, stop:side);
        List<PublicCue> sequence=[];
        for(int i=0;i<60*600;i++)
        {
            if (i%1800==0) bird.Offer();
            bird.Advance(Frame);
            var cue = PublicCue.Read(bird.S);
            if (!cue.Operating) {sequence.Clear();continue;}
            sequence.Add(cue);
            if (cue.Sound && Math.Abs(cue.X)>.99) return sequence;
        }
        throw new InvalidOperationException("未取得真实示范");
    }

    static string Social(Action<string> print)
    {
        var left=Demonstration(-1);
        var right=Demonstration(1);
        StringBuilder csv = new("seed,demoDirection,testStop,exposure,sighting,approach,firstDirection,matched,bias\n");
        print("## 看见后的首次选择");
        print("");
        print("| 接收信息 | 看到位移 | 接近 | 首推 | 与示范同向 |");
        print("|---|---:|---:|---:|---:|");
        string[] labels = ["无示范","只见同伴","只见物件","仅声音","完整"];
        foreach(var mode in Enum.GetValues<Exposure>())
        {
            int visits=0, tried=0, matches=0, observed=0;
            for(int i=0;i<96;i++)
            {
                int side=i%2==0 ? -1 : 1;
                int stop=i%4<2 ? -1 : 1;
                var bird = new Habitat((ulong)(43001+i),stop:stop);
                var dark=bird.Fork();
                dark.SetNight(true);
                foreach (var cue in side<0 ? left : right)
                {
                    bird.Advance(Frame);
                    bird.Observe(cue,mode);
                    dark.Advance(Frame);
                    dark.Observe(cue,mode);
                }
                var m=bird.S.Memory;
                Require(m.Attempts==0 && m.Gate.Attempts==0 && m.Openings==0 && m.Rewards==0 &&
                    m.Left.Probability==.5 && m.Right.Probability==.5 && m.Grip.Probability==.5,"将示范写成自身经验");
                Require(dark.S.Memory.Social.BoxBias==0 && dark.S.Memory.Social.Sightings==0,"暗期方向泄漏");
                double bias=m.Social.BoxBias;
                if (mode is Exposure.None or Exposure.Presence or Exposure.Sound)
                    Require(bias==0 && m.Social.Sightings==0,"遮挡泄漏");
                Require(m.Social.Sightings<=1,"重复示范");
                observed+=m.Social.Sightings;
                bird.Observe(default,mode);
                int first=0;
                for (int t=0;t<90*60;t++)
                {
                    if (t%2700==0) bird.Offer();
                    bird.Advance(Frame);
                    if (bird.S.Action==Act.Push){ first=bird.S.Direction;break; }
                }
                if (first!=0) tried++;
                if (first==side) matches++;
                if (m.Visits>0) visits++;
                csv.AppendLine($"{bird.S.Seed},{side},{stop},{mode},{m.Social.Sightings},{m.Visits>0},{first},{first==side},{bias:F6}");
            }
            print($"| {labels[(int)mode]} | {observed}/96 | {visits}/96 | {tried}/96 | {matches}/{tried} |");
        }
        print("");
        print("每档从同一起始个体出发，只替换示范期间公开的线索。声响为时间对齐的事件，观察视野采用位置、朝向时间、活动状态与遮挡条件的近似。观察未增加任何自有成功或食物收益。完整条件还会参考过往观察可靠性和信任程度。只见物件也会改变选择，结果不能单独证明动作模仿。[逐档记录](social.csv)");
        print("");
        return csv.ToString();
    }

    static string Transfer(Action<string> print)
    {
        var rows = new int[4,7];
        StringBuilder csv = new("seed,boxStop,gateStop,forget,boxStrokes,visits,firstDirection,attempts,openings,exits,retreats\n");
        for(int i=0;i<64;i++)
        {
            int side=i%2==0 ? -1 : 1;
            var bird = new Habitat((ulong)(59001+i),stop:side);
            for(int j=0;j<12;j++){ bird.Offer(); bird.Advance(30); }
            while(bird.S.Place==Site.Box || bird.S.Destination==Site.Box) bird.Advance(Frame);
            int[] choices=new int[4];
            for(int condition=0;condition<4;condition++)
            {
                bool clear=condition%2==1, reverse=condition>=2;
                var f=new Flock(bird.Fork(forget:clear));
                if (reverse) Require(f.ReverseGate(),"门闩反转被拒绝");
                var s=f.First.S;
                int first=0;
                for(int t=0;t<240*60;t++)
                {
                    if (t%1800==0) f.OfferGate();
                    f.Advance(Frame);
                    if (first==0 && s.Place==Site.Gate && s.Action==Act.Push) first=s.Direction;
                }
                choices[condition]=first;
                var g=s.Memory.Gate;
                rows[condition,0]+=g.Visits>0 ? 1:0;
                rows[condition,1]+=first!=0 ? 1:0;
                rows[condition,2]+=first==s.GateStop ? 1:0;
                rows[condition,3]+=g.Attempts;
                rows[condition,4]+=g.Openings;
                rows[condition,5]+=g.Exits;
                rows[condition,6]+=g.Retreats;
                csv.AppendLine($"{s.Seed},{side},{s.GateStop},{clear},{bird.S.Memory.Attempts},{g.Visits},{first},{g.Attempts},{g.Openings},{g.Exits},{g.Retreats}");
            }
            Require(choices[0]==choices[2] && choices[1]==choices[3],"第一次出手前得知门闩机关");
        }
        print("## 从盒盖到门闩");
        print("");
        print("| 旧经验与门闩 | 到门边 | 首推 | 首推方向有效 | 推门闩 | 滑开 | 飞出 | 退回 |");
        print("|---|---:|---:|---:|---:|---:|---:|---:|");
        string[] labels=["保留 · 同向","清空 · 同向","保留 · 反向","清空 · 反向"];
        for(int i=0;i<4;i++)
            print($"| {labels[i]} | {rows[i,0]}/64 | {rows[i,1]}/64 | {rows[i,2]}/{rows[i,1]} | {rows[i,3]} | {rows[i,4]} | {rows[i,5]} | {rows[i,6]} |");
        print("");
        print("首次出手前暗换门内限位，两组的逐档首推方向均保持一致。相似滑块的方向预测被设为弱先验，实际推门后逐步减弱。反方向可能产生负迁移。不同于盒盖，门闩不提供食物。两种装置的成功、失手和方向记录分别保存。[逐档记录](gate.csv)");
        return csv.ToString();
    }
}
