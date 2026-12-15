using Qiyu.Core;
internal static partial class Wild
{
    private static void Bonds()
    {
        int near=0,wary=0,interrupt=0,decline=0,reply=0;
        for(int i=0;i<64;i++)
        {
            var f=new Flock((Species)(i%2),seed:(ulong)(70010+i));
            f.Join((ulong)(80010+i));
            var known=f.Fork();var distant=f.Fork();
            foreach(var pair in new[]{known,distant})
            {
                bool friendly=pair==known;
                var a=pair.First.S;var b=pair.Second!.S;
                foreach(var state in new[]{a,b})
                {
                    state.Place=state.Destination=Site.PerchA;
                    for(int j=0;j<10;j++)state.Memory.Social.Result(friendly,.19);
                }
                bool tested=false;
                for(int t=0;t<900;t++)
                {
                    pair.Advance(.1);
                    Check(a.Meeting==Encounter.None== (b.Meeting==Encounter.None),"one-sided interaction");
                    if(!tested&&a.Interaction>.9)
                    {
                        tested=true;
                        var branch=pair.Fork();Check(!branch.Leave(),"separation during approach");
                        branch.Tap();branch.Advance(.1);
                        Check(!branch.First.S.Mutual&&!branch.Second!.S.Mutual,"social interruption");
                        interrupt++;
                        var reset=pair.Fork();reset.Advance(5);
                        var other=pair.Fork();for(int j=0;j<300;j++)other.Advance(1d/60);
                        Check(reset.Save()==other.Save(),"social replay");
                    }
                }
                var x=a.Memory.Social;var y=b.Memory.Social;
                Check(x.Given==y.Received&&y.Given==x.Received,"one-sided contact");
                if(friendly)near+=x.Given+y.Given;
                else wary+=x.Given+y.Given;
                decline+=x.Declines+y.Declines;
                reply+=x.Replies+y.Replies;
            }
        }
        for(int n=0;n<8;n++)
        {
            var f=new Flock(Species.PeachFaced,seed:(ulong)(593+n));f.Join((ulong)(628+n));f.Advance(3600);
            reply+=f.First.S.Memory.Social.Replies+f.Second!.S.Memory.Social.Replies;
        }
        Check(reply>0,"call response");
        Console.WriteLine($"history n=64 mutual bouts in 90s friendly={near}, wary={wary}, declines={decline}, replies including 8 long pairs={reply}, interruptions tested={interrupt}");
        Check(near>wary+15 && interrupt>15 && decline>0,"relationship history must affect choices");
    }
}
