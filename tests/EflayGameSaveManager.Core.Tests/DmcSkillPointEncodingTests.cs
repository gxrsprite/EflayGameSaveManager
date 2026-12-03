using System.Buffers.Binary;
using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcSkillPointEncodingTests
{
    [Fact]
    public void ZeroAvailablePointsWritesSignedBonusAndAcquiredCounter()
    {
        byte[] profile = [9, 0, 0, 0, 5, 0, 0, 0, 6, 0, 0, 0, 3, 0, 0, 0];
        byte[] counter = [9, 0, 0, 0];
        var before = DmcSkillPointPlan.FromBytes(profile);
        var after = before.WithUnspent(0);
        var afterCounter = DmcSkillPointPlan.AdjustAcquiredCounter(BinaryPrimitives.ReadUInt32LittleEndian(counter), before.Total, after.Total);
        byte[] nextCounter = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(nextCounter, afterCounter);
        DmcSkillPointWrite.Execute(() => { }, () => { }, () => profile.ToArray(), () => counter.ToArray(),
            value => profile = value.ToArray(), value => counter = value.ToArray(),
            profile.ToArray(), after.ToBytes(), counter.ToArray(), nextCounter);
        Assert.Equal(new byte[] { 4, 0, 0, 0, 0, 0, 0, 0, 6, 0, 0, 0, 254, 255, 255, 255 }, profile);
        Assert.Equal(new DmcSkillPointPlan(4, 0, 6, -2), DmcSkillPointPlan.FromBytes(profile));
        Assert.Equal(4u, BinaryPrimitives.ReadUInt32LittleEndian(counter));
    }

    [Fact]
    public void ShortOrOversizedProfileIsRejected()
    {
        Assert.Throws<ArgumentException>(() => DmcSkillPointPlan.FromBytes(new byte[15]));
        Assert.Throws<ArgumentException>(() => DmcSkillPointPlan.FromBytes(new byte[17]));
    }
}
