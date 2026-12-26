using UnityEngine;

namespace Gukmul
{
    /// <summary>정해진 고리 길을 도는 차. 신호, 앞차, 사람, 오토바이 앞에서 멈춘다. 씬에 놓인 자리에서 출발한다.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class TrafficCar : MonoBehaviour
    {
        [Tooltip("돌아다니는 고리 길의 점들 (마지막 점은 첫 점으로 이어진다)")]
        public Vector3[] path;
        public Transform[] wheels;
        [Tooltip("차 중심에서 앞 범퍼까지 (m)")]
        public float nose = 2f;
        [Tooltip("평소 속도 (m/s)")]
        public float cruise = 7.5f;
        [Tooltip("커브 속도 (m/s)")]
        public float cornerSpeed = 4f;
        public float acceleration = 3f, braking = 8f;

        public float Speed { get; private set; }

        const float CarGap = 2.5f, BikeGap = 6.5f;   // 오토바이 뒤에는 카메라가 있어서 더 멀리 선다
        Rigidbody rb;
        float[] at;      // 점마다 시작점부터의 거리
        float length, start, s;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            at = new float[path.Length];
            for (int i = 1; i < path.Length; i++) at[i] = at[i - 1] + Vector3.Distance(path[i - 1], path[i]);
            length = at[path.Length - 1] + Vector3.Distance(path[path.Length - 1], path[0]);
            float best = float.MaxValue;
            for (float d = 0f; d < length; d += 0.5f)
            {
                float dist = (Point(d) - transform.position).sqrMagnitude;
                if (dist < best) { best = dist; start = d; }
            }
            s = start;
        }

        Vector3 Point(float d)
        {
            d = Mathf.Repeat(d, length);
            int i = System.Array.BinarySearch(at, d);
            if (i < 0) i = ~i - 1;
            float end = i + 1 < at.Length ? at[i + 1] : length;
            return Vector3.Lerp(path[i], path[(i + 1) % path.Length], (d - at[i]) / Mathf.Max(end - at[i], 1e-4f));
        }

        Vector3 Heading(float d) => (Point(d + 1.3f) - Point(d - 1.3f)).normalized;

        /// <summary>처음 자리로. 오토바이가 그 근처에 있으면 앞으로 더 간 자리에 둔다.</summary>
        public void Restart(Vector3 bike)
        {
            s = start;
            while (Vector3.Distance(Point(s), bike) < 18f) s += 2f;
            Speed = 0f;
            transform.SetPositionAndRotation(Point(s), Quaternion.LookRotation(Heading(s)));
            rb.position = transform.position;
            rb.rotation = transform.rotation;
        }

        internal void Step(Traffic traffic, float dt)
        {
            Vector3 dir = Heading(s), front = Point(s) + dir * (nose + 0.1f);
            bool turning = Vector3.Dot(dir, Heading(s + 6f)) < 0.97f || Vector3.Dot(dir, Heading(s - 2f)) < 0.97f;
            float target = turning ? cornerSpeed : cruise;

            float stop = traffic.DistanceToRed(front, dir, Speed, braking);
            float gap = Traffic.Gap(front, dir, 0.85f, 14f, rb, out bool bike) - (bike ? BikeGap : CarGap);
            float room = Mathf.Max(0f, Mathf.Min(stop, gap) - 0.2f);
            // 남은 거리 안에 편하게(최대 제동의 절반) 설 수 있는 속도
            if (!float.IsInfinity(room)) target = Mathf.Min(target, Mathf.Sqrt(braking * room));
            Speed = Mathf.MoveTowards(Speed, target, (target > Speed ? acceleration : braking) * dt);

            s = Mathf.Repeat(s + Speed * dt, length);
            rb.MovePosition(Point(s));
            rb.MoveRotation(Quaternion.LookRotation(Heading(s)));
            foreach (var w in wheels) w.Rotate(Speed * dt / 0.4f * Mathf.Rad2Deg, 0f, 0f, Space.Self);
        }
    }
}
