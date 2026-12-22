using System.Buffers.Binary;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Klang.Core;

namespace Klang.WindowsIntegration;

/// <summary>What Klang is willing to share with Discord. Contains no dictated text.</summary>
public sealed record DiscordActivity(
    string Details,
    string State,
    string? LargeImageKey,
    string? LargeImageText,
    string? SmallImageKey,
    string? SmallImageText,
    bool ShowSessionTimestamp);

/// <summary>
/// Minimal Discord Rich Presence client speaking directly to Discord's local named-pipe IPC.
/// It never shows dialogs and never throws into the app: when Discord is not running the
/// background worker simply retries quietly. Only the dictation state and the selected model
/// name leave the process - never transcripts, dictated words or target application names.
/// </summary>
public sealed class DiscordPresence : IDisposable
{
    public const string DiscordApplicationId = "1582095434900574291";
    private const int MaxFrameBytes = 1024 * 1024;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(15);

    private readonly object gate = new();
    private readonly object writeGate = new();
    private readonly ManualResetEventSlim wake = new(false);
    private readonly Thread worker;
    private readonly long sessionStart = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    private DiscordActivity? desired;
    private string applicationId = DiscordApplicationId;
    private long version;
    private bool enabled = true;
    private volatile bool disposed;
    private NamedPipeClientStream? pipe;
    private volatile bool pipeClosed;
    private volatile string status = "Bereit";

    /// <summary>A short, user-readable connection state for the settings page.</summary>
    public string Status => status;
    public event Action<string>? StatusChanged;
    private void SetStatus(string value)
    {
        if (status == value) return;
        status = value;
        try { StatusChanged?.Invoke(value); } catch { }
    }

    public DiscordPresence()
    {
        worker = new Thread(WorkerLoop) { IsBackground = true, Name = "Klang Discord Rich Presence" };
        worker.Start();
    }

    /// <summary>
    /// Applies settings and dictation state. Cheap and safe to call from any thread; it only
    /// stores the desired activity and wakes the background worker.
    /// </summary>
    public void Apply(AppSettings settings, OperationState state, string? speechModelName, bool cloud = false)
    {
        ArgumentNullException.ThrowIfNull(settings);
        lock (gate)
        {
            enabled = settings.DiscordRichPresence;
            applicationId = DiscordApplicationId;
            desired = enabled ? ActivityFor(state, speechModelName, cloud) : null;
            version++;
            if (!enabled) SetStatus("Rich Presence aus");
            else if (!IsUsableApplicationId(applicationId)) SetStatus("Application ID fehlt");
            else if (status is "Rich Presence aus" or "Application ID fehlt") SetStatus("Verbinde…");
        }
        wake.Set();
    }

    /// <summary>Clears the presence and disconnects immediately.</summary>
    public void Stop()
    {
        lock (gate) { enabled = false; desired = null; version++; }
        wake.Set();
    }

    /// <summary>Maps the dictation state to the small, privacy-safe presence text.</summary>
    internal static DiscordActivity ActivityFor(OperationState state, string? speechModelName, bool cloud = false)
    {
        var model = string.IsNullOrWhiteSpace(speechModelName) ? "Whisper AI" : speechModelName.Trim();
        return state switch
        {
            OperationState.Recording => new DiscordActivity(
                "Diktiert gerade live...", "Spracherkennung aktiv",
                "klang_logo", "Klang – Voice-to-Text", "mic_active", "Mikrofon aktiv", false),
            OperationState.Paused => new DiscordActivity(
                "Diktat pausiert", "Pausiert",
                "klang_logo", "Klang – Voice-to-Text", "mic_active", "Mikrofon pausiert", false),
            OperationState.Transcribing or OperationState.Enhancing or OperationState.Inserting => new DiscordActivity(
                "Wandelt Sprache in Text um...", "On-Device AI",
                "klang_logo", "Klang – Voice-to-Text", null, null, false),
            _ => new DiscordActivity(
                "Bereit zum Diktieren", $"{model} • {(cloud ? "Groq" : "Lokal")}",
                "klang_logo", "Klang – Voice-to-Text", null, null, true)
        };
    }

    /// <summary>Discord application ids are numeric snowflakes; the placeholder never connects.</summary>
    internal static bool IsUsableApplicationId(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length is >= 17 and <= 20
        && ulong.TryParse(value, out var id) && id > 0;

    /// <summary>The activity object sent to Discord, or null to clear the presence.</summary>
    internal static Dictionary<string, object?>? ActivityPayload(DiscordActivity? activity, long sessionStartUnix)
    {
        if (activity is null) return null;
        var payload = new Dictionary<string, object?>
        {
            ["details"] = activity.Details,
            ["state"] = activity.State
        };
        var assets = new Dictionary<string, string>();
        if (!string.IsNullOrEmpty(activity.LargeImageKey)) assets["large_image"] = activity.LargeImageKey;
        if (!string.IsNullOrEmpty(activity.LargeImageText)) assets["large_text"] = activity.LargeImageText;
        if (!string.IsNullOrEmpty(activity.SmallImageKey)) assets["small_image"] = activity.SmallImageKey;
        if (!string.IsNullOrEmpty(activity.SmallImageText)) assets["small_text"] = activity.SmallImageText;
        if (assets.Count > 0) payload["assets"] = assets;
        if (activity.ShowSessionTimestamp) payload["timestamps"] = new Dictionary<string, object?> { ["start"] = sessionStartUnix };
        return payload;
    }

    private void WorkerLoop()
    {
        while (!disposed)
        {
            bool active;
            string appId;
            DiscordActivity? activity;
            long currentVersion;
            lock (gate) { active = enabled; appId = applicationId; activity = desired; currentVersion = version; }

            if (!active || !IsUsableApplicationId(appId))
            {
                ClosePipe();
                if (wake.Wait(RetryDelay)) wake.Reset();
                continue;
            }

            NamedPipeClientStream? connection = null;
            try
            {
                connection = Connect(out var pipeIndex);
                if (connection is null)
                {
                    SetStatus("Discord nicht aktiv");
                    if (wake.Wait(RetryDelay)) wake.Reset();
                    continue;
                }
                pipeClosed = false;
                lock (gate) pipe = connection;
                WriteFrame(connection, 0, JsonSerializer.Serialize(new Dictionary<string, object?> { ["v"] = 1, ["client_id"] = appId }));
                SetStatus("Verbinde…");
                if (!WaitForReady(connection, TimeSpan.FromSeconds(3)))
                {
                    ClosePipe();
                    if (wake.Wait(RetryDelay)) wake.Reset();
                    continue;
                }
                SetStatus($"Verbunden mit Discord · discord-ipc-{pipeIndex}");
                var reader = new Thread(() => ReadLoop(connection)) { IsBackground = true, Name = "Klang Discord Rich Presence reader" };
                reader.Start();

                var sentVersion = long.MinValue;
                while (!disposed)
                {
                    lock (gate) { active = enabled; activity = desired; currentVersion = version; }
                    if (!active)
                    {
                        TrySend(connection, null);
                        break;
                    }
                    if (pipeClosed) break;
                    if (currentVersion != sentVersion)
                    {
                        if (!TrySend(connection, activity)) break;
                        sentVersion = currentVersion;
                    }
                    // Zero CPU while idle: the worker sleeps until the state changes, the pipe
                    // closes or the app shuts down.
                    wake.Wait();
                    wake.Reset();
                }
            }
            catch
            {
                // Discord may disappear at any moment. Reconnect silently, never surface an error.
            }
            finally
            {
                ClosePipe();
                if (!disposed && wake.Wait(RetryDelay)) wake.Reset();
            }
        }
    }

    private static NamedPipeClientStream? Connect(out int pipeIndex)
    {
        pipeIndex = -1;
        for (var index = 0; index < 10; index++)
        {
            var candidate = new NamedPipeClientStream(".", "discord-ipc-" + index, PipeDirection.InOut);
            try
            {
                candidate.Connect(500);
                pipeIndex = index;
                return candidate;
            }
            catch
            {
                try { candidate.Dispose(); } catch { }
            }
        }
        return null;
    }

    /// <summary>Waits for Discord's READY frame, answering pings. Returns false with a final status on failure.</summary>
    private bool WaitForReady(NamedPipeClientStream connection, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        try
        {
            while (DateTime.UtcNow < deadline)
            {
                var remaining = (int)Math.Max(100, (deadline - DateTime.UtcNow).TotalMilliseconds);
                using var cancellation = new CancellationTokenSource(remaining);
                var frame = ReadFrame(connection, cancellation.Token);
                if (frame is null) break;
                if (frame.Value.Opcode == 3) { WriteFrame(connection, 4, frame.Value.Json); continue; }
                if (frame.Value.Opcode == 2)
                {
                    SetStatus(frame.Value.Json.Contains("Invalid Client ID", StringComparison.OrdinalIgnoreCase) ? "Application ID ungültig – Discord kennt diese ID nicht" : "Discord getrennt");
                    return false;
                }
                if (frame.Value.Opcode == 1)
                {
                    if (IsErrorFrame(frame.Value.Json)) { SetStatus("Application ID ungültig – Discord kennt diese ID nicht"); return false; }
                    if (frame.Value.Json.Contains("\"evt\":\"READY\"", StringComparison.Ordinal)) return true;
                }
            }
        }
        catch { }
        if (status == "Verbinde…") SetStatus("Discord antwortet nicht");
        return false;
    }
    private void ReadLoop(NamedPipeClientStream connection)
    {
        try
        {
            while (!disposed)
            {
                var frame = ReadFrame(connection);
                if (frame is null) break;
                if (frame.Value.Opcode == 3) WriteFrame(connection, 4, frame.Value.Json); // ping -> pong
                else if (frame.Value.Opcode == 2)
                {
                    SetStatus(frame.Value.Json.Contains("Invalid Client ID", StringComparison.OrdinalIgnoreCase) ? "Application ID ungültig" : "Discord getrennt");
                    break;
                }
                else if (frame.Value.Opcode == 1)
                {
                    if (IsErrorFrame(frame.Value.Json)) { SetStatus("Application ID ungültig"); break; }
                }
            }
        }
        catch
        {
            // A broken pipe is the normal way Discord says goodbye.
        }
        finally
        {
            if (status == "Verbunden") SetStatus("Discord getrennt");
            pipeClosed = true;
            wake.Set();
        }
    }

    private static bool IsErrorFrame(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty("evt", out var evt) && evt.GetString() == "ERROR";
        }
        catch { return false; }
    }

    private bool TrySend(NamedPipeClientStream connection, DiscordActivity? activity)
    {
        try
        {
            SendActivity(connection, activity);
            return true;
        }
        catch
        {
            pipeClosed = true;
            return false;
        }
    }

    private void SendActivity(NamedPipeClientStream connection, DiscordActivity? activity)
    {
        var payload = new Dictionary<string, object?>
        {
            ["cmd"] = "SET_ACTIVITY",
            ["args"] = new Dictionary<string, object?>
            {
                ["pid"] = Environment.ProcessId,
                ["activity"] = ActivityPayload(activity, sessionStart)
            },
            ["nonce"] = Guid.NewGuid().ToString()
        };
        WriteFrame(connection, 1, JsonSerializer.Serialize(payload));
    }

    private void WriteFrame(NamedPipeClientStream connection, int opcode, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        Span<byte> header = stackalloc byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(header, opcode);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], bytes.Length);
        lock (writeGate)
        {
            connection.Write(header);
            connection.Write(bytes);
            connection.Flush();
        }
    }

    private static (int Opcode, string Json)? ReadFrame(NamedPipeClientStream connection, CancellationToken token = default)
    {
        var header = new byte[8];
        if (!ReadExactly(connection, header, token)) return null;
        var opcode = BinaryPrimitives.ReadInt32LittleEndian(header);
        var length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
        if (length < 0 || length > MaxFrameBytes) return null;
        var payload = new byte[length];
        if (!ReadExactly(connection, payload, token)) return null;
        return (opcode, Encoding.UTF8.GetString(payload));
    }

    private static bool ReadExactly(Stream stream, byte[] buffer, CancellationToken token)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = token.CanBeCanceled
                ? stream.ReadAsync(buffer.AsMemory(offset), token).AsTask().GetAwaiter().GetResult()
                : stream.Read(buffer, offset, buffer.Length - offset);
            if (read <= 0) return false;
            offset += read;
        }
        return true;
    }

    private void ClosePipe()
    {
        NamedPipeClientStream? current;
        lock (gate) { current = pipe; pipe = null; }
        if (current is null) return;
        try { current.Dispose(); } catch { }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        wake.Set();
        ClosePipe();
        if (worker != Thread.CurrentThread && worker.Join(TimeSpan.FromSeconds(2))) wake.Dispose();
    }
}
