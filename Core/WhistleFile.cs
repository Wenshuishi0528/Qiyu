using System.Buffers.Binary;
namespace Qiyu.Core;

// Linear PCM and IEEE Float WAV. Bound the duration before allocating decoded data.
public static class WhistleFile
{
    public const int MaxBytes=8388608;
    public static float[] Decode(byte[] bytes)
    {
        if(bytes.Length is <44 or >MaxBytes || !bytes.AsSpan(0,4).SequenceEqual("RIFF"u8) ||
            !bytes.AsSpan(8,4).SequenceEqual("WAVE"u8))return [];
        int format=0,channels=0,hz=0,bits=0,start=0,len=0;
        int U(int i)=>BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i));
        int N(int i)=>BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(i));
        for(int i=12;i<=bytes.Length-8;)
        {
            int size=N(i+4),a=i+8;
            if(size<0||size>bytes.Length-a)return [];
            if(bytes.AsSpan(i,4).SequenceEqual("fmt "u8)&&size>=16)
            {
                format=U(a);channels=U(a+2);hz=N(a+4);bits=U(a+14);
                if(format==65534&&size>=40)format=U(a+24);
            }
            else if(bytes.AsSpan(i,4).SequenceEqual("data"u8)){start=a;len=size;}
            i=a+size+(size&1);
        }
        if(channels is <1 or >2||hz is <8000 or >192000||start==0||
            !(format==1&&bits is 8 or 16 or 24 or 32||format==3&&bits==32))return [];
        int frame=bits/8*channels;
        int samples=len/frame;
        if(samples<hz/4||samples>8*hz||len%frame!=0)return [];
        float Get(int i)
        {
            int j=start+frame*i;
            return bits switch {
                8=>(bytes[j]-128)/128f,16=>(short)U(j)/32768f,
                24=>((int)(sbyte)bytes[j+2]*65536+U(j))/8388608f,
                _=>format==3?BitConverter.Int32BitsToSingle(N(j)):N(j)/2147483648f
            };
        }
        var pcm=new float[(int)((long)samples*Phonation.Rate/hz)];
        for(int k=0;k<pcm.Length;k++)
        {
            double at=(double)k*hz/Phonation.Rate;
            int ix=(int)at;
            float a=Get(ix),b=Get(Math.Min(samples-1,ix+1));
            pcm[k]=a+(b-a)*(float)(at-ix);
        }
        return Normalize(pcm);
    }
    public static float[] Normalize(float[] pcm)
    {
        if(pcm.Length is <6000 or >192000||pcm.Any(v=>!float.IsFinite(v)||Math.Abs(v)>1.1f))return [];
        float mean=pcm.Average(), peak=pcm.Max(v=>Math.Abs(v-mean));
        if(peak<.0005||pcm.Count(v=>Math.Abs(v)>.9995)>pcm.Length/250)return [];
        for(int i=0;i<pcm.Length;i++)pcm[i]=(pcm[i]-mean)*(.31f/peak);
        return pcm;
    }
}
