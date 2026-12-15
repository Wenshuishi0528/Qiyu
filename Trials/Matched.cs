using System.Text;
using Qiyu.Core;
internal static partial class Wild
{
    // Same adult initial states and no bowl relocation as the frozen v0.7 travel study.
    static void Matched(string? folder)
    {
        var rows=new StringBuilder("species,seed,air,hops,walks,climbs,intervals,quick,return10s,allLayoutsSameRoutes\n");
        foreach(Species sp in Enum.GetValues<Species>())
        {
            int same=0,quick=0,returning=0,intervals=0;
            var air=new List<int>();var winged=new List<int>();
            for(int i=0;i<64;i++)
            {
                ulong seed=i==0?37UL:(ulong)(710000+i);
                bool identical=true;
                var routes=new List<(Site,Site,Passage)>();
                int[] groups=new int[4];int shortGap=0,back=0;
                for(int layout=0;layout<3;layout++)
                {
                    var f=new Flock(sp,seed:seed);var s=f.First.S;
                    s.Layout=layout;
                    var order=new List<(Site,Site,Passage)>();
                    long last=-6000;Site? from=null,to=null;
                    while(s.Ticks<216000)
                    {
                        if(s.Action==Act.Fly)
                        {
                            order.Add((s.Place,s.Destination,s.Mode));
                            if(layout==0)
                            {
                                groups[(int)s.Mode]++;
                                if(s.Mode==Passage.Flight)
                                {
                                    if(s.Ticks-last<=600)
                                    {
                                        shortGap++;
                                        if(from==s.Destination&&to==s.Place)back++;
                                    }
                                    last=s.Started+s.Length;from=s.Place;to=s.Destination;
                                }
                            }
                        }
                        f.Advance(Math.Min(216000-s.Ticks,s.Length)/60d);
                    }
                    if(layout==0)routes=order;
                    else identical&=routes.SequenceEqual(order);
                }
                if(identical)same++;
                air.Add(groups[0]);winged.Add(groups[0]+groups[2]);
                int gaps=Math.Max(0,groups[0]-1);
                intervals+=gaps;quick+=shortGap;returning+=back;
                rows.AppendLine($"{sp},{seed},{groups[0]},{groups[2]},{groups[1]},{groups[3]},{gaps},{shortGap},{back},{identical}");
            }
            Console.WriteLine($"v07 matched {sp} n=64 median full={Median(air)}, incl hops={Median(winged)}, 10s={quick}/{intervals}, reverse={returning}, all routes same={same}");
            Check(same<40,"layout sensitivity");
        }
        if(folder!=null)File.WriteAllText(Path.Combine(folder,"matched.csv"),rows.ToString());
    }
}
