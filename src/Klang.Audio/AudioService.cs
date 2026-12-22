using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Klang.Core;
using System.Diagnostics;

namespace Klang.Audio;

public sealed class AudioCaptureService : IAudioCaptureService, IMMNotificationClient
{
    private readonly MMDeviceEnumerator devices = new();
    private readonly List<(WasapiCapture Capture, WaveFileWriter Writer, string Path, TaskCompletionSource Done)> active = [];
    private string? destination;
    private volatile bool stopping;
    private volatile bool paused;
    /// <summary>While paused the device keeps running but incoming samples are discarded.</summary>
    public bool IsPaused => paused;
    public void Pause() => paused = true;
    public void Resume() => paused = false;
    private Task? stopTask;
    public bool IsCapturing=>active.Count!=0;
    public event Action<float>? Level;
    public event Action<string>? Faulted;
    public event Action? DevicesChanged;
    public AudioCaptureService() => devices.RegisterEndpointNotificationCallback(this);
    public IReadOnlyList<(string Id, string Name)> Microphones() => devices.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active).Select(d => { using (d) return (d.ID, d.FriendlyName); }).ToList();
    public void Start(string path, CaptureMode mode, string? microphoneId)
    {
        if (active.Count != 0) throw new InvalidOperationException("Recording is already running.");
        destination = path; stopping = false; paused = false; stopTask=null;
        try
        {
            if (mode is CaptureMode.Microphone or CaptureMode.Both)
            {
                var device = GetCaptureDevice(microphoneId);
                using (device) Attach(new WasapiCapture(device), path + ".mic.wav");
            }
            if (mode is CaptureMode.System or CaptureMode.Both) Attach(new WasapiLoopbackCapture(), path + ".system.wav");
            foreach (var item in active) item.Capture.StartRecording();
        }
        catch (Exception error) { DisposeActive(); throw new InvalidOperationException("No microphone found or the audio device is unavailable. Check Windows microphone privacy settings and choose an input device.", error); }
    }
    private MMDevice GetDefaultCaptureDevice()
    {
        try { return devices.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications); }
        catch (System.Runtime.InteropServices.COMException)
        {
            // Some Windows setups have a multimedia default but no communications default.
            return devices.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia);
        }
    }
    private MMDevice GetCaptureDevice(string? microphoneId)
    {
        if (string.IsNullOrWhiteSpace(microphoneId)) return GetDefaultCaptureDevice();
        try { return devices.GetDevice(microphoneId); }
        catch (System.Runtime.InteropServices.COMException)
        {
            // A saved endpoint can disappear after a headset or USB microphone is removed.
            return GetDefaultCaptureDevice();
        }
    }
    private void Attach(WasapiCapture capture, string path)
    {
        WaveFileWriter writer;
        try{writer=new WaveFileWriter(path,capture.WaveFormat);}catch{capture.Dispose();throw;}
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        active.Add((capture, writer, path, done));
        capture.DataAvailable += (_, e) =>
        {
            // A paused dictation must not grow the file with silence.
            if (paused) return;
            lock (writer)
            {
                if (done.Task.IsCompleted) return;
                writer.Write(e.Buffer, 0, e.BytesRecorded);
            }
            // Measure outside the writer lock: a slow disk write must never delay the level
            // loop, and the level loop must never delay the audio callback's file write.
            float peak = 0; double squareSum=0; var samples=0;
            if (capture.WaveFormat.BitsPerSample == 32)
            {
                var floating=capture.WaveFormat.Encoding==WaveFormatEncoding.IeeeFloat||capture.WaveFormat is WaveFormatExtensible extensible&&extensible.SubFormat==new Guid("00000003-0000-0010-8000-00aa00389b71");
                for (int i = 0; i + 3 < e.BytesRecorded; i += 4){var sample=floating?BitConverter.ToSingle(e.Buffer,i):BitConverter.ToInt32(e.Buffer,i)/2147483648f;if(float.IsFinite(sample)){peak=Math.Max(peak,Math.Abs(sample));squareSum+=(double)sample*sample;samples++;}}
            }
            else if (capture.WaveFormat.BitsPerSample == 16)
                for (int i = 0; i + 1 < e.BytesRecorded; i += 2) { var sample=BitConverter.ToInt16(e.Buffer, i) / 32768f; peak = Math.Max(peak, Math.Abs(sample)); squareSum+=(double)sample*sample;samples++; }
            // RMS reflects sustained speech rather than a single click. The square-root
            // response makes quiet natural speech visible without letting a peak pin the UI.
            var rms=samples==0?0:Math.Sqrt(squareSum/samples);
            Level?.Invoke(Math.Clamp((float)(Math.Sqrt(rms)*2.2),0,1));
        };
        capture.RecordingStopped += (_, e) =>
        {
            lock (writer) { writer.Flush(); done.TrySetResult(); }
            if (e.Exception is not null && !stopping) Faulted?.Invoke("Recording device was disconnected. Your captured audio can still be recovered.");
        };
    }
    public Task StopAsync()=>stopTask??=StopCoreAsync();
    private async Task StopCoreAsync()
    {
        if (active.Count == 0) { paused = false; return; }
        paused = false;
        stopping = true;
        foreach (var item in active) item.Capture.StopRecording();
        var captured=active.ToArray();var finalPath=destination;
        try{await Task.WhenAll(captured.Select(i => i.Done.Task)).WaitAsync(TimeSpan.FromSeconds(8));}
        catch(TimeoutException){System.Diagnostics.Debug.WriteLine("Audio capture did not stop within 8 s; mixing the audio that was written.");}
        finally{foreach (var item in captured) { item.Capture.Dispose(); item.Writer.Dispose(); }active.Clear();}
        var paths = captured.Select(i => i.Path).ToArray();
        try
        {
            await Task.Run(() =>
            {
                var readers = paths.Select(p => new AudioFileReader(p)).ToArray();
                try
                {
                    var sources = readers.Select(r => AudioFiles.Mono16k(r)).ToArray();
                    ISampleProvider mixed = sources.Length == 1 ? sources[0] : new MixingSampleProvider(sources);
                    WaveFileWriter.CreateWaveFile16(finalPath!, mixed);
                }
                finally { foreach (var r in readers) r.Dispose(); }
            });
        }
        finally { foreach (var p in paths) File.Delete(p); }
    }
    private void DisposeActive()
    {
        stopping = true;
        foreach (var item in active) { item.Capture.Dispose(); lock(item.Writer){item.Done.TrySetResult();item.Writer.Dispose();} File.Delete(item.Path); }
        active.Clear();
    }
    public void Dispose() { DisposeActive(); devices.UnregisterEndpointNotificationCallback(this); devices.Dispose(); }
    public void OnDeviceStateChanged(string deviceId, DeviceState newState) => DevicesChanged?.Invoke();
    public void OnDeviceAdded(string pwstrDeviceId) => DevicesChanged?.Invoke();
    public void OnDeviceRemoved(string deviceId) => DevicesChanged?.Invoke();
    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId) => DevicesChanged?.Invoke();
    public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
}
public static class AudioFiles
{
    public static (TimeSpan Duration,double Rms,float Peak) Analyze(string wave,CancellationToken token)
    {
        using var reader=new AudioFileReader(wave);var buffer=new float[16384];long count=0;double squareSum=0;float peak=0;int read;
        while((read=reader.Read(buffer,0,buffer.Length))>0)
        {
            token.ThrowIfCancellationRequested();
            for(int i=0;i<read;i++)
            {
                var sample=buffer[i];
                // A device that delivers a value that is not a number must not turn the
                // measurement into a number that is not a number.
                if(!float.IsFinite(sample))continue;
                squareSum+=(double)sample*sample;peak=Math.Max(peak,Math.Abs(sample));
            }
            count+=read;
        }
        return(reader.TotalTime,count==0?0:Math.Sqrt(squareSum/count),peak);
    }
    /// <summary>The gentle gain used by normalization; 1 means leave the samples alone.</summary>
    internal static float GainFor(float peak,double rms)
    {
        var gain=1f;
        if(peak<.25f)gain=Math.Min(4f,.7f/peak);
        if(rms>0&&rms<.02)gain=Math.Max(gain,(float)Math.Min(4,.06/rms));
        return gain;
    }

    /// <summary>Outcome of the single-pass preparation (duration and level of the source).</summary>
    public readonly record struct PreparedAudio(bool Written,TimeSpan Duration,float Peak,double Rms,bool SpeechDetected);

    /// <summary>
    /// One analysis pass (frame levels, peak, RMS) and one write pass that applies the
    /// silence trim and the gentle gain together. Replaces the former analyze + trim +
    /// normalize chain (four full reads) with two, and never leaves a stray trim copy.
    /// </summary>
    public static PreparedAudio Prepare(string source,string destination,CancellationToken token)
    {
        const int rate=16000;
        var frame=SilenceTrim.FrameSize(rate);
        var levels=new List<double>();
        long totalSamples=0;
        double squareSum=0;
        float peak=0;
        using(var reader=new AudioFileReader(source))
        {
            var provider=Mono16k(reader);
            var buffer=new float[16384];
            var frameSum=0d;var inFrame=0;int read;
            while((read=provider.Read(buffer,0,buffer.Length))>0)
            {
                token.ThrowIfCancellationRequested();
                for(var index=0;index<read;index++)
                {
                    var sample=buffer[index];
                    if(!float.IsFinite(sample))sample=0f;
                    var magnitude=Math.Abs(sample);
                    if(magnitude>peak)peak=magnitude;
                    squareSum+=(double)sample*sample;
                    frameSum+=(double)sample*sample;
                    inFrame++;totalSamples++;
                    if(inFrame==frame){levels.Add(Math.Sqrt(frameSum/frame));frameSum=0;inFrame=0;}
                }
            }
            if(inFrame>0)levels.Add(Math.Sqrt(frameSum/inFrame));
        }
        var duration=TimeSpan.FromSeconds(totalSamples/(double)rate);
        var rms=totalSamples==0?0:Math.Sqrt(squareSum/totalSamples);
        if(duration.TotalMilliseconds<250||peak<.002f)return new(false,duration,peak,rms,false);
        var plan=SilenceTrim.PlanFromLevels(levels,rate,(int)Math.Min(totalSamples,int.MaxValue));
        var gain=GainFor(peak,rms);
        if(!plan.Trimmed&&gain<1.15f)return new(false,duration,peak,rms,plan.SpeechDetected);
        using(var reader=new AudioFileReader(source))
        {
            var provider=Mono16k(reader);
            var buffer=new float[16384];
            long skipped=0;
            while(skipped<plan.StartSample)
            {
                token.ThrowIfCancellationRequested();
                var read=provider.Read(buffer,0,(int)Math.Min(buffer.Length,plan.StartSample-skipped));
                if(read<=0)break;
                skipped+=read;
            }
            WaveFileWriter.CreateWaveFile16(destination,new BoundedSamples(provider,plan.LengthSamples,gain));
        }
        return new(true,duration,peak,rms,plan.SpeechDetected);
    }

    /// <summary>
    /// Gentle gain for quiet or mumbled speech before Whisper. Returns false when the
    /// level is already fine, so normal recordings stay bit-identical.
    /// </summary>
    public static bool Normalize(string source,string destination,CancellationToken token)
    {
        using var reader=new AudioFileReader(source);
        if(reader.WaveFormat.SampleRate!=16000||reader.WaveFormat.Channels!=1)return false;
        var buffer=new float[16384];var samples=new List<float>();int read;float peak=0;double squareSum=0;
        while((read=reader.Read(buffer,0,buffer.Length))>0)
        {
            token.ThrowIfCancellationRequested();
            for(var i=0;i<read;i++)
            {
                var sample=buffer[i];
                if(!float.IsFinite(sample))sample=0;
                peak=Math.Max(peak,Math.Abs(sample));
                squareSum+=(double)sample*sample;
                samples.Add(sample);
            }
        }
        if(samples.Count==0||peak<1e-4f)return false;
        var rms=Math.Sqrt(squareSum/samples.Count);
        var gain=GainFor(peak,rms);
        if(gain<1.15f)return false;
        for(var i=0;i<samples.Count;i++)samples[i]=Math.Clamp(samples[i]*gain,-1f,1f);
        WaveFileWriter.CreateWaveFile16(destination,new FloatSampleProvider(samples.ToArray(),16000));
        return true;
    }
    public static ISampleProvider Mono16k(ISampleProvider input)
    {
        if (input.WaveFormat.Channels == 2) input = new StereoToMonoSampleProvider(input);
        else if (input.WaveFormat.Channels != 1) throw new InvalidDataException("This audio stream has unsupported channel routing. Convert it with the bundled decoder.");
        return input.WaveFormat.SampleRate == 16000 ? input : new SpeechResampler(input);
    }
    /// <summary>Bounded captured WAV conversion through the existing native C# speech resampler; no decoder process.</summary>
    public static async Task ConvertCapturedWaveAsync(string input,string output,CancellationToken token)
    {
        var needsDecoder=await Task.Run(()=>
        {
            using var reader=new AudioFileReader(input);if(reader.WaveFormat.Channels>2)return true;
            WaveFileWriter.CreateWaveFile16(output,new CancellableSamples(Mono16k(reader),token));return false;
        },token);
        if(needsDecoder)await ConvertAsync(input,output,token);
    }
    private sealed class CancellableSamples(ISampleProvider source,CancellationToken token):ISampleProvider
    {
        public WaveFormat WaveFormat=>source.WaveFormat;
        public int Read(float[] buffer,int offset,int count){token.ThrowIfCancellationRequested();var read=source.Read(buffer,offset,count);for(var i=offset;i<offset+read;i++)if(!float.IsFinite(buffer[i]))buffer[i]=0;return read;}
    }
    public static async Task ConvertAsync(string input, string output, CancellationToken token)
    {
        var ffmpeg = Path.Combine(AppContext.BaseDirectory, "native", "ffmpeg.exe");
        if (!File.Exists(ffmpeg)) throw new FileNotFoundException("The bundled media decoder is missing. Reinstall Klang.");
        var start = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var arg in new[] { "-nostdin", "-v", "error", "-y", "-i", input, "-vn", "-ac", "1", "-ar", "16000", "-c:a", "pcm_s16le", output }) start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync(token); var stdout = process.StandardOutput.ReadToEndAsync(token);
        try { await process.WaitForExitAsync(token); await Task.WhenAll(error, stdout); }
        catch { if (!process.HasExited) process.Kill(true); throw; }
        if (process.ExitCode != 0) throw new InvalidDataException("This media file could not be decoded. It may be damaged, encrypted, or have no audio track.");
    }
    public static TimeSpan Duration(string wave) { using var reader = new WaveFileReader(wave); return reader.TotalTime; }

    /// <summary>
    /// Removes leading and trailing silence from a recording. The file is streamed twice so a
    /// long recording never has to be held in memory, and an internal pause is never touched.
    /// </summary>
    public static bool TrimSilence(string source, string destination, CancellationToken token = default)
    {
        const int rate = 16000;
        var frame = SilenceTrim.FrameSize(rate);
        var levels = new List<double>();
        long totalSamples = 0;
        using (var reader = new AudioFileReader(source))
        {
            var provider = Mono16k(reader);
            var buffer = new float[16384];
            var squareSum = 0d;
            var inFrame = 0;
            int read;
            while ((read = provider.Read(buffer, 0, buffer.Length)) > 0)
            {
                token.ThrowIfCancellationRequested();
                for (var index = 0; index < read; index++)
                {
                    var sample = buffer[index];
                    // A broken capture can deliver a value that is not a number. It carries no
                    // sound and must not poison the level measurement.
                    if (!float.IsFinite(sample)) sample = 0f;
                    squareSum += (double)sample * sample;
                    inFrame++;
                    totalSamples++;
                    if (inFrame == frame)
                    {
                        levels.Add(Math.Sqrt(squareSum / frame));
                        squareSum = 0;
                        inFrame = 0;
                    }
                }
            }
            if (inFrame > 0) levels.Add(Math.Sqrt(squareSum / inFrame));
        }
        var plan = SilenceTrim.PlanFromLevels(levels, rate, (int)Math.Min(totalSamples, int.MaxValue));
        // Nothing worth keeping away: no file is written, so the caller keeps the original.
        // The former copy left a stale .trim.wav behind whenever the caller discarded it.
        if (!plan.Trimmed) return false;

        using (var reader = new AudioFileReader(source))
        {
            var provider = Mono16k(reader);
            var buffer = new float[16384];
            // Skip exactly StartSample samples. Skipping whole buffers overshot by up to
            // one buffer (~1 s) and cut the first spoken words.
            long skipped = 0;
            while (skipped < plan.StartSample)
            {
                var read = provider.Read(buffer, 0, (int)Math.Min(buffer.Length, plan.StartSample - skipped));
                if (read <= 0) break;
                skipped += read;
            }
            // The kept range streams straight into the writer: a long recording is never
            // held twice in memory as a list plus its final array.
            // The result is written through the same 16 bit path the recorder uses, so the
            // trimmed file has exactly the format the speech engine expects.
            WaveFileWriter.CreateWaveFile16(destination, new BoundedSamples(provider, plan.LengthSamples));
        }
        return true;
    }

    /// <summary>Forwards a bounded number of samples and replaces non-finite values with silence.</summary>
    private sealed class BoundedSamples(ISampleProvider source, long limit, float gain = 1f) : ISampleProvider
    {
        private long written;
        public WaveFormat WaveFormat => source.WaveFormat;
        public int Read(float[] buffer, int offset, int count)
        {
            var wanted = (int)Math.Min(count, limit - written);
            if (wanted <= 0) return 0;
            var read = source.Read(buffer, offset, wanted);
            for (var index = offset; index < offset + read; index++)
            {
                var sample = buffer[index];
                buffer[index] = float.IsFinite(sample) ? Math.Clamp(sample * gain, -1f, 1f) : 0f;
            }
            written += read;
            return read;
        }
    }

    /// <summary>Feeds a buffer of mono samples to the wave writer.</summary>
    private sealed class FloatSampleProvider(float[] samples, int rate) : ISampleProvider
    {
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(rate, 1);
        private int position;
        public int Read(float[] buffer, int offset, int count)
        {
            var available = Math.Min(count, samples.Length - position);
            if (available <= 0) return 0;
            Array.Copy(samples, position, buffer, offset, available);
            position += available;
            return available;
        }
    }
}
// Sinc conversion retains the upper speech band; the generic two-filter interpolator attenuates sibilants.
internal sealed class SpeechResampler : ISampleProvider
{
    private readonly ISampleProvider source;
    private readonly NAudio.Dsp.WdlResampler resampler=new();
    public WaveFormat WaveFormat {get;}=WaveFormat.CreateIeeeFloatWaveFormat(16000,1);
    public SpeechResampler(ISampleProvider source)
    {
        this.source=source;resampler.SetMode(false,0,true,64,32);resampler.SetFeedMode(false);resampler.SetRates(source.WaveFormat.SampleRate,16000);
    }
    public int Read(float[] buffer,int offset,int count)
    {
        var required=resampler.ResamplePrepare(count,1,out var input,out var start);
        var available=source.Read(input,start,required);
        return resampler.ResampleOut(buffer,offset,available,count,1);
    }
}
public sealed class AudioDucker : IDisposable
{
    private MMDevice? device;
    private float previous;
    private readonly string recoveryPath = Path.Combine(Brand.DataRoot, "volume-recovery.txt");
    public void Recover()
    {
        if (!File.Exists(recoveryPath)) return;
        var lines = File.ReadAllLines(recoveryPath);
        try
        {
            using var enumerator = new MMDeviceEnumerator(); using var endpoint = enumerator.GetDevice(lines[0]);
            endpoint.AudioEndpointVolume.MasterVolumeLevelScalar = float.Parse(lines[1], System.Globalization.CultureInfo.InvariantCulture);
        }
        finally { File.Delete(recoveryPath); }
    }
    public void Begin()
    {
        if (device is not null) return;
        using var enumerator = new MMDeviceEnumerator(); device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        previous = device.AudioEndpointVolume.MasterVolumeLevelScalar;
        File.WriteAllLines(recoveryPath, [device.ID, previous.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
        device.AudioEndpointVolume.MasterVolumeLevelScalar = previous * .25f;
    }
    public void Dispose()
    {
        if (device is null) return;
        try { device.AudioEndpointVolume.MasterVolumeLevelScalar = previous; File.Delete(recoveryPath); }
        finally { device.Dispose(); device = null; }
    }
}
