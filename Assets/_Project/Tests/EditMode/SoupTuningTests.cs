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
        Assert.AreEqual(0f, t.LossRate(SpillCause.Accel, t.accelThreshold));
        Assert.AreEqual(0f, t.LossRate(SpillCause.Brake, -t.brakeThreshold));
        Assert.AreEqual(0f, t.LossRate(SpillCause.Turn, -t.turnThreshold));
        Assert.AreEqual(0f, t.LossRate(SpillCause.Bump, t.bumpThreshold));
        Assert.AreEqual(0f, t.CrashLoss(t.crashThreshold));
    }

    [Test]
    public void RoughDriving_SpillsInProportionToExcess()
    {
        Assert.AreEqual(2f * t.accelLoss, t.LossRate(SpillCause.Accel, t.accelThreshold + 2f), 1e-4f);
        Assert.AreEqual(3f * t.brakeLoss, t.LossRate(SpillCause.Brake, -(t.brakeThreshold + 3f)), 1e-4f);
        // 가속과 제동은 방향을 구분하고, 커브는 양쪽 다, 방지턱은 위로 튕길 때만 센다
        Assert.AreEqual(0f, t.LossRate(SpillCause.Accel, -50f));
        Assert.AreEqual(0f, t.LossRate(SpillCause.Brake, 50f));
        Assert.AreEqual(t.turnLoss, t.LossRate(SpillCause.Turn, -(t.turnThreshold + 1f)), 1e-4f);
        Assert.AreEqual(2f * t.bumpLoss, t.LossRate(SpillCause.Bump, t.bumpThreshold + 2f), 1e-4f);
        Assert.AreEqual(0f, t.LossRate(SpillCause.Bump, -9.81f), "자유낙하는 쏟아지지 않는다");
        Assert.AreEqual(4f * t.crashLoss, t.CrashLoss(t.crashThreshold + 4f), 1e-4f);
    }

    [Test]
    public void Score_RewardsSoupAndSpeed()
    {
        Assert.AreEqual(Mathf.RoundToInt(100 * t.soupPoints + 30f * t.timePoints), t.Score(100f, 30f));
        Assert.AreEqual(Mathf.RoundToInt(50 * t.soupPoints), t.Score(50f, -5f), "늦으면 시간 보너스 0, 음수 없음");
        Assert.Greater(t.Score(80f, 40f), t.Score(80f, 20f));
    }

    [Test]
    public void Stars_NeedBothSoupAndTime()
    {
        Assert.AreEqual(5, t.Stars(1f, 1f));
        Assert.AreEqual(1, t.Stars(0.05f, 0f), "도착만 하면 최소 1개");
        Assert.Less(t.Stars(1f, 0f), 5, "안 쏟아도 아슬아슬하게 도착하면 만점은 아니다");
        Assert.Less(t.Stars(1f, 1f, 2), 5, "신호를 어기면 만점이 아니다");
        Assert.Less(t.Stars(0.4f, 1f), 4, "빨라도 많이 쏟으면 별이 적다");
        for (float s = 0f; s < 1f; s += 0.1f)
            Assert.GreaterOrEqual(t.Stars(s + 0.1f, 0.3f), t.Stars(s, 0.3f), "국물이 많을수록 별이 줄지 않는다");
    }
}
