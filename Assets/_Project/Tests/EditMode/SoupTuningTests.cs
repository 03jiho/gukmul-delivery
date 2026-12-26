using Gukmul;
using NUnit.Framework;
using UnityEngine;

public class SoupTuningTests
{
    SoupTuning t;

    [SetUp] public void SetUp() => t = ScriptableObject.CreateInstance<SoupTuning>();
    [TearDown] public void TearDown() => Object.DestroyImmediate(t);

    [Test]
    public void GentleDriving_SpillsNothing()
    {
        Assert.AreEqual(0f, t.ContinuousLoss(t.accelThreshold, 0f, 0f, 1f));
        Assert.AreEqual(0f, t.ContinuousLoss(-t.brakeThreshold, -t.turnThreshold, -t.bumpThreshold, 1f));
        Assert.AreEqual(0f, t.CrashLoss(t.crashThreshold));
    }

    [Test]
    public void RoughDriving_SpillsInProportionToExcess()
    {
        Assert.AreEqual(2f * t.accelLoss * 0.5f, t.ContinuousLoss(t.accelThreshold + 2f, 0f, 0f, 0.5f), 1e-4f);
        Assert.AreEqual(3f * t.brakeLoss, t.ContinuousLoss(-(t.brakeThreshold + 3f), 0f, 0f, 1f), 1e-4f);
        // 급커브·방지턱은 방향과 상관없이 세고, 동시에 일어나면 더해진다
        float turn = 1f * t.turnLoss;
        Assert.AreEqual(turn, t.ContinuousLoss(0f, -(t.turnThreshold + 1f), 0f, 1f), 1e-4f);
        Assert.AreEqual(2f * t.bumpLoss, t.ContinuousLoss(0f, 0f, -(t.bumpThreshold + 2f), 1f), 1e-4f);
        Assert.AreEqual(t.accelLoss + turn, t.ContinuousLoss(t.accelThreshold + 1f, t.turnThreshold + 1f, 0f, 1f), 1e-4f);
        Assert.AreEqual(4f * t.crashLoss, t.CrashLoss(t.crashThreshold + 4f), 1e-4f);
    }

    [Test]
    public void Score_RewardsSoupAndSpeed()
    {
        Assert.AreEqual(Mathf.RoundToInt(100 * t.soupPoints + (t.parTime - 30f) * t.timePoints), t.Score(100f, 30f));
        Assert.AreEqual(Mathf.RoundToInt(50 * t.soupPoints), t.Score(50f, t.parTime + 100f), "늦으면 시간 보너스 0, 음수 없음");
        Assert.Greater(t.Score(80f, 20f), t.Score(80f, 40f));
    }
}
