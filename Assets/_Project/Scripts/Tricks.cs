using UnityEngine;

namespace Gukmul
{
    public enum Trick { Drift, NearMiss, Jump, Smash, Perfect }

    /// <summary>
    /// 묘기: 드리프트, 차 옆 스치기, 점프, 상자 부수기, 별 5개 배달. 이어서 하면 콤보가 쌓여 돈이 커지고 부스터가 찬다.
    /// 부딪히거나 사람을 놀라게 하면 콤보가 끊긴다.
    /// </summary>
    public class Tricks : MonoBehaviour
    {
        public GameManager gm;
        [Tooltip("다음 묘기를 기다려 주는 시간 (초)")]
        public float comboTime = 5f;
        [Tooltip("콤보로 돈이 커지는 최대 배율")]
        public int maxMultiplier = 5;

        [Header("돈 (원, 콤보 1일 때)")]
        public int driftPay = 100;   // 불꽃 단계마다
        public int nearMissPay = 200, jumpPay = 200, smashPay = 50, perfectPay = 500;

        [Header("차 옆 스치기")]
        [Tooltip("차체에서 이만큼 안쪽으로 지나가면 성공 (m)")]
        public float nearDistance = 1.25f;
        [Tooltip("상대 속도가 이보다 빨라야 한다 (m/s)")]
        public float nearSpeed = 9f;

        public int Combo { get; private set; }
        public int Multiplier => Mathf.Clamp(Combo, 1, maxMultiplier);
        /// <summary>콤보가 끊기기까지 남은 비율 0~1</summary>
        public float ComboLeft => Combo > 0 ? Mathf.Clamp01(timer / comboTime) : 0f;
        public int BestCombo { get; private set; }
        public int Earned { get; private set; }

        /// <summary>묘기, 단계(드리프트), 받은 돈</summary>
        public event System.Action<Trick, int, int> Done;
        /// <summary>콤보가 끊길 때 (끊긴 콤보)</summary>
        public event System.Action<int> Broken;

        BikeController bike;
        float timer, sinceCrash;
        float[] close, cooldown;   // 차마다: 이번에 가장 가까웠던 거리, 다시 셀 때까지 남은 시간

        void Awake()
        {
            bike = gm.bike;
            close = new float[gm.traffic.cars.Length];
            cooldown = new float[close.Length];
        }

        void OnEnable()
        {
            bike.Drifted += OnDrifted;
            bike.Landed += OnLanded;
            gm.soup.Crashed += OnCrashed;
            gm.Delivered += OnDelivered;
            gm.Spilled += OnSpilled;
            gm.Violated += OnViolated;
        }

        void OnDisable()
        {
            bike.Drifted -= OnDrifted;
            bike.Landed -= OnLanded;
            gm.soup.Crashed -= OnCrashed;
            gm.Delivered -= OnDelivered;
            gm.Spilled -= OnSpilled;
            gm.Violated -= OnViolated;
        }

        public void Restart()
        {
            Combo = BestCombo = Earned = 0;
            timer = 0f;
            sinceCrash = 9f;
            for (int i = 0; i < close.Length; i++) { close[i] = float.MaxValue; cooldown[i] = 0f; }
            foreach (var s in FindObjectsByType<Smashable>(FindObjectsSortMode.None)) s.Restore();
        }

        void OnDrifted(int level) => Do(Trick.Drift, driftPay * level, 0f, level);
        void OnLanded(float air) { if (air > 0.42f) Do(Trick.Jump, Mathf.RoundToInt(jumpPay * Mathf.Max(1f, air / 0.6f) / 50f) * 50, 0.15f); }
        void OnDelivered(Order o, int stars, int pay) { if (stars == 5) Do(Trick.Perfect, perfectPay, 0f); }
        void OnSpilled(Order o) => Break();
        void OnViolated(Violation v) { if (v == Violation.Pedestrian) Break(); }

        void OnCrashed(float deltaV)
        {
            if (deltaV < 2.5f) return;
            sinceCrash = 0f;
            Break();
        }

        public void Smash() => Do(Trick.Smash, smashPay, 0.05f);

        void Do(Trick trick, int pay, float fuel, int level = 0)
        {
            if (gm.Phase != Phase.Drive) return;
            Combo++;
            BestCombo = Mathf.Max(BestCombo, Combo);
            timer = comboTime;
            pay *= Multiplier;
            Earned += pay;
            gm.Earn(pay);
            bike.AddFuel(fuel * (gm.Carrying != null ? gm.Carrying.food.fuel : 1f));
            Done?.Invoke(trick, level, pay);
        }

        void Break()
        {
            if (Combo > 1) Broken?.Invoke(Combo);
            Combo = 0;
        }

        void Update()
        {
            if (gm.Phase != Phase.Drive || Combo == 0) return;
            // 드리프트하거나 떠 있는 동안, 가게 앞에 멈춰 선 동안에는 끊지 않는다
            if (bike.DriftDir == 0 && bike.AirTime <= 0f) timer -= Time.deltaTime;
            if (timer <= 0f) Combo = 0;
        }

        void FixedUpdate()
        {
            if (gm.Phase != Phase.Drive) return;
            float dt = Time.fixedDeltaTime;
            sinceCrash += dt;
            var cars = gm.traffic.cars;
            Vector3 p = bike.transform.position, v = bike.transform.forward * bike.ForwardSpeed;
            for (int i = 0; i < cars.Length; i++)
            {
                cooldown[i] -= dt;
                if (!cars[i].isActiveAndEnabled) continue;
                Transform t = cars[i].transform;
                if ((t.position - p).sqrMagnitude > 100f) { close[i] = float.MaxValue; continue; }
                Vector3 local = t.InverseTransformPoint(p);
                float dx = Mathf.Max(0f, Mathf.Abs(local.x) - 1.15f), dz = Mathf.Max(0f, Mathf.Abs(local.z) - cars[i].nose - 0.7f);
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                bool fast = (v - t.forward * cars[i].Speed).magnitude > nearSpeed;
                if (d < nearDistance && fast) close[i] = Mathf.Min(close[i], d);
                else if (close[i] < nearDistance && d > nearDistance)
                {
                    // 지나가고 나서 센다. 그사이 부딪혔으면 스친 것이 아니다
                    close[i] = float.MaxValue;
                    if (cooldown[i] > 0f || sinceCrash < 1.2f) continue;
                    cooldown[i] = 2f;
                    Do(Trick.NearMiss, nearMissPay, 0.12f);
                }
            }
        }

        public static string Name(Trick t, int level) => t switch
        {
            Trick.Drift => level >= 3 ? "환상 드리프트!" : level == 2 ? "멋진 드리프트!" : "드리프트",
            Trick.NearMiss => "아슬아슬!",
            Trick.Jump => "점프!",
            Trick.Smash => "와장창!",
            _ => "완벽한 배달!",
        };
    }
}
