using Klang.App;
using Xunit;

namespace Klang.Tests;

public sealed class HardwareCalibrationTests
{
    [Fact]
    public void AMeasuredFactorIsSmoothedPersistedAndScopedToTheHardware()
    {
        var root = Path.Combine(Path.GetTempPath(), "Klang-calibration-" + Guid.NewGuid().ToString("N"));
        try
        {
            var calibration = new HardwareCalibration(root, "test-hardware");
            Assert.Null(calibration.FactorFor("small"));
            calibration.Record("small", 10, 1);
            Assert.Equal(10, calibration.FactorFor("small")!.Value, 3);
            calibration.Record("small", 10, 2);
            Assert.Equal(8.5, calibration.FactorFor("small")!.Value, 3);
            double? persisted = null;
            for (var attempt = 0; attempt < 100 && Math.Abs((persisted ?? 0) - 8.5) > .001; attempt++)
            {
                Thread.Sleep(10);
                persisted = new HardwareCalibration(root, "test-hardware").FactorFor("small");
            }
            Assert.Equal(8.5, persisted!.Value, 3);
            // A different GPU/CPU profile ignores the old numbers.
            Assert.Null(new HardwareCalibration(root, "other-hardware").FactorFor("small"));
            Assert.Equal(0.5, HardwareCalibration.SecondsFor(20), 3);
        }
        finally { try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { } }
    }
}
