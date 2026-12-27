using Unity.Cinemachine;
using UnityEngine;

namespace Gukmul
{
    /// <summary>Cinemachine 추적 카메라를 속도와 커브에 맞춰 움직이고, 방지턱과 충돌에서 흔든다.</summary>
    [RequireComponent(typeof(CinemachineCamera), typeof(CinemachineFollow), typeof(CinemachineImpulseSource))]
    public class ChaseCamera : MonoBehaviour
    {
        public BikeController bike;
        public SoupTank soup;
        [Tooltip("카메라가 바라보는 점 (오토바이의 자식)")]
        public Transform lookPoint;

        [Header("속도감 (느릴 때 → 최고 속도)")]
        public Vector3 slowOffset = new Vector3(0f, 3.8f, -4.8f);
        public Vector3 fastOffset = new Vector3(0f, 3.7f, -4.6f);
        public float slowFov = 54f, fastFov = 66f;
        [Tooltip("부스터를 쓸 때 더 넓어지는 화각")]
        public float boostFov = 13f;
        [Tooltip("속도 변화를 따라가는 빠르기 (1/s)")]
        public float response = 2.5f;

        [Header("앞쪽 보기 (m)")]
        public float slowLookAhead = 1.5f, fastLookAhead = 3f;
        [Tooltip("커브에서 안쪽을 미리 보는 거리")]
        public float cornerLook = 1.8f;

        [Header("흔들림 (0이면 끔)")]
        [Range(0f, 2f)] public float shake = 1f;

        CinemachineCamera cam;
        CinemachineFollow follow;
        CinemachineImpulseSource impulse;
        float speed01, corner, bumpCooldown, kick;

        void Awake()
        {
            cam = GetComponent<CinemachineCamera>();
            follow = GetComponent<CinemachineFollow>();
            impulse = GetComponent<CinemachineImpulseSource>();
        }

        /// <summary>오토바이가 순간 이동했을 때 따라가는 과정 없이 바로 뒤로 간다.</summary>
        public void Snap()
        {
            speed01 = corner = kick = 0f;
            cam.PreviousStateIsValid = false;
        }

        void OnEnable() { soup.Crashed += OnCrashed; bike.Landed += OnLanded; }
        void OnDisable() { soup.Crashed -= OnCrashed; bike.Landed -= OnLanded; }

        void OnLanded(float air)
        {
            if (air > 0.35f) Shake(Vector3.down * Mathf.Min(air * 0.3f, 0.35f));
        }

        void OnCrashed(float deltaV)
        {
            if (deltaV < soup.tuning.crashThreshold) return;
            Vector2 side = Random.insideUnitCircle.normalized;
            Shake(new Vector3(side.x, side.y, 0f) * Mathf.Min(0.12f + deltaV * 0.05f, 0.6f));
        }

        void FixedUpdate()
        {
            bumpCooldown -= Time.fixedDeltaTime;
            if (bumpCooldown > 0f || soup.VerticalAccel < soup.tuning.bumpThreshold) return;
            Shake(Vector3.down * Mathf.Min(soup.VerticalAccel * 0.012f, 0.25f));
            bumpCooldown = 0.25f;
        }

        void Shake(Vector3 velocity)
        {
            if (shake > 0f) impulse.GenerateImpulse(velocity * shake);
        }

        void Update()
        {
            float k = 1f - Mathf.Exp(-response * Time.deltaTime);
            speed01 = Mathf.Lerp(speed01, Mathf.Clamp01(bike.ForwardSpeed / bike.tuning.maxSpeed), k);
            corner = Mathf.Lerp(corner, Mathf.Clamp(bike.LatAccel / 10f, -1f, 1f), k);
            kick = Mathf.Lerp(kick, bike.Boosting ? 1f : 0f, 1f - Mathf.Exp(-5f * Time.deltaTime));
            cam.Lens.FieldOfView = Mathf.Lerp(slowFov, fastFov, speed01) + kick * boostFov;
            follow.FollowOffset = Vector3.Lerp(slowOffset, fastOffset, speed01);
            lookPoint.localPosition = new Vector3(corner * cornerLook, 1.2f, Mathf.Lerp(slowLookAhead, fastLookAhead, speed01));
        }
    }
}
