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

    [SetUp]
    public void SetUp()
    {
        // 물리 한 걸음(0.02초)은 그대로라 결과는 같고 기다리는 시간만 준다
        Time.timeScale = 5f;
        Save.prefix = $"test{System.Diagnostics.Process.GetCurrentProcess().Id}_";   // 에디터 두 개를 같이 돌려도 섞이지 않게
        Save.Clear();
        Random.InitState(5);
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        Save.Clear();
        Save.prefix = "";
    }

    protected IEnumerator Load(int day = 1)
    {
        Save.Day = day;
        SceneManager.LoadScene("Town");
        yield return null;
        yield return null;
        gm = Object.FindAnyObjectByType<GameManager>();
        bike = gm.bike;
        Object.FindAnyObjectByType<Tutorial>().enabled = false;   // 출발 전에 시간을 멈추지 않게
        gm.StartGame();
    }

    protected void Go()
    {
        gm.Go();
        bike.readDevices = false;
    }

    /// <summary>하루를 끝까지 자동으로 달린다. skilled면 드리프트와 부스터를 쓰고 신호를 무시한다.</summary>
    protected IEnumerator DriveDay(bool skilled, float maxTime = 400f)
    {
        Time.timeScale = 15f;
        float cruise = skilled ? 40f : 13f;
        List<Vector3> route = null;
        Vector3 goal = Vector3.zero, anchor = Vector3.zero;
        int at = 0;
        float stuck = 0f, pass = 0f;
        var body = bike.GetComponent<Rigidbody>();
        while (gm.Phase == Phase.Drive && gm.Elapsed < maxTime)
        {
            Vector3 p = bike.transform.position;
            p.y = 0f;
            Vector3 want = gm.Carrying != null ? gm.Carrying.customer.spot.position
                : gm.Offers.OrderBy(o => Streets.Length(p, o.food.shop.position)).First().food.shop.position;
            if (route == null || want != goal || stuck > 4f)
            {
                // 앞이 막혀 못 가면 사람이 R을 누르듯 길로 돌아가서, 잠깐은 기다리지 않고 지나간다
                if (stuck > 4f) { bike.Place(Streets.OnRoad(p), bike.transform.rotation); pass = 2f; }
                goal = want;
                route = Streets.Route(p, goal);
                at = 0;
                stuck = 0f;
            }
            while (at < route.Count - 1 && Vector3.Distance(p, route[at]) < 8f) at++;
            bool last = at == route.Count - 1;
            float left = Vector3.Distance(p, route[at]);
            // 길 가운데로 달리다가 끝에서만 손님 쪽으로 붙는다
            Vector3 aim = last && left > 13f ? Streets.OnRoad(goal) : route[at];
            Vector3 to = bike.transform.InverseTransformPoint(new Vector3(aim.x, bike.transform.position.y, aim.z));
            float angle = Mathf.Atan2(to.x, to.z);
            bike.steer = Mathf.Clamp(angle * 3f, -1f, 1f);

            float target = Mathf.Min(cruise, Mathf.Sqrt((skilled ? 9f : 6f) * 2f * Mathf.Max(0f, left - (last ? 2f : 9f)) + (last ? 4f : skilled ? 144f : 49f)));
            if (Mathf.Abs(angle) > 0.5f) target = Mathf.Min(target, skilled ? 12f : 6f);
            Vector3 dir = bike.transform.forward, front = bike.transform.position + dir;
            float room = Traffic.Gap(front, dir, 0.45f, 18f, body, out _) - 2f;
            if ((pass -= Time.fixedDeltaTime) > 0f) room = float.PositiveInfinity;
            float light = gm.traffic.DistanceToRed(front, dir, bike.ForwardSpeed, 6f);
            bool red = light < 12f;
            if (!skilled) room = Mathf.Min(room, light);
            if (!float.IsInfinity(room)) target = Mathf.Min(target, Mathf.Sqrt(9f * Mathf.Max(0f, room - 0.5f)));

            bike.drift = skilled && Mathf.Abs(angle) > (bike.DriftDir != 0 ? 0.2f : 0.6f);
            bike.boost = skilled && bike.Fuel > 0.1f && Mathf.Abs(angle) < 0.12f && left > 32f && target > 20f;
            bike.throttle = Mathf.Clamp(target - bike.ForwardSpeed, -1f, 1f);
            // 울타리에 대고 비비며 조금씩 움직이는 것도 막힌 것이다
            if (Vector3.Distance(p, anchor) > 3f || !skilled && red) { anchor = p; stuck = 0f; }
            else stuck += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }
        yield return null;
    }

    protected void Report(string name) => Debug.Log($"[LAP] {name}: 시간 {gm.Elapsed:0}초 배달 {gm.Deliveries} (별5 {gm.BestStars}, 쏟음 {gm.Spoiled}) 번 돈 {gm.Earned}/{gm.Goal} 묘기 {gm.tricks.Earned} 콤보 {gm.tricks.BestCombo} 위반 {gm.Violations}");
}

/// <summary>영업 하루의 흐름과 묘기.</summary>
public class LoopTests : DrivingTests
{
    [UnityTest]
    public IEnumerator Title_Ready_Tutorial_Pause()
    {
        SceneManager.LoadScene("Town");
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
        gm.StartGame();
        Assert.IsTrue(gm.readyPanel.activeSelf);
        Assert.IsFalse(gm.pot.activeSelf, "음식을 받기 전에는 냄비가 없음");
        Go();
        yield return new WaitForSeconds(2f);
        Assert.IsTrue(tutorial.panel.activeSelf);
        Assert.AreEqual(gm.startTime, gm.TimeLeft, "첫날은 출발하기 전에 시간이 흐르면 안 됨");
        bike.throttle = 1f;
        yield return new WaitForSeconds(1.2f);
        Assert.Less(gm.TimeLeft, gm.startTime);

        float scale = Time.timeScale, left = gm.TimeLeft;
        Vector3 p = bike.transform.position;
        pause.Set(true);
        yield return new WaitForSecondsRealtime(0.3f);
        Assert.AreEqual(left, gm.TimeLeft);
        Assert.AreEqual(p, bike.transform.position, "멈추면 오토바이도 서야 함");
        pause.retry.onClick.Invoke();
        Assert.AreEqual(scale, Time.timeScale, "멈추기 전 빠르기로 돌아와야 함");
        Assert.AreEqual(Phase.Ready, gm.Phase);
        pause.Set(true);
        pause.title.onClick.Invoke();
        Assert.AreEqual(Phase.Title, gm.Phase);
        Assert.IsFalse(gm.readyPanel.activeSelf);
    }

    [UnityTest]
    public IEnumerator TimeOut_EndsDay_KeepsMoney_AndUpgrades()
    {
        yield return Load();
        Go();
        gm.Earn(5000);
        Time.timeScale = 30f;
        yield return new WaitForSeconds(gm.startTime + 3f);
        Assert.AreEqual(Phase.Result, gm.Phase);
        Assert.IsTrue(gm.resultPanel.activeSelf);
        Assert.IsFalse(gm.Won);
        Assert.AreEqual(5000, Save.Money);
        Assert.AreEqual(1, Save.Day, "목표를 못 채우면 같은 날을 다시");

        Save.Money = 13000;
        gm.Next();
        Assert.AreEqual(Phase.Ready, gm.Phase);
        float before = bike.TopSpeed;
        gm.BuyUpgrade(Upgrade.Engine);
        Assert.AreEqual(1, Save.Level(Upgrade.Engine));
        Assert.AreEqual(1000, Save.Money);
        Assert.Greater(bike.TopSpeed, before);
        gm.BuyUpgrade(Upgrade.Engine);
        Assert.AreEqual(1, Save.Level(Upgrade.Engine), "돈이 모자라면 못 산다");

        Go();
        gm.Earn(gm.Goal);
        yield return new WaitForSeconds(gm.startTime + 3f);
        Assert.IsTrue(gm.Won);
        Assert.AreEqual(2, Save.Day, "목표를 채우면 다음 날");
    }

    [UnityTest]
    public IEnumerator Drift_KeepsSoupAndSpeed_AndFillsBoost()
    {
        yield return Load();
        Go();
        var result = new List<(float lost, float speed)>();
        // 아무것도 없는 넓은 바닥에서 돈다
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position = new Vector3(600f, -0.5f, 0f);
        floor.transform.localScale = new Vector3(400f, 1f, 400f);
        Physics.SyncTransforms();
        foreach (bool drift in new[] { false, true })
        {
            bike.Place(new Vector3(600f, 0f, 0f), Quaternion.identity);
            bike.GetComponent<Rigidbody>().linearVelocity = Vector3.forward * 17f;
            gm.soup.Refill(1f);
            gm.soup.draining = true;
            bike.AddFuel(-1f);
            bike.throttle = 1f;
            bike.steer = 1f;
            bike.drift = drift;
            yield return new WaitForSeconds(1.3f);
            result.Add((gm.soup.LostBy(SpillCause.Turn), bike.GetComponent<Rigidbody>().linearVelocity.magnitude));
            Assert.AreEqual(drift ? 1 : 0, bike.DriftDir);
            bike.drift = false;
            bike.steer = 0f;
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(drift, bike.Fuel > 0.2f, "드리프트해야 부스터가 찬다");
        }
        Debug.Log($"[LAP] 커브 1.3초: 그냥 {result[0].lost:0.0} 잃고 {result[0].speed:0.0}m/s, 드리프트 {result[1].lost:0.0} 잃고 {result[1].speed:0.0}m/s");
        Assert.Greater(result[0].lost, 3f, "그냥 확 꺾으면 쏟아져야 함");
        Assert.Less(result[1].lost, result[0].lost * 0.5f, "드리프트하면 덜 쏟아져야 함");
        Assert.Greater(result[1].speed, 12f, "드리프트해도 느려지지 않아야 함");

        bike.Place(new Vector3(600f, 0f, -150f), Quaternion.identity);
        bike.AddFuel(1f);
        bike.throttle = 1f;
        yield return new WaitForSeconds(2f);
        bike.boost = true;
        yield return new WaitForSeconds(1.5f);
        Assert.Greater(bike.ForwardSpeed, bike.TopSpeed * 1.1f, "부스터는 최고 속도를 넘어야 함");
        Assert.Less(bike.Fuel, 0.6f);
    }

    [UnityTest]
    public IEnumerator Ramp_Smash_NearMiss_BuildCombo()
    {
        yield return Load();
        Go();
        yield return null;
        // 골목 점프대
        bike.Place(new Vector3(12f, 0f, 40f), Quaternion.Euler(0f, 90f, 0f));
        bike.GetComponent<Rigidbody>().linearVelocity = Vector3.right * 14f;
        gm.soup.Refill(1f);
        gm.soup.draining = true;
        bike.throttle = 1f;
        float air = 0f;
        for (float t = 0f; t < 2.4f; t += Time.fixedDeltaTime) { air = Mathf.Max(air, bike.AirTime); yield return new WaitForFixedUpdate(); }
        Debug.Log($"[LAP] 점프 {air:0.00}초, 착지로 잃은 국물 {gm.soup.LostBy(SpillCause.Bump):0.0}, 콤보 {gm.tricks.Combo}");
        Assert.Greater(air, 0.42f, "점프대에서 떠야 함");
        Assert.GreaterOrEqual(gm.tricks.Combo, 1);
        Assert.Less(gm.soup.LostBy(SpillCause.Bump), 25f, "점프 한 번에 다 쏟으면 안 됨");

        // 상자
        int combo = gm.tricks.Combo;
        var box = Object.FindObjectsByType<Smashable>(FindObjectsSortMode.None).First(s => s.name == "Crate" && Mathf.Abs(s.transform.position.x - 56.4f) < 0.5f);
        bike.Place(new Vector3(box.transform.position.x, 0f, box.transform.position.z - 14f), Quaternion.identity);
        bike.GetComponent<Rigidbody>().linearVelocity = Vector3.forward * 12f;
        yield return new WaitForSeconds(1.2f);
        Assert.Greater(gm.tricks.Combo, combo, "상자를 치면 콤보");
        Assert.Greater(bike.ForwardSpeed, 9f, "상자는 속도를 거의 줄이지 않는다");

        // 마주 오는 차 옆
        combo = gm.tricks.Combo;
        var car = gm.traffic.cars.First(c => c.isActiveAndEnabled && c.Speed > 4f && Mathf.Abs(c.transform.forward.z) > 0.99f && c.transform.position.z > 40f && c.transform.position.z < 130f);
        Vector3 f = car.transform.forward;
        bike.Place(car.transform.position + f * 26f - Vector3.Cross(Vector3.up, f) * 2.2f, Quaternion.LookRotation(-f));
        bike.GetComponent<Rigidbody>().linearVelocity = -f * 14f;
        yield return new WaitForSeconds(1.8f);
        Assert.Greater(gm.tricks.Combo, combo, "차 옆을 스치면 콤보");
    }

    [UnityTest]
    public IEnumerator EmptySoup_LosesOrder_ButDayGoesOn()
    {
        yield return Load();
        Go();
        var o = gm.Offers[0];
        bike.Place(o.food.shop.position, Quaternion.identity);
        yield return null;
        yield return null;
        Assert.AreSame(o, gm.Carrying);
        Assert.IsTrue(gm.pot.activeSelf && gm.customerBeacon.Shown);
        Assert.IsFalse(gm.shopBeacons.Any(b => b.Shown));
        gm.soup.tuning = Object.Instantiate(gm.soup.tuning);   // 에셋 원본을 건드리지 않게
        gm.soup.tuning.accelThreshold = 0f;
        gm.soup.tuning.accelLoss = 1000f;
        bike.throttle = 1f;
        yield return new WaitForSeconds(1f);
        Assert.IsNull(gm.Carrying);
        Assert.AreEqual(1, gm.Spoiled);
        Assert.AreEqual(Phase.Drive, gm.Phase, "쏟아도 영업은 계속");
        Assert.IsTrue(gm.shopBeacons.All(b => b.Shown));
    }

    [Test]
    public void SynthLoops_HaveNoSeam()
    {
        foreach (var clip in new[] { GameAudio.EngineLoop(), GameAudio.BrakeLoop(), GameAudio.RainLoop(), GameAudio.BoostLoop() })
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
}

/// <summary>하루를 통째로 자동 운전해서 난이도와 돈의 균형을 본다.</summary>
public class DayTests : DrivingTests
{
    [UnityTest]
    [Timeout(300000)]
    public IEnumerator CarefulDay_Delivers_SkilledDay_EarnsMore()
    {
        var earned = new List<int>();
        foreach (bool skilled in new[] { false, true })
        {
            int sum = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                Save.Clear();
                yield return Load();
                Random.InitState(seed);
                gm.Prepare();
                Go();
                yield return DriveDay(skilled);
                Report((skilled ? "능숙하게 " : "조심히 ") + seed);
                Assert.AreEqual(Phase.Result, gm.Phase, "하루는 끝나야 함");
                sum += gm.Earned;
            }
            earned.Add(sum / 3);
        }
        Assert.Greater(earned[1], earned[0] * 1.25f, "잘 몰면 확실히 더 벌어야 함");
        Assert.Greater(earned[1], gm.firstGoal, "잘 몰면 첫날 목표를 채워야 함");
    }

    [UnityTest]
    [Timeout(300000)]
    public IEnumerator RainyNight_IsPlayable()
    {
        yield return Load(3);
        Assert.IsTrue(gm.Rainy && gm.weather.Raining && bike.wet);
        Go();
        yield return DriveDay(true);
        Report("비 오는 3일차");
        Assert.GreaterOrEqual(gm.Deliveries, 2);
        Assert.Greater(gm.weather.Night, 0.3f, "영업하는 동안 어두워져야 함");
    }
}

/// <summary>동네: 차, 신호, 사람, 장애물, 빗길.</summary>
public class TownTests : DrivingTests
{
    [UnityTest]
    public IEnumerator Walls_AreSolid_AndSpillSoup()
    {
        yield return Load();
        Go();
        var car = Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).First(c => c.name == "CarCollider" && c.size.z > c.size.x);
        bike.Place(new Vector3(car.bounds.center.x, 0f, car.bounds.min.z - 6f), Quaternion.identity);
        gm.soup.Refill(1f);
        gm.soup.draining = true;
        bike.throttle = 1f;
        yield return new WaitForSeconds(2.5f);
        Assert.Greater(gm.soup.LostBy(SpillCause.Crash), 5f, "차에 부딪히면 쏟아져야 함");
        Assert.Less(bike.transform.position.z, car.bounds.center.z, "차를 뚫고 지나가면 안 됨");
        // 막힌 채로 계속 가속해도 움직이지 않으니 쏟아지면 안 된다
        float before = gm.soup.Amount;
        yield return new WaitForSeconds(3f);
        Assert.AreEqual(before, gm.soup.Amount, 1f, "막혀서 서 있는데 국물이 줄면 안 됨");
        // 그대로 가속하면서 왼쪽으로 꺾으면 차를 돌아 나가야 한다
        bike.steer = -1f;
        float left = 0f;
        for (float t = 0f; t < 4f; t += Time.fixedDeltaTime) { left = Mathf.Max(left, bike.ForwardSpeed); yield return new WaitForFixedUpdate(); }
        Assert.Greater(left, 4f, "차 뒤에 끼면 스스로 빠져나올 수 있어야 함");
    }

    [UnityTest]
    public IEnumerator RedLight_AndPedestrian_AreFined()
    {
        yield return Load();
        Go();
        gm.Earn(9000);
        var s = gm.traffic.signals[0];
        foreach (var want in new[] { SignalLight.Green, SignalLight.Red })
        {
            int before = gm.Violations;
            bike.throttle = 0f;
            // 신호가 막 바뀌었을 때 들어간다
            float limit = Time.time + 40f;
            while (s.Light(gm.traffic, true) == want && Time.time < limit) yield return new WaitForFixedUpdate();
            while (s.Light(gm.traffic, true) != want && Time.time < limit) yield return new WaitForFixedUpdate();
            bike.Place(s.transform.position + new Vector3(0f, 0f, -9f), Quaternion.identity);
            bike.throttle = 1f;
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(before + (want == SignalLight.Red ? 1 : 0), gm.Violations, $"{want}에 들어갔을 때");
        }
        int fined = gm.Violations;
        var walker = gm.traffic.people.First(p => p.signal == null);
        bike.Place(walker.transform.position + new Vector3(0f, 0f, -8f), Quaternion.identity);
        bike.throttle = 1f;
        yield return new WaitForSeconds(2f);
        Assert.AreEqual(fined + 1, gm.Violations, "사람을 놀라게 하면 벌금");
    }

    [UnityTest]
    public IEnumerator Traffic_KeepsMoving_WithoutOverlap()
    {
        yield return Load();
        gm.traffic.Restart();   // 차가 가장 많은 날
        bike.Place(new Vector3(90f, 0f, 45f), Quaternion.identity);   // 공원 안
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
        yield return Load();
        gm.Go();
        bike.readDevices = false;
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
    public IEnumerator Sites_AreClear_AndReachable()
    {
        yield return Load();
        yield return new WaitForFixedUpdate();
        foreach (var t in gm.foods.Select(f => f.shop).Concat(gm.customers.Select(c => c.spot)))
            Assert.IsFalse(Physics.CheckSphere(t.position + Vector3.up * 1.2f, 1f, 1), $"{t.name} 자리에 장애물이 있음");
        // 골목과 공원 길은 양 끝이 뚫려 있어야 한다 (점프대 위 높이에서 본다)
        foreach (var (a, b) in new[] { (new Vector3(3, 1.6f, 40), new Vector3(57, 1.6f, 40)), (new Vector3(3, 1.6f, 120), new Vector3(57, 1.6f, 120)), (new Vector3(63, 1.6f, 120), new Vector3(117, 1.6f, 120)),
                     (new Vector3(63, 1.6f, 40), new Vector3(117, 1.6f, 40)), (new Vector3(90, 1.6f, 3), new Vector3(90, 1.6f, 77)) })
            Assert.IsFalse(Physics.SphereCast(a, 0.45f, (b - a).normalized, out var hit, (b - a).magnitude, 1), $"{a}에서 {b}로 가는 길이 {hit.collider?.name}에 막힘");
        foreach (var food in gm.foods) foreach (var c in gm.customers)
            Assert.AreEqual(c.spot.position, Streets.Route(food.shop.position, c.spot.position).Last());
    }
}
