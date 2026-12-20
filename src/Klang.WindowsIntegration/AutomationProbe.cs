using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Klang.WindowsIntegration;

/// <summary>
/// Runs UI Automation calls on a dedicated single threaded apartment that owns a message
/// pump. Automation reaches into other processes and can block for a long time when one of
/// them is busy, so the user interface never performs the call itself and never waits for it
/// without a limit. A probe that runs past its budget is abandoned: a fresh worker with its
/// own queue takes over, and the old thread exits as soon as its blocked call returns.
/// </summary>
public sealed class AutomationProbe : IDisposable
{
    private sealed class Worker(BlockingCollection<Action> queue)
    {
        public BlockingCollection<Action> Queue { get; } = queue;
        public Thread? Thread { get; set; }
        public volatile bool Abandoned;
    }

    private readonly object gate = new();
    private readonly ConcurrentDictionary<Worker, byte> workers = new();
    private Worker? worker;
    private volatile bool disposed;

    [DllImport("user32.dll")] private static extern bool PeekMessage(out MESSAGE message, nint window, uint filterMin, uint filterMax, uint flags);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MESSAGE message);
    [DllImport("user32.dll")] private static extern nint DispatchMessage(ref MESSAGE message);
    [StructLayout(LayoutKind.Sequential)] private struct MESSAGE { public nint window; public uint id; public nint wParam, lParam; public uint time; public int x, y; }

    /// <summary>For tests: abandoned threads leave this list when their blocked call returns.</summary>
    internal int WorkerCount => workers.Count;

    /// <summary>
    /// Runs <paramref name="work"/> with a hard time limit. Returns null when the call did
    /// not finish in time or failed; the caller then continues without that information.
    /// </summary>
    public T? TryRun<T>(Func<T> work, TimeSpan timeout) where T : class
    {
        if (disposed) return null;
        var current = EnsureWorker();
        if (current is null) return null;
        var completion = new TaskCompletionSource<T?>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            if(!current.Queue.TryAdd(() =>
            {
                try { completion.TrySetResult(work()); }
                catch (Exception) { completion.TrySetResult(null); }
            })) return null;
        }
        catch (ObjectDisposedException) { return null; }
        catch (InvalidOperationException) { return null; }
        if (!completion.Task.Wait(timeout))
        {
            // The worker is stuck inside another process and cannot be killed. Mark it
            // abandoned so it exits after the call returns, and give the next request a
            // fresh queue instead of letting two threads consume the same one.
            lock (gate)
            {
                if (ReferenceEquals(worker, current))
                {
                    current.Abandoned = true;
                    worker = null;
                }
            }
            return null;
        }
        return completion.Task.GetAwaiter().GetResult();
    }

    private Worker? EnsureWorker()
    {
        lock (gate)
        {
            if (disposed) return null;
            if (worker is { Abandoned: false } current && current.Thread is { IsAlive: true }) return current;
            var queue = new BlockingCollection<Action>(new ConcurrentQueue<Action>(), 1);
            var created = new Worker(queue);
            var thread = new Thread(() => Pump(created)) { IsBackground = true, Name = "Klang automation" };
            thread.SetApartmentState(ApartmentState.STA);
            workers[created] = 0;
            thread.Start();
            created.Thread = thread;
            worker = created;
            return created;
        }
    }

    private void Pump(Worker owner)
    {
        try
        {
            while (!disposed && !owner.Abandoned)
            {
                Action work;
                try { work = owner.Queue.Take(); }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { return; }
                if (disposed || owner.Abandoned) return;
                try { work(); }
                catch (Exception) { /* a failed probe must never take the worker down */ }
                Drain();
            }
        }
        catch (Exception) { }
        finally { workers.TryRemove(owner, out _); }
    }

    private static void Drain()
    {
        try
        {
            while (PeekMessage(out var message, nint.Zero, 0, 0, 1))
            {
                TranslateMessage(ref message);
                DispatchMessage(ref message);
            }
        }
        catch (Exception) { }
    }

    public void Dispose()
    {
        disposed = true;
        lock (gate)
        {
            try { worker?.Queue.CompleteAdding(); } catch (ObjectDisposedException) { }
            worker = null;
        }
    }
}
