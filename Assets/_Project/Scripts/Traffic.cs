using UnityEngine;

namespace Gukmul
{
    public enum Violation { Signal, Pedestrian }

    /// <summary>동네의 신호, 차, 보행자를 한 시계로 움직이고, 오토바이가 신호를 어겼는지 본다.</summary>
    public class Traffic : MonoBehaviour
    {
        public BikeController bike;
        public TrafficSignal[] signals;
        public TrafficCar[] cars;
        public Pedestrian[] people;

        [Header("신호 (초)")]
        public float green = 6f;
        public float yellow = 1.5f;
        [Tooltip("양쪽 모두 빨간불인 시간")]
        public float allRed = 1f;

        /// <summary>오토바이가 규칙을 어길 때마다</summary>
        public event System.Action<Violation> Violated;
        public float Clock { get; private set; }

        /// <summary>차, 보행자, 오토바이가 있는 레이어. 땅을 찾는 레이캐스트에는 걸리지 않는다.</summary>
        const int RoadUsers = 1 << 2;
        static readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>모두 처음 자리로. 새 주문을 시작할 때마다 같은 상황에서 출발한다.</summary>
        public void Restart(int carCount = int.MaxValue)
        {
            Clock = 0f;
            for (int i = 0; i < cars.Length; i++) cars[i].gameObject.SetActive(i < carCount);
            foreach (var s in signals) { s.Show(this); s.BikeInside = s.Contains(bike.transform.position); }
            foreach (var c in cars) c.Restart(bike.transform.position);
            foreach (var p in people) p.Restart();
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Clock += dt;
            foreach (var s in signals)
            {
                s.Show(this);
                bool inside = s.Contains(bike.transform.position);
                if (inside && !s.BikeInside && s.RanRed(this, bike.transform.position)) Report(Violation.Signal);
                s.BikeInside = inside;
            }
            foreach (var c in cars) if (c.isActiveAndEnabled) c.Step(this, dt);
            foreach (var p in people) p.Step(this, dt);
        }

        public void Report(Violation v) => Violated?.Invoke(v);

        /// <summary>앞에 멈춰야 할 신호가 있으면 정지선까지의 거리, 없으면 무한대.</summary>
        public float DistanceToRed(Vector3 front, Vector3 dir, float speed, float braking)
        {
            float best = float.PositiveInfinity;
            foreach (var s in signals)
            {
                float d = s.DistanceToLine(front, dir);
                var light = s.Light(this, Mathf.Abs(dir.z) > Mathf.Abs(dir.x));
                if (light == SignalLight.Green || light == SignalLight.Yellow && d < speed * speed / (2f * braking)) continue;
                best = Mathf.Min(best, d);
            }
            return best;
        }

        /// <summary>앞에 있는 차, 사람, 오토바이까지의 거리. 마주 오는 차는 옆으로 비켜 가므로 세지 않는다.</summary>
        public static float Gap(Vector3 front, Vector3 dir, float halfWidth, float look, Rigidbody self, out bool isBike)
        {
            isBike = false;
            float best = float.PositiveInfinity;
            int n = Physics.BoxCastNonAlloc(front + Vector3.up * 0.9f, new Vector3(halfWidth, 0.4f, 0.05f), dir, hits,
                Quaternion.LookRotation(dir), look, RoadUsers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var other = hits[i].rigidbody;
                if (other == null || other == self || hits[i].distance >= best) continue;
                if (other.TryGetComponent<TrafficCar>(out _) && Vector3.Dot(other.transform.forward, dir) < -0.3f) continue;
                best = hits[i].distance;
                isBike = other.TryGetComponent<BikeController>(out _);
            }
            return best;
        }
    }
}
