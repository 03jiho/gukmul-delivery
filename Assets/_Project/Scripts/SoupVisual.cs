using UnityEngine;

namespace Gukmul
{
    /// <summary>
    /// 냄비 속 국물이 출렁이고, 튀고, 김이 나는 모습. 액체 시뮬레이션이 아니라
    /// 표면 기울기를 스프링 하나로 흔들고 그 높이로 원판 메시를 움직인다. 국물 양(SoupTank)에는 영향을 주지 않는다.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class SoupVisual : MonoBehaviour
    {
        public BikeController bike;
        public SoupTank soup;
        public ParticleSystem splash, steam;
        [Tooltip("국물 위에 떠서 같이 출렁이는 고명")]
        public Transform[] floaters;

        [Header("냄비 크기 (m)")]
        public float radius = 0.3f;
        public float fullLevel = 0.21f, emptyLevel = 0.03f;

        [Header("출렁임")]
        [Tooltip("1g로 가속할 때 표면 기울기")]
        public float slopePerG = 0.38f;
        public float maxSlope = 0.5f;
        [Tooltip("출렁이는 빠르기 (Hz)")]
        public float sloshFrequency = 1.7f;
        [Tooltip("멎는 정도 (0~1). 낮을수록 오래 출렁인다")]
        [Range(0f, 1f)] public float sloshDamping = 0.14f;
        [Tooltip("방지턱에서 생기는 잔물결의 최대 높이 (m)")]
        public float maxRipple = 0.035f;

        [Header("튀는 효과와 김")]
        [Tooltip("국물 1%가 줄 때 튀는 방울 수")]
        public float dropsPerPercent = 7f;
        public float steamRate = 9f;

        const int Rings = 5, Segments = 20;

        Mesh mesh;
        Vector3[] vertices;
        Vector2 slope, slopeVelocity;   // x = 좌우, y = 앞뒤
        float ripple, dropsPending;
        Rigidbody rb;

        void Awake()
        {
            rb = bike.GetComponent<Rigidbody>();
            BuildDisc();
        }

        /// <summary>음식에 맞는 국물 색. 튀는 방울도 같은 색이 된다.</summary>
        public void SetColor(Color color)
        {
            var m = GetComponent<Renderer>().material;
            m.SetColor("_BaseColor", color);
            splash.GetComponent<Renderer>().sharedMaterial = m;
            dropsPending = 0f;
        }

        void OnEnable() => soup.Spilled += OnSpilled;
        void OnDisable() => soup.Spilled -= OnSpilled;
        void OnDestroy() => Destroy(mesh);

        void OnSpilled(SpillCause cause, float amount)
        {
            dropsPending += amount / soup.tuning.startAmount * 100f * dropsPerPercent;
            if (cause == SpillCause.Crash) slopeVelocity += Random.insideUnitCircle.normalized * 5f;
        }

        void FixedUpdate() =>
            ripple = Mathf.Min(maxRipple, ripple + Mathf.Abs(soup.VerticalAccel) * 0.0006f);

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            // 국물은 가속하는 반대쪽으로 쏠린다
            Vector2 target = new Vector2(-bike.LatAccel, -bike.LongAccel) / 9.81f * slopePerG;
            float omega = 2f * Mathf.PI * sloshFrequency;
            slopeVelocity += ((target - slope) * (omega * omega) - slopeVelocity * (2f * sloshDamping * omega)) * dt;
            slope = Vector2.ClampMagnitude(slope + slopeVelocity * dt, maxSlope);
            ripple *= Mathf.Exp(-2.5f * dt);

            for (int i = 0; i < vertices.Length; i++)
                vertices[i].y = Height(vertices[i].x, vertices[i].z);
            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            foreach (var f in floaters)
            {
                Vector3 p = f.localPosition;
                f.localPosition = new Vector3(p.x, Height(p.x, p.z) + 0.006f, p.z);
                f.localRotation = Quaternion.FromToRotation(Vector3.up, new Vector3(-slope.x, 1f, -slope.y));
            }

            EmitDrops();
            var emission = steam.emission;
            emission.rateOverTime = steamRate * soup.Ratio;
        }

        float Height(float x, float z)
        {
            float level = Mathf.Lerp(emptyLevel, fullLevel, Mathf.Sqrt(soup.Ratio));   // 절반 남아도 뒤에서 보이게
            float r = Mathf.Sqrt(x * x + z * z) / radius;
            float wave = ripple * Mathf.Cos(r * 8f - Time.time * 16f);
            return Mathf.Max(emptyLevel * 0.5f, level + slope.x * x + slope.y * z + wave);
        }

        void EmitDrops()
        {
            int count = Mathf.Min((int)dropsPending, 90);
            if (count == 0) return;
            dropsPending -= (int)dropsPending;
            // 국물이 쏠린 쪽 가장자리에서 튀어 나간다
            Vector3 side = new Vector3(slope.x, 0f, slope.y);
            side = side.sqrMagnitude > 0.0025f ? side.normalized : Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Vector2 rnd = Random.insideUnitCircle;
                Vector3 dir = (side * 1.2f + new Vector3(rnd.x, 0f, rnd.y)).normalized;
                var p = new ParticleSystem.EmitParams
                {
                    position = transform.TransformPoint(dir * radius + Vector3.up * (fullLevel + 0.05f)),
                    velocity = rb.linearVelocity * 0.85f + transform.TransformDirection(dir) * Random.Range(0.6f, 2f)
                               + Vector3.up * Random.Range(1.2f, 3.2f),
                    startSize = Random.Range(0.06f, 0.15f),
                };
                splash.Emit(p, 1);
            }
        }

        void BuildDisc()
        {
            vertices = new Vector3[1 + Rings * Segments];
            var tris = new int[Segments * 3 + (Rings - 1) * Segments * 6];
            int t = 0;
            for (int ring = 0; ring < Rings; ring++)
            for (int s = 0; s < Segments; s++)
            {
                float a = s * 2f * Mathf.PI / Segments, r = radius * (ring + 1) / Rings;
                int here = 1 + ring * Segments + s, next = 1 + ring * Segments + (s + 1) % Segments;
                vertices[here] = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                if (ring == 0) { tris[t++] = 0; tris[t++] = here; tris[t++] = next; continue; }
                int inHere = here - Segments, inNext = next - Segments;
                tris[t++] = inHere; tris[t++] = here; tris[t++] = next;
                tris[t++] = inHere; tris[t++] = next; tris[t++] = inNext;
            }
            mesh = new Mesh { name = "SoupSurface", vertices = vertices, triangles = tris };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
    }
}
