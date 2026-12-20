using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Klang.Core;
using Klang.Models;
using Klang.Transcription;

internal static class SpeechBenchmark
{
    public static async Task RunAsync(string[] args)
    {
        if (args.Length != 4) throw new ArgumentException("--benchmark input.wav report.json model-id language");
        using var manager = new ModelManager();
        var model = manager.Catalog.Single(item => item.Id == args[2]);
        if (!manager.IsInstalled(model)) throw new InvalidOperationException("Install the model before benchmarking.");
        await manager.EnsureVerifiedAsync(model, CancellationToken.None);
        using ITranscriptionEngine engine = model.Engine switch
        {
            "NeMo-Speech.cpp" => new ParakeetEngine(),
            "Qwen3-ASR" => new QwenEngine(),
            _ => new WhisperEngine()
        };
        if (engine is WhisperEngine whisperEngine)
            whisperEngine.ConfigureBackend(
                Environment.GetEnvironmentVariable("KLANG_BENCH_GPU") == "1" ? ProcessingDevice.Gpu : ProcessingDevice.Cpu,
                4,
                Environment.GetEnvironmentVariable("KLANG_BENCH_FAST") == "1");
        var clock = Stopwatch.StartNew();
        await engine.WarmAsync(manager.PathFor(model), CancellationToken.None);
        var loadMs = clock.Elapsed.TotalMilliseconds;
        var runs = new List<object>();
        using var process = Process.GetCurrentProcess();
        for (var repetition = 0; repetition < 3; repetition++)
        {
            var cpu = process.TotalProcessorTime;
            clock.Restart();
            var prompt = Environment.GetEnvironmentVariable("KLANG_BENCH_PROMPT") ?? "";
            var result = await engine.TranscribeAsync(args[0], manager.PathFor(model), args[3], prompt, true, CancellationToken.None);
            var elapsed = clock.Elapsed.TotalMilliseconds;
            process.Refresh();
            if (string.IsNullOrWhiteSpace(result.Text)) throw new InvalidDataException("Empty benchmark transcript.");
            runs.Add(new { elapsedMs = elapsed, text = result.Text, audioSeconds = result.Duration.TotalSeconds,
                cpuMs = (process.TotalProcessorTime - cpu).TotalMilliseconds, workingSetBytes = process.WorkingSet64 });
        }
        await File.WriteAllTextAsync(args[1], JsonSerializer.Serialize(new
        {
            testedAt = DateTimeOffset.UtcNow, model = model.Id, language = args[3], inputSha256 =
                Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(await File.ReadAllBytesAsync(args[0]))),
            loadMs, runs, limitations = "File recognition only. Working set and CPU exclude child processes. First load may use the OS file cache."
        }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
