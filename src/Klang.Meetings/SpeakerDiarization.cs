using SherpaOnnx;
using Klang.Core;
namespace Klang.Meetings;
public sealed class SpeakerDiarization : ISpeakerDiarizationService, IDisposable
{
    private SpeakerEmbeddingExtractor? extractor;
    private readonly List<float[]> centroids=[];
    /// <remarks>
    /// Reads only the requested segment from disk instead of the whole recording, so a
    /// long meeting keeps a flat memory profile. Requires the mono 16-bit/float WAV the
    /// capture and transcription paths already produce.
    /// </remarks>
    public Task<IReadOnlyList<TranscriptSegment>> LabelAsync(string wave,IReadOnlyList<TranscriptSegment> segments,string model,CancellationToken token)=>Task.Run<IReadOnlyList<TranscriptSegment>>(()=>
    {
        using var reader=new NAudio.Wave.AudioFileReader(wave);
        if(reader.WaveFormat.Channels!=1)throw new InvalidDataException("Speaker diarization requires mono audio.");
        if(reader.WaveFormat.Encoding!=NAudio.Wave.WaveFormatEncoding.IeeeFloat)throw new InvalidDataException("Speaker diarization requires 32-bit float audio.");
        extractor ??= new SpeakerEmbeddingExtractor(new SpeakerEmbeddingExtractorConfig { Model=model,NumThreads=2,Debug=0,Provider="cpu" });
        var sampleRate=reader.WaveFormat.SampleRate;
        var block=new float[8192];
        var output=new List<TranscriptSegment>();
        foreach(var segment in segments)
        {
            token.ThrowIfCancellationRequested();
            var start=Math.Clamp(segment.Start.TotalSeconds,0,reader.TotalTime.TotalSeconds);
            var end=Math.Clamp(segment.End.TotalSeconds,start,reader.TotalTime.TotalSeconds);
            if(end-start<1){output.Add(segment with {Speaker="Unknown speaker"});continue;}
            reader.CurrentTime=TimeSpan.FromSeconds(start);
            using var stream=extractor.CreateStream();
            var remaining=(long)((end-start)*sampleRate);
            while(remaining>0)
            {
                token.ThrowIfCancellationRequested();
                var read=reader.Read(block,0,(int)Math.Min(block.Length,remaining));
                if(read<=0)break;
                stream.AcceptWaveform(sampleRate,block[..read]);
                remaining-=read;
            }
            stream.InputFinished();
            if(!extractor.IsReady(stream)){output.Add(segment with {Speaker="Unknown speaker"});continue;}
            var embedding=extractor.Compute(stream);Normalize(embedding);
            var scores=centroids.Select(x=>x.Zip(embedding,(a,b)=>a*b).Sum()).ToArray();
            var best=scores.Length==0?-1:Array.IndexOf(scores,scores.Max());
            if(best<0||scores[best]<.65f){best=centroids.Count;centroids.Add(embedding);}
            else {for(int j=0;j<embedding.Length;j++)centroids[best][j]=.8f*centroids[best][j]+.2f*embedding[j];Normalize(centroids[best]);}
            output.Add(segment with {Speaker=$"Speaker {best+1}"});
        }
        return output;
    },token);
    private static void Normalize(float[] values){var length=Math.Sqrt(values.Sum(x=>(double)x*x));if(length>0)for(int i=0;i<values.Length;i++)values[i]/=(float)length;}
    public void Dispose(){extractor?.Dispose();}
}
