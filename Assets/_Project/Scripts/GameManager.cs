using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gukmul
{
    [System.Serializable]
    public class Food
    {
        public string name = "국밥";
        [Tooltip("음식을 받는 자리. 앞쪽(+z)에 사장님이 선다")]
        public Transform shop;
        [Tooltip("기본 음식값 (원). 거리에 따라 더 붙는다")]
        public int price = 3000;
        [Tooltip("쏟아지는 양에 곱하는 값. 1보다 크면 잘 쏟아진다")]
        public float sensitivity = 1f;
        public Color color = new Color(0.93f, 0.42f, 0.12f);
        [Tooltip("이 음식을 싣고 있을 때 부스터가 차는 배율")]
        public float fuel = 1f;
        [Tooltip("주문 표시에 나오는 짧은 설명")]
        public string note = "";
    }

    [System.Serializable]
    public class Customer
    {
        public string name = "손님";
        [Tooltip("전달하는 자리. 앞쪽(+z)에 손님이 선다")]
        public Transform spot;
    }

    public class Order
    {
        public Food food;
        public Customer customer;
        public int fare;
        /// <summary>식기까지 걸리는 시간 (초)</summary>
        public float patience;
        /// <summary>가게에서 손님까지 길을 따라간 거리 (m)</summary>
        public float distance;
    }

    public enum Phase { Title, Ready, Drive, Result }

    /// <summary>
    /// 게임 흐름: 시작 화면 → 영업 준비(정비) → 하루 영업 → 정산 → 다음 날.
    /// 영업 중에는 멈추는 화면이 없다: 가게를 골라 음식을 받고, 배달하면 시간이 늘어나고, 시간이 다 되면 하루가 끝난다.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public BikeController bike;
        public SoupTank soup;
        public SoupVisual soupVisual;
        public ChaseCamera chase;
        public Tricks tricks;
        public Traffic traffic;
        public Weather weather;
        [Tooltip("하루를 시작하는 자리")]
        public Transform start;
        [Tooltip("냄비. 음식을 싣지 않았으면 숨긴다")]
        public GameObject pot;
        public Beacon[] shopBeacons;
        public Beacon customerBeacon;
        public Food[] foods;
        public Customer[] customers;

        [Header("받기와 전달")]
        public float zoneRadius = 4.2f;
        [Tooltip("이 속도(m/s)보다 느려야 음식을 받는다 / 전달된다")]
        public float pickupSpeed = 6f, deliverSpeed = 3.5f;

        [Tooltip("배달 거리 (m, 길을 따라)")]
        public float minDistance = 50f, maxDistance = 160f;

        [Header("시간 (초)")]
        public float startTime = 60f;
        [Tooltip("음식을 받으면 늘어나는 시간: 기본 + 배달 거리 1m마다")]
        public float pickupTime = 5f, timePerMeter = 0.075f;
        [Tooltip("전달하면 별 하나마다 늘어나는 시간")]
        public float timePerStar = 1.2f;
        [Tooltip("배달할 때마다 늘어나는 시간이 줄어드는 비율")]
        public float timeDecay = 0.955f;
        [Tooltip("식기까지의 시간: 기본 + 배달 거리 1m마다")]
        public float patienceBase = 14f, patiencePerMeter = 0.14f;
        [Tooltip("완전히 밤이 되는 때")]
        public float nightAt = 150f;

        [Header("돈 (원)")]
        [Tooltip("배달 거리 1m마다 붙는 값")]
        public float farePerMeter = 22f;
        [Tooltip("첫날 목표와 날마다 늘어나는 값")]
        public int firstGoal = 35000, goalStep = 9000;

        [Header("창")]
        public GameObject[] titleOnly;
        public GameObject playHud, readyPanel, resultPanel;
        public Button startButton, goButton, nextButton;
        public Text titleBest, readyTitle, readyBody, readyMoney, resultTitle, resultBody, nextLabel;
        public Button[] upgradeButtons;
        public Text[] upgradeLabels;
        public Image[] stars;
        public Color starOn = new Color(1f, 0.74f, 0.16f), starOff = new Color(0.85f, 0.78f, 0.7f);

        public Phase Phase { get; private set; }
        public int Day { get; private set; }
        public int Goal => firstGoal + goalStep * (Day - 1);
        public bool Rainy => Day % 3 == 0;
        public float TimeLeft { get; private set; }
        /// <summary>오늘 영업한 시간</summary>
        public float Elapsed { get; private set; }
        public int Earned { get; private set; }
        public int Deliveries { get; private set; }
        public int Spoiled { get; private set; }
        public int Violations { get; private set; }
        public int BestStars { get; private set; }
        public Order[] Offers { get; } = new Order[3];
        public Order Carrying { get; private set; }
        /// <summary>싣고 있는 음식의 따뜻함 0~1</summary>
        public float Warmth { get; private set; }
        public bool Won => Earned >= Goal;
        /// <summary>켜져 있으면 시간이 흐르지 않는다 (튜토리얼에서 출발하기 전)</summary>
        [System.NonSerialized] public bool holdClock;

        public event System.Action<Order> PickedUp;
        /// <summary>주문, 별, 받은 돈</summary>
        public event System.Action<Order, int, int> Delivered;
        public event System.Action<Order> Spilled;
        public event System.Action<Violation> Violated;
        public event System.Action<float> TimeAdded;
        public event System.Action GoalReached;
        public event System.Action<int> StarShown;
        public event System.Action<bool> Bought;

        void Awake()
        {
            startButton.onClick.AddListener(StartGame);
            goButton.onClick.AddListener(Go);
            nextButton.onClick.AddListener(Next);
            for (int i = 0; i < upgradeButtons.Length; i++)
            {
                int u = i;
                upgradeButtons[i].onClick.AddListener(() => BuyUpgrade((Upgrade)u));
            }
            traffic.Violated += OnViolated;
        }

        void Start() => ShowTitle();

        public void ShowTitle()
        {
            Prepare();
            Phase = Phase.Title;
            readyPanel.SetActive(false);
            foreach (var g in titleOnly) g.SetActive(true);
            titleBest.text = Save.BestEarned > 0 ? $"{Save.Day}일차   하루 최고 {Save.BestEarned:N0}원   최고 콤보 {Save.BestCombo}" : "";
        }

        public void StartGame()
        {
            if (Phase == Phase.Title) Prepare();
        }

        /// <summary>하루를 시작하기 전: 오늘 조건을 보고 오토바이를 정비한다.</summary>
        public void Prepare()
        {
            StopAllCoroutines();
            Phase = Phase.Ready;
            Day = Save.Day;
            TimeLeft = startTime;
            Elapsed = Earned = Deliveries = Spoiled = Violations = BestStars = 0;
            foreach (var g in titleOnly) g.SetActive(false);
            playHud.SetActive(false);
            resultPanel.SetActive(false);
            readyPanel.SetActive(true);

            Unload();
            bike.Place(start.position, start.rotation);
            HoldBike();
            bike.AddFuel(0.4f - bike.Fuel);
            bike.wet = Rainy;
            weather.Set(Rainy);
            weather.SetNight(0f);
            traffic.Restart(11 + Day * 2);
            tricks.Restart();
            chase.Snap();
            MakeOffers(true);
            ShowReady();
        }

        void ShowReady()
        {
            bike.enginePower = 1f + 0.08f * Save.Level(Upgrade.Engine);
            bike.tirePower = 1f + 0.15f * Save.Level(Upgrade.Tire);
            bike.boostPower = 1f + 0.2f * Save.Level(Upgrade.Boost);
            soup.lid = 1f - 0.12f * Save.Level(Upgrade.Lid);

            readyTitle.text = $"{Day}일차 영업 준비";
            readyBody.text = $"오늘 목표   {Goal:N0}원\n{DayNote()}";
            readyMoney.text = $"모은 돈   {Save.Money:N0}원";
            for (int i = 0; i < upgradeButtons.Length; i++)
            {
                var u = (Upgrade)i;
                int cost = Save.Cost(u);
                string price = cost == 0 ? "정비 끝!" : $"{cost:N0}원";
                upgradeLabels[i].text = $"{i + 1}. {UpgradeName(u)}   {Save.Level(u)}/{Save.MaxLevel}\n{UpgradeNote(u)}\n{price}";
                upgradeButtons[i].interactable = cost > 0 && Save.Money >= cost;
            }
        }

        string DayNote()
        {
            if (Day == 1) return "가게에서 음식을 받아 손님에게 배달하세요.\n배달할 때마다 시간이 늘어나요!";
            if (Rainy) return "비 오는 날! 길이 미끄럽지만\n드리프트는 더 잘 미끄러져요.";
            return Day == 2 ? "차가 늘었어요. 차 옆을 아슬아슬하게\n지나가면 콤보와 부스터가 쌓여요!" : "차가 점점 많아져요.\n묘기를 이어서 큰돈을 벌어 보세요.";
        }

        static string UpgradeName(Upgrade u) => u switch { Upgrade.Engine => "엔진", Upgrade.Tire => "타이어", Upgrade.Lid => "냄비 뚜껑", _ => "부스터 통" };
        static string UpgradeNote(Upgrade u) => u switch
        {
            Upgrade.Engine => "더 빨리 달려요",
            Upgrade.Tire => "드리프트 불꽃이 빨리 커져요",
            Upgrade.Lid => "국물이 덜 쏟아져요",
            _ => "부스터를 오래 써요",
        };

        public void BuyUpgrade(Upgrade u)
        {
            if (Phase != Phase.Ready) return;
            Bought?.Invoke(Save.Buy(u));
            ShowReady();
        }

        /// <summary>영업 시작.</summary>
        public void Go()
        {
            if (Phase != Phase.Ready) return;
            Phase = Phase.Drive;
            readyPanel.SetActive(false);
            playHud.SetActive(true);
            bike.readDevices = true;
            ShowBeacons();
        }

        /// <summary>정산 창에서 넘어간다. 목표를 채웠으면 다음 날, 아니면 같은 날을 다시.</summary>
        public void Next()
        {
            if (Phase == Phase.Result && resultPanel.activeSelf) Prepare();
        }

        void Update()
        {
            if (Time.timeScale == 0f) return;   // 일시정지
            if (Phase != Phase.Drive)
            {
                if (Phase == Phase.Ready) UpgradeKeys();
                if (Confirmed()) { if (Phase == Phase.Title) StartGame(); else if (Phase == Phase.Ready) Go(); else Next(); }
                return;
            }
            var k = Keyboard.current;
            if (k != null && k.rKey.wasPressedThisFrame) ResetBike();

            if (!holdClock)
            {
                TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
                Elapsed += Time.deltaTime;
            }
            weather.SetNight(Mathf.Clamp01(Elapsed / nightAt));

            float speed = Mathf.Abs(bike.ForwardSpeed);
            if (Carrying == null)
            {
                foreach (var o in Offers)
                    if (speed < pickupSpeed && Near(o.food.shop)) { PickUp(o); break; }
            }
            else
            {
                Warmth = Mathf.Max(0f, Warmth - Time.deltaTime / Carrying.patience);
                if (soup.IsEmpty) SpillAll();
                else if (speed < deliverSpeed && Near(Carrying.customer.spot)) Deliver();
            }
            if (TimeLeft <= 0f) EndDay();
        }

        bool Near(Transform t)
        {
            Vector3 d = t.position - bike.transform.position;
            return d.x * d.x + d.z * d.z < zoneRadius * zoneRadius;
        }

        // ---- 주문 ----

        /// <summary>새 주문 3개: 서로 다른 가게, 하나는 가까운 곳에서.</summary>
        void MakeOffers(bool first)
        {
            Vector3 here = bike.transform.position;
            var pool = new System.Collections.Generic.List<Food>(foods);
            // 방금 있던 자리의 가게가 또 나오면 그 자리에서 바로 받게 되니 뺀다
            pool.RemoveAll(f => Vector3.Distance(f.shop.position, here) < 12f);
            pool.Sort((a, b) => Vector3.Distance(a.shop.position, here).CompareTo(Vector3.Distance(b.shop.position, here)));
            for (int i = 0; i < Offers.Length; i++)
            {
                int pick = i == 0 ? (first ? 0 : Random.Range(0, 2)) : Random.Range(0, pool.Count);
                Offers[i] = MakeOrder(pool[pick]);
                pool.RemoveAt(pick);
            }
        }

        Order MakeOrder(Food food)
        {
            Customer who;
            float distance;
            int guard = 0;
            do
            {
                who = customers[Random.Range(0, customers.Length)];
                distance = Streets.Length(food.shop.position, who.spot.position);
            }
            while ((distance < minDistance || distance > maxDistance) && ++guard < 60);
            return new Order
            {
                food = food, customer = who, distance = distance,
                fare = Mathf.RoundToInt((food.price + distance * farePerMeter) / 100f) * 100,
                patience = patienceBase + distance * patiencePerMeter,
            };
        }

        void ShowBeacons()
        {
            for (int i = 0; i < shopBeacons.Length; i++)
            {
                if (Carrying == null) shopBeacons[i].Show(Offers[i].food.shop);
                else shopBeacons[i].Hide();
            }
            if (Carrying != null) customerBeacon.Show(Carrying.customer.spot);
        }

        void PickUp(Order o)
        {
            Carrying = o;
            Warmth = 1f;
            soup.Refill(o.food.sensitivity * (Rainy ? soup.tuning.rainLoss : 1f));
            soup.draining = true;
            soupVisual.SetColor(o.food.color);
            pot.SetActive(true);
            customerBeacon.Hide();
            ShowBeacons();
            AddTime(pickupTime + o.distance * timePerMeter);
            PickedUp?.Invoke(o);
        }

        void Deliver()
        {
            var o = Carrying;
            int stars = soup.tuning.Stars(soup.Ratio, Warmth);
            int pay = o.fare + soup.tuning.Tip(o.fare, stars);
            Deliveries++;
            BestStars += stars == 5 ? 1 : 0;
            Unload();
            Earn(pay);
            AddTime(stars * timePerStar);
            bike.AddFuel(0.06f * stars);
            customerBeacon.Leave(stars >= 3);
            MakeOffers(false);
            ShowBeacons();
            Delivered?.Invoke(o, stars, pay);
        }

        void SpillAll()
        {
            var o = Carrying;
            Spoiled++;
            Unload();
            customerBeacon.Hide();
            MakeOffers(false);
            ShowBeacons();
            Spilled?.Invoke(o);
        }

        void Unload()
        {
            Carrying = null;
            soup.Refill(1f);
            soup.draining = false;
            pot.SetActive(false);
        }

        public void Earn(int amount)
        {
            bool before = Won;
            Earned = Mathf.Max(0, Earned + amount);
            if (Won && !before) GoalReached?.Invoke();
        }

        void AddTime(float seconds)
        {
            seconds *= Mathf.Pow(timeDecay, Deliveries);
            TimeLeft += seconds;
            TimeAdded?.Invoke(seconds);
        }

        void OnViolated(Violation v)
        {
            if (Phase != Phase.Drive) return;
            Violations++;
            Earn(-soup.tuning.fine);
            Violated?.Invoke(v);
        }

        /// <summary>끼었을 때 가까운 길 가운데로 옮긴다. 대신 시간을 조금 잃는다.</summary>
        void ResetBike()
        {
            var route = Streets.Route(bike.transform.position, Carrying != null ? Carrying.customer.spot.position : Offers[0].food.shop.position);
            Vector3 p = Streets.OnRoad(bike.transform.position), to = route[0] - p;
            to.y = 0f;
            to = Mathf.Abs(to.x) > Mathf.Abs(to.z) ? new Vector3(to.x, 0f, 0f) : new Vector3(0f, 0f, to.z);
            bike.Place(p, to.sqrMagnitude > 1f ? Quaternion.LookRotation(to) : bike.transform.rotation);
            chase.Snap();
            TimeLeft = Mathf.Max(0f, TimeLeft - 2f);
        }

        static bool Confirmed()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) || g != null && g.buttonSouth.wasPressedThisFrame;
        }

        void UpgradeKeys()
        {
            var k = Keyboard.current;
            if (k == null) return;
            var keys = new[] { k.digit1Key, k.digit2Key, k.digit3Key, k.digit4Key };
            for (int i = 0; i < upgradeButtons.Length; i++) if (keys[i].wasPressedThisFrame) BuyUpgrade((Upgrade)i);
        }

        // ---- 정산 ----

        void EndDay()
        {
            Phase = Phase.Result;
            HoldBike();   // 손을 뗀 상태로 두면 감속해서 멈춘다
            soup.draining = false;
            foreach (var b in shopBeacons) b.Hide();
            customerBeacon.Hide();

            bool record = Earned > Save.BestEarned;
            Save.Money += Earned;
            if (record) Save.BestEarned = Earned;
            if (tricks.BestCombo > Save.BestCombo) Save.BestCombo = tricks.BestCombo;
            if (Won) Save.Day = Day + 1;
            PlayerPrefs.Save();

            resultTitle.text = Won ? $"{Day}일차 목표 달성!" : "오늘은 조금 모자라요";
            resultBody.text = $"번 돈   {Earned:N0} / {Goal:N0}원{(record ? "   최고 기록!" : "")}\n" +
                $"배달   {Deliveries}건 (별 5개 {BestStars}건)\n묘기로 번 돈   {tricks.Earned:N0}원   최고 콤보 {tricks.BestCombo}\n" +
                (Violations > 0 ? $"벌금   {Violations}번 -{Violations * soup.tuning.fine:N0}원\n" : "") +
                (Won ? "내일은 손님이 더 많을 거예요." : "번 돈은 그대로 남아요. 정비하고 다시!");
            nextLabel.text = Won ? "다음 날 (Enter)" : "다시 도전 (Enter)";
            StartCoroutine(ShowResult(DayStars(Earned / (float)Goal)));
        }

        /// <summary>목표를 채우면 별 3개, 훨씬 넘기면 5개</summary>
        public static int DayStars(float ratio) => ratio >= 1.8f ? 5 : ratio >= 1.35f ? 4 : ratio >= 1f ? 3 : ratio >= 0.6f ? 2 : 1;

        IEnumerator ShowResult(int count)
        {
            foreach (var s in stars) { s.color = starOff; s.rectTransform.localScale = Vector3.one; }
            yield return new WaitForSeconds(1.1f);
            playHud.SetActive(false);
            resultPanel.SetActive(true);
            for (int i = 0; i < count; i++)
            {
                stars[i].color = starOn;
                StarShown?.Invoke(i);
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.22f)
                {
                    stars[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(1.7f, 1f, t);
                    yield return null;
                }
                stars[i].rectTransform.localScale = Vector3.one;
            }
        }

        void HoldBike()
        {
            bike.readDevices = false;
            bike.throttle = bike.steer = 0f;
            bike.gentle = bike.drift = bike.boost = false;
        }

        public static string CauseName(SpillCause cause) => cause switch
        {
            SpillCause.Accel => "급가속",
            SpillCause.Brake => "급정거",
            SpillCause.Turn => "급커브",
            SpillCause.Bump => "덜컹",
            _ => "충돌",
        };
    }
}
