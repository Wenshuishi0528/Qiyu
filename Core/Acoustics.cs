using static System.Math;

namespace Qiyu.Core;

public static partial class Phonation
{
    /// <summary>Room path in metres. Noise is relative digital amplitude, not sound pressure level.</summary>
    public static float[] Transmit(float[] dry,double distanceMetres,double noise,ulong seed)
    {
        if (dry is not {Length: >0 and <=MaxSamples} || !double.IsFinite(distanceMetres) ||
            !double.IsFinite(noise)) return [];
        var signal=new float[dry.Length];
        var turbulence=new Noise(seed);
        double d=Clamp(distanceMetres,0,18);
        double direct=1/(1+.55*d), scale=Clamp(noise,0,.8);
        double smooth=0,wind=0;
        int delay=(int)Round(d*Rate/343);
        int a=delay+158+(int)(13*d), b=delay+307+(int)(7*d), c=delay+472;
        for(int i=0;i<signal.Length;i++)
        {
            if (!float.IsFinite(dry[i])) return [];
            double random=turbulence.Signed();
            wind+=.17*(random-wind);
            double sound=i>=delay?dry[i-delay]:0;
            if(i>=a)sound+=.13*dry[i-a];
            if(i>=b)sound+=.081*dry[i-b];
            if(i>=c)sound-=.048*dry[i-c];
            smooth+=(.97-.011*d)*(sound-smooth);
            signal[i]=(float)Clamp(direct*smooth + scale*(.56*random+1.66*wind),-1,1);
        }
        return signal;
    }

    /// <summary>
    /// Monophonic, separated whistle notes. Returns no tune for unreliable input:
    /// a loud unpitched section must not silently disappear and change the motif.
    /// Samples alone enter this detector, never the sender's private motor program.
    /// </summary>
    public static Syllable[] Hear(float[] pcm)
    {
        const int hop=120; // 5 ms
        if (pcm is not {Length: >=12*hop and <=MaxSamples}) return [];
        int frames=pcm.Length/hop;
        Span<double> rms=stackalloc double[frames];
        int clipped=0;
        for(int j=0;j<frames;j++)
        {
            double energy=0;
            for(int k=0;k<hop;k++)
            {
                double sample=pcm[j*hop+k];
                if(!double.IsFinite(sample)||Abs(sample)>1) return [];
                if(Abs(sample)>.9995)clipped++;
                energy+=sample*sample;
            }
            rms[j]=Sqrt(energy/hop);
        }
        if (clipped>Max(12,pcm.Length/300)) return [];
        Span<double> order=stackalloc double[frames];
        rms.CopyTo(order);
        order.Sort();
        double top=order[(frames*975)/1000];
        if (top<.0006) return [];
        double bottom=order[(frames*15)/100];
        double floor=Max(.0005,Max(.14*top,Min(2.25*bottom,.39*top)));
        Span<Syllable> notes=stackalloc Syllable[MaxNotes];
        int start=-1,last=-1,previousEnd=0,count=0;
        for(int i=0;i<frames+6;i++)
        {
            if(i<frames && rms[i]>=floor)
            {
                if(start<0)start=i;
                last=i;
            }
            if(start<0 || i-last<=4)continue;
            int n=last-start+1;
            if(n>=7)
            {
                if(n<11||n>319||count>=MaxNotes)return [];
                int offset=start*hop, length=n*hop;
                if(!Contour(pcm,offset,length,out double centre,out double glide))return [];
                if(count>0) notes[count-1]=notes[count-1] with { Gap=(offset-previousEnd)/(double)Rate };
                notes[count++]=new(centre,length/(double)Rate,0,glide);
                previousEnd=offset+length;
            }
            start=-1;
        }
        return notes[..count].ToArray();
    }

    // Sample the interior of each note. Fit pitch in log space to recover the
    // centre and sweep; heavily discontinuous or ambiguous glides are rejected.
    private static bool Contour(float[] samples,int offset,int width,out double centre,out double glide)
    {
        centre=glide=0;
        int n=0;
        double sx=0,sy=0,sxx=0,sxy=0,syy=0;
        for(int k=-3;k<=3;k++)
        {
            double x=k*.114;
            int at=offset+(int)Round((.5+x)*width);
            double hz=Periodicity(samples,at);
            if(hz<=0)continue;
            double y=12*Log2(hz/1000);
            n++;sx+=x;sy+=y;sxx+=x*x;sxy+=x*y;syy+=y*y;
        }
        if(n<5)return false;
        double cov=sxy-sx*sy/n;
        double gradient=cov/(sxx-sx*sx/n);
        if(Abs(gradient)>15 || syy-sy*sy/n-gradient*cov>n*.80)return false;
        centre=1000*Ratio((sy-gradient*sx)/n);
        glide=Clamp(gradient,-12,12);
        return centre>=440 && centre<=2900;
    }

    // Normalised short-lag correlation with a sub-sample estimate. Start the
    // peak search at lag two, so e.g. a 3450 Hz tone isn't read as 1725 Hz.
    private static double Periodicity(float[] samples,int centre)
    {
        const int window=192, maxLag=58;
        int offset=Clamp(centre-window/2-7,0,samples.Length-window-maxLag);
        var block=samples.AsSpan(offset,window+maxLag);
        double a=0,dc=0;
        for(int i=0;i<window;i++){double x=block[i];a+=x*x;dc+=x;}
        a-=dc*dc/window;
        if(a<1e-9)return 0;
        double older=1, previous=1;
        for(int lag=1;lag<=maxLag;lag++)
        {
            double cross=0,b=0,sum=0;
            for(int j=0;j<window;j++)
            {
                double y=block[j+lag];
                cross+=block[j]*y;
                b+=y*y;
                sum+=y;
            }
            b-=sum*sum/window;
            double next=(cross-dc*sum/window)/Sqrt(Max(1e-20,a*b));
            // A high, off-grid tone can miss the .79 criterion at one period
            // and cross it at two. Its one-sample correlation is too small
            // for our whistle band. Do not accidentally learn an octave below.
            if(lag==1 && next<.42) return 0;
            if(lag>=3 && previous>.79 && previous>=older && previous>next)
            {
                double period=lag-1 + .5*(older-next)/(older-2*previous+next);
                double hz=Rate/period;
                return hz>=390 && hz<=3040 ? hz : 0;
            }
            older=previous;
            previous=next;
        }
        return 0;
    }
}
