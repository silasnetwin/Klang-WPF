using Klang.WindowsIntegration;
using Xunit;

namespace Klang.Tests;

public sealed class AutomationProbeTests
{
    [Fact]
    public void AStuckProbeIsReplacedAndItsThreadExitsAfterTheCall()
    {
        using var probe = new AutomationProbe();
        using var block = new ManualResetEventSlim(false);
        Assert.Null(probe.TryRun(() => { block.Wait(); return "late"; }, TimeSpan.FromMilliseconds(50)));
        // A fresh worker owns a fresh queue, so it can still answer.
        Assert.Equal("second", probe.TryRun(() => "second", TimeSpan.FromSeconds(2)));
        block.Set();
        for (var attempt = 0; attempt < 100 && probe.WorkerCount > 1; attempt++) Thread.Sleep(20);
        // The abandoned thread left instead of competing for future work.
        Assert.Equal(1, probe.WorkerCount);
    }
}
