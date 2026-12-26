using UnityEngine;
using UnityEngine.UI;

namespace Gukmul
{
    /// <summary>첫 주문에서 조작과 국물 규칙을 그때그때 알려준다. 한 번 배달하면 다시 나오지 않는다.</summary>
    [DefaultExecutionOrder(-10)]   // GameManager가 시간을 재기 전에 멈춰야 한다
    public class Tutorial : MonoBehaviour
    {
        public GameManager gm;
        public GameObject panel;
        public Text text;
        public Transform[] bumps;
        [Tooltip("안내 하나를 보여주는 시간 (초)")]
        public float tipTime = 5f;
        [Tooltip("신호와 방지턱을 미리 알려주는 거리 (m)")]
        public float warnDistance = 20f;

        const string Depart = "W를 눌러 출발하세요!\n출발하면 시간이 흘러요.";
        const string Red = "빨간불이에요!\n하얀 정지선 앞에서 멈추세요.";
        const string Bump = "방지턱이에요!\n천천히 넘어야 덜 쏟아져요.";
        const string Goal = "초록 원 안에 멈추면\n배달 완료!";
        static readonly string[] Tips =
        {
            "Shift를 누른 채 몰면 살살 가요.\n국물이 훨씬 덜 쏟아져요.",
            "A, D로 방향을 바꿔요.\n초록 화살표를 따라가세요.",
            "국물을 많이 남기고 빨리 가면\n별을 많이 받아요.",
        };

        bool done, started;
        float tipClock, shownFor;

        void OnDisable()
        {
            gm.holdClock = false;
            if (panel != null) panel.SetActive(false);
        }

        void Update()
        {
            if (gm.Delivered) done = true;
            bool on = !done && gm.Index == 0 && gm.Phase == Phase.Drive;
            if (!on)
            {
                started = false;
                tipClock = 0f;
            }
            else if (gm.bike.ForwardSpeed > 1f) started = true;
            gm.holdClock = on && !started;

            string say = on ? Pick() : null;
            shownFor += Time.deltaTime;
            // 신호와 방지턱이 번갈아 나와도 읽을 수 있게 한 안내를 잠깐은 붙잡아 둔다
            if (on && panel.activeSelf && say != text.text && shownFor < 1.5f && text.text != Depart) return;
            if (say != null && say != text.text) shownFor = 0f;
            panel.SetActive(say != null);
            if (say != null) text.text = say;
        }

        string Pick()
        {
            if (!started) return Depart;
            var b = gm.bike.transform;
            if (gm.traffic != null && gm.traffic.DistanceToRed(b.position, b.forward, gm.bike.ForwardSpeed, 6f) < warnDistance) return Red;
            foreach (var bump in bumps)
            {
                Vector3 d = b.InverseTransformPoint(bump.position);
                if (d.z > 0f && d.z < warnDistance && Mathf.Abs(d.x) < 5f) return Bump;
            }
            if (Vector3.Distance(b.position, gm.goal.position) < 25f) return Goal;
            tipClock += Time.deltaTime;
            int i = (int)(tipClock / tipTime);
            return i < Tips.Length ? Tips[i] : null;
        }
    }
}
