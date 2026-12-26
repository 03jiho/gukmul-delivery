using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Gukmul;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>씬을 실제로 달려 보는 테스트의 공통 부분: 씬 열기와 자동 운전.</summary>
public abstract class DrivingTests
{
    protected GameManager gm;
    protected BikeController bike;
    Vector3[] bumps;

    // 물리 한 걸음(0.02초)은 그대로라 결과는 같고 기다리는 시간만 준다
    [SetUp] public void SpeedUp() => Time.timeScale = 5f;
    [TearDown] public void NormalSpeed() => Time.timeScale = 1f;

    protected IEnumerator Load(string scene)
    {
        SceneManager.LoadScene(scene);
        yield return null;
        yield return null;
        gm = Object.FindAnyObjectByType<GameManager>();
        bike = gm.bike;
        bumps = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "Bump").Select(t => t.position).ToArray();
    }

    protected void Accept(bool gentle)
    {
        gm.Accept();
        bike.readDevices = false;
        bike.gentle = gentle;
    }

    /// <summary>길을 꺾는 점들을 따라 달린다. slow는 방지턱, 커브, 도착 앞에서 늦추는 속도.</summary>
    protected IEnumerator Drive(Vector2[] corners, float cruise, float slow)
    {
        var route = new List<Vector2>();
        for (int c = 1; c < corners.Length - 1; c++)
        {
            Vector2 into = (corners[c] - corners[c - 1]).normalized, away = (corners[c + 1] - corners[c]).normalized;
            route.Add(corners[c] - into * 14);
            route.Add(corners[c] - into * 5 + away * 3);
            route.Add(corners[c] + away * 12);
        }
        route.Add(corners[corners.Length - 1]);

        int i = 0;
        float limit = Time.time + 120f;
        while (!gm.Finished && Time.time < limit)
        {
            Vector3 p = bike.transform.position;
            var here = new Vector2(p.x, p.z);
            while (i < route.Count - 1 && Vector2.Distance(here, route[i]) < 4f) i++;
            Vector3 to = bike.transform.InverseTransformPoint(new Vector3(route[i].x, p.y, route[i].y));
            bike.steer = Mathf.Clamp(Mathf.Atan2(to.x, to.z) * 3f, -1f, 1f);

            bool careful = corners.Skip(1).Any(c => Vector2.Distance(here, c) < 20f)
                || bumps.Any(b => { Vector3 d = bike.transform.InverseTransformPoint(b); return d.z > -2f && d.z < 11f && Mathf.Abs(d.x) < 5f; });
            float target = careful ? slow : cruise;
            if (i == route.Count - 1 && to.magnitude < 4f) target = 0f;
            float diff = target - bike.ForwardSpeed;
            bike.throttle = target <= 0f && bike.ForwardSpeed < 0.5f ? 0f : Mathf.Clamp(diff, -1f, 1f);
            yield return new WaitForFixedUpdate();
        }
        yield return null;
    }

    protected void Report(string name) => Debug.Log($"[LAP] {name}: 완료={gm.Delivered} 별={gm.Stars} 시간={gm.Elapsed:0.0}/{gm.Current.timeLimit:0} 국물={gm.soup.Amount:0.0} " +
        $"점수={gm.soup.tuning.Score(gm.soup.Amount, gm.TimeLeft)} 가속={gm.soup.LostBy(SpillCause.Accel):0.0} 제동={gm.soup.LostBy(SpillCause.Brake):0.0} " +
        $"커브={gm.soup.LostBy(SpillCause.Turn):0.0} 턱={gm.soup.LostBy(SpillCause.Bump):0.0} 충돌={gm.soup.LostBy(SpillCause.Crash):0.0}");
}

/// <summary>시험용 코스: 손맛과 국물 규칙.</summary>
public class PrototypeTests : DrivingTests
{
    static readonly Vector2[] Course = { new(0, 2), new(0, 80), new(60, 80), new(60, 6) };

    [UnityTest]
    public IEnumerator CarefulLap_BeatsRoughLap_OnSoup()
    {
        yield return Load("Prototype");
        Accept(true);
        yield return Drive(Course, 11f, 5.5f);
        Report("시험용 조심");
        Assert.IsTrue(gm.Delivered, "조심히 몰면 완주해야 함");
        Assert.IsTrue(gm.resultPanel.activeSelf);
        float careful = gm.soup.Ratio, carefulTime = gm.Elapsed;

        yield return Load("Prototype");
        Accept(false);
        yield return Drive(Course, 16f, 10f);
        Report("시험용 거칠게");
        Assert.IsTrue(gm.Finished);
        Assert.Greater(careful, 0.85f, "조심히 몰면 국물이 거의 남아야 함");
        Assert.Less(gm.soup.Ratio, careful - 0.15f, "거칠게 몰면 눈에 띄게 더 쏟아져야 함");
        Assert.Less(gm.Elapsed, carefulTime, "대신 거칠게 몰면 더 빨라야 함");
    }

    [UnityTest]
    public IEnumerator EmptySoup_Fails_AndRetryStartsFresh()
    {
        yield return Load("Prototype");
        // 에셋 원본을 건드리지 않게 복사본으로 바꾼다
        gm.soup.tuning = Object.Instantiate(gm.soup.tuning);
        gm.soup.tuning.accelLoss = 1000f;
        Accept(false);
        bike.throttle = 1f;
        yield return new WaitForSeconds(2f);
        Assert.IsTrue(gm.Finished);
        Assert.IsFalse(gm.Delivered, "국물이 0이면 실패");
        Assert.IsTrue(gm.resultPanel.activeSelf);
        StringAssert.Contains("급가속", gm.resultBody.text, "가장 많이 쏟은 이유가 보여야 함");

        gm.Next();
        yield return new WaitForFixedUpdate();
        Assert.AreEqual(Phase.Order, gm.Phase);
        Assert.AreEqual(1f, gm.soup.Ratio, "다시 하면 국물이 가득 차 있어야 함");
        Assert.Less(Vector3.Distance(bike.transform.position, gm.Current.shop.position), 0.5f, "가게 앞으로 돌아와야 함");
        Assert.Less(Mathf.Abs(bike.ForwardSpeed), 0.5f);
    }
}

/// <summary>실제 게임 씬: 주문 3개의 흐름.</summary>
public class TownTests : DrivingTests
{
    static readonly Vector2[][] Routes =
    {
        new Vector2[] { new(2, 18), new(0, 80), new(60, 80), new(56.5f, 104) },
        new Vector2[] { new(62, 112), new(60, 160), new(120, 160), new(122.5f, 44) },
        new Vector2[] { new(100, 2), new(0, 0), new(-2.5f, 142) },
    };

    IEnumerator FullShift(string name, float cruise, float slow, bool gentle)
    {
        yield return Load("Town");
        int stars = 0;
        for (int i = 0; i < Routes.Length; i++)
        {
            Assert.AreEqual(Phase.Order, gm.Phase);
            Assert.AreEqual(i, gm.Index);
            Assert.IsTrue(gm.orderPanel.activeSelf);
            Accept(gentle);
            yield return Drive(Routes[i], cruise, slow);
            Report($"{gm.Current.food} {name}");
            Assert.IsTrue(gm.Delivered, $"{name} 몰면 제한시간 안에 배달할 수 있어야 함: {gm.Current.food}");
            stars += gm.Stars;
            gm.Next();
            yield return null;
        }
        Assert.AreEqual(Phase.Summary, gm.Phase, "주문 3개가 끝나면 합계가 나와야 함");
        Assert.AreEqual(stars, gm.TotalStars);
        Debug.Log($"[LAP] {name} 합계 별 {gm.TotalStars}/15 점수 {gm.TotalScore}");
        gm.Next();
        Assert.AreEqual(0, gm.Index, "처음부터 다시");
        Assert.AreEqual(0, gm.TotalStars);
    }

    [UnityTest] public IEnumerator ThreeOrders_DrivenGently() => FullShift("조심히", 11f, 5.5f, true);
    [UnityTest] public IEnumerator ThreeOrders_DrivenWell() => FullShift("능숙하게", 15f, 6.5f, false);

    [UnityTest]
    public IEnumerator TimeOut_Fails()
    {
        yield return Load("Town");
        Accept(false);
        Time.timeScale = 30f;
        yield return new WaitForSeconds(gm.Current.timeLimit + 2f);
        Assert.IsTrue(gm.Finished);
        Assert.IsFalse(gm.Delivered);
        StringAssert.Contains("제한시간", gm.resultBody.text);
    }

    [UnityTest]
    public IEnumerator ParkedCars_AreSolid_AndSpillSoup()
    {
        yield return Load("Town");
        Accept(false);
        // 남북으로 세워진 차의 뒤에서 들이받는다
        var car = Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).First(c => c.name == "CarCollider" && c.size.z > c.size.x);
        bike.Place(new Vector3(car.bounds.center.x, 0f, car.bounds.min.z - 6f), Quaternion.identity);
        bike.throttle = 1f;
        yield return new WaitForSeconds(2.5f);
        Assert.Greater(gm.soup.LostBy(SpillCause.Crash), 5f, "차에 부딪히면 쏟아져야 함");
        Assert.Less(bike.transform.position.z, car.bounds.center.z, "차를 뚫고 지나가면 안 됨");

        // 막힌 채로 계속 가속해도 움직이지 않으니 쏟아지면 안 된다
        float before = gm.soup.Amount;
        yield return new WaitForSeconds(3f);
        Assert.Less(Mathf.Abs(bike.ForwardSpeed), 1f, "차에 막혀 있어야 함");
        Assert.AreEqual(before, gm.soup.Amount, 1f, "막혀서 서 있는데 국물이 줄면 안 됨");
    }

    [UnityTest]
    public IEnumerator OrderSpots_AreFreeOfObstacles()
    {
        yield return Load("Town");
        foreach (var o in gm.orders)
        foreach (var t in new[] { o.shop, o.spot })
            Assert.IsFalse(Physics.CheckSphere(t.position + Vector3.up * 1.2f, 1f), $"{t.name} 자리에 장애물이 있음");
    }
}
