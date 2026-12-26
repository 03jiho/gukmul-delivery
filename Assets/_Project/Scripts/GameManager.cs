using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gukmul
{
    [System.Serializable]
    public class Order
    {
        public string food = "국밥", customer = "손님";
        [Tooltip("출발하는 자리와 방향")]
        public Transform shop;
        [Tooltip("전달하는 자리")]
        public Transform spot;
        [Tooltip("제한시간 (초)")]
        public float timeLimit = 60f;
        [Tooltip("쏟아지는 양에 곱하는 값. 1보다 크면 잘 쏟아진다")]
        public float sensitivity = 1f;
        public Color soupColor = new Color(0.93f, 0.42f, 0.12f);
        [Tooltip("비가 오는 주문. 길이 미끄럽고 더 쏟아진다")]
        public bool rain;
    }

    public enum Phase { Title, Order, Drive, Result, Summary }

    /// <summary>게임 흐름: 시작 화면 → 주문 받기 → 운전 → 전달(또는 실패) → 별점 → 다음 주문 → 마지막에 합계.</summary>
    public class GameManager : MonoBehaviour
    {
        public BikeController bike;
        public SoupTank soup;
        public SoupVisual soupVisual;
        public ChaseCamera chase;
        [Tooltip("목적지 표시. 주문마다 손님 자리로 옮겨 간다")]
        public Transform goal;
        [Tooltip("신호, 차, 보행자. 없어도 된다 (시험용 씬)")]
        public Traffic traffic;
        [Tooltip("비. 없어도 된다 (시험용 씬)")]
        public Weather weather;
        public Order[] orders;
        [Tooltip("목적지 반경 (m)")]
        public float deliverRadius = 3f;
        [Tooltip("이 속도(m/s)보다 느려야 전달된다")]
        public float deliverMaxSpeed = 1.5f;

        [Header("HUD")]
        public Text timeText;
        public Text speedText, hintText;
        [Tooltip("신호 위반처럼 점수가 깎일 때 뜨는 글자")]
        public Text warnText;
        [Tooltip("목적지 방향을 가리키는 화살표 (위쪽이 정면)")]
        public RectTransform arrow;
        public Color timeColor = Color.white, hurryColor = new Color(1f, 0.36f, 0.25f);

        [Header("시작 화면")]
        [Tooltip("시작 화면에서만 켜지는 것 (제목, 카메라)")]
        public GameObject[] titleOnly;
        [Tooltip("시작 화면에서는 숨기는 것 (게이지, 시간 등)")]
        public GameObject playHud;
        public Button startButton;

        [Header("주문 창")]
        public GameObject orderPanel;
        public Text orderTitle, orderBody;
        public Button acceptButton;

        [Header("결과 창")]
        public GameObject resultPanel;
        public Text resultTitle, resultBody, nextLabel;
        public Image[] stars;
        public Button nextButton;
        public Color starOn = new Color(1f, 0.74f, 0.16f), starOff = new Color(0.85f, 0.78f, 0.7f);
        [Tooltip("실패했을 때 쏟아지는 장면을 보여주고 나서 결과 창을 띄우는 시간 (초)")]
        public float failDelay = 0.8f;

        public Phase Phase { get; private set; }
        public int Index { get; private set; }
        public Order Current => orders[Index];
        public float Elapsed { get; private set; }
        public float TimeLeft => Mathf.Max(0f, Current.timeLimit - Elapsed);
        public bool Finished => Phase >= Phase.Result;
        public bool Delivered { get; private set; }
        public int Stars { get; private set; }
        /// <summary>이번 주문에서 규칙을 어긴 횟수</summary>
        public int Violations { get; private set; }
        /// <summary>켜져 있으면 시간이 흐르지 않는다 (튜토리얼에서 출발하기 전)</summary>
        [System.NonSerialized] public bool holdClock;
        /// <summary>결과 창에서 별이 하나 켜질 때마다 (몇 번째인지)</summary>
        public event System.Action<int> StarShown;
        public int TotalStars { get; private set; }
        public int TotalScore { get; private set; }

        void Awake()
        {
            startButton.onClick.AddListener(StartGame);
            acceptButton.onClick.AddListener(Accept);
            nextButton.onClick.AddListener(Next);
            if (traffic != null) traffic.Violated += OnViolated;
        }

        void Start() => ShowTitle();

        public void ShowTitle()
        {
            ShowOrder(0);
            Phase = Phase.Title;
            orderPanel.SetActive(false);
            TitleVisible(true);
        }

        /// <summary>시작 화면에서 첫 주문으로 넘어간다.</summary>
        public void StartGame()
        {
            if (Phase != Phase.Title) return;
            Phase = Phase.Order;
            TitleVisible(false);
            orderPanel.SetActive(true);
        }

        void TitleVisible(bool on)
        {
            foreach (var g in titleOnly) g.SetActive(on);
            playHud.SetActive(!on);
        }

        /// <summary>같은 주문을 처음부터 다시.</summary>
        public void Retry() => ShowOrder(Index);

        void ShowOrder(int index)
        {
            StopAllCoroutines();
            Index = index;
            if (index == 0) TotalStars = TotalScore = 0;
            Phase = Phase.Order;
            Elapsed = 0f;
            Delivered = false;
            Stars = Violations = 0;
            warnTimer = 0f;

            var o = Current;
            bike.Place(o.shop.position, o.shop.rotation);
            HoldBike();
            bike.wet = o.rain;
            soup.Refill(o.sensitivity * (o.rain ? soup.tuning.rainLoss : 1f));
            if (weather != null) weather.Set(o.rain);
            if (traffic != null) traffic.Restart();
            soup.draining = false;
            soupVisual.SetColor(o.soupColor);
            chase.Snap();
            goal.position = o.spot.position;

            resultPanel.SetActive(false);
            orderPanel.SetActive(true);
            orderTitle.text = $"주문 {index + 1}/{orders.Length}   {o.food}";
            string spill = o.sensitivity > 1.1f ? "찰랑찰랑, 아주 잘 쏟아져요" : o.sensitivity < 0.9f ? "걸쭉해서 잘 안 쏟아져요" : "보통이에요";
            orderBody.text = $"받는 곳   {o.customer}\n제한시간   {o.timeLimit:0}초\n국물   {spill}" + (o.rain ? "\n날씨   비! 길이 미끄러워요" : "");
        }

        /// <summary>주문을 받고 출발한다.</summary>
        public void Accept()
        {
            if (Phase != Phase.Order) return;
            Phase = Phase.Drive;
            orderPanel.SetActive(false);
            soup.draining = true;
            bike.readDevices = true;
        }

        /// <summary>결과 창에서 넘어간다: 실패면 같은 주문을 다시, 성공이면 다음 주문, 끝이면 합계.</summary>
        public void Next()
        {
            if (Phase == Phase.Summary) ShowOrder(0);
            else if (Phase != Phase.Result || !resultPanel.activeSelf) return;
            else if (!Delivered) ShowOrder(Index);
            else if (Index + 1 < orders.Length) ShowOrder(Index + 1);
            else ShowSummary();
        }

        void Update()
        {
            if (Time.timeScale == 0f) return;   // 일시정지
            speedText.text = $"{Mathf.Abs(bike.ForwardSpeed) * 3.6f:0} km/h";
            timeText.text = $"{Mathf.CeilToInt(TimeLeft)}초";
            timeText.color = Phase == Phase.Drive && TimeLeft < 10f ? hurryColor : timeColor;
            GuideToGoal(out float dist);
            warnTimer -= Time.deltaTime;
            warnText.enabled = warnTimer > 0f;
            warnText.rectTransform.localScale = Vector3.one * (1f + 0.5f * Mathf.Clamp01(warnTimer / WarnTime * 6f - 5f));

            if (Phase != Phase.Drive)
            {
                if (Confirmed()) { if (Phase == Phase.Title) StartGame(); else if (Phase == Phase.Order) Accept(); else Next(); }
                return;
            }
            var k = Keyboard.current;
            if (k != null && k.rKey.wasPressedThisFrame) { Retry(); return; }

            if (!holdClock) Elapsed += Time.deltaTime;
            bool inZone = dist < deliverRadius;
            hintText.text = inZone ? "멈춰서 전달하세요!" : $"{Current.customer}   {dist:0}m";

            if (soup.IsEmpty) Finish(false, "국물이 다 쏟아졌어요.");
            else if (inZone && Mathf.Abs(bike.ForwardSpeed) < deliverMaxSpeed) Finish(true, null);
            else if (TimeLeft <= 0f) Finish(false, "제한시간이 지났어요.");
        }

        const float WarnTime = 1.6f;
        float warnTimer;

        void OnViolated(Violation v)
        {
            if (Phase != Phase.Drive) return;
            Violations++;
            warnTimer = WarnTime;
            warnText.text = $"{(v == Violation.Signal ? "신호 위반!" : "사람 조심!")}  -{soup.tuning.violationPoints}점";
        }

        static bool Confirmed()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) || g != null && g.buttonSouth.wasPressedThisFrame;
        }

        void GuideToGoal(out float dist)
        {
            Vector3 to = goal.position - bike.transform.position;
            to.y = 0f;
            dist = to.magnitude;
            arrow.gameObject.SetActive(Phase == Phase.Drive && dist > deliverRadius);
            Vector3 view = chase.transform.forward;
            view.y = 0f;
            arrow.localRotation = Quaternion.Euler(0f, 0f, -Vector3.SignedAngle(view, to, Vector3.up));
        }

        void Finish(bool delivered, string reason)
        {
            Phase = Phase.Result;
            Delivered = delivered;
            soup.draining = false;
            HoldBike();   // 손을 뗀 상태로 두면 감속해서 멈춘다
            hintText.text = "";

            if (delivered)
            {
                Stars = soup.tuning.Stars(soup.Ratio, TimeLeft / Current.timeLimit, Violations);
                int score = soup.tuning.Score(soup.Amount, TimeLeft, Violations);
                TotalStars += Stars;
                TotalScore += score;
                resultTitle.text = "배달 완료!";
                resultBody.text = $"남은 국물   {soup.Ratio * 100f:0}%\n남은 시간   {TimeLeft:0}초\n{WorstCause()}\n{(Violations > 0 ? $"교통 위반   {Violations}번 -{Violations * soup.tuning.violationPoints}점\n" : "")}점수   {score}";
                nextLabel.text = Index + 1 < orders.Length ? "다음 주문 (Enter)" : "오늘의 결과 (Enter)";
            }
            else
            {
                resultTitle.text = "배달 실패";
                resultBody.text = $"{reason}\n{WorstCause()}\n\nShift를 누르면 살살 몰 수 있어요.";
                nextLabel.text = "다시 하기 (Enter)";
            }
            StartCoroutine(ShowResult(Stars, delivered ? 0f : failDelay));
        }

        void ShowSummary()
        {
            Phase = Phase.Summary;
            resultTitle.text = "오늘 배달 끝!";
            resultBody.text = $"받은 별   {TotalStars}/{orders.Length * stars.Length}\n총점   {TotalScore}\n\n수고하셨어요!";
            nextLabel.text = "처음부터 다시 (Enter)";
            StopAllCoroutines();
            StartCoroutine(ShowResult(Mathf.RoundToInt(TotalStars / (float)orders.Length), 0f));
        }

        /// <summary>결과 창을 띄우고 별을 하나씩 튀어나오게 한다.</summary>
        IEnumerator ShowResult(int count, float delay)
        {
            foreach (var s in stars) { s.color = starOff; s.rectTransform.localScale = Vector3.one; }
            if (delay > 0f) yield return new WaitForSeconds(delay);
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
            bike.throttle = 0f;
            bike.steer = 0f;
            bike.gentle = false;
        }

        string WorstCause()
        {
            var worst = SpillCause.Accel;
            foreach (SpillCause c in System.Enum.GetValues(typeof(SpillCause)))
                if (soup.LostBy(c) > soup.LostBy(worst)) worst = c;
            float percent = soup.LostBy(worst) / soup.tuning.startAmount * 100f;
            return percent < 1f ? "거의 안 쏟았어요!" : $"가장 많이 쏟은 이유   {CauseName(worst)} -{percent:0}%";
        }

        public static string CauseName(SpillCause cause) => cause switch
        {
            SpillCause.Accel => "급가속",
            SpillCause.Brake => "급정거",
            SpillCause.Turn => "급커브",
            SpillCause.Bump => "방지턱",
            _ => "충돌",
        };
    }
}
