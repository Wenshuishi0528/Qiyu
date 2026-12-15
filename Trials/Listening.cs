using Qiyu.Core;
internal static partial class Wild
{
    private static void Listening()
    {
        static void Block(Flock f,int delay,int count,bool door=false)
        {
            for(int j=0;j<count;j++)
            {
                f.Whistle(1);f.Advance(delay);
                if(door)f.OfferGate();else f.Offer();
                f.Advance(30-delay);
            }
        }
        int before=0,offset=0,changed=0;
        for(int i=0;i<48;i++)
        {
            var source=new Flock((Species)(i%2),seed:(ulong)(52800+i));
            var paired=source.Fork();var shifted=source.Fork();var off=source.Fork(false);
            Block(paired,2,12);Block(shifted,14,12);Block(off,2,12);
            Check(off.First.S.Memory.Ear.Box[1]==0,"frozen association");
            bool Anticipate(Flock f,Site target)
            {
                f.Advance(60);
                Seek(f,s=>s.Action==Act.Idle&&s.Duration-s.Elapsed>4&&s.Place is Site.PerchA or Site.PerchB,1800,false);
                var s=f.First.S;
                int n=s.Memory.Ear.Predictions;
                f.Whistle(1);
                f.Advance(.85);
                return s.Memory.Ear.Predictions>n && s.Memory.Ear.Expected==target && s.OrientWeight>.6 &&
                    s.Focus==(target==Site.Box?Attention.FoodBox:Attention.Latch);
            }
            if(Anticipate(paired,Site.Box))before++;
            if(Anticipate(shifted,Site.Box))offset++;
            Check(paired.First.S.Memory.Ear.Heard[1]==shifted.First.S.Memory.Ear.Heard[1],"unequal exposures");
            paired=Flock.Load(paired.Save());
            Block(paired,2,12,true);
            if(Anticipate(paired,Site.Gate))changed++;
            Check(paired.First.S.Memory.Ear.Door[0]==0,"tone leak");
        }
        var adult=Flock.Adopt(Species.PeachFaced,LifeStage.Adult,915);
        var baby=Flock.Adopt(Species.PeachFaced,LifeStage.Juvenile,915);
        Check(adult.First.S.Memory.Life.EarlyAttempts>0 && baby.First.S.Memory.Life.EarlyAttempts==0 &&
            adult.First.S.Memory.Attempts==0 && adult.First.S.Memory.Gate.Attempts==0 &&
            adult.First.S.Ticks==0 && adult.First.S.Memory.Left.Probability==.5,"history leakage");
        Console.WriteLine($"tone n=48 paired gaze={before}, delayed={offset}, switched door={changed}");
        Check(before>offset+21 && changed>22,"prediction and updating");
    }
}
