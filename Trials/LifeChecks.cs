using System.Text;
using Qiyu.Core;

internal static class LifeChecks
{
    static void Require(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }
    static string Name(Species species) => species==Species.PeachFaced ? "桃脸牡丹" : "玄凤";

    public static void Run(string? dir)
    {
        StringBuilder report = new();
        StringBuilder csv = new("species,seed,learning,rewardWindows,visits,attempts,slips,rewards,climbs\n");
        StringBuilder songs = new("species,seed,motif,exposures,strength,practiceTraining,practiceSilent,peerExposure,peerPractice\n");
        void Print(string line) { Console.WriteLine(line); report.AppendLine(line); }
        Print("# 物种、成长、布置和可选声音学习");
        Print("");
        Print("试验均在无渲染的逻辑核心中完成。[运行与分组方案](物种与成长试验方案.md)");
        Print("");
        Print("## 两个物种的单鸟练习");
        Print("");
        Print("| 物种 | 启用取食窗 | 冻结取食窗 | 启用时推盒 | 启用时滑脱 | 启用时完成攀爬 |");
        Print("|---|---:|---:|---:|---:|---:|");
        foreach(var species in Enum.GetValues<Species>()) Learn(species,csv,Print);
        Print("");
        Print("每个条件 32 档，各 16 窗，每窗展示一次滑盒。两种鸟使用相同预测更新式与方向选择规则。移动方式和部分动作时长不同，成绩不代表认知等级。[逐档结果](species.csv)");
        Print("");
        Print("## 独立进食幼鸟到成年");
        Print("");
        foreach(var species in Enum.GetValues<Species>()) Maturation(species,Print);
        Print("");
        Print("成熟度随实际模拟步数前进。个体经历、同伴熟悉程度和声型记忆另行更新。12 个模拟小时属于体验用缩时，未拟合实鸟年龄，也未测试依赖亲鸟的雏鸟。");
        Print("");
        Layouts(Print);
        Print("");
        Print("## 内置口哨声型");
        Print("");
        Print("| 物种 | 训练期尝试档 | 停止示范后尝试档 | 期间尝试总次数 | 禁用时尝试 | 新同伴听过 | 新同伴尝试 |");
        Print("|---|---:|---:|---:|---:|---:|---:|");
        foreach(var species in Enum.GetValues<Species>()) Vocal(species,songs,Print);
        Print("");
        Print("每个物种 32 档。停止示范后观察 5 分钟，随后加入同伴再观察 8 分钟。禁用时仍允许自然叫声。三种声型是预设的输入类别，个体更新暴露强度、练习协调和发声选择。此基准只测试预设口哨。新旋律辨识、同伴输入与试唱纠错另见 --field 测试。[逐档声型记录](voices.csv)");
        if (dir==null) return;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"物种与成长验收.md"),report.ToString(),new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir,"species.csv"),csv.ToString(),new UTF8Encoding(true));
        File.WriteAllText(Path.Combine(dir,"voices.csv"),songs.ToString(),new UTF8Encoding(true));
    }

    static void Learn(Species species,StringBuilder csv,Action<string> print)
    {
        int wins=0,frozen=0,attempts=0,slips=0,climbs=0;
        for(int i=0;i<32;i++)
        {
            var origin=new Flock(species,seed:(ulong)(71501+i));
            if (origin.First.S.Stop!=(i%2==0 ? -1 : 1)) Require(origin.Reverse(),"盒子换向");
            foreach(bool learning in new[]{true,false})
            {
                var sim=origin.Fork(learning);
                var s=sim.First.S;
                var m=s.Memory;
                int count=0;
                for(int j=0;j<16;j++)
                {
                    int before=m.Rewards;
                    sim.Offer();
                    for(int k=0;k<30;k++)
                    {
                        sim.Advance(1);
                        if (s.Climbing)
                        {
                            Require(species==Species.PeachFaced && s.Action==Act.Fly &&
                                s.Place is Site.PerchA or Site.PerchB &&
                                s.Destination is Site.PerchA or Site.PerchB &&
                                s.Duration is >=2.5 and <=3.4,"攀爬路段或时长异常");
                            Require(Flock.Load(sim.Save()).Save()==sim.Save(),"攀行读档不一致");
                        }
                    }
                    if (m.Rewards>before) count++;
                }
                if (learning)
                {
                    wins+=count;
                    attempts+=m.Attempts;
                    slips+=m.Slips;
                    climbs+=m.Climbs;
                }
                else
                {
                    frozen+=count;
                    Require(m.Left.Probability==.5 && m.Right.Probability==.5,"冻结方向漂移");
                }
                csv.AppendLine($"{species},{s.Seed},{learning},{count},{m.Visits},{m.Attempts},{m.Slips},{m.Rewards},{m.Climbs}");
            }
        }
        Require(wins>frozen && (species==Species.PeachFaced ? climbs>0 : climbs==0),"物种条件异常");
        print($"| {Name(species)} | {wins}/512 | {frozen}/512 | {attempts} | {slips} | {climbs} |");
    }

    static void Maturation(Species species,Action<string> print)
    {
        var f=new Flock(species,LifeStage.Juvenile,seed:95173);
        Require(f.First.S.Maturity==0 && f.First.S.Memory.Attempts==0,"新生状态异常");
        int meals=0,water=0,cross=0;
        for(int j=0;j<12*3600;j++)
        {
            f.Advance(1);
            var state=f.First.S;
            foreach(var e in state.Events.AsEnumerable().Reverse().TakeWhile(e=>e.Time>j))
            {
                if(e.Kind=="eat") meals++;
                if(e.Kind=="drink") water++;
            }
            if (j==6*3600-1)
            {
                Require(state.Stage==LifeStage.Juvenile && state.Maturity==.5,"成长速率错误");
                cross=state.Memory.Attempts;
                f=Flock.Load(f.Save());
                Require(f.First.S.Memory.Attempts==cross && f.First.S.Maturity==.5,"成长读档中断");
            }
        }
        var s=f.First.S;
        Require(s.Stage==LifeStage.Adult && s.Maturity==1 && meals>0 && water>0 &&
            s.Memory.Attempts>=cross && cross>0 && s.Memory.FirstOpening!=null,
            "自然成长经历缺失");
        print($"- {Name(species)}在 6 小时存档时成熟度为 0.50，尝试推盒 {cross} 次。12 小时后进入成年，累计推盒 {s.Memory.Attempts} 次，食盘啄食 {meals} 次，饮水 {water} 次。首次开盒的长期记录仍在。");
    }

    static void Layouts(Action<string> print)
    {
        var f=new Flock(Species.PeachFaced,seed:84141);
        Require(f.Join(55211,LifeStage.Juvenile) && f.Second!.S.Species==f.First.S.Species,"同种入住");
        for(int layout=1;layout<=3;layout++)
        {
            bool changed=false;
            for(int t=0;t<900 && !changed;t++)
            {
                f.Advance(1);
                var s=f.First.S;
                var b=f.Second!.S;
                double left=s.Memory.Left.Probability;
                Site oldFood=s.Food;
                if (!f.Rehouse(layout%3))
                {
                    Require(s.Food==oldFood && b.Food==oldFood,"拒绝换场后食盘移位");
                    continue;
                }
                changed=true;
                Require(!s.Memory.FoodKnown && !b.Memory.FoodKnown && oldFood!=s.Food && b.Food==s.Food &&
                    left==s.Memory.Left.Probability,"布局清空了动作证据或暴露食盘位置");
                Require(f.SetToy(layout%3),"新玩具被拒");
                string save=f.Save();
                f=Flock.Load(save);
                Require(f.Layout==layout%3 && f.Toy==layout%3 && f.Save()==save,"布置未保存");
                f.Advance(900);
                Require(f.First.S.Memory.FoodKnown && f.Second!.S.Memory.FoodKnown &&
                    f.First.S.Memory.KnownFood==f.First.S.Food && f.Second.S.Memory.KnownFood==f.Second.S.Food,
                    "新食盘未发现");
            }
            Require(changed,"无法换场");
        }
        int busy=0;
        for(int t=0;t<3600 && busy<10;t++)
        {
            if(t%120==0)f.Offer();
            f.Advance(.25);
            if (f.First.S.Action!=Act.Push || f.First.S.Place!=Site.Box) continue;
            Require(!f.Rehouse(1) && !f.SetToy(1),"推动时换场或换玩具");
            busy++;
        }
        Require(busy>0,"未检验占用");
        print($"三套布置和三种滑盒外观依次切换后存取一致。两只桃脸牡丹在重布置时均失去食盘位置确认，随后分别重新发现。推盒中的 {busy} 个取样点均拒绝换场和替换玩具。");
    }

    static void Vocal(Species species,StringBuilder csv,Action<string> print)
    {
        int trained=0,free=0,freeAttempts=0,heard=0,copied=0;
        for(int i=0;i<32;i++)
        {
            int motif=i%3;
            var f=new Flock(species,seed:(ulong)(63201+i)){SongLearning=true};
            var off=f.Fork();
            off.SongLearning=false;
            var still=f.Fork(learning:false);
            for(int j=0;j<12;j++)
            {
                foreach(var sim in new[]{f,off,still})
                {
                    sim.Whistle(motif);
                    sim.Advance(24);
                }
            }
            Require(off.First.S.Memory.Voice.Exposures.Sum()==0 && off.First.S.Memory.Voice.Practice.Sum()==0 &&
                still.First.S.Memory.Voice.Strength.Sum()==0,"声音关闭或冻结失效");
            f=Flock.Load(f.Save());
            var voice=f.First.S.Memory.Voice;
            int during=voice.Practice[motif];
            if (during>0) trained++;
            f.Advance(300);
            int silent=voice.Practice[motif]-during;
            double initialStrength=voice.Strength[motif];
            if (silent>0) free++;
            freeAttempts+=silent;
            Require(voice.Practice.Sum()==voice.Practice[motif],"出现未接触声型");
            int exposures=voice.Exposures[motif];
            Require(f.Join((ulong)(65901+i)) && f.Second!.S.Memory.Voice.Exposures.Sum()==0,"同伴入场已拥有记忆");
            f.Advance(480);
            var peer=f.Second!.S.Memory.Voice;
            Require(peer.Exposures.Sum()==peer.FromPeer[motif] && peer.Practice.Sum()==peer.Practice[motif],"未暴露声型被使用");
            if (peer.FromPeer[motif]>0) heard++;
            if (peer.Practice[motif]>0) copied++;
            csv.AppendLine($"{species},{f.First.S.Seed},{motif},{exposures},{initialStrength:F6},{during},{silent},{peer.FromPeer[motif]},{peer.Practice[motif]}");
        }
        Require(free>0 && heard>0,"缺少自发尝试或声音暴露");
        print($"| {Name(species)} | {trained}/32 | {free}/32 | {freeAttempts} | 0 | {heard}/32 | {copied}/32 |");
    }
}
