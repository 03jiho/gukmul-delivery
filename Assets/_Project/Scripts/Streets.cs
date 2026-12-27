using System.Collections.Generic;
using UnityEngine;

namespace Gukmul
{
    /// <summary>동네 길의 격자. 큰길과 골목, 공원 길이 모두 이어져 있어서 어느 두 점 사이든 길을 찾을 수 있다.</summary>
    public static class Streets
    {
        public static readonly float[] X = { 0f, 60f, 120f }, Z = { 0f, 40f, 80f, 120f, 160f };

        /// <summary>from에서 to까지 꺾이는 점들 (to 포함, from 제외).</summary>
        public static List<Vector3> Route(Vector3 from, Vector3 to)
        {
            Vector3 a = Snap(from, out bool aNS), b = Snap(to, out bool bNS);
            var best = new List<Vector3>();
            // 같은 길 위라면 곧장
            if (aNS == bNS && (aNS ? a.x == b.x : a.z == b.z)) { best.Add(to); return best; }
            float shortest = float.MaxValue;
            foreach (var p in Ends(a, aNS))
            foreach (var q in Ends(b, bNS))
            foreach (bool xFirst in new[] { true, false })
            {
                Vector3 mid = xFirst ? new Vector3(q.x, 0f, p.z) : new Vector3(p.x, 0f, q.z);
                float length = Flat(a, p) + Flat(p, mid) + Flat(mid, q) + Flat(q, b);
                if (length >= shortest - 0.01f) continue;
                shortest = length;
                best.Clear();
                Vector3 last = a;
                foreach (var c in new[] { p, mid, q }) if (Flat(last, c) > 0.5f) { best.Add(c); last = c; }
                best.Add(to);
            }
            return best;
        }

        public static float Length(Vector3 from, Vector3 to)
        {
            float sum = 0f;
            foreach (var p in Route(from, to)) { sum += Flat(from, p); from = p; }
            return sum;
        }

        /// <summary>가장 가까운 길 가운데</summary>
        public static Vector3 OnRoad(Vector3 p) => Snap(p, out _);

        static Vector3 Snap(Vector3 p, out bool northSouth)
        {
            float x = Nearest(X, p.x), z = Nearest(Z, p.z);
            northSouth = Mathf.Abs(p.x - x) <= Mathf.Abs(p.z - z);
            return northSouth ? new Vector3(x, 0f, Mathf.Clamp(p.z, Z[0], Z[^1])) : new Vector3(Mathf.Clamp(p.x, X[0], X[^1]), 0f, z);
        }

        static IEnumerable<Vector3> Ends(Vector3 p, bool northSouth)
        {
            foreach (float v in northSouth ? Z : X)
            {
                if (Mathf.Abs(v - (northSouth ? p.z : p.x)) > (northSouth ? 40f : 60f)) continue;
                yield return northSouth ? new Vector3(p.x, 0f, v) : new Vector3(v, 0f, p.z);
            }
        }

        static float Nearest(float[] values, float v)
        {
            float best = values[0];
            foreach (float x in values) if (Mathf.Abs(x - v) < Mathf.Abs(best - v)) best = x;
            return best;
        }

        static float Flat(Vector3 a, Vector3 b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.z - b.z);
    }
}
