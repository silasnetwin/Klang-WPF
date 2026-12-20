using System.Threading.Channels;
using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Klang.Audio;
using Klang.Core;

namespace Klang.Meetings;

public sealed record AudioChunk(string Path, TimeSpan Offset, string Source);
public interface IMeetingCapture:IDisposable
{
    System.Threading.Channels.ChannelReader<AudioChunk> Chunks {get;}
    TimeSpan Elapsed {get;}
    bool IsPaused {get;}
    bool IsCapturing {get;}
    event Action<string>? Error;
    void Start(CaptureMode mode,string? deviceId);
    Task PauseAsync();
    void Resume();
    Task StopAsync();
}
public sealed class MeetingCapture : IMeetingCapture
{
    private readonly List<Track> tracks=[];
    private readonly Channel<AudioChunk> chunks=Channel.CreateBounded<AudioChunk>(new BoundedChannelOptions(8) { SingleReader=true,FullMode=BoundedChannelFullMode.Wait });
    private readonly string directory;
    private readonly Stopwatch clock=new();
    public bool IsPaused {get;private set;}
    public bool IsCapturing=>tracks.Any(x=>x.IsRunning);
    public TimeSpan Elapsed=>clock.Elapsed;
    public ChannelReader<AudioChunk> Chunks => chunks.Reader;
    public event Action<float>? Level;
    public event Action<string>? Error;
    public MeetingCapture(string directory) {this.directory=directory;}
    public void Start(CaptureMode mode,string? deviceId)
    {
        if(tracks.Count!=0)throw new InvalidOperationException("Meeting capture already started.");
        using var devices=new MMDeviceEnumerator();
        try
        {
            if(mode is CaptureMode.Microphone or CaptureMode.Both)
            {
                using var device=deviceId is null?devices.GetDefaultAudioEndpoint(DataFlow.Capture,Role.Communications):devices.GetDevice(deviceId);
                tracks.Add(new Track(new WasapiCapture(device),"Microphone",directory,chunks.Writer,x=>Level?.Invoke(x),x=>Error?.Invoke(x),()=>clock.Elapsed));
            }
            if(mode is CaptureMode.System or CaptureMode.Both)tracks.Add(new Track(new WasapiLoopbackCapture(),"System audio",directory,chunks.Writer,x=>Level?.Invoke(x),x=>Error?.Invoke(x),()=>clock.Elapsed));
            clock.Restart();foreach(var track in tracks)track.Start();
        }
        catch {Dispose();throw;}
    }
    public async Task PauseAsync(){if(IsPaused)return;clock.Stop();foreach(var track in tracks)await track.StopAsync();IsPaused=true;}
    public void Resume(){if(!IsPaused)return;clock.Start();foreach(var track in tracks)track.Start();IsPaused=false;}
    public async Task StopAsync()
    {
        clock.Stop();
        foreach(var track in tracks)await track.StopAsync();
        // The writers must finish before the reader sees the channel complete.
        foreach(var track in tracks)await track.DrainAsync();
        chunks.Writer.TryComplete();
    }
    public void Dispose(){clock.Stop();foreach(var track in tracks)track.Dispose();tracks.Clear();chunks.Writer.TryComplete();while(chunks.Reader.TryRead(out var chunk)){try{File.Delete(chunk.Path);}catch(IOException){}}}
    private sealed class Track : IDisposable
    {
        private readonly WasapiCapture capture;
        private readonly MeetingChunkWriter writer;
        private TaskCompletionSource stopped=new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly MemoryStream buffer=new();
        private TimeSpan offset;
        private readonly Func<TimeSpan> clock;
        private volatile bool running, disposed;
        public bool IsRunning=>running;
        private readonly int chunkSize;
        private readonly Action<string> error;
        private bool stopping;
        public Track(WasapiCapture capture,string source,string directory,ChannelWriter<AudioChunk> output,Action<float> level,Action<string> error,Func<TimeSpan> clock)
        {
            this.error=error;this.clock=clock;this.capture=capture;chunkSize=capture.WaveFormat.AverageBytesPerSecond*5;
            // Disk writes happen on this worker: the WASAPI callback only copies bytes.
            writer=new MeetingChunkWriter(directory,source,capture.WaveFormat,output,error);
            capture.DataAvailable+=(_,e)=>
            {
                lock(buffer)
                {
                    if(disposed)return;
                    if(buffer.Length==0)offset=TimeSpan.FromSeconds(Math.Max(0,clock().TotalSeconds-e.BytesRecorded/(double)capture.WaveFormat.AverageBytesPerSecond));
                    buffer.Write(e.Buffer,0,e.BytesRecorded);
                    if(capture.WaveFormat.BitsPerSample==32&&e.BytesRecorded>=4)level(Math.Clamp(Math.Abs(BitConverter.ToSingle(e.Buffer,0)),0,1));
                    if(buffer.Length>=chunkSize)Flush();
                }
            };
            capture.RecordingStopped+=(_,e)=>{lock(buffer){if(!disposed)Flush();}if(e.Exception is not null&&!stopping)error("An audio device disconnected. Stop the meeting to finish processing the captured audio.");running=false;stopped.TrySetResult();};
        }
        private void Flush()
        {
            if(buffer.Length==0)return;
            var data=buffer.ToArray();
            var at=offset;
            buffer.SetLength(0);
            if(!writer.TryEnqueue(data,at))error("Audio cannot be written fast enough. Recording is stopping.");
        }
        public void Start(){if(running)throw new InvalidOperationException("Track is already recording.");stopping=false;stopped=new(TaskCreationOptions.RunContinuationsAsynchronously);running=true;try{capture.StartRecording();}catch{running=false;throw;}}
        public async Task StopAsync(){if(!running)return;stopping=true;capture.StopRecording();await stopped.Task.WaitAsync(TimeSpan.FromSeconds(8));}
        /// <summary>Waits until every queued chunk is on disk. Called once, at the final stop.</summary>
        public async Task DrainAsync()
        {
            writer.Complete();
            try { await writer.Completion.WaitAsync(TimeSpan.FromSeconds(8)); }
            catch (TimeoutException) { error("Writing the meeting audio did not finish in time."); }
        }
        public void Dispose(){lock(buffer){disposed=true;}capture.Dispose();buffer.Dispose();writer.Complete();}
    }
}

public interface ISpeakerDiarizationService
{
    Task<IReadOnlyList<TranscriptSegment>> LabelAsync(string wave,IReadOnlyList<TranscriptSegment> segments,string model,CancellationToken token);
}
public sealed class MeetingDocument
{
    public string Title {get;set;}="Meeting";
    public DateTimeOffset Date {get;set;}=DateTimeOffset.Now;
    public TimeSpan Duration {get;set;}
    public List<TranscriptSegment> Segments {get;}=[];
    public string Summary {get;set;}="";
    public void Rename(string oldName,string newName){for(int i=0;i<Segments.Count;i++)if(Segments[i].Speaker==oldName)Segments[i]=Segments[i] with {Speaker=newName};}
    public string Text(bool markdown=false)=>$"{(markdown?"# ":"")}{Title}\n{Date:g} · {Duration:g}\nParticipants: {string.Join(", ",Segments.Select(x=>x.Speaker).Where(x=>x.Length>0).Distinct())}\n\n"+string.Join("\n\n",Segments.OrderBy(x=>x.Start).Select(x=>$"[{x.Start:hh\\:mm\\:ss}] {x.Speaker}\n{x.Text}"))+(Summary.Length>0?"\n\nSummary\n"+Summary:"");
}
