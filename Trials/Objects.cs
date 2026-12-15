using Qiyu.Core;

internal static partial class Wild
{
    private static void Seek(Flock f,Func<State,bool> done,int seconds=2400,bool cue=true)
    {
        var s=f.First.S;
        for(int t=0;t<seconds*10;t++)
        {
            if(done(s))return;
            if(cue && t%240==0)f.Offer();
            f.Advance(.1);
        }
        throw new InvalidOperationException($"event missing seed {s.Seed} t={s.Time} {s.Action} {s.Place}");
    }
    private static void Train(Flock f,int attempts)
    {
        Seek(f,s=>s.Memory.Attempts>=attempts);
        Seek(f,s=>!Flock.Reserved(s,Site.Box),240,false);
    }
    private static int Probe(Flock f)
    {
        Seek(f,s=>s.Action==Act.Push&&s.Place==Site.Box);
        return f.First.S.Direction;
    }
    private static void Objects()
    {
        int a=0,b=0,shared=0,different=0;
        for(int i=0;i<64;i++)
        {
            int sign=i%2==0?1:-1;
            var f=new Flock(new Habitat((ulong)(19101+i),true,sign));
            Train(f,12);
            Check(f.SetToy(1)&&f.Reverse(),"switch to B");
            Train(f,12);
            var again=f.Fork();
            var unknown=f.Fork();
            var hidden=f.Fork();
            Check(again.SetToy(0)&&unknown.SetToy(0)&&unknown.SetCover(Surface.Woven)&&hidden.SetToy(0)&&hidden.SetCover(Surface.Occluded),"surface controls");
            Check(hidden.First.S.Memory.Left.Probability==.5&&hidden.First.S.Memory.Right.Probability==.5,"unseen appearance");
            var swapped=again.Fork();Check(swapped.Reverse(),"hidden mechanism");
            int chosen=Probe(again);int other=Probe(f);
            Check(Probe(swapped)==chosen,"hidden stop leak");
            if(chosen==sign)a++; if(other==-sign)b++;
            if(Probe(unknown)==sign)shared++;
            if(chosen!=other)different++;
        }
        Console.WriteLine($"objects n=64 A restored={a} B retained={b} A wearing B={shared} changed={different}");
        Check(a>44&&b>44&&a>shared+26,"surface discrimination");
        var home=new Flock();home.Join();
        home.AutomaticLight();home.Advance(12*3600);
        Check(home.First.S.Night&&home.Second!.S.Night,"automatic dusk");
        home=Flock.Load(home.Save());
        home.Advance(10*3600);
        Check(home.First.S.Hunger<.96&&home.Second!.S.Thirst<.96,"overnight metabolism");
        home.Advance(2*3600);
        Check(!home.First.S.Night&&!home.Second!.S.Night&&home.Second.S.GrainBed.SequenceEqual(home.First.S.GrainBed),"dawn/shared food");
        Console.WriteLine("24h automatic lights and shared dish passed");
    }
}
