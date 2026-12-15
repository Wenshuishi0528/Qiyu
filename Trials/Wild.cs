using Qiyu.Core;
using System.Text;

internal static partial class Wild
{
    private static void Check(bool ok,string label)
    {
        if(!ok)throw new InvalidOperationException(label);
    }
    private static double Median(IEnumerable<int> ns)
    {
        int[] a=ns.Order().ToArray();
        return .5*(a[(a.Length-1)/2]+a[a.Length/2]);
    }
    internal static void Run(string? folder)
    {
        Objects();
        Listening();
        Bonds();
        Combination(folder);
        Lifecycle();
        Matched(folder);
        var csv=new StringBuilder("species,seed,flights,walks,hops,climbs,airWithin10sOfAnyArrival,firstBoxSec,groomPasses\n");
        foreach(var kind in Enum.GetValues<Species>())
        {
            var counts=new List<int>();var first=new List<int>();
            int soon=0, flights=0, resume=0, steps=0, links=0;
            var latencies=new HashSet<long>();
            for(int i=0;i<64;i++)
            {
                ulong seed=(ulong)(16001+i);
                var f=new Flock(kind,seed:seed);var s=f.First.S;
                int visit=-1, quick=0;
                bool probed=false;
                while(s.Ticks<216000)
                {
                    f.Advance(1d/60);
                    if(s.Action==Act.Fly&&s.Started==s.Ticks)
                    {
                        if(s.Mode==Passage.Flight && s.Ticks-s.LastLanding<=600)quick++;
                        if(s.Place==Site.Box&&s.Destination is Site.FoodLeft or Site.FoodRight ||
                           s.Destination==Site.Box&&s.Place is Site.FoodLeft or Site.FoodRight)
                            Check(s.GroundTravel,"adjacent unsupported flight");
                    }
                    if(visit<0&&s.Memory.Visits>0)visit=(int)s.Time;
                    if(!probed&&s.Action==Act.Preen&&s.Time>60&&s.Elapsed>1&&s.Duration-s.Elapsed>5)
                    {
                        var fork=f.Fork();var a=fork.First.S;int before=a.Memory.Resumptions;
                        fork.Tap();latencies.Add(a.Oriented-a.Ticks);
                        var reload=Flock.Load(fork.Save());
                        fork.Advance(5);reload.Advance(5);
                        Check(fork.Save()==reload.Save(),"attention reload");
                        resume+=a.Memory.Resumptions-before;probed=true;
                    }
                }
                var total=s.Memory.TravelCounts;flights+=total[0];steps+=total[1];soon+=quick;
                counts.Add(total[0]);if(visit>=0)first.Add(visit);
                csv.AppendLine($"{kind},{seed},{string.Join(',',total)},{quick},{visit},{s.Memory.Groomed.Sum()}");
                links+=s.Space.Between(Site.FoodRight,Site.Water).Mode==Passage.Walk?1:0;
                if(s.GroundTravel){ Check(!f.SetBridge(true),"bridge locked mid-step");while(s.GroundTravel)f.Advance(.1); }
                Check(f.SetBridge(true)&&s.Space.Between(Site.FoodRight,Site.Water).Mode==Passage.Walk,"bridge path");
            }
            Console.WriteLine($"{kind} n=64 median flights={Median(counts)} firstBox(s)={Median(first)} visited={first.Count} 10sAfterAnyArrival={soon}/{flights} walks={steps} resumed={resume} latencies={latencies.Count}");
            Check(links==0&&latencies.Count>=4&&resume>=20&&steps>0&&first.Count>=48,"natural movement and partial interruptions");
        }
        if(folder!=null) File.WriteAllText(Path.Combine(folder,"movement.csv"),csv.ToString());
    }
}
