using UnityEngine;
using UnityEngine.UI;

namespace Gukmul
{
    /// <summary>국물 게이지. 줄어들 때 흔들리고, 방금 잃은 만큼 잔상이 남고, 왜 쏟았는지 글자로 알려준다.</summary>
    public class SoupHud : MonoBehaviour
    {
        public SoupTank soup;
        public RectTransform gauge, fill, ghost;
        public Image fillImage;
        public Text label, popup;
        public Color full = new Color(1f, 0.62f, 0.2f), low = new Color(0.9f, 0.2f, 0.15f);
        [Tooltip("게이지가 흔들리는 최대 폭 (px)")]
        public float shake = 12f;
        [Tooltip("원인 글자가 남아 있는 시간 (초)")]
        public float popupTime = 0.8f;

        static readonly int Causes = System.Enum.GetValues(typeof(SpillCause)).Length;
        readonly float[] recent = new float[Causes];   // 원인별로 이어서 잃은 양
        readonly float[] timer = new float[Causes];
        Vector2 home;
        float jolt, ghostRatio = 1f;

        void Awake() => home = gauge.anchoredPosition;
        void OnEnable() => soup.Spilled += OnSpilled;
        void OnDisable() => soup.Spilled -= OnSpilled;

        void OnSpilled(SpillCause cause, float amount)
        {
            float percent = amount / soup.tuning.startAmount * 100f;
            recent[(int)cause] += percent;
            timer[(int)cause] = popupTime;
            jolt = Mathf.Min(1f, jolt + percent * 0.25f);
        }

        void Update()
        {
            float dt = Time.deltaTime, ratio = soup.Ratio;
            jolt *= Mathf.Exp(-5f * dt);
            gauge.anchoredPosition = home + Random.insideUnitCircle * (jolt * shake);

            fill.anchorMax = new Vector2(ratio, 1f);
            fillImage.color = Color.Lerp(Color.Lerp(low, full, ratio), Color.white, jolt * 0.6f);
            ghostRatio = Mathf.Max(ratio, Mathf.MoveTowards(ghostRatio, ratio, 0.18f * dt));
            ghost.anchorMax = new Vector2(ghostRatio, 1f);
            label.text = $"국물 {ratio * 100f:0}%";

            int show = -1;
            for (int i = 0; i < Causes; i++)
            {
                timer[i] -= dt;
                if (timer[i] <= 0f) recent[i] = 0f;
                else if (recent[i] >= 0.5f && (show < 0 || recent[i] > recent[show])) show = i;
            }
            popup.enabled = show >= 0;
            if (show < 0) return;
            popup.text = $"{GameManager.CauseName((SpillCause)show)}!  -{Mathf.Max(1f, recent[show]):0}%";
            popup.color = new Color(0.86f, 0.2f, 0.08f, Mathf.Clamp01(timer[show] / popupTime * 2f));
            popup.rectTransform.localScale = Vector3.one * (1f + jolt * 0.35f);
        }
    }
}
