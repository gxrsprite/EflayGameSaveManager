using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcItemResourceTests
{
    [Theory]
    [InlineData(DmcItemType.BlueOrbFragment, "OrbFragment_Blue")]
    [InlineData(DmcItemType.PurpleOrbFragment, "OrbFragment_Purple")]
    [InlineData(DmcItemType.SmallVitalStar, "VitalStar_Small")]
    [InlineData(DmcItemType.LargeVitalStar, "VitalStar_Large")]
    [InlineData(DmcItemType.SmallDevilStar, "DevilTriggerStar_Small")]
    [InlineData(DmcItemType.LargeDevilStar, "DevilTriggerStar_Large")]
    public void ItemUsesNameFromPickupStats(DmcItemType type, string expected) =>
        Assert.Equal(expected, DmcGameTrainer.ItemResourceName(type));

    [Fact]
    public void UnknownItemIsRejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DmcGameTrainer.ItemResourceName((DmcItemType)999));
}
