using System.Globalization;
using System.Text;
using Qiyu.Core;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Console.OutputEncoding = new UTF8Encoding(false);

if(args.FirstOrDefault()=="--migrate"){Wild.Migrate(args[1]);return;}
if(args.FirstOrDefault()=="--field"){FieldChecks.Run(args[1]);return;}
if(args.FirstOrDefault()=="--home"){Home.Run();return;}
if(args.FirstOrDefault()=="--wild"){Wild.Run(args.ElementAtOrDefault(1));return;}

if (args.Length > 0 && args[0] == "--pair")
{
    PairChecks.Run(args.Length > 1 ? args[1] : null);
    return;
}

if (args.Length > 0 && args[0] == "--life")
{
    LifeChecks.Run(args.Length > 1 ? args[1] : null);
    return;
}

// An observation aid for aligning contact checks in the desktop renderer with the same seeded core.
if (args.Length > 0 && args[0] == "--timeline")
{
    var bird = new Habitat(args.Length > 1 ? ulong.Parse(args[1]) : 37);
    State state = bird.S;
    int seconds = args.Length > 2 ? int.Parse(args[2]) : 180;
    Console.WriteLine("tick,seconds,place,destination,act,duration,stroke,event,text");
    long serial = 0;
    for (int i = 0; i < seconds*60; ++i)
    {
        if (state.Progress == 0 || state.Serial > serial)
        {
            var e = state.Events.LastOrDefault(o=>o.Serial > serial);
            Console.WriteLine($"{state.Ticks},{state.Time:F3},{state.Place},{state.Destination},{state.Action},{state.Duration:F3},{state.Direction},{e?.Kind},{e?.Text}");
            serial = state.Serial;
        }
        bird.Advance(1.0/60);
    }
    return;
}

const int windows = 16, seeds = 64, firstSeed = 16001;
var csv = new StringBuilder("seed,initialStop,learning,phase,winMask,visits,strokes,slips,openings,rewards,firstEffective,first3CorrectRate,last8CorrectRate,brierSum,nEffective,lastSuccessError\n");
var holdoutCsv = new StringBuilder("seed,initialStop,onlineMask,frozenMask,passiveFirstVisitSec,passiveFirstGripSec,passiveVisits,passiveAttempts,passiveRewards\n");
var paired = new List<double>();
var reversals = new List<double>();
var records = new List<Run>();
int contactPairs = 0, restored = 0;

for (int i = 0; i < seeds; ++i)
{
    ulong seed = (ulong)(firstSeed + i);
    int stop = i % 2 == 0 ? -1 : 1;
    var source = new Habitat(seed, stop: stop);
    var online = source.Fork();
    var frozen = source.Fork(learning: false);
    CheckMirror(source, new Habitat(seed, stop: -stop));
    int n = records.Count;
    foreach (var sim in new[] { online, frozen })
    {
        Run before = Block(sim);
        double boundary = sim.S.Time;
        while (!sim.Reverse())
        {
            sim.Advance(1.0/60);
            Check(sim.S.Time - boundary < 10, "换挡等待过长");
        }
        Run after = Block(sim);
        records.Add(before);
        records.Add(after);
        foreach (Run r in new[] {before, after})
            csv.AppendLine($"{seed},{stop},{sim.S.Learning},{(r == before ? 1 : 2)},{r.Mask},{r.Visits},{r.Attempts},{r.Slips},{r.Openings},{r.Rewards},{r.First},{r.Early:F5},{r.Late:F5},{r.Error:F6},{r.Valid},{r.RecentError:F6}");
    }
    paired.Add(records[n].Rate - records[n + 2].Rate);
    reversals.Add(records[n + 1].Rate - records[n + 3].Rate);
    Check(source.S.Memory.Attempts == 0 && source.S.Time == 0, "测试污染原档");
    var copy = online.Fork(learning: true, forget: true);
    Check(copy.S.Memory.Left.Probability == .5 && copy.S.Memory.Right.Probability == .5 &&
          copy.S.Memory.Grip.Probability == .5 && copy.S.Memory.Yield.Probability == .5,
          "清空副本仍保留方向预测");
}

var report = new StringBuilder();
void Write(string line = "") { Console.WriteLine(line); report.AppendLine(line); }
Write("# 栖羽 v0.13 · 滑盖学习复测");
Write();
Write("按 [预先写下的方案](Protocol.md) 在同一 .NET 核心中加速运行。每组 64 个初始档，左右各 32，窗口 30 秒，每窗展示一次。一个窗口内吃到多颗只计一次。每只鸟分母均为 16 窗，未接近和滑脱均保留。每种条件共有 1024 个窗口。");
Write();
Write("| 条件 | 有取食的窗口 | 未到盒档数 | 未接触档数 | 到访 | 尝试 | 滑脱 | 滑开 | 吃到 | 首次握稳时方向有效 | 前 3 次 | 末 8 次 |");
Write("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
var labels = new[]{"学习","学习 · 反转","冻结","冻结 · 反转"};
for (int k = 0; k < 4; k++)
{
    var runs = Group(k);
    Write($"| {labels[k]} | {runs.Sum(r=>r.Wins)} ({Pct(runs.Average(r=>r.Rate))}) | {runs.Count(r=>r.Visits==0)} | {runs.Count(r=>r.Attempts==0)} | {runs.Sum(r=>r.Visits)} | {runs.Sum(r=>r.Attempts)} | {runs.Sum(r=>r.Slips)} | {runs.Sum(r=>r.Openings)} | {runs.Sum(r=>r.Rewards)} | {runs.Count(r=>r.First==1)}/{runs.Count(r=>r.First!=0)} | {Pct(runs.Where(r=>r.Valid>0).Average(r=>r.Early))} | {Pct(runs.Where(r=>r.Valid>0).Average(r=>r.Late))} |");
}
Write();
Write("首个有效方向按每段第一次握稳的动作判定。末两栏为握稳条件下方向有效的个体平均比例，样本不足时取所有可用动作。换挡须待手头操作结束，间隔不计入两侧观察窗。");
Write();
double lower = ReportEffect("主指标", paired);
ReportEffect("反转后", reversals);
Write();
var acquired = Group(0);
Write($"学习组首段握稳的 {acquired.Sum(r=>r.Valid)} 次操作按接触前预测与实际位移计算 Brier 分数。在线预测 {acquired.Sum(r=>r.Error)/acquired.Sum(r=>r.Valid):F4}，同一批接触上的冻结预测 0.2500。分数越低误差越小。滑脱不更新方向。");
var reversed = Group(1);
Write();
Write($"补充比较相同接触上的近期成功记忆基线。该基线首段误差 {acquired.Sum(r=>r.RecentError)/acquired.Sum(r=>r.Valid):F4}，反转后 {reversed.Sum(r=>r.RecentError)/reversed.Sum(r=>r.Valid):F4}。在线预测在反转后为 {reversed.Sum(r=>r.Error)/reversed.Sum(r=>r.Valid):F4}。这些离线误差不能单独证明哪种策略取食更多。");
Write();
Write($"镜像档逐帧比较首次握稳施力前的动作、位置、朝向选择和状态，共 {contactPairs}/{seeds} 对达到接触并一致。每个初始档在推盖中途存取并带输入重演 130 秒，共 {restored}/{seeds} 对末态 JSON 完全相同。冻结组预测保持初值，复制及清空测试通过。");
Write();
double replication = Holdout();
Natural();
Inputs();
Stress();
Write();
Write("本次检验覆盖逻辑核心、单轴接触和档案连续性。随机数重放限定本 .NET 版本。这些记录不能证明真实玄凤的策略、三维喙尖与脚趾接触的精度、其他盒型的迁移能力或图形程序连续八小时的负载。");
Write();
Write("在 Qiyu 目录下运行 `dotnet run --project Trials -c Release -- Trials` 可重建本页和 [逐档结果](results.csv)。winMask 从左到右为各窗是否取得食物。firstEffective 为 1 表示首次握稳即滑开，−1 表示未动，0 表示无有效接触。");
if (args.Length > 0)
{
    Directory.CreateDirectory(args[0]);
    File.WriteAllText(Path.Combine(args[0],"results.csv"), csv.ToString(), new UTF8Encoding(true));
    File.WriteAllText(Path.Combine(args[0],"holdout.csv"), holdoutCsv.ToString(), new UTF8Encoding(true));
    File.WriteAllText(Path.Combine(args[0],"验收记录.md"), report.ToString(), new UTF8Encoding(false));
}
Check(lower > 0 && replication > 0, "主指标区间下界未达标");

Run[] Group(int k) => records.Where((_,idx) => idx % 4 == k).ToArray();
string Pct(double v) => $"{100*v:F1}%";

double ReportEffect(string name, List<double> values)
{
    var rng = new Random(2457);
    var samples = new double[10000];
    for (int i=0; i<samples.Length; ++i)
    {
        double total = 0;
        for (int j=0; j<values.Count; j++) total += values[rng.Next(values.Count)];
        samples[i] = total / values.Count;
    }
    Array.Sort(samples);
    Write($"- {name}的取食窗口比例配对差为 {values.Average()*100:F1} 个百分点。按初始档配对重抽 10,000 次，95% 分位数区间为 [{samples[250]*100:F1}, {samples[9749]*100:F1}]。改善 {values.Count(x=>x>0)} 档，持平 {values.Count(x=>x==0)} 档，下降 {values.Count(x=>x<0)} 档。");
    return samples[250];
}

Run Block(Habitat sim)
{
    State s = sim.S;
    var m = s.Memory;
    var r = new Run();
    int lastSuccess = (m.LatestReversal ?? m.FirstOpening)?.Direction ?? 0;
    int attempts = m.Attempts, visits = m.Visits, slips = m.Slips, openings = m.Openings, rewards = m.Rewards;
    long serial = s.Serial;
    for (int window=0; window<windows; window++)
    {
        int before = m.Rewards;
        sim.Offer();
        for (int t=0; t<30*60; t++)
        {
            double prior = s.Lid;
            sim.Advance(1.0/60);
            Geometry(s, prior);
            if (s.Serial == serial) continue;
            foreach (var e in s.Events.Where(e=>e.Serial>serial))
            {
                if (e.Kind is not ("blocked" or "open")) continue;
                int y = e.Kind == "open" ? 1 : 0;
                r.Directions.Add(y);
                r.Error += (e.Before-y)*(e.Before-y);
                double prediction = lastSuccess == 0 ? .5 : lastSuccess == e.Direction ? .8 : .2;
                r.RecentError += (prediction-y)*(prediction-y);
                if (y==1) lastSuccess = e.Direction;
                Check(e.Direction == (y==1 ? s.Stop : -s.Stop), "限位与喙动作不符");
                if (!s.Learning) Check(e.Before == .5 && e.After == .5, "冻结条件发生学习");
            }
            serial = s.Serial;
        }
        r.Mask += m.Rewards > before ? "1" : "0";
    }
    r.Visits = m.Visits-visits;
    r.Attempts = m.Attempts-attempts;
    r.Slips = m.Slips-slips;
    r.Openings = m.Openings-openings;
    r.Rewards = m.Rewards-rewards;
    Check(r.Valid == r.Attempts-r.Slips && r.Openings == r.Directions.Sum(), "接触记录缺失");
    return r;
}

void CheckMirror(Habitat source, Habitat mirror)
{
    var sim = source.Fork();
    var a = sim.S;
    var b = mirror.S;
    for (int t=0; t<480*60; t++)
    {
        if (t%1800 == 0) { sim.Offer(); mirror.Offer(); }
        sim.Advance(1.0/60);
        mirror.Advance(1.0/60);
        Check(a.Action == b.Action && a.Direction == b.Direction && a.Destination == b.Destination &&
              a.Place == b.Place && a.Progress == b.Progress && a.Lid == b.Lid && a.Serial == b.Serial &&
              a.BillContact == b.BillContact && a.BillX == b.BillX &&
              a.Choice.Value == b.Choice.Value && a.Stroke.Value == b.Stroke.Value,
              "首次接触前隐藏方向泄漏");
        if (!a.BillContact) continue;
        contactPairs++;
        string json = sim.Save();
        var reload = Habitat.Load(json);
        Check(json == reload.Save(), "存档往返不一致");
        foreach(var clone in new[]{sim, reload})
        {
            Check(!clone.Reverse(), "操作时可以换挡");
            clone.Advance(3.125);
            clone.Tap();
            clone.MoveFood();
            clone.Whistle();
            clone.Advance(22.875);
            clone.Offer();
            clone.Advance(104);
        }
        Check(sim.Save() == reload.Save(), "重演不一致");
        restored++;
        return;
    }
    throw new InvalidOperationException("镜像检查未接触");
}

void Geometry(State s, double prior)
{
    Check(Math.Abs(s.StepX) <= .56 && s.Reach is >=0 and <=1 && Math.Abs(s.Lid)<=1, "活动越界");
    if (Math.Abs(s.Lid) > Math.Abs(prior))
        Check(s.BillContact && s.Place==Site.Box && s.Action==Act.Push && s.Reach == 1 &&
              s.BillX==Habitat.Travel*s.Lid, "未接触却推动盒盖");
    if (Math.Abs(s.Lid) < Math.Abs(prior))
        Check(s.Action is Act.Reward or Act.Look && s.Reach==0, "闭盖干涉");
    if (s.Action == Act.Peck) Check(s.Place == s.Food, "在空位吃到食物");
    if (s.Action == Act.Step) Check(s.Place is Site.PerchA or Site.PerchB, "在地面侧移");
    Check(s.Memory.Openings >= s.Memory.Rewards && s.Events.Count <=96 && s.RecentStrokes.Count<=32, "记录异常");
}

double Holdout()
{
    Write("## 未参与先导的初始档");
    Write();
    List<double> differences = [];
    int wins = 0, baseline = 0;
    List<int> visits = [], grips = [];
    for (int i=0; i<seeds; i++)
    {
        ulong seed = (ulong)(29001+i);
        int stop = i%2==0 ? 1 : -1;
        var bird = new Habitat(seed, stop:stop);
        Run online = Block(bird.Fork());
        Run frozen = Block(bird.Fork(learning:false));
        differences.Add(online.Rate - frozen.Rate);
        wins += online.Wins;
        baseline += frozen.Wins;
        int visit = 0, grip = 0;
        var m = bird.S.Memory;
        for (int t=1; t<=600; t++)
        {
            bird.Advance(1);
            if (m.Visits>0 && visit==0) visit = t;
            if (m.Grip.Success>0 && grip==0) grip = t;
        }
        visits.Add(visit);
        grips.Add(grip);
        holdoutCsv.AppendLine($"{seed},{stop},{online.Mask},{frozen.Mask},{visit},{grip},{m.Visits},{m.Attempts},{m.Rewards}");
    }
    Write($"另用 [64 个初始档](holdout.csv) 在相同程序和盒型上复核，每侧 {seeds*windows} 窗。学习组 {wins} 窗取食，冻结组 {baseline} 窗取食。");
    Write();
    double lower = ReportEffect("补充复核", differences);
    Write();
    Write("用同样的初始档从头运行，不吹口哨、不展示盒子。以整秒记录首次到访与握稳施力完成的时刻，表中是截至该时点已出现相应行为的个体数。CSV 中首次时刻为 0 表示全程未发生。");
    Write();
    Write("| 日间无输入 | 主动到访 | 完成握稳操作 |");
    Write("|---|---:|---:|");
    foreach (int t in new[]{60,300,600})
        Write($"| {t/60} 分钟 | {visits.Count(v=>v>0 && v<=t)}/{seeds} | {grips.Count(v=>v>0 && v<=t)}/{seeds} |");
    Write();
    return lower;
}

void Natural()
{
    Write("## 无输入的日间运行");
    Write();
    var sim = new Habitat();
    var s = sim.S;
    long[] counts = new long[Enum.GetValues<Act>().Length];
    int meals = 0, drinks = 0, calls = 0, flights = 0;
    double first = 0, maxHunger = 0, maxThirst = 0;
    for(int t=0;t<8*3600*60;t++)
    {
        double prior = s.Lid;
        sim.Advance(1.0/60);
        Geometry(s, prior);
        counts[(int)s.Action]++;
        if (s.Memory.Visits==1 && first==0) first = s.Time;
        if (s.Progress == 0)
        {
            if (s.Action==Act.Peck) meals++;
            if (s.Action==Act.Drink) drinks++;
            if (s.Action==Act.Call) calls++;
            if (s.Action==Act.Fly) flights++;
        }
        maxHunger = Math.Max(maxHunger, s.Hunger);
        maxThirst = Math.Max(maxThirst, s.Thirst);
    }
    Write($"默认种子 37，在无绘制条件加速运行 8 个模拟小时。首次来到盒边用时 {first:F1} 秒，共到访 {s.Memory.Visits} 次，推盖 {s.Memory.Attempts} 次，从盒中取食 {s.Memory.Rewards} 次。食盘啄食动作 {meals} 次，饮水动作 {drinks} 次，短鸣 {calls} 次，换位 {flights} 次。饥饿和口渴峰值为 {maxHunger:F2} 和 {maxThirst:F2}。末态 JSON {Encoding.UTF8.GetByteCount(sim.Save())} 字节。");
    Write();
    Write("| 静立 | 张望 | 理羽 | 休息 | 侧步 | 换位 | 食盘 | 饮水 | 近看 | 推盒 | 取食 | 短鸣 |");
    Write("|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
    Write("| "+string.Join(" | ", counts.Select(c=>Pct((double)c/counts.Sum())))+" |");
    Check(counts.All(c=>c>0), "缺少自然活动");
    Check(first > 0 && first < 600 && maxHunger < .99 && maxThirst < .99, "自然活动异常");
}

void Inputs()
{
    var bird = new Habitat(313);
    bird.SetNight(true);
    bird.Advance(120);
    while (bird.S.Action != Act.Rest && bird.S.Time<300) bird.Advance(1);
    Check(bird.S.Action==Act.Rest, "暗期未休息");
    var lastKnown = bird.S.Memory.KnownFood;
    Check(bird.MoveFood() && bird.S.Memory.KnownFood == lastKnown, "暗期搬盘造成空间记忆泄漏");
    bird.SetNight(false);
    bird.Advance(1200);
    Check(bird.S.Memory.KnownFood == bird.S.Food, "没有重新发现食盘");
    for (int i = 0; i < 12; i++) bird.Whistle();
    Check(bird.S.Memory.Habituation > .98, "声音习惯化失败");
    bird.Advance(300);
    Check(bird.S.Memory.Habituation < .2, "声音敏感性未恢复");
    Write();
    Write("另测暗期休息、未目睹搬盘时保留旧位置、白天重新发现、连续口哨的习惯化与静置后的恢复。上述状态检查通过。");
}

void Stress()
{
    var original = new Habitat(214);
    var batched = original.Fork();
    var rng = new Random(836);
    int loads = 0;
    for (int sec = 0; sec < 1800; sec++)
    {
        int input = rng.Next(16);
        foreach (var bird in new[]{original,batched})
        {
            switch (input)
            {
                case 0: bird.Whistle(); break;
                case 1: bird.Tap(); break;
                case 2: bird.Reverse(); break;
                case 3: bird.MoveFood(); break;
                case 4: bird.SetNight(sec % 100 < 17); break;
                case 5:
                case 6: bird.Offer(); break;
            }
        }
        int fps = sec%2==0 ? 120 : 30;
        for (int j=0;j<fps;j++) original.Advance(1.0/fps);
        batched.Advance(1);
        if (sec % 7 != 0) continue;
        batched = Habitat.Load(batched.Save());
        Check(original.Save() == batched.Save(), "渲染频率或读档影响因果轨迹");
        loads++;
    }
    Check(original.Save() == batched.Save(), "重放末态异常");
    foreach (var sample in original.S.RecentStrokes.Where(s=>!s.Held))
        Check(sample.LeftBefore == sample.LeftAfter && sample.RightBefore == sample.RightAfter &&
              sample.LidX == 0, "滑脱污染方向估计");
    Check(original.S.Memory.FirstOpening is not null && original.S.Memory.FirstOpening.Serial < original.S.Events.First().Serial,
        "长期记录未保留首次滑开");
    bool rejected = false;
    try { _ = Habitat.Load(original.Save().Replace("\"Version\":1,", "")); }
    catch (System.Text.Json.JsonException) { rejected = true; }
    Check(rejected, "无版本的异常存档未被拒绝");
    Write();
    Write($"混合干预 30 模拟分钟，逐秒切换 30 与 120 帧的输入步长，对照按整秒批量推进且每 7 秒读档一次的副本。{loads} 次检查以及最终 JSON 均一致。另验证过期事件移除后首次开盒留存、无版本档案被拒绝。");
}

static void Check(bool condition, string error)
{
    if (!condition) throw new Exception(error);
}

sealed class Run
{
    public string Mask = "";
    public int Visits, Attempts, Slips, Openings, Rewards;
    public double Error, RecentError;
    public List<int> Directions = [];
    public int Valid => Directions.Count;
    public int Wins => Mask.Count(x => x=='1');
    public double Rate => (double)Wins/Mask.Length;
    public int First => Valid==0 ? 0 : 2*Directions[0]-1;
    public double Early => Valid==0 ? 0 : Directions.Take(3).Average();
    public double Late => Valid==0 ? 0 : Directions.TakeLast(8).Average();
}
