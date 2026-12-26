using UnityEngine;

namespace Gukmul
{
    /// <summary>두 점 사이를 왔다 갔다 하는 보행자. signal이 있으면 그 신호가 초록일 때만 건넌다.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Pedestrian : MonoBehaviour
    {
        public Vector3 a, b;
        public TrafficSignal signal;
        public Transform body, legL, legR;
        [Tooltip("걷는 속도 (m/s)")]
        public float speed = 1.9f;
        [Tooltip("끝에서 쉬는 시간 (초)")]
        public float rest = 2f;

        Rigidbody rb;
        Vector3 startPos;
        float t, waiting, stride, hop;   // t: a(0) ~ b(1)
        float startT;
        bool toB = true, walking;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            startPos = transform.position;
            startT = Vector3.Distance(a, startPos) / Vector3.Distance(a, b);
        }

        public void Restart()
        {
            t = startT;
            toB = t < 0.5f;
            walking = t > 0.01f && t < 0.99f;
            waiting = hop = 0f;
            transform.position = rb.position = startPos;
            Pose();
        }

        internal void Step(Traffic traffic, float dt)
        {
            hop = Mathf.Max(0f, hop - dt);
            Vector3 dir = (toB ? b - a : a - b).normalized;
            float length = Vector3.Distance(a, b);
            if (!walking)
            {
                waiting -= dt;
                // 다 건널 시간이 남았을 때만 출발한다 (노란불과 모두 빨간불 시간까지 쓴다)
                if (waiting <= 0f && (signal == null || signal.Light(traffic, Mathf.Abs(dir.z) > 0.5f, out float left) == SignalLight.Green
                        && left + traffic.yellow + traffic.allRed > length / speed)) walking = true;
            }
            Vector3 toBike = traffic.bike.transform.position - transform.position;
            bool blocked = Vector3.Dot(toBike, dir) > 0f && toBike.sqrMagnitude < 1.8f * 1.8f;
            bool move = walking && !blocked && hop <= 0f;
            if (move)
            {
                t = Mathf.MoveTowards(t, toB ? 1f : 0f, speed * dt / length);
                stride += speed * dt * 4.2f;
                if (t == (toB ? 1f : 0f)) { walking = false; toB = !toB; waiting = rest; }
            }
            else stride = 0f;
            rb.MovePosition(Vector3.Lerp(a, b, t));
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(dir), 360f * dt));
            Pose();
        }

        void Pose()
        {
            float swing = Mathf.Sin(stride) * 32f;
            legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            // 놀라면 폴짝 뛴다
            body.localPosition = Vector3.up * (Mathf.Abs(Mathf.Sin(stride)) * 0.05f + Mathf.Sin(Mathf.Clamp01(hop / 0.6f) * Mathf.PI) * 0.8f);
        }

        void OnTriggerEnter(Collider other)
        {
            var bike = other.GetComponentInParent<BikeController>();
            if (bike == null || hop > 0f || Mathf.Abs(bike.ForwardSpeed) < 1.5f) return;
            hop = 0.6f;
            GetComponentInParent<Traffic>().Report(Violation.Pedestrian);
        }
    }
}
