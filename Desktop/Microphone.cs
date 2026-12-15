using System;
using System.Runtime.InteropServices;
using Qiyu.Core;
namespace Qiyu;

// Open only on a deliberate press. One buffer bounds capture even if the game thread pauses.
internal sealed class Microphone:IDisposable
{
    [StructLayout(LayoutKind.Sequential, Pack=2)]
    private struct WaveFormat
    {
        public ushort Format,Channels;
        public uint Rate,Bytes;
        public ushort Block,Bits,Extra;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Header
    {
        public IntPtr Data;
        public uint Capacity,Used;
        public UIntPtr User;
        public uint Flags,Loops;
        public IntPtr Next;
        public UIntPtr Reserved;
    }
    const string Lib="winmm.dll";
    [DllImport(Lib)] private static extern uint waveInOpen(out IntPtr h,uint id,ref WaveFormat f,IntPtr callback,IntPtr user,uint flags);
    [DllImport(Lib)] private static extern uint waveInPrepareHeader(IntPtr h,IntPtr b,uint size);
    [DllImport(Lib)] private static extern uint waveInAddBuffer(IntPtr h,IntPtr b,uint size);
    [DllImport(Lib)] private static extern uint waveInStart(IntPtr h);
    [DllImport(Lib)] private static extern uint waveInReset(IntPtr h);
    [DllImport(Lib)] private static extern uint waveInUnprepareHeader(IntPtr h,IntPtr b,uint size);
    [DllImport(Lib)] private static extern uint waveInClose(IntPtr h);
    private IntPtr device,header,storage;
    private bool prepared;
    private int retries;
    private const int Capacity=Phonation.Rate*2*8;
    private readonly uint size=(uint)Marshal.SizeOf<Header>();
    public bool Begin()
    {
        var f=new WaveFormat{Format=1,Channels=1,Rate=Phonation.Rate,Bytes=Phonation.Rate*2,Block=2,Bits=16};
        if(waveInOpen(out var h,uint.MaxValue,ref f,0,0,0)!=0)return false;
        device=h;
        storage=Marshal.AllocHGlobal(Capacity);header=Marshal.AllocHGlobal((int)size);
        Marshal.StructureToPtr(new Header{Data=storage,Capacity=Capacity},header,false);
        prepared=waveInPrepareHeader(device,header,size)==0;
        return prepared&&waveInAddBuffer(device,header,size)==0&&waveInStart(device)==0;
    }
    public float[] Finish()
    {
        if(!prepared||waveInReset(device)!=0)return [];
        int count=(int)Math.Min(Capacity,Marshal.PtrToStructure<Header>(header).Used)/2;
        var data=new short[count];
        Marshal.Copy(storage,data,0,count);
        return WhistleFile.Normalize(Array.ConvertAll(data,x=>x/32768f));
    }
    public void Dispose()
    {
        if(device!=0)
        {
            waveInReset(device);
            if(prepared&&waveInUnprepareHeader(device,header,size)!=0)
            {
                // MMRESULT WAVERR_STILLPLAYING. Keep ownership of both allocations until returned.
                int delay=++retries<10?120:1500;
                _=System.Threading.Tasks.Task.Delay(delay).ContinueWith(_=>Dispose());
                return;
            }
            prepared=false;waveInClose(device);device=0;
        }
        if(storage!=0){Marshal.FreeHGlobal(storage);storage=0;}
        if(header!=0){Marshal.FreeHGlobal(header);header=0;}
    }
}
