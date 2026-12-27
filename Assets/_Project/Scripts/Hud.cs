using UnityEngine;
using UnityEngine.UI;

namespace Gukmul
{
    [System.Serializable]
    public class Marker
    {
        public RectTransform root, arrow;
        public Text title, detail;
        public RectTransform blip;
        [System.NonSerialized] public int shownDistance = -1;
    }

    /// <summary>영업 중 화면: 시간, 번 돈과 목표, 부스터, 실은 음식의 따뜻함, 콤보, 주문 표시, 작은 지도, 손님 한마디.</summary>
    public class Hud : MonoBehaviour
    {
        public GameManager gm;
        public Text clock, clockPop, money, goal, speed;
        public RectTransform goalFill, boostFill, comboFill, warmFill;
        public Image boostImage, warmImage;
        public GameObject orderCard, bubble, comboBar;
        public Text orderText, combo, trick, banner, bubbleText;
        [Tooltip("가게 3개, 손님 1개")]
        public Marker[] markers;
        public RectTransform map, mapBike;
        [Tooltip("지도에 보이는 땅: 왼쪽 아래와 크기 (m)")]
        public Vector2 mapOrigin = new Vector2(-12f, -12f), mapSize = new Vector2(144f, 184f);
        [Tooltip("길바닥에 그리는 안내선")]
        public LineRenderer route;
        public Color hurry = new Color(1f, 0.36f, 0.25f), calm = Color.white;
        public Color boostReady = new Color(0.35f, 0.8f, 1f), boostUsing = new Color(1f, 0.55f, 0.2f);
        public Color warm = new Color(1f, 0.55f, 0.2f), cold = new Color(0.5f, 0.7f, 1f);

        Camera cam;
        RectTransform canvas;
        float clockPopLeft, trickLeft, bannerLeft, bubbleLeft, goalPop, routeWait;
        int shownClock = -1, shownMoney = -1, shownSpeed = -1, shownCombo = -1;
        float moneyShown;

        void Awake()
        {
            cam = Camera.main;
            canvas = (RectTransform)transform;
        }

        void OnEnable()
        {
            gm.PickedUp += OnPickedUp;
            gm.Delivered += OnDelivered;
            gm.Spilled += OnSpilled;
            gm.Violated += OnViolated;
            gm.TimeAdded += OnTimeAdded;
            gm.GoalReached += OnGoal;
            gm.tricks.Done += OnTrick;
            gm.tricks.Broken += OnBroken;
        }

        void OnDisable()
        {
            gm.PickedUp -= OnPickedUp;
            gm.Delivered -= OnDelivered;
            gm.Spilled -= OnSpilled;
            gm.Violated -= OnViolated;
            gm.TimeAdded -= OnTimeAdded;
            gm.GoalReached -= OnGoal;
            gm.tricks.Done -= OnTrick;
            gm.tricks.Broken -= OnBroken;
        }

        void OnPickedUp(Order o)
        {
            orderText.text = $"{o.food.name}   {o.fare:N0}원\n{o.customer.name}";
            Say($"{o.customer.name}까지\n식기 전에 부탁해요!", 2.6f);
        }

        void OnDelivered(Order o, int stars, int pay)
        {
            Banner($"별 {stars}개!   +{pay:N0}원", new Color(1f, 0.86f, 0.3f));
            Say(Review(stars, gm.Warmth), 3.2f);
        }

        void OnSpilled(Order o)
        {
            Banner("다 쏟았어요!", hurry);
            Say("괜찮아요!\n다른 주문을 받아 봐요.", 2.6f);
        }

        void OnViolated(Violation v) => Banner($"{(v == Violation.Signal ? "신호 위반!" : "사람 조심!")}   벌금 {gm.soup.tuning.fine:N0}원", hurry);
        void OnGoal() => Banner("오늘 목표 달성!", new Color(0.55f, 1f, 0.6f), 2.6f);
        void OnBroken(int count) => Trick($"콤보 끊김  {count}", new Color(0.8f, 0.75f, 0.8f));
        void OnTrick(Trick t, int level, int pay) => Trick($"{Tricks.Name(t, level)}  +{pay:N0}원", level >= 3 ? new Color(1f, 0.6f, 0.85f) : new Color(1f, 0.9f, 0.55f));

        void OnTimeAdded(float seconds)
        {
            clockPop.text = $"+{seconds:0}초";
            clockPopLeft = 1.4f;
        }

        static string Review(int stars, float warmth)
        {
            string[] says = stars switch
            {
                5 => new[] { "국물이 그대로예요!\n최고예요!", "뜨끈뜨끈하네요!\n단골 할게요!", "우와, 벌써 왔어요?\n완벽해요!" },
                4 => new[] { "잘 먹을게요!\n맛있겠다!", "빨리 왔네요!\n고마워요!" },
                3 => new[] { "조금 흘렀지만\n괜찮아요!", "음, 나쁘지 않아요." },
                _ => warmth < 0.15f ? new[] { "다 식었잖아요...", "면이 불었어요..." } : new[] { "국물은 어디 갔죠?", "건더기만 왔네요..." },
            };
            return says[Random.Range(0, says.Length)];
        }

        void Say(string text, float seconds) { bubbleText.text = text; bubbleLeft = seconds; bubble.SetActive(true); }
        void Trick(string text, Color c) { trick.text = text; trick.color = c; trickLeft = 1.5f; }
        void Banner(string text, Color c, float seconds = 1.8f) { banner.text = text; banner.color = c; bannerLeft = seconds; }

        void Update()
        {
            if (Time.timeScale == 0f) return;
            float dt = Time.deltaTime;
            bool driving = gm.Phase == Phase.Drive;
            var bike = gm.bike;

            int seconds = Mathf.CeilToInt(gm.TimeLeft);
            if (seconds != shownClock) { shownClock = seconds; clock.text = seconds.ToString(); }
            bool late = driving && gm.TimeLeft < 10f;
            clock.color = late ? hurry : calm;
            clock.rectTransform.localScale = Vector3.one * (late ? 1f + 0.18f * (gm.TimeLeft - Mathf.Floor(gm.TimeLeft)) : 1f);
            Pop(clockPop, ref clockPopLeft, dt);

            moneyShown = Mathf.MoveTowards(moneyShown, gm.Earned, Mathf.Max(2000f, Mathf.Abs(gm.Earned - moneyShown) * 4f) * dt);
            int coins = Mathf.RoundToInt(moneyShown);
            if (coins != shownMoney)
            {
                shownMoney = coins;
                money.text = $"{coins:N0}원";
                goal.text = gm.Won ? "목표 달성!" : $"목표 {gm.Goal:N0}원";
                goalFill.anchorMax = new Vector2(Mathf.Clamp01(moneyShown / gm.Goal), 1f);
            }
            int kmh = Mathf.RoundToInt(Mathf.Abs(bike.ForwardSpeed) * 3.6f);
            if (kmh != shownSpeed) { shownSpeed = kmh; speed.text = kmh.ToString(); }
            boostFill.anchorMax = new Vector2(bike.Fuel, 1f);
            boostImage.color = bike.Boosting ? boostUsing : boostReady;

            bool carrying = gm.Carrying != null;
            if (orderCard.activeSelf != carrying) orderCard.SetActive(carrying);
            if (carrying)
            {
                warmFill.anchorMax = new Vector2(gm.Warmth, 1f);
                warmImage.color = Color.Lerp(cold, warm, gm.Warmth * 1.4f);
            }

            var t = gm.tricks;
            if (t.Combo != shownCombo)
            {
                shownCombo = t.Combo;
                combo.text = t.Combo > 1 ? $"콤보 {t.Combo}   x{t.Multiplier}" : "";
                combo.rectTransform.localScale = Vector3.one * 1.35f;
            }
            combo.rectTransform.localScale = Vector3.Lerp(combo.rectTransform.localScale, Vector3.one, 10f * dt);
            comboBar.SetActive(t.Combo > 1);
            comboFill.anchorMax = new Vector2(t.ComboLeft, 1f);
            Pop(trick, ref trickLeft, dt);
            Pop(banner, ref bannerLeft, dt);
            if ((bubbleLeft -= dt) <= 0f && bubble.activeSelf) bubble.SetActive(false);

            route.enabled = driving && carrying;
            if (route.enabled && (routeWait -= dt) <= 0f) { routeWait = 0.25f; DrawRoute(); }
        }

        static void Pop(Text t, ref float left, float dt)
        {
            left -= dt;
            t.enabled = left > 0f;
            if (left > 0f) t.rectTransform.localScale = Vector3.one * Mathf.Lerp(t.rectTransform.localScale.x, 1f, 12f * dt);
            else t.rectTransform.localScale = Vector3.one * 1.5f;
        }

        void DrawRoute()
        {
            Vector3 p = gm.bike.transform.position;
            var points = Streets.Route(p, gm.Carrying.customer.spot.position);
            route.positionCount = points.Count + 1;
            route.SetPosition(0, new Vector3(p.x, 0.07f, p.z));
            for (int i = 0; i < points.Count; i++) route.SetPosition(i + 1, new Vector3(points[i].x, 0.07f, points[i].z));
        }

        void LateUpdate()
        {
            for (int i = 0; i < markers.Length; i++)
            {
                bool customer = i == markers.Length - 1;
                bool show = gm.Phase == Phase.Drive && customer == (gm.Carrying != null);
                var m = markers[i];
                if (m.root.gameObject.activeSelf != show) { m.root.gameObject.SetActive(show); m.blip.gameObject.SetActive(show); m.shownDistance = -1; }
                if (!show) continue;
                var order = customer ? gm.Carrying : gm.Offers[i];
                Place(m, customer ? 0 : i, customer ? order.customer.spot.position : order.food.shop.position, order, customer);
            }
            var b = gm.bike.transform;
            mapBike.anchorMin = mapBike.anchorMax = OnMap(b.position);
            mapBike.localRotation = Quaternion.Euler(0f, 0f, -b.eulerAngles.y);
        }

        Vector2 OnMap(Vector3 p) => new Vector2((p.x - mapOrigin.x) / mapSize.x, (p.z - mapOrigin.y) / mapSize.y);

        void Place(Marker m, int row, Vector3 at, Order order, bool customer)
        {
            m.blip.anchorMin = m.blip.anchorMax = OnMap(at);
            int distance = Mathf.RoundToInt(Vector3.Distance(gm.bike.transform.position, at) / 5f) * 5;
            if (distance != m.shownDistance)
            {
                m.shownDistance = distance;
                m.title.text = customer ? order.customer.name : $"{order.food.name}  {order.fare:N0}원";
                m.detail.text = customer || order.food.note == "" ? $"{distance}m" : $"{distance}m   {order.food.note}";
            }
            Vector2 half = canvas.rect.size / 2f, limit = half - new Vector2(190f, 170f);
            Vector3 v = cam.WorldToViewportPoint(at + Vector3.up * 5.6f);
            Vector2 pos = new Vector2((v.x - 0.5f) * canvas.rect.width, (v.y - 0.5f) * canvas.rect.height);
            if (v.z < 0.5f)
            {
                // 뒤에 있으면 좌우 끝으로 보낸다
                Vector3 local = cam.transform.InverseTransformPoint(at);
                pos = new Vector2(Mathf.Sign(local.x) * half.x * 2f, -half.y * 0.2f);
            }
            var inside = new Vector2(Mathf.Clamp(pos.x, -limit.x, limit.x), Mathf.Clamp(pos.y, -limit.y + 120f, limit.y - 40f));
            bool off = Mathf.Abs(pos.x - inside.x) > 1f;
            if (off) inside.y = 4f - 84f * row;   // 옆으로 빠진 표시끼리 겹치지 않게 차례로 쌓는다
            m.root.anchoredPosition = inside;
            m.arrow.localRotation = Quaternion.Euler(0f, 0f, off ? (pos.x > 0f ? -90f : 90f) : 180f);
            m.arrow.anchoredPosition = off ? new Vector2(Mathf.Sign(pos.x) * 178f, 0f) : new Vector2(0f, -62f);
            // 가까이 가면 사람과 고리가 보이게 비켜 준다
            m.root.localScale = Vector3.one * (off ? 0.9f : Mathf.Lerp(0.62f, 1f, Mathf.InverseLerp(120f, 25f, distance)));
        }
    }
}
