using UnityEngine;
using UnityEngine.UI;

namespace Gukmul
{
    /// <summary>첫날에 조작과 규칙을 상황에 맞춰 알려준다. 배달을 세 번 하면 다시 나오지 않는다.</summary>
    [DefaultExecutionOrder(-10)]   // GameManager가 시간을 재기 전에 멈춰야 한다
    public class Tutorial : MonoBehaviour
    {
        public GameManager gm;
        public GameObject panel;
        public Text text;

        const string Depart = "W를 눌러 출발하세요!\n출발하면 시간이 흘러요.";
        const string Shop = "주황 기둥이 가게예요. A, D로 방향을 바꿔\n원 안에서 속도를 줄이면 음식을 받아요.";
        const string Carry = "초록 선을 따라가세요.\n급하게 꺾거나 서면 국물이 쏟아져요.";
        const string Drift = "모퉁이에서 Space를 누른 채 꺾으면 드리프트!\n몸을 기울여서 국물이 안 쏟아져요.";
        const string Boost = "드리프트로 파란 부스터가 찼어요.\nShift를 눌러 쓰세요!";
        const string Give = "초록 원 안에 멈추면\n배달 완료!";
        const string More = "차 옆을 스치고, 점프하고, 드리프트를 이으면\n콤보가 쌓여 돈이 커져요!";

        bool started, drifted, boosted;
        float shownFor, moreFor;

        void OnEnable() => gm.bike.Drifted += OnDrifted;

        void OnDisable()
        {
            gm.bike.Drifted -= OnDrifted;
            gm.holdClock = false;
            if (panel != null) panel.SetActive(false);
        }

        void OnDrifted(int level) => drifted = true;

        void Update()
        {
            bool on = gm.Day == 1 && Save.Day == 1 && gm.Phase == Phase.Drive && gm.Deliveries < 3;
            if (gm.Phase == Phase.Ready) { started = false; moreFor = 0f; }
            if (on && gm.bike.ForwardSpeed > 1f) started = true;
            if (gm.bike.Boosting) boosted = true;
            gm.holdClock = on && !started;

            string say = on ? Pick() : null;
            shownFor += Time.deltaTime;
            // 안내가 번갈아 나와도 읽을 수 있게 한 안내를 잠깐은 붙잡아 둔다
            if (on && panel.activeSelf && say != text.text && shownFor < 2f && text.text != Depart) return;
            if (say != null && say != text.text) shownFor = 0f;
            panel.SetActive(say != null);
            if (say != null) text.text = say;
        }

        string Pick()
        {
            if (!started) return Depart;
            if (gm.Carrying == null)
            {
                if (gm.Deliveries == 0) return Shop;
                return (moreFor += Time.deltaTime) < 7f ? More : null;
            }
            if (Vector3.Distance(gm.bike.transform.position, gm.Carrying.customer.spot.position) < 28f) return Give;
            if (drifted && !boosted && gm.bike.Fuel > 0.2f) return Boost;
            if (!drifted && gm.Warmth < 0.86f) return Drift;
            return gm.Deliveries == 0 ? Carry : null;
        }
    }
}
