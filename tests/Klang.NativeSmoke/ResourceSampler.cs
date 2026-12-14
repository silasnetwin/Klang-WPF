using System.Diagnostics;
using System.Runtime.InteropServices;

internal sealed class ResourceSampler:IDisposable
{
    private readonly Process process;
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private readonly System.Threading.Timer timer;
    private readonly GpuMemoryCounter gpu;
    private double initialCpu;
    private double previousCpu,previousMs,peakCpu;
    private long peakWorkingSet,peakPrivate;
    private int peakActiveThreads,peakThreads,sampling,gpuSamples;
    private double? peakGpu;
    private Dictionary<int,double> priorThreads=[];
    private readonly Dictionary<int,double> threadCpu=[];
    internal ResourceSampler(int? pid=null)
    {
        process=pid.HasValue?Process.GetProcessById(pid.Value):Process.GetCurrentProcess();process.Refresh();
        initialCpu=previousCpu=process.TotalProcessorTime.TotalMilliseconds;gpu=new(process.Id);Sample();timer=new(_=>Sample(),null,100,100);
    }
    internal void BeginMeasurement()
    {
        while(Interlocked.Exchange(ref sampling,1)!=0)Thread.Sleep(1);
        try
        {
            process.Refresh();clock.Restart();initialCpu=previousCpu=process.TotalProcessorTime.TotalMilliseconds;previousMs=peakCpu=0;
            peakWorkingSet=process.WorkingSet64;peakPrivate=process.PrivateMemorySize64;peakActiveThreads=peakThreads=gpuSamples=0;peakGpu=null;priorThreads.Clear();threadCpu.Clear();
        }
        finally{Volatile.Write(ref sampling,0);}
    }
    private void Sample()
    {
        if(Interlocked.Exchange(ref sampling,1)!=0)return;
        try
        {
            process.Refresh();var now=clock.Elapsed.TotalMilliseconds;var cpu=process.TotalProcessorTime.TotalMilliseconds;
            if(now-previousMs>=50)peakCpu=Math.Max(peakCpu,100*(cpu-previousCpu)/(now-previousMs)/Environment.ProcessorCount);
            previousCpu=cpu;previousMs=now;peakWorkingSet=Math.Max(peakWorkingSet,process.WorkingSet64);peakPrivate=Math.Max(peakPrivate,process.PrivateMemorySize64);
            var current=new Dictionary<int,double>();var active=0;
            foreach(ProcessThread thread in process.Threads)
            {
                using(thread)
                {
                    try
                    {
                        var time=thread.TotalProcessorTime.TotalMilliseconds;current[thread.Id]=time;
                        if(priorThreads.TryGetValue(thread.Id,out var old)){var delta=Math.Max(0,time-old);threadCpu[thread.Id]=threadCpu.GetValueOrDefault(thread.Id)+delta;if(delta>=1)active++;}
                    }
                    catch(Exception error)when(error is InvalidOperationException or System.ComponentModel.Win32Exception){}
                }
            }
            priorThreads=current;peakThreads=Math.Max(peakThreads,current.Count);peakActiveThreads=Math.Max(peakActiveThreads,active);
            var dedicated=gpu.Read();if(dedicated.HasValue){gpuSamples++;peakGpu=Math.Max(peakGpu??0,dedicated.Value);}
        }
        finally{Volatile.Write(ref sampling,0);}
    }
    internal object Finish()
    {
        timer.DisposeAsync().AsTask().GetAwaiter().GetResult();Sample();clock.Stop();process.Refresh();
        var cpu=process.TotalProcessorTime.TotalMilliseconds-initialCpu;
        return new{milliseconds=clock.Elapsed.TotalMilliseconds,cpuMs=cpu,averageCpuPercentTotal=100*cpu/clock.Elapsed.TotalMilliseconds/Environment.ProcessorCount,peakCpuPercentTotal=peakCpu,peakSampledWorkingSetBytes=peakWorkingSet,peakPrivateBytes=peakPrivate,peakProcessThreadCount=peakThreads,peakActiveThreadsPer100ms=peakActiveThreads,topThreadCpuMs=threadCpu.Values.OrderDescending().Take(8).ToArray(),peakDedicatedGpuBytes=peakGpu,gpuCounterSamples=gpuSamples,gpuCounterStatus=gpu.Status,scope="100 ms samples; CPU includes profiler overhead. Active threads include CLR/monitoring threads. GPU is per-process dedicated memory; null means unavailable. Native-engine calls exclude capture and insertion."};
    }
    public void Dispose(){timer.Dispose();gpu.Dispose();process.Dispose();}
    private sealed class GpuMemoryCounter:IDisposable
    {
        private IntPtr query,counter;private readonly string prefix;
        internal string Status {get;private set;}="PDH counter unavailable";
        internal GpuMemoryCounter(int pid)
        {
            prefix="pid_"+pid+"_";
            var status=Open(null,IntPtr.Zero,out query);
            if(status==0)status=Add(query,@"\GPU Process Memory(*)\Dedicated Usage",IntPtr.Zero,out counter);
            if(status!=0)Status="PDH unavailable: 0x"+status.ToString("X8");
        }
        internal double? Read()
        {
            if(query==IntPtr.Zero||counter==IntPtr.Zero)return null;
            var status=Collect(query);if(status!=0){Status="PDH collect: 0x"+status.ToString("X8");return null;}
            uint bytes=0,count=0;status=Values(counter,0x200,ref bytes,ref count,IntPtr.Zero);
            if(status!=0x800007D2||bytes==0){Status="PDH data unavailable: 0x"+status.ToString("X8");return null;}
            var buffer=Marshal.AllocHGlobal(checked((int)bytes));
            try
            {
                status=Values(counter,0x200,ref bytes,ref count,buffer);if(status!=0){Status="PDH format: 0x"+status.ToString("X8");return null;}
                double total=0;var stride=Marshal.SizeOf<Item>();
                for(var i=0;i<count;i++){var item=Marshal.PtrToStructure<Item>(buffer+i*stride);if(item.Value.Status<=1&&(Marshal.PtrToStringUni(item.Name)?.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)??false))total+=item.Value.Number;}
                Status="Windows per-process dedicated GPU memory counter";return total;
            }
            finally{Marshal.FreeHGlobal(buffer);}
        }
        [StructLayout(LayoutKind.Explicit,Size=16)]private struct Value{[FieldOffset(0)]internal uint Status;[FieldOffset(8)]internal double Number;}
        [StructLayout(LayoutKind.Sequential)]private struct Item{internal IntPtr Name;internal Value Value;}
        [DllImport("pdh.dll",EntryPoint="PdhOpenQueryW",CharSet=CharSet.Unicode)]private static extern uint Open(string? source,IntPtr user,out IntPtr query);
        [DllImport("pdh.dll",EntryPoint="PdhAddEnglishCounterW",CharSet=CharSet.Unicode)]private static extern uint Add(IntPtr query,string path,IntPtr user,out IntPtr counter);
        [DllImport("pdh.dll",EntryPoint="PdhCollectQueryData")]private static extern uint Collect(IntPtr query);
        [DllImport("pdh.dll",EntryPoint="PdhGetFormattedCounterArrayW")]private static extern uint Values(IntPtr counter,uint format,ref uint bytes,ref uint count,IntPtr items);
        [DllImport("pdh.dll",EntryPoint="PdhCloseQuery")]private static extern uint Close(IntPtr query);
        public void Dispose(){if(query!=IntPtr.Zero){Close(query);query=IntPtr.Zero;}}
    }
}
