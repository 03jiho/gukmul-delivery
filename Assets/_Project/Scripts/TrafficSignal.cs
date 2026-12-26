using UnityEngine;

namespace Gukmul
{
    public enum SignalLight { Red, Yellow, Green }

    /// <summary>교차로 하나의 신호. 남북과 동서가 번갈아 켜진다.</summary>
    public class TrafficSignal : MonoBehaviour
    {
        [Tooltip("신호가 시작하는 시점을 늦추는 시간 (초). 교차로마다 다르게")]
        public float offset;
        [Tooltip("빨강, 노랑, 초록 순서로 신호등 하나에 3개씩")]
        public Renderer[] northSouth, eastWest;
        [Tooltip("켜진 재질: 빨강, 노랑, 초록")]
        public Material[] lit;
        public Material unlit;

        /// <summary>교차로 중심에서 정지선까지 (횡단보도 바깥)</summary>
        public const float StopLine = 9f;
        const float Box = 5.5f;

        internal bool BikeInside;
        SignalLight? shownNS, shownEW;

        /// <summary>그 방향 신호와, 그 신호가 초록일 때 바뀌기까지 남은 시간</summary>
        public SignalLight Light(Traffic t, bool ns, out float greenLeft)
        {
            float half = t.green + t.yellow + t.allRed;
            float at = Mathf.Repeat(t.Clock + offset + (ns ? 0f : half), half * 2f);
            greenLeft = Mathf.Max(0f, t.green - at);
            return at < t.green ? SignalLight.Green : at < t.green + t.yellow ? SignalLight.Yellow : SignalLight.Red;
        }

        public SignalLight Light(Traffic t, bool ns) => Light(t, ns, out _);

        internal bool Contains(Vector3 p)
        {
            Vector3 d = p - transform.position;
            return Mathf.Abs(d.x) < Box && Mathf.Abs(d.z) < Box;
        }

        /// <summary>방금 교차로에 들어온 쪽의 신호가 빨간불이었나</summary>
        internal bool RanRed(Traffic t, Vector3 p)
        {
            Vector3 d = p - transform.position;
            return Light(t, Mathf.Abs(d.z) > Mathf.Abs(d.x)) == SignalLight.Red;
        }

        /// <summary>dir로 달릴 때 정지선까지. 이미 지났거나 이 교차로로 가지 않으면 무한대.</summary>
        internal float DistanceToLine(Vector3 front, Vector3 dir)
        {
            Vector3 to = transform.position - front;
            to.y = 0f;
            float along = Vector3.Dot(to, dir), side = (to - dir * along).magnitude;
            // 정지선에 딱 맞춰 선 차가 '지났다'고 착각하지 않게 1m 봐준다
            return side < 4.5f && along > StopLine - 1f ? Mathf.Max(0f, along - StopLine) : float.PositiveInfinity;
        }

        internal void Show(Traffic t)
        {
            Apply(northSouth, Light(t, true), ref shownNS);
            Apply(eastWest, Light(t, false), ref shownEW);
        }

        void Apply(Renderer[] lamps, SignalLight now, ref SignalLight? shown)
        {
            if (shown == now) return;
            shown = now;
            for (int i = 0; i < lamps.Length; i++) lamps[i].sharedMaterial = i % 3 == (int)now ? lit[i % 3] : unlit;
        }
    }
}
