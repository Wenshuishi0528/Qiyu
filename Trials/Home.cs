using Qiyu.Core;

internal static class Home
{
    static void Check(bool value,string name)
    {
        if(!value)throw new Exception(name);
        Console.WriteLine("PASS "+name);
    }
    static void Places(Species kind)
    {
        var start=new Flock(kind,seed:9018);
        start.Rehouse(4);
        var bird=start.First;
        bird.Relocate(Site.Sill);
        bird.S.LastLanding=bird.S.Ticks;
        bird.Begin(new(Act.Idle,Site.Sill));
        bird.S.Length=7000;
        start.Advance(88);
        var disturbed=start.Fork(); var frozen=start.Fork(false);
        disturbed.Tap();frozen.Tap();
        foreach(var group in new[]{start,disturbed,frozen})
        {
            group.Advance(.2);
            group.First.Begin(new(Act.Fly,Site.Tree));
        }
        var calm=bird.S.Memory;var alert=disturbed.First.S.Memory;
        Console.WriteLine($"Window after identical 88s, calm {calm.Comfort[0]:F3}, disturbed {alert.Comfort[0]:F3}, frozen {frozen.First.S.Memory.Comfort[0]:F3}");
        Check(calm.Comfort[0]>.5 && alert.Comfort[0]<.5 && frozen.First.S.Memory.Comfort.All(x=>x==.5)
              && alert.Comfort[1]==.5 && calm.Comfort[2]==.5 && Flock.Load(disturbed.Save()).Save()==disturbed.Save(),"site-specific learning and frozen control");
        var p=new Sense(Site.Gate,Act.Look,false,50,false,false,false,.3,.2,.27,.74,.1,0,0,.51,.06,true,false,0,null,bird.S.Space);
        int Visits(Memory m)
        {
            var c=new Stream64{Value=365};var motor=new Stream64{Value=812};
            int n=0;
            for(int i=0;i<2000;i++)if(Policy.Choose(p,m,c,motor).Site==Site.Sill)n++;
            return n;
        }
        int good=Visits(calm),bad=Visits(alert);
        Check(good>bad+50,$"matched choices, window chosen {good} vs {bad} out of 2000");
    }
    static void Map(Species kind)
    {
        var f=new Flock(kind,seed:7309);
        Check(f.Rehouse(3)&&f.Join(7341),"inhabit cage");
        var a=f.First.S;var b=f.Second!.S;
        var birds=new[]{a,b};
        for(int i=0;i<9000;i++)
        {
            f.Advance(.2);
            if(!f.Inside)throw new Exception("closed door crossed");
        }
        Check(birds.All(x=>x.Memory.Sips>0&&x.Memory.Grains>0),"food and water reachable from both seats");
        int count=a.Floor.Count(3);
        Check(f.Rehouse(4)&&a.Floor.Count(4)==count,"switch door without resetting shared space");
        bool loaded=false;
        double outdoor=0,air=0;
        int blocked=0;
        for(int i=0;i<36000;i++)
        {
            f.Advance(.2);
            if(a.Place>=Site.Sill)outdoor+=.2;
            if(a.Action==Act.Fly&&a.Mode==Passage.Flight)air+=.2;
            foreach(var s in birds)
            {
                if(!s.Space.Connected(s.Place,s.Destination))throw new Exception("invalid transit");
                if(!s.Inside && f.Rehouse(3))throw new Exception("early latch");
                if(s.Place==Site.Gate&&s.Destination>=Site.Sill&&!loaded)
                {
                    var again=Flock.Load(f.Save());
                    loaded=again.Save()==f.Save();
                }
            }
            if(Flock.Reserved(a,Site.Gate)&&Flock.Reserved(b,Site.Gate))blocked++;
        }
        Console.WriteLine($"{kind} two hours indoors, outside cage {outdoor:F1}s, airborne {air:F1}s. Outings {a.Memory.Outings}/{b.Memory.Outings}. Sill, tree, desk arrivals {a.Memory.Arrivals(Site.Sill)}/{a.Memory.Arrivals(Site.Tree)}/{a.Memory.Arrivals(Site.Desk)}");
        Check(loaded&&blocked==0,"in-flight restoration and door reservations");
        Check(birds.All(s=>s.Memory.Outings>=1 && new[]{Site.Sill,Site.Tree,Site.Desk}.All(p=>s.Memory.Arrivals(p)>0)),"both birds visit all perches");
        Check(a.Memory.Gate.Attempts==0&&b.Memory.Gate.Attempts==0,"no slider learning at real doorway");
        while(f.Inside && a.Time<12600)f.Advance(.1);
        Check(!f.Inside&&!f.Rehouse(3),"cannot close during outing");
        f.RequestLayout(3);
        var pending=Flock.Load(f.Save());
        Check(pending.PendingLayout==3 && pending.First.S.Recall && pending.Second!.S.Recall && pending.Save()==f.Save(),"closing request survives reload");
        pending.RequestLayout(4);
        Check(pending.PendingLayout==-1 && !pending.First.S.Recall && !pending.Second!.S.Recall,"cancel a pending close");
        for(int i=0;i<1600&&!f.Inside;i++)f.Advance(.1);
        Check(f.Inside&&f.Rehouse(3)&&f.Layout==3&&Flock.Load(f.Save()).Save()==f.Save(),"recall through open door then latch");
        var space=new Space(4,kind,true);
        foreach(Site p in Enum.GetValues<Site>())foreach(Site q in Enum.GetValues<Site>())
        {
            if(p==q||!space.Connected(p,q)||space.Between(p,q).Mode!=Passage.Flight)continue;
            for(int i=0;i<=100;i++)
            {
                var x=space.Air(p,q,space.At(p),space.At(q),i/100f);
                if(Space.Outer(p)||Space.Outer(q))
                {
                    if(Math.Abs(x.X)<Space.HalfWidth+1.7 && x.Z<Space.HalfDepth-.001)throw new Exception($"hit cage {p} {q} {x}");
                    if(Math.Abs(x.Z-Space.HalfDepth)<.6&&Math.Abs(x.X)<Space.HalfWidth && (Math.Abs(x.X)>1.64 || x.Y>6.8))throw new Exception("clearance");
                }
                else if(Math.Abs(x.X)>Space.HalfWidth || Math.Abs(x.Z)>Space.HalfDepth+.001 || x.Y>Space.Top-2.1)throw new Exception($"out of cage {p} {q} {x}");
            }
        }
        Check(true,"sampled flight centerlines and approach clearance");
        float nearest=float.MaxValue;
        for(int i=0;i<=100;i++)for(int j=0;j<=100;j++)
        {
            var x=space.Air(Site.Gate,Site.Tree,space.At(Site.Gate),space.At(Site.Tree),i/100f);
            var y=space.Air(Site.Sill,Site.Desk,space.At(Site.Sill),space.At(Site.Desk),j/100f);
            nearest=Math.Min(nearest,(x-y).Length());
        }
        Check(nearest>3.0f,$"crossing centerlines min {nearest*10:F1} cm");
        if(kind==Species.PeachFaced)
        {
            var at=space.At(Site.PerchA)+System.Numerics.Vector3.Transform(new System.Numerics.Vector3(0,.24f,-.2622f),
                System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitY,Space.Turn));
            Check(space.SurfaceBelow(at)>6.0f && space.SurfaceBelow(at)<at.Y,"upper perch drop intercepted by a rung");
        }
        f.SetNight(true);
        int outings=a.Memory.Outings;
        f.Rehouse(4);f.Advance(1800);
        Check(a.Memory.Outings==outings&&f.Inside,"no new night departures");
        var lit=a.Floor;
        int baseline=lit.Count(4);
        for(int i=0;i<100;i++)
        {
            a.Digestion.Solids=1.65;a.Digestion.Urates=.26;
            var end=a.Time+600;
            while(a.Digestion.Solids>1 && a.Time<end)f.Advance(.25);
        }
        Check(lit.Spots.Count==96&&lit.Count(4)>=baseline+100,"bounded traces and retained count");
        while(!f.Leave()&&a.Time<36000)f.Advance(.5);
        Check(f.Second==null&&f.Join()&&ReferenceEquals(a.Floor,b.Floor),"rejoin shared floor");
    }
    internal static void Run()
    {
        foreach(var kind in new[]{Species.Cockatiel,Species.PeachFaced})
        {
            Places(kind);
            Map(kind);
            var f=new Flock(kind);
            var s=f.First.S;
            var trial=f.Fork();
            trial.First.S.Digestion.Crop+=.8;
            trial.First.S.Digestion.Water+=.3;
            f.Advance(45);trial.Advance(45);
            Check(trial.First.S.Digestion.Gut>s.Digestion.Gut&&trial.First.S.Digestion.Liquid>s.Digestion.Liquid&&
                trial.First.S.Digestion.Solids>s.Digestion.Solids,kind+" separate food and water transit");
            Check(f.Join(),"paired");
            var t=f.Second!.S;
            long deadline=s.Ticks+60*4800;
            while(s.Digestion.Posture!=25 && s.Ticks<deadline)f.Advance(1/60d);
            Check(s.Digestion.Posture==25 && s.Action!=Act.Fly,"grounded before voiding");
            var resumed=Flock.Load(f.Save());
            f.Advance(1);resumed.Advance(1);
            Check(f.Save()==resumed.Save()&&s.Digestion.Count==1,"mid posture resume without duplicate drop");
            f.Advance(7200);
            Check(t.Digestion.Count>0&&s.Digestion.Count>1&&s.Floor.Count(s.Layout)==s.Digestion.Count+t.Digestion.Count,"shared floor with separate bodies");
            Check(s.Floor.Spots.All(p=>p.FromY>p.Y)&&s.Floor.Spots.Select(p=>p.Wet).Distinct().Count()>1,"gravity and hydration");
            Console.WriteLine($"{kind} elapsed {s.Time:F1}s, voids {s.Digestion.Count}/{t.Digestion.Count}, grains {s.Memory.Grains}/{t.Memory.Grains}, sips {s.Memory.Sips}/{t.Memory.Sips}");
            var copy=f.Fork();
            Check(ReferenceEquals(copy.First.S.Floor,copy.Second!.S.Floor)&&!ReferenceEquals(copy.First.S.Floor,s.Floor),"forked shared world isolated");
            var previous=s.Digestion.Last;
            f.Clean();
            Check(s.Floor.Count(s.Layout)==0&&t.Floor.Spots.Count==0&&s.Digestion.Last==previous&&copy.First.S.Floor.Count(s.Layout)>0,"clean leaves learning, biology and copy intact");
        }
    }
}
