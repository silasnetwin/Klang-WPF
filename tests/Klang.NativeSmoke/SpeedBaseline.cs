using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using Klang.Core;
using Klang.Models;
using Klang.Transcription;
using Klang.WindowsIntegration;

namespace Klang.NativeSmoke;

/// <summary>
/// Local, repeatable speed baseline for every installed speech model on this PC.
/// Recognition only: no microphone, insertion or UI. The JSON report stays on disk;
/// nothing is sent anywhere.
/// </summary>
internal static class SpeedBaseline
{
    private sealed record Fixture(string Name, string Path, double Seconds, string Sha256);
    private sealed class FloatProvider(float[] samples, int rate) : NAudio.Wave.ISampleProvider
    {
        private int position;
        public NAudio.Wave.WaveFormat WaveFormat { get; } = NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(rate, 1);
        public int Read(float[] buffer, int offset, int count)
        {
            var available = Math.Min(count, samples.Length - position);
            if (available <= 0) return 0;
            Array.Copy(samples, position, buffer, offset, available);
            position += available;
            return available;
        }
    }

    internal static async Task RunAsync(string[] args)
    {
        var reportPath = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
        var cpuOnly = args.Contains("--cpu");
        var runs = Math.Clamp(IntOption(args, "--runs=", 2), 1, 5);
        var threadCounts = (Option(args, "--threads=") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(value => int.TryParse(value, out var threads) ? threads : 0).Where(threads => threads > 0).Distinct().Order().ToArray();
        var fixtureDirectory = Option(args, "--fixtures=") ?? Path.Combine(Path.GetDirectoryName(reportPath)!, "speed-fixtures");
        var baseWave = Option(args, "--base=") ?? Path.GetFullPath(Path.Combine("third_party", "whisper.cpp", "samples", "jfk.wav"));
        if (!File.Exists(baseWave)) throw new FileNotFoundException("The public reference WAV was not found. Run from the repository root or pass --base=path.", baseWave);
        var fixtures = EnsureFixtures(fixtureDirectory, baseWave);

        var hardware = HardwareDetector.Detect();
        using var manager = new ModelManager();
        var wanted = Option(args, "--models=")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var models = manager.Catalog
            .Where(model => IsSpeech(model) && manager.IsInstalled(model)
                && (wanted is null || wanted.Contains(model.Id, StringComparer.OrdinalIgnoreCase)))
            .ToArray();
        var rows = new List<object>();
        using var process = Process.GetCurrentProcess();
        foreach (var model in models)
        {
            if (model.Engine == "Qwen3-ASR" && !QwenEngine.RuntimeAvailable)
            {
                rows.Add(new { id = model.Id, engine = model.Engine, skipped = "Qwen runtime not packaged" });
                continue;
            }
            ITranscriptionEngine? engine = null;
            try
            {
                engine = model.Engine switch
                {
                    "NeMo-Speech.cpp" => new ParakeetEngine(),
                    "Qwen3-ASR" => new QwenEngine(),
                    _ => new WhisperEngine()
                };
                var whisper = engine as WhisperEngine;
                if (whisper is not null)
                    whisper.ConfigureBackend(cpuOnly ? ProcessingDevice.Cpu : ProcessingDevice.Automatic, 0, fastDecoding: true);
                if (engine is ParakeetEngine parakeet) parakeet.CpuThreads = 4;
                var modelPath = manager.PathFor(model);
                var loadClock = Stopwatch.StartNew();
                await engine.WarmAsync(modelPath, default);
                loadClock.Stop();
                var backend = engine is WhisperEngine configuredWhisper
                    ? (configuredWhisper.UsingGpu == true ? "GPU" : "CPU")
                    : "CPU";
                // One warm-up call is excluded from the measurements.
                await engine.TranscribeAsync(fixtures[0].Path, modelPath, "en", "", true, default);
                var measured = new List<object>();
                foreach (var fixture in fixtures)
                {
                    var elapsed = new List<double>();
                    var cpu = new List<double>();
                    for (var run = 0; run < runs; run++)
                    {
                        process.Refresh();
                        var before = process.TotalProcessorTime;
                        var clock = Stopwatch.StartNew();
                        await engine.TranscribeAsync(fixture.Path, modelPath, "en", "", true, default);
                        clock.Stop();
                        process.Refresh();
                        elapsed.Add(clock.Elapsed.TotalMilliseconds);
                        cpu.Add((process.TotalProcessorTime - before).TotalMilliseconds);
                    }
                    elapsed.Sort();
                    var median = elapsed[elapsed.Count / 2];
                    measured.Add(new
                    {
                        fixture = fixture.Name,
                        audioSeconds = fixture.Seconds,
                        runsMs = elapsed.Select(value => Math.Round(value, 1)).ToArray(),
                        medianMs = Math.Round(median, 1),
                        realtimeFactor = Math.Round(fixture.Seconds / (median / 1000), 2),
                        cpuMs = Math.Round(cpu[cpu.Count / 2], 1),
                        workingSetBytes = process.WorkingSet64,
                        peakWorkingSetBytes = process.PeakWorkingSet64,
                        vramBytes = VramForProcess(process.Id)
                    });
                }
                // Optional thread sweep on the longest fixture: the cap should follow data.
                var sweeps = new List<object>();
                if (whisper is not null && threadCounts.Length > 0)
                {
                    var fixture = fixtures[^1];
                    foreach (var threads in threadCounts)
                    {
                        whisper.ConfigureBackend(cpuOnly ? ProcessingDevice.Cpu : ProcessingDevice.Automatic, threads, fastDecoding: true);
                        await engine.TranscribeAsync(fixture.Path, modelPath, "en", "", true, default);
                        var elapsed = new List<double>();
                        var cpu = new List<double>();
                        for (var run = 0; run < runs; run++)
                        {
                            process.Refresh();
                            var before = process.TotalProcessorTime;
                            var clock = Stopwatch.StartNew();
                            await engine.TranscribeAsync(fixture.Path, modelPath, "en", "", true, default);
                            clock.Stop();
                            process.Refresh();
                            elapsed.Add(clock.Elapsed.TotalMilliseconds);
                            cpu.Add((process.TotalProcessorTime - before).TotalMilliseconds);
                        }
                        elapsed.Sort();
                        var median = elapsed[elapsed.Count / 2];
                        sweeps.Add(new { threads, fixture = fixture.Name, runsMs = elapsed.Select(value => Math.Round(value, 1)).ToArray(), medianMs = Math.Round(median, 1), realtimeFactor = Math.Round(fixture.Seconds / (median / 1000), 2), cpuMs = Math.Round(cpu[cpu.Count / 2], 1) });
                        Console.WriteLine($"  threads {threads,2}: {median,8:0} ms  {fixture.Seconds / (median / 1000),6:0.00}x realtime");
                    }
                    whisper.ConfigureBackend(cpuOnly ? ProcessingDevice.Cpu : ProcessingDevice.Automatic, 0, fastDecoding: true);
                }
                await engine.UnloadAsync(default);
                rows.Add(new
                {
                    id = model.Id, engine = model.Engine, name = model.Name, bytes = model.Bytes,
                    backend, loadMs = Math.Round(loadClock.Elapsed.TotalMilliseconds, 1), runs = measured, threadSweeps = sweeps
                });
                Console.WriteLine($"{model.Id,-22} backend={backend,-4} load={loadClock.Elapsed.TotalMilliseconds,7:0} ms");
                foreach (var entry in measured)
                {
                    var value = entry.GetType().GetProperty("medianMs")!.GetValue(entry);
                    var factor = entry.GetType().GetProperty("realtimeFactor")!.GetValue(entry);
                    var fixture = entry.GetType().GetProperty("fixture")!.GetValue(entry);
                    Console.WriteLine($"  {fixture,-8} {value,8} ms  {factor,6}x realtime");
                }
            }
            catch (Exception error)
            {
                rows.Add(new { id = model.Id, engine = model.Engine, error = error.GetType().Name + ": " + error.Message });
                Console.WriteLine($"{model.Id,-22} FAILED {error.GetType().Name}: {error.Message}");
            }
            finally { engine?.Dispose(); }
        }

        var report = new
        {
            testedAt = DateTimeOffset.UtcNow,
            appVersion = Brand.Version,
            backendRequest = cpuOnly ? "CPU" : "Automatic (GPU when the runtime is present)",
            runs,
            hardware = new
            {
                os = hardware.OperatingSystem,
                logicalProcessors = hardware.LogicalProcessors,
                totalMemoryBytes = hardware.TotalMemoryBytes,
                graphics = hardware.GraphicsAdapter,
                graphicsMemoryBytes = hardware.GraphicsMemoryBytes,
                cudaRuntime = hardware.CudaRuntime,
                vulkanRuntime = hardware.VulkanRuntime
            },
            fixtures = fixtures.Select(fixture => new { fixture.Name, fixture.Seconds, fixture.Sha256 }),
            models = rows,
            limitations = "Recognition only: no microphone, insertion, UI or child processes. One process, warm model per row, one excluded warm-up. realtimeFactor = audio seconds per wall second (higher is better). VRAM is nvidia-smi process memory when available. Fixtures derive from the public whisper.cpp JFK sample."
        };
        await File.WriteAllTextAsync(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("Report: " + reportPath);
    }

    private static bool IsSpeech(ModelDefinition model) =>
        model.Engine is "Whisper" or "NeMo-Speech.cpp" or "Qwen3-ASR";

    /// <summary>4 s, the full 11 s reference and a ~55 s repetition, generated once.</summary>
    private static Fixture[] EnsureFixtures(string directory, string baseWave)
    {
        Directory.CreateDirectory(directory);
        using var reader = new NAudio.Wave.AudioFileReader(baseWave);
        if (reader.WaveFormat.Channels != 1 || reader.WaveFormat.SampleRate != 16_000)
            throw new InvalidDataException("The reference WAV must be 16 kHz mono.");
        var all = new List<float>();
        var buffer = new float[16_384];
        int read;
        while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
            for (var index = 0; index < read; index++) all.Add(buffer[index]);
        if (all.Count == 0) throw new InvalidDataException("The reference WAV is empty.");
        var medium = all.ToArray();
        var shortSamples = medium[..Math.Min(medium.Length, 4 * 16_000)];
        var longSamples = new List<float>();
        while (longSamples.Count < 55 * 16_000) longSamples.AddRange(medium);
        var definitions = new (string Name, float[] Samples)[] { ("short", shortSamples), ("medium", medium), ("long", longSamples.ToArray()) };
        return definitions.Select(definition =>
        {
            var path = Path.Combine(directory, definition.Name + ".wav");
            NAudio.Wave.WaveFileWriter.CreateWaveFile16(path, new FloatProvider(definition.Samples, 16_000));
            var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
            return new Fixture(definition.Name, path, definition.Samples.Length / 16_000d, hash);
        }).ToArray();
    }

    /// <summary>Per-process GPU memory from nvidia-smi, or null when it is not available.</summary>
    private static long? VramForProcess(int pid)
    {
        try
        {
            var start = new ProcessStartInfo("nvidia-smi", "--query-compute-apps=pid,used_memory --format=csv,noheader,nounits")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            using var process = Process.Start(start);
            if (process is null) return null;
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(4000);
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = line.Split(',', StringSplitOptions.TrimEntries);
                if (parts.Length == 2 && int.TryParse(parts[0], out var owner) && owner == pid && long.TryParse(parts[1], out var mib))
                    return mib * 1024 * 1024;
            }
            return null;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException) { return null; }
    }

    private static string? Option(string[] args, string prefix) =>
        args.FirstOrDefault(arg => arg.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];

    private static int IntOption(string[] args, string prefix, int fallback) =>
        int.TryParse(Option(args, prefix), out var value) ? value : fallback;
}
