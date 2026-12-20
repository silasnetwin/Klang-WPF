using System.Diagnostics;
using System.Text;
using Klang.Core;

namespace Klang.Enhancement;

public sealed record CliResult(int ExitCode, string StandardOutput, string StandardError);

/// <summary>
/// Runs one external CLI without a shell. Arguments are passed as a list, output is
/// bounded, and a timeout or cancellation kills the whole process tree.
/// </summary>
public static class CliRunner
{
    private const int MaxOutputChars = 1024 * 1024;

    public static async Task<CliResult> RunAsync(string executable, IReadOnlyList<string> arguments, string? stdin, TimeSpan timeout, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(executable)) throw new ArgumentException("No CLI executable configured.", nameof(executable));
        var start = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = stdin is not null,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = new Process { StartInfo = start };
        try
        {
            if (!process.Start()) throw new InvalidOperationException("The CLI could not be started.");
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            throw new InvalidOperationException($"The CLI '{executable}' could not be started. Check the command in the settings.", exception);
        }
        var output = ReadBoundedAsync(process.StandardOutput);
        var errorOutput = ReadBoundedAsync(process.StandardError);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        try
        {
            if (stdin is not null)
            {
                await process.StandardInput.WriteAsync(stdin.AsMemory(), deadline.Token);
                await process.StandardInput.FlushAsync(deadline.Token);
                process.StandardInput.Close();
            }
            await process.WaitForExitAsync(deadline.Token);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(true); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
            try { await Task.WhenAll(output, errorOutput).WaitAsync(TimeSpan.FromSeconds(1)); } catch { }
            if (token.IsCancellationRequested) throw;
            throw new TimeoutException($"The CLI did not answer within {timeout.TotalSeconds:0} seconds.");
        }
        return new(process.ExitCode, await output, await errorOutput);
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader)
    {
        var builder = new StringBuilder();
        var buffer = new char[8192];
        int read;
        while ((read = await reader.ReadAsync(buffer, 0, buffer.Length)) > 0)
            if (builder.Length < MaxOutputChars) builder.Append(buffer, 0, Math.Min(read, MaxOutputChars - builder.Length));
        return builder.ToString();
    }
}

/// <summary>
/// Optional enhancement through an installed CLI (claude, codex, …). It is only chosen
/// when the user enables it; the text is then handed to that tool by design.
/// </summary>
public sealed class CliEnhancementEngine(AppSettings settings) : IEnhancementEngine
{
    public async Task<string> EnhanceAsync(string text, string instruction, string modelPath, bool keepLoaded, CancellationToken cancellationToken)
    {
        var prompt = CliPrompt.Compose(instruction, text);
        var arguments = CliPrompt.BuildArguments(settings.CliArguments, prompt, settings.CliPromptViaStdin);
        if (!arguments.PromptIncluded && !settings.CliPromptViaStdin)
            throw new InvalidOperationException("The CLI arguments contain no {prompt} and stdin is disabled. Add {prompt} or enable stdin in the settings.");
        var result = await CliRunner.RunAsync(settings.CliCommand, arguments.Values,
            settings.CliPromptViaStdin ? prompt : null,
            TimeSpan.FromSeconds(settings.CliTimeoutSeconds), cancellationToken);
        if (result.ExitCode != 0)
            throw new InvalidOperationException($"The CLI exited with code {result.ExitCode}. Check the command in the settings.");
        var output = result.StandardOutput.Trim();
        if (output.Length == 0) throw new InvalidDataException("The CLI returned no text.");
        return output;
    }

    public Task WarmAsync(string modelPath, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task UnloadAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public void Dispose() { }
}
