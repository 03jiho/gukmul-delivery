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

        public float Amount { get; private set; }
        public float Ratio => tuning.startAmount > 0f ? Amount / tuning.startAmount : 0f;
        public bool IsEmpty => Amount <= 0f;

        /// <summary>마지막 물리 프레임의 위아래 가속도 (m/s², 중력 제외). 2단계 출렁임 표현에도 쓴다.</summary>
        public float VerticalAccel { get; private set; }

        BikeController bike;
        Rigidbody rb;
        float prevVerticalSpeed;

        void Awake()
        {
            bike = GetComponent<BikeController>();
            rb = GetComponent<Rigidbody>();
            Amount = tuning.startAmount;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            float vy = rb.linearVelocity.y;
            // 공중에서는 자유낙하라 출렁이지 않는다: 중력만큼 떨어지는 건 0으로 친다
            VerticalAccel = bike.Grounded ? (vy - prevVerticalSpeed) / dt : 0f;
            prevVerticalSpeed = vy;
            // 앞뒤·옆 가속도는 측정값 대신 오토바이가 낸 값을 쓴다: 충돌 순간의 속도 튐이 급정거로 두 번 세지지 않는다.
            Spill(tuning.ContinuousLoss(bike.LongAccel, bike.LatAccel, VerticalAccel, dt));
        }

        void OnCollisionEnter(Collision collision)
        {
            // 위를 향한 면(바닥에 차체가 닿음)은 수직 가속도로 이미 센다. 옆에서 부딪힌 것만 충돌로 센다.
            if (collision.contactCount == 0 || collision.GetContact(0).normal.y > 0.5f) return;
            Spill(tuning.CrashLoss(collision.impulse.magnitude / rb.mass));
        }

        void Spill(float amount)
        {
            if (!draining || amount <= 0f) return;
            Amount = Mathf.Max(0f, Amount - amount);
        }
    }
}
