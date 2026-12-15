using Qiyu.Core;
internal static partial class Wild
{
    static void Lifecycle()
    {
        int reads=0,joins=0,changes=0;
        foreach(Species species in Enum.GetValues<Species>())
        {
            var f=new Flock(species,LifeStage.Juvenile,32122);
            var random=new Random(67186);
            f.Join(22123);
            for(int j=0;j<3600;j++)
            {
                var s=f.First.S;
                switch(random.Next(18))
                {
                    case 0:f.Tap();break;
                    case 1:f.Whistle(random.Next(3));break;
                    case 2:f.SetBridge(!s.Bridge);break;
                    case 3:f.Reverse();break;
                    case 4:f.ReverseGate();break;
                    case 5:f.MoveFood();break;
                    case 6:if(f.ConfigurePuzzle(!s.Puzzle,random.NextDouble()>.5))changes++;break;
                    case 7:if(!f.Leave()&&f.Join())joins++;break;
                    case 8:f.Rehouse(random.Next(3));break;
                    case 9:f.SetToy(random.Next(3));break;
                    case 10:f.SetNight(!s.Night);break;
                    case 11:f.AutomaticLight();break;
                    case 12:f.SongLearning=!f.SongLearning;break;
                    case 13:f.OfferGate();break;
                    default:f.Offer();break;
                }
                f.Advance(3);
                if(j%6!=0)continue;
                string json=f.Save();
                var copy=Flock.Load(json);
                Check(copy.Save()==json,"cross-feature roundtrip");
                var a=f.Fork();a.Advance(8);
                for(int k=0;k<480;k++)copy.Advance(1d/60);
                Check(copy.Save()==a.Save(),"branch divergence");
                reads++;
            }
        }
        Check(joins>0&&changes>0,"coverage");
        Console.WriteLine($"mixed two-species simulation 6 h, {joins} returns, {changes} apparatus changes, {reads} reloads");
    }
}
