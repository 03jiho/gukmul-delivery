using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Gukmul
{
    /// <summary>한 번의 배달: 운전 → (도착해서 멈춤 = 성공 | 국물 0 = 실패) → 결과 화면 → 다시 하기.</summary>
    // ponytail: UI 글자는 기본 폰트(LegacyRuntime)라 에디터에서는 한글이 OS 폰트로 보이지만 WebGL에서는 깨진다.
    //           4단계 시험 빌드 전에 한글 TMP 폰트 에셋으로 바꾼다.
    public class GameManager : MonoBehaviour
    {
        public BikeController bike;
        public SoupTank soup;
        public Transform goal;
        [Tooltip("목적지 반경 (m)")]
        public float deliverRadius = 3f;
        [Tooltip("이 속도(m/s)보다 느려야 전달된다")]
        public float deliverMaxSpeed = 1.5f;

        [Header("HUD")]
        public RectTransform soupFill;
        public Image soupFillImage;
        public Text soupText, timeText, speedText, hintText;
        public Color soupFull = new Color(1f, 0.62f, 0.2f);
        public Color soupLow = new Color(0.9f, 0.2f, 0.15f);

        [Header("결과")]
        public GameObject resultPanel;
        public Text resultTitle, resultBody;
        public Button retryButton;

        public float Elapsed { get; private set; }
        public bool Finished { get; private set; }
        public bool Delivered { get; private set; }

        void Awake()
        {
            resultPanel.SetActive(false);
            retryButton.onClick.AddListener(Restart);
        }

        void Update()
        {
            if (Finished)
            {
                var k = Keyboard.current;
                if (k != null && (k.enterKey.wasPressedThisFrame || k.rKey.wasPressedThisFrame)) Restart();
                return;
            }

            Elapsed += Time.deltaTime;
            float ratio = soup.Ratio;
            soupFill.anchorMax = new Vector2(ratio, 1f);
            soupFillImage.color = Color.Lerp(soupLow, soupFull, ratio);
            soupText.text = $"국물 {ratio * 100f:0}%";
            timeText.text = $"{Elapsed:0.0}초";
            speedText.text = $"{Mathf.Abs(bike.ForwardSpeed) * 3.6f:0} km/h";

            Vector3 toGoal = goal.position - bike.transform.position;
            toGoal.y = 0f;
            float dist = toGoal.magnitude;
            bool inZone = dist < deliverRadius;
            hintText.text = inZone ? "멈춰서 전달하세요!" : $"목적지까지 {dist:0}m";

            if (soup.IsEmpty) Finish(false);
            else if (inZone && Mathf.Abs(bike.ForwardSpeed) < deliverMaxSpeed) Finish(true);
        }

        void Finish(bool delivered)
        {
            Finished = true;
            Delivered = delivered;
            soup.draining = false;
            bike.readDevices = false;   // 손을 뗀 상태로 두면 감속해서 멈춘다
            bike.throttle = 0f;
            bike.steer = 0f;
            hintText.text = "";

            resultPanel.SetActive(true);
            string worst = WorstCause();
            if (delivered)
            {
                resultTitle.text = "배달 완료!";
                resultBody.text =
                    $"남은 국물   {soup.Ratio * 100f:0}%\n" +
                    $"걸린 시간   {Elapsed:0.0}초\n" +
                    $"{worst}\n" +
                    $"점수   {soup.tuning.Score(soup.Amount, Elapsed)}";
            }
            else
            {
                resultTitle.text = "배달 실패…";
                resultBody.text = $"국물이 다 쏟아졌어요.\n{worst}\n\nShift를 누르면 살살 몰 수 있어요.";
            }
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

        public void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
