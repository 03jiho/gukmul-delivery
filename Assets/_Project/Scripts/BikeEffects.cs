using UnityEngine;

namespace Gukmul
{
    /// <summary>주행 연출: 드리프트 불꽃과 연기와 바퀴 자국, 부스터 불길, 속도선, 배달할 때 튀는 동전.</summary>
    public class BikeEffects : MonoBehaviour
    {
        public GameManager gm;
        public ParticleSystem sparks, smoke, flame, wind, coins;
        public TrailRenderer skid;
        [Tooltip("불꽃 1, 2, 3단계 색 (아직 단계 전이면 첫 색)")]
        public Color[] levels = { new Color(0.4f, 0.75f, 1f), new Color(1f, 0.6f, 0.15f), new Color(1f, 0.3f, 0.75f) };

        BikeController bike;
        Transform cam;
        int shownLevel;

        void Awake()
        {
            bike = gm.bike;
            cam = Camera.main.transform;
        }

        void OnEnable()
        {
            gm.Delivered += OnDelivered;
            gm.tricks.Done += OnTrick;
            bike.Landed += OnLanded;
        }

        void OnDisable()
        {
            gm.Delivered -= OnDelivered;
            gm.tricks.Done -= OnTrick;
            bike.Landed -= OnLanded;
        }

        void OnDelivered(Order o, int stars, int pay) => coins.Emit(6 + stars * 5);
        void OnTrick(Trick t, int level, int pay) { if (t == Trick.Smash) smoke.Emit(8); }
        void OnLanded(float air) { if (air > 0.35f) smoke.Emit(Mathf.Min(24, (int)(air * 26f))); }

        void Update()
        {
            bool drifting = bike.DriftDir != 0 && bike.Grounded;
            Rate(sparks, drifting ? 40f + 45f * bike.DriftLevel : 0f);
            Rate(smoke, drifting ? 26f : 0f);
            Rate(flame, bike.Boosting ? 90f : 0f);
            skid.emitting = drifting || bike.Grounded && bike.LongAccel < -9f;
            if (drifting)
            {
                var main = sparks.main;
                main.startColor = levels[Mathf.Clamp(bike.DriftLevel - 1, 0, levels.Length - 1)];
                // 단계가 오를 때 한 번 크게 튄다
                if (bike.DriftLevel > shownLevel) sparks.Emit(30);
            }
            shownLevel = bike.DriftLevel;

            float rush = Mathf.InverseLerp(bike.tuning.maxSpeed * 0.95f, bike.tuning.boostSpeed, bike.ForwardSpeed);
            Rate(wind, gm.Phase == Phase.Drive ? rush * 90f : 0f);
            wind.transform.SetPositionAndRotation(cam.position + cam.forward * 11f, cam.rotation);
        }

        static void Rate(ParticleSystem ps, float rate)
        {
            var e = ps.emission;
            e.rateOverTime = rate;
        }
    }
}
