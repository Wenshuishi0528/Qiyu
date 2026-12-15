using System.Text;
using Qiyu.Core;
internal static partial class Wild
{
    private static void Combination(string? folder)
    {
        int warm=0,cold=0,reversed=0,zero=0,held=0,newOrder=0,retained=0;
        StringBuilder csv=new("seed,box,gate,boltFirst,transfer4,ablation4,rewardsBeforeSwap,rewardsAfterSwap,oldAttempt\n");
        for(int i=0;i<64;i++)
        {
            int a=i%2==0?1:-1,b=i%4<2?1:-1;
            bool start=i%8<4;ulong seed=(ulong)(73501+i);
            var f=new Flock(new Habitat(seed,true,a));var s=f.First.S;
            s.Species=i%16<8?Species.Cockatiel:Species.PeachFaced;
            if(s.GateStop!=b)Check(f.ReverseGate(),"prepare gate");
            Train(f,12);
            for(int j=0;j<36000 && s.Memory.Gate.Attempts<10;j++)
            {
                if(j%240==0)f.OfferGate();
                f.Advance(.1);
            }
            Check(s.Memory.Gate.Attempts>=10,"insufficient latch practice");
            Seek(f,t=>t.Place is Site.PerchA or Site.PerchB && t.Action!=Act.Fly,420,false);
            Check(f.ConfigurePuzzle(true,start),"new problem");
            var p=s.Memory.Problem;
            Check(p.Attempts==0&&p.Solved==0&&p.Actions.All(x=>x.Probability==.5),"prior apparatus information");
            var untouched=s.Memory.Attempts;
            var clone=f.Fork();var flip=f.Fork();
            Check(flip.ConfigurePuzzle(true,!start)&&flip.Reverse()&&flip.ReverseGate(),"hidden control");
            int d=Probe(clone);int other=Probe(flip);
            Check(d==other&&clone.First.S.Control==flip.First.S.Control&&clone.First.S.Ticks==flip.First.S.Ticks,$"order leak {seed} stroke {d}/{other} ticks {clone.First.S.Ticks}/{flip.First.S.Ticks} gate {clone.First.S.Memory.Gate.Attempts}/{flip.First.S.Memory.Gate.Attempts}");
            var ablate=f.Fork();ablate.First.S.Memory.Problem.Transfer=false;
            var freeze=f.Fork(false);
            static void RunTo(Flock scenario,int contacts)
                =>Seek(scenario,t=>t.Memory.Problem.Attempts>=contacts,4200);
            Seek(f,t=>t.WorkingPuzzle&&t.BillContact&&t.Progress>.47,900);
            Check(!f.ConfigurePuzzle(false,false)&&!f.Reverse(),"no mid-contact change");
            Check(Math.Abs(.176*s.ActiveSlide-s.BillX)<1e-7,"slider contact");
            var branch=f.Fork();var split=f.Fork();branch.Advance(15);
            for(int k=0;k<900;k++)split.Advance(1d/60);
            Check(branch.Save()==split.Save(),"contact interrupted");
            held++;
            RunTo(f,4);RunTo(ablate,4);RunTo(freeze,16);
            Check(freeze.First.S.Memory.Problem.Actions.All(x=>x.Probability==.5)&&freeze.First.S.Memory.Problem.Return.All(x=>x==0),"frozen puzzle");
            bool t1=p.Solved>0,t2=ablate.First.S.Memory.Problem.Solved>0;
            if(t1)warm++;if(t2)cold++;
            RunTo(f,22);
            Seek(f,t=>!Flock.Reserved(t,Site.Box),420,false);
            int first=p.Rewards;
            if(first==0)zero++;
            Check(f.ConfigurePuzzle(true,!start),"swap");
            int count=p.Attempts;
            RunTo(f,count+26);
            Seek(f,t=>!Flock.Reserved(t,Site.Box),420,false);
            int after=p.Rewards-first;
            if(after>0)reversed++;
            if(after>=2)newOrder++;
            Check(s.Memory.Attempts==untouched,"contaminated simple history");
            Check(f.ConfigurePuzzle(false,false),"return to old problem");
            int old=Probe(f);
            if(old==a)retained++;
            csv.AppendLine($"{seed},{a},{b},{start},{t1},{t2},{first},{after},{old}");
        }
        Console.WriteLine($"double n=64 opened in 4 contacts prior={warm} without transfer={cold} zero reward initial={zero}, order reversal={reversed} repeated={newOrder}, old correct={retained}, replay={held}");
        if(folder!=null)File.WriteAllText(Path.Combine(folder,"combination.csv"),csv.ToString());
        Check(warm>cold && reversed>45 && retained>43,"transfer / reversal / preservation");
    }
}
