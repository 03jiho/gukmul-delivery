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
        Object.FindAnyObjectByType<Tutorial>().enabled = false;   // 출발 전에 시간을 멈추지 않게
        gm.StartGame();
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
        // 길 가운데를 따라 달리다가 끝에서만 손님 쪽으로 붙는다 (차선 사이로 지나간다)
        static Vector2 Along(Vector2 from, Vector2 to) => Mathf.Abs(to.x - from.x) > Mathf.Abs(to.y - from.y) ? new Vector2(Mathf.Sign(to.x - from.x), 0) : new Vector2(0, Mathf.Sign(to.y - from.y));
        static Vector2 OnLine(Vector2 p, Vector2 line, Vector2 dir) => dir.x != 0 ? new Vector2(p.x, line.y) : new Vector2(line.x, p.y);
        Vector2 first = Along(corners[0], corners[1]);
        route.Add(OnLine(corners[0] + first * 10f, corners[1], first));
        for (int c = 1; c < corners.Length - 1; c++)
        {
            Vector2 into = (corners[c] - corners[c - 1]).normalized, away = (corners[c + 1] - corners[c]).normalized;
            route.Add(corners[c] - into * 14);
            route.Add(corners[c] - into * 5 + away * 3);
            route.Add(corners[c] + away * 12);
        }
        Vector2 goal = corners[corners.Length - 1], lastCorner = corners[corners.Length - 2], last = Along(lastCorner, goal);
        route.Add(OnLine(goal - last * 12f, lastCorner, last));
        route.Add(goal);

        int i = 0;
        gm.soup.Crashed += v => { if (v > 1.5f) Debug.Log($"[LAP]   충돌 {v:0.0}m/s 위치 {bike.transform.position} 시간 {gm.Elapsed:0.0}"); };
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
            // 신호와 앞에 있는 차, 사람
            if (gm.traffic != null)
            {
                Vector3 dir = bike.transform.forward, front = bike.transform.position + dir;
                float room = Mathf.Min(gm.traffic.DistanceToRed(front, dir, bike.ForwardSpeed, 6f),
                    Traffic.Gap(front, dir, 0.45f, 16f, bike.GetComponent<Rigidbody>(), out _) - 2f) - 0.5f;
                if (!float.IsInfinity(room)) target = Mathf.Min(target, Mathf.Sqrt(2f * 4.5f * Mathf.Max(0f, room)));
            }
            float diff = target - bike.ForwardSpeed;
            bike.throttle = target <= 0f && bike.ForwardSpeed < 0.5f ? 0f : Mathf.Clamp(diff, -1f, 1f);
            yield return new WaitForFixedUpdate();
        }
        yield return null;
    }

    protected void Report(string name) => Debug.Log($"[LAP] {name}: 완료={gm.Delivered} 별={gm.Stars} 시간={gm.Elapsed:0.0}/{gm.Current.timeLimit:0} 국물={gm.soup.Amount:0.0} 위반={gm.Violations} " +
        $"점수={gm.soup.tuning.Score(gm.soup.Amount, gm.TimeLeft, gm.Violations)} 가속={gm.soup.LostBy(SpillCause.Accel):0.0} 제동={gm.soup.LostBy(SpillCause.Brake):0.0} " +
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
    public IEnumerator Title_Tutorial_Pause()
    {
        SceneManager.LoadScene("Prototype");
        yield return null;
        yield return null;
        gm = Object.FindAnyObjectByType<GameManager>();
        bike = gm.bike;
        var pause = Object.FindAnyObjectByType<PauseMenu>();
        var tutorial = Object.FindAnyObjectByType<Tutorial>();

        Assert.AreEqual(Phase.Title, gm.Phase);
        Assert.IsFalse(gm.playHud.activeSelf);
        pause.Set(true);
        Assert.IsFalse(pause.Paused, "시작 화면에서는 멈출 게 없음");
        gm.Accept();
        Assert.AreEqual(Phase.Title, gm.Phase, "주문을 보기 전에 출발하면 안 됨");
        gm.StartGame();
        Assert.IsTrue(gm.playHud.activeSelf && gm.orderPanel.activeSelf);

        Accept(false);
        yield return new WaitForSeconds(2f);
        Assert.IsTrue(tutorial.panel.activeSelf);
        Assert.AreEqual(0f, gm.Elapsed, "첫 주문은 출발하기 전에 시간이 흐르면 안 됨");
        bike.throttle = 1f;
        yield return new WaitForSeconds(1.5f);
        Assert.Greater(gm.Elapsed, 0.5f);

        float scale = Time.timeScale, elapsed = gm.Elapsed;
        Vector3 at = bike.transform.position;
        pause.Set(true);
        yield return new WaitForSecondsRealtime(0.3f);
        Assert.AreEqual(elapsed, gm.Elapsed);
        Assert.AreEqual(at, bike.transform.position, "멈추면 오토바이도 서야 함");
        pause.retry.onClick.Invoke();
        Assert.AreEqual(scale, Time.timeScale, "멈추기 전 빠르기로 돌아와야 함");
        Assert.AreEqual(Phase.Order, gm.Phase);
        pause.Set(true);
        pause.title.onClick.Invoke();
        Assert.AreEqual(Phase.Title, gm.Phase);
        Assert.IsFalse(gm.orderPanel.activeSelf);
    }

    [Test]
    public void SynthLoops_HaveNoSeam()
    {
        foreach (var clip in new[] { GameAudio.EngineLoop(), GameAudio.BrakeLoop(), GameAudio.RainLoop() })
        {
            var x = new float[clip.samples];
            clip.GetData(x, 0);
            float step = 0f, loud = 0f;
            for (int i = 1; i < x.Length; i++) { step = Mathf.Max(step, Mathf.Abs(x[i] - x[i - 1])); loud += x[i] * x[i]; }
            loud = Mathf.Sqrt(loud / x.Length);
            Debug.Log($"[LAP] 소리 {clip.name}: 크기 {loud:0.000}, 가장 큰 변화 {step:0.000}, 이음새 {Mathf.Abs(x[0] - x[^1]):0.000}");
            Assert.Greater(loud, 0.02f, clip.name);
            Assert.LessOrEqual(Mathf.Abs(x[0] - x[^1]), step, clip.name + "의 이음새가 튀면 안 됨");
        }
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
        new Vector2[] { new(2, 18), new(0, 80), new(60, 80), new(58.2f, 104) },
        new Vector2[] { new(62, 112), new(60, 160), new(120, 160), new(120.6f, 44) },
        new Vector2[] { new(100, 2), new(0, 0), new(-0.5f, 142) },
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
            Assert.AreEqual(0, gm.Violations, "신호를 지키고 사람을 피하면 감점이 없어야 함");
            Assert.AreEqual(gm.Current.rain, gm.weather.Raining);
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
    public IEnumerator RedLight_CostsPoints_GreenDoesNot()
    {
        yield return Load("Town");
        Accept(false);
        var s = gm.traffic.signals[0];
        foreach (var want in new[] { SignalLight.Green, SignalLight.Red })
        {
            int before = gm.Violations;
            bike.throttle = 0f;
            // 신호가 막 바뀌었을 때 들어간다
            float limit = Time.time + 40f;
            while (s.Light(gm.traffic, true) == want && Time.time < limit) yield return new WaitForFixedUpdate();
            while (s.Light(gm.traffic, true) != want && Time.time < limit) yield return new WaitForFixedUpdate();
            Assert.AreEqual(want, s.Light(gm.traffic, true));
            bike.Place(s.transform.position + new Vector3(0f, 0f, -9f), Quaternion.identity);
            bike.throttle = 1f;
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(before + (want == SignalLight.Red ? 1 : 0), gm.Violations, $"{want}에 들어갔을 때");
        }
        Assert.Less(gm.soup.tuning.Score(100f, 10f, gm.Violations), gm.soup.tuning.Score(100f, 10f));
    }

    [UnityTest]
    public IEnumerator Pedestrian_HopsAndCostsPoints()
    {
        yield return Load("Town");
        Accept(false);
        var walker = gm.traffic.people.First(p => p.signal == null);
        bike.Place(walker.transform.position + new Vector3(0f, 0f, -8f), Quaternion.identity);
        bike.throttle = 1f;
        yield return new WaitForSeconds(3f);
        Assert.AreEqual(1, gm.Violations);
    }

    [UnityTest]
    public IEnumerator Traffic_KeepsMoving_WithoutOverlap()
    {
        yield return Load("Town");
        bike.Place(new Vector3(90f, 0f, 82f), Quaternion.identity);   // 차가 안 다니는 곳
        yield return new WaitForFixedUpdate();
        Time.timeScale = 20f;
        var cars = gm.traffic.cars;
        var travelled = new float[cars.Length];
        float closest = float.MaxValue, end = Time.time + 120f;
        int ranRed = 0;
        var inside = new bool[cars.Length];
        while (Time.time < end)
        {
            for (int i = 0; i < cars.Length; i++)
            {
                travelled[i] += cars[i].Speed * Time.fixedDeltaTime;
                Vector3 p = cars[i].GetComponent<Rigidbody>().position;
                for (int j = 0; j < i; j++) closest = Mathf.Min(closest, Vector3.Distance(p, cars[j].GetComponent<Rigidbody>().position));
                bool now = false;
                foreach (var s in gm.traffic.signals)
                {
                    Vector3 d = p - s.transform.position;
                    // 앞 범퍼가 정지선을 막 넘은 때. 노란불에 넘는 것은 괜찮으니 반대쪽이 초록일 때만 센다
                    float line = TrafficSignal.StopLine - cars[i].nose - 0.5f;
                    if (Mathf.Abs(d.x) > line || Mathf.Abs(d.z) > line) continue;
                    now = true;
                    if (!inside[i] && s.Light(gm.traffic, Mathf.Abs(d.z) < Mathf.Abs(d.x)) == SignalLight.Green)
                    {
                        ranRed++;
                        Debug.Log($"[LAP]   신호 위반: 차 {i} 위치 {p} 속도 {cars[i].Speed:0.0} 시각 {gm.traffic.Clock:0.0}");
                    }
                }
                inside[i] = now;
            }
            yield return new WaitForFixedUpdate();
        }
        Debug.Log($"[LAP] 차 {cars.Length}대 2분: 가장 가까운 두 차 {closest:0.0}m, 이동 {travelled.Min():0}~{travelled.Max():0}m, 신호 위반 {ranRed}");
        Assert.Greater(closest, 3.5f, "차끼리 겹치면 안 됨");
        Assert.Greater(travelled.Min(), 250f, "멈춰 버린 차가 있으면 안 됨");
        Assert.AreEqual(0, ranRed, "차는 신호를 지켜야 함");
    }

    [UnityTest]
    public IEnumerator Rain_MakesBrakingLonger_AndSlides()
    {
        yield return Load("Town");
        Accept(false);
        var result = new List<(float stop, float slide)>();
        foreach (bool wet in new[] { false, true })
        {
            bike.wet = wet;
            bike.steer = 0f;
            bike.Place(new Vector3(60f, 0f, 146f), Quaternion.Euler(0f, 180f, 0f));
            bike.throttle = 1f;
            yield return new WaitForSeconds(1.2f);
            Vector3 from = bike.transform.position;
            bike.throttle = -1f;
            while (bike.ForwardSpeed > 0.6f) yield return new WaitForFixedUpdate();
            float stop = Vector3.Distance(from, bike.transform.position);

            bike.throttle = 0f;
            var rb = bike.GetComponent<Rigidbody>();
            bike.Place(new Vector3(60f, 0f, 110f), Quaternion.identity);
            rb.linearVelocity = Vector3.right * 2f;
            yield return new WaitForSeconds(0.3f);
            result.Add((stop, Mathf.Abs(rb.linearVelocity.x)));
        }
        Assert.Greater(result[1].stop, result[0].stop * 1.1f, "젖으면 늦게 서야 함");
        Assert.Greater(result[1].slide, result[0].slide * 2f, "젖으면 더 미끄러져야 함");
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
