using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcSkillPointPlanTests
{
    [Fact]
    public void SettingAvailablePointsPreservesSpentAndExperience()
    {
        var result = new DmcSkillPointPlan(9, 5, 6, 3).WithUnspent(20);
        Assert.Equal(new DmcSkillPointPlan(24, 20, 6, 18), result);
        Assert.Equal(4, result.Total - result.Unspent);
    }

    [Fact]
    public void CustomAmountCanBeSetAfterConsistentInfinitePointTopUps()
    {
        // Two points were spent after the initial top-up; total minus unspent remains six.
        var afterTopUp = new DmcSkillPointPlan(1_000_005, 999_999, 6, 999_999);
        var result = afterTopUp.WithUnspent(2);
        Assert.Equal(new DmcSkillPointPlan(8, 2, 6, 2), result);
        Assert.Equal(6, result.Total - result.Unspent);
    }

    [Fact]
    public void ReducingToZeroPreservesSpentAndExperienceWithSignedBonus()
    {
        var points = new DmcSkillPointPlan(9, 5, 6, 3);
        Assert.Equal(new DmcSkillPointPlan(4, 0, 6, -2), points.WithUnspent(0));
        Assert.Equal(points, points.WithUnspent(0).WithUnspent(5));
        Assert.Equal(new DmcSkillPointPlan(0, 0, 6, -6), new DmcSkillPointPlan(6, 6, 6, 0).WithUnspent(0));
        var extreme = new DmcSkillPointPlan(0, 0, int.MaxValue, -int.MaxValue);
        Assert.Equal(new DmcSkillPointPlan(999999, 999999, int.MaxValue, -2146483648), extreme.WithUnspent(999999));
        Assert.Throws<InvalidOperationException>(() => new DmcSkillPointPlan(1, 0, 6, -4).WithUnspent(0));
    }

    [Fact]
    public void InvalidCountersAndOutOfRangeInputsAreRejected()
    {
        Assert.Throws<InvalidOperationException>(() => new DmcSkillPointPlan(9, 5, 5, 3).WithUnspent(20));
        Assert.Throws<InvalidOperationException>(() => new DmcSkillPointPlan(2, 3, 2, 0).WithUnspent(4));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DmcSkillPointPlan(9, 5, 6, 3).WithUnspent(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DmcSkillPointPlan(9, 5, 6, 3).WithUnspent(1_000_000));
        Assert.Throws<InvalidOperationException>(() => new DmcSkillPointPlan(int.MaxValue, 0, int.MaxValue, 0).WithUnspent(1));
    }
    [Fact]
    public void AcquiredCounterFollowsTheTotalPointDelta()
    {
        Assert.Equal(24u, DmcSkillPointPlan.AdjustAcquiredCounter(9, 9, 24));
        Assert.Equal(6u, DmcSkillPointPlan.AdjustAcquiredCounter(9, 9, 6));
        Assert.Equal(1_000_005u, DmcSkillPointPlan.AdjustAcquiredCounter(9, 9, 1_000_005));
        Assert.Throws<InvalidOperationException>(() => DmcSkillPointPlan.AdjustAcquiredCounter(0, 9, 8));
        Assert.Throws<InvalidOperationException>(() => DmcSkillPointPlan.AdjustAcquiredCounter(uint.MaxValue, 9, 10));
    }

    [Fact]
    public void FreezeSyncRejectsChangesInconsistentWithAddOnlyHook()
    {
        Assert.Equal(24u, DmcSkillPointPlan.PlanFreezeCounterSync(9, 9, 24, 9));
        Assert.Equal(24u, DmcSkillPointPlan.PlanFreezeCounterSync(9, 9, 24, 15));
        Assert.Equal(24u, DmcSkillPointPlan.PlanFreezeCounterSync(9, 9, 24, 24));
        Assert.Throws<InvalidOperationException>(() => DmcSkillPointPlan.PlanFreezeCounterSync(9, 9, 24, 8));
        Assert.Throws<InvalidOperationException>(() => DmcSkillPointPlan.PlanFreezeCounterSync(9, 9, 24, 25));
        Assert.Throws<InvalidOperationException>(() => DmcSkillPointPlan.PlanFreezeCounterSync(9, 9, 8, 9));
    }

    [Fact]
    public void ProfileAccessorMustReadTheRelocatedFrameworkGlobal()
    {
        byte[] code = [0xa1, 0x28, 0xc3, 0xb2, 0x02];
        Assert.True(DmcGameTrainer.IsExpectedProfileAccessor(code, 0x02b2c328));
        Assert.False(DmcGameTrainer.IsExpectedProfileAccessor(code, 0x03b2c328));
        Assert.False(DmcGameTrainer.IsExpectedProfileAccessor(code.AsSpan(0, 4), 0x02b2c328));
        code[0] = 0x90;
        Assert.False(DmcGameTrainer.IsExpectedProfileAccessor(code, 0x02b2c328));
    }

}
