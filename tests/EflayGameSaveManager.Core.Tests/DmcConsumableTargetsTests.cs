using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcConsumableTargetsTests
{
    [Fact]
    public void UsesAvailableCountersAndSkipsMissingOnes()
    {
        var targets = DmcConsumableTargets.Resolve(name => name switch
        {
            "VitalStar_Small" => (0x20000u, 11u),
            "Orb_Gold" => (0x30000u, 12u),
            _ => null
        });
        Assert.Equal(new[] { (0x20000u, 11u), (0x30000u, 12u) }, targets);
    }

    [Fact]
    public void RejectsNoCountersDuplicateAddressesAndLookupFailure()
    {
        Assert.Throws<InvalidOperationException>(() => DmcConsumableTargets.Resolve(_ => null));
        Assert.Throws<InvalidOperationException>(() => DmcConsumableTargets.Resolve(_ => (0x20000u, 11u)));
        Assert.Throws<IOException>(() => DmcConsumableTargets.Resolve(_ => throw new IOException("read failed")));
    }
}
