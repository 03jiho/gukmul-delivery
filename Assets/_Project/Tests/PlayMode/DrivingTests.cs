using System.Collections;
using Gukmul;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>씬을 실제로 달려 보는 테스트. 자동 운전이 코스를 완주한다. 두 씬은 코스가 같아서 결과도 같아야 한다.</summary>
public class PrototypeSmokeTest : SceneSmokeTest { protected override string Scene => "Prototype"; }
public class TownSmokeTest : SceneSmokeTest { protected override string Scene => "Town"; }

public abstract class SceneSmokeTest
{
    protected abstract string Scene { get; }

    // 도로를 따라가는 점 (x, z). 상자 3개를 비껴 간다.
    static readonly Vector2[] Route =
    {
        new Vector2(0, 66), new Vector2(3, 75), new Vector2(12, 80), new Vector2(48, 80), new Vector2(57, 75),
        new Vector2(60, 66), new Vector2(61, 50), new Vector2(61.5f, 45), new Vector2(58.8f, 33),
        new Vector2(61.5f, 21), new Vector2(60, 6),
    };

    GameManager gm;
    BikeController bike;

    // 물리 한 걸음(0.02초)은 그대로라 결과는 같고 기다리는 시간만 준다
    [SetUp] public void SpeedUp() => Time.timeScale = 5f;
    [TearDown] public void NormalSpeed() => Time.timeScale = 1f;

    IEnumerator Load()
    {
        SceneManager.LoadScene(Scene);
        yield return null;
        yield return null;
        gm = Object.FindAnyObjectByType<GameManager>();
        bike = gm.bike;
        bike.readDevices = false;
    }

    /// <summary>정해진 순항 속도로 코스를 달린다. slow는 방지턱과 커브에서 늦추는 속도.</summary>
    IEnumerator Drive(float cruise, float slow, bool gentle)
    {
        bike.gentle = gentle;
        int i = 0;
        float limit = Time.time + 90f;
        while (!gm.Finished && Time.time < limit)
        {
            Vector3 p = bike.transform.position;
            while (i < Route.Length - 1 && Vector2.Distance(new Vector2(p.x, p.z), Route[i]) < 4f) i++;
            Vector3 to = bike.transform.InverseTransformPoint(new Vector3(Route[i].x, p.y, Route[i].y));
            bike.steer = Mathf.Clamp(Mathf.Atan2(to.x, to.z) * 3f, -1f, 1f);
            float target = NearHazard(p) || i >= Route.Length - 5 ? slow : cruise;
            if (i == Route.Length - 1) target = Mathf.Min(target, to.magnitude < 4f ? 0f : slow);
            float diff = target - bike.ForwardSpeed;
            bike.throttle = target <= 0f && bike.ForwardSpeed < 0.5f ? 0f : Mathf.Clamp(diff, -1f, 1f);
            yield return new WaitForFixedUpdate();
        }
    }

    static bool NearHazard(Vector3 p) =>
        p.z > 58f || Mathf.Abs(p.z - 21f) < 7f && p.x < 5f || Mathf.Abs(p.z - 41f) < 7f && p.x < 5f;

    void Report(string name) => Debug.Log($"[LAP] {Scene} {name}: 완료={gm.Delivered} 시간={gm.Elapsed:0.0} 국물={gm.soup.Amount:0.0} " +
        $"점수={gm.soup.tuning.Score(gm.soup.Amount, gm.Elapsed)} 가속={gm.soup.LostBy(SpillCause.Accel):0.0} 제동={gm.soup.LostBy(SpillCause.Brake):0.0} " +
        $"커브={gm.soup.LostBy(SpillCause.Turn):0.0} 턱={gm.soup.LostBy(SpillCause.Bump):0.0} 충돌={gm.soup.LostBy(SpillCause.Crash):0.0}");

    [UnityTest]
    public IEnumerator CarefulLap_BeatsRoughLap_OnSoup()
    {
        yield return Load();
        yield return Drive(11f, 5.5f, true);
        Report("조심");
        Assert.IsTrue(gm.Delivered, "조심히 몰면 완주해야 함");
        Assert.IsTrue(gm.resultPanel.activeSelf);
        float careful = gm.soup.Ratio, carefulTime = gm.Elapsed;

        yield return Load();
        yield return Drive(14f, 7.5f, false);
        Report("적당히");   // 점수 균형 참고용: 셋 중 가장 높은 게 좋다

        yield return Load();
        yield return Drive(16f, 10f, false);
        Report("거칠게");
        Assert.IsTrue(gm.Finished);
        Assert.Greater(careful, 0.85f, "조심히 몰면 국물이 거의 남아야 함");
        Assert.Less(gm.soup.Ratio, careful - 0.15f, "거칠게 몰면 눈에 띄게 더 쏟아져야 함");
        Assert.Less(gm.Elapsed, carefulTime, "대신 거칠게 몰면 더 빨라야 함");
    }

    [UnityTest]
    public IEnumerator EmptySoup_ShowsFailure()
    {
        yield return Load();
        // 에셋 원본을 건드리지 않게 복사본으로 바꾼다
        gm.soup.tuning = Object.Instantiate(gm.soup.tuning);
        gm.soup.tuning.accelLoss = 1000f;
        bike.throttle = 1f;
        yield return new WaitForSeconds(1.5f);
        Assert.IsTrue(gm.Finished);
        Assert.IsFalse(gm.Delivered, "국물이 0이면 실패");
        Assert.IsTrue(gm.resultPanel.activeSelf);
        StringAssert.Contains("급가속", gm.resultBody.text, "가장 많이 쏟은 이유가 보여야 함");
    }

    [UnityTest]
    public IEnumerator NoShortcut_FromStartToGoal()
    {
        yield return Load();
        Vector3 up = Vector3.up * 0.7f;
        Assert.IsTrue(Physics.Linecast(bike.transform.position + up, gm.goal.position + up), "출발점에서 목적지로 곧장 갈 수 있으면 안 됨");
    }
}
