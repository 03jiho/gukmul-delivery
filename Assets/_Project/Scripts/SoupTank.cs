using UnityEngine;

namespace Gukmul
{
    /// <summary>
    /// 그릇에 남은 국물 양. 오토바이가 낸 가속도(급가속·급정거·급커브), 수직 속도 변화(방지턱), 옆 충돌로 줄어든다.
    /// 액체 시뮬레이션은 하지 않는다. 화면 표현은 이 값을 읽어서 한다.
    /// </summary>
    [RequireComponent(typeof(BikeController))]
    public class SoupTank : MonoBehaviour
    {
        public SoupTuning tuning;
        [Tooltip("끄면 국물이 줄지 않는다 (결과 화면 이후)")]
        public bool draining = true;
        /// <summary>냄비 뚜껑을 정비하면 줄어드는 비율 (1 = 처음 상태)</summary>
        [System.NonSerialized] public float lid = 1f;

        /// <summary>음식마다 다른 쏟아지는 정도 (1 = 보통)</summary>
        public float Sensitivity { get; private set; } = 1f;
        public float Amount { get; private set; }
        public float Ratio => tuning.startAmount > 0f ? Amount / tuning.startAmount : 0f;
        public bool IsEmpty => Amount <= 0f;
        /// <summary>국물이 줄 때마다 (원인, 줄어든 양)</summary>
        public event System.Action<SpillCause, float> Spilled;
        /// <summary>옆으로 부딪힐 때마다 (속도 변화 m/s)</summary>
        public event System.Action<float> Crashed;

        readonly float[] lost = new float[System.Enum.GetValues(typeof(SpillCause)).Length];
        public float LostBy(SpillCause cause) => lost[(int)cause];

        /// <summary>마지막 물리 프레임의 위아래 가속도 (m/s², 중력 제외). 2단계 출렁임 표현에도 쓴다.</summary>
        public float VerticalAccel { get; private set; }

        BikeController bike;
        Rigidbody rb;
        float prevVerticalSpeed, landing;

        void Awake()
        {
            bike = GetComponent<BikeController>();
            rb = GetComponent<Rigidbody>();
            bike.Landed += air => { if (air > 0.3f) landing = 0.5f; };
            Refill(1f);
        }

        /// <summary>새 음식을 싣는다.</summary>
        public void Refill(float sensitivity)
        {
            Sensitivity = sensitivity;
            Amount = tuning.startAmount;
            System.Array.Clear(lost, 0, lost.Length);
            prevVerticalSpeed = 0f;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            float vy = rb.linearVelocity.y;
            // 공중에서는 자유낙하라 출렁이지 않는다: 중력만큼 떨어지는 건 0으로 친다
            VerticalAccel = bike.Grounded ? (vy - prevVerticalSpeed) / dt : 0f;
            prevVerticalSpeed = vy;
            // 앞뒤·옆 가속도는 측정값 대신 오토바이가 낸 값을 쓴다: 충돌 순간의 속도 튐이 급정거로 두 번 세지지 않는다.
            SpillAt(SpillCause.Accel, bike.LongAccel, dt);
            SpillAt(SpillCause.Brake, bike.LongAccel, dt);
            SpillAt(SpillCause.Turn, bike.LatAccel, dt);
            landing = bike.OnRamp ? 0.3f : landing - dt;   // 점프대는 타라고 있는 것이라 덜 쏟아진다
            Spill(SpillCause.Bump, tuning.LossRate(SpillCause.Bump, VerticalAccel) * dt * (landing > 0f ? tuning.landingLoss : 1f));
        }

        void OnCollisionEnter(Collision collision)
        {
            // 위를 향한 면(바닥에 차체가 닿음)은 수직 가속도로 이미 센다. 옆에서 부딪힌 것만 충돌로 센다.
            if (collision.contactCount == 0 || collision.GetContact(0).normal.y > 0.5f) return;
            float deltaV = collision.impulse.magnitude / rb.mass;
            Crashed?.Invoke(deltaV);
            Spill(SpillCause.Crash, tuning.CrashLoss(deltaV));
        }

        void SpillAt(SpillCause cause, float accel, float dt) => Spill(cause, tuning.LossRate(cause, accel) * dt);

        void Spill(SpillCause cause, float amount)
        {
            amount = Mathf.Min(amount * Sensitivity * lid, Amount);
            if (!draining || amount <= 0f) return;
            Amount -= amount;
            lost[(int)cause] += amount;
            Spilled?.Invoke(cause, amount);
        }
    }
}
