using UnityEngine;

namespace Gukmul
{
    /// <summary>오토바이 속도와 핸들링. 값은 Inspector에서 조정한다 (플레이 중 변경도 즉시 반영).</summary>
    [CreateAssetMenu(menuName = "국물배달/Bike Tuning", fileName = "BikeTuning")]
    public class BikeTuning : ScriptableObject
    {
        [Header("속도")]
        [Tooltip("최고 속도 (m/s). 20 m/s = 72 km/h")]
        public float maxSpeed = 20f;
        [Tooltip("정지 상태에서의 가속도 (m/s²). 최고 속도에 가까울수록 줄어든다")]
        public float acceleration = 11f;
        [Tooltip("브레이크 감속도 (m/s²)")]
        public float brakeDeceleration = 15f;
        [Tooltip("손을 뗐을 때 속도가 줄어드는 비율 (1/s)")]
        public float coastDrag = 0.5f;
        [Tooltip("가속·브레이크 입력이 끝까지 차오르는 빠르기 (1/s)")]
        public float throttleResponse = 5f;
        [Tooltip("Shift(살살)를 누르고 있을 때 가속·브레이크·조향 세기 배율")]
        [Range(0.1f, 1f)] public float gentleFactor = 0.55f;
        public float reverseMaxSpeed = 4f;
        public float reverseAcceleration = 4f;

        [Header("핸들링")]
        [Tooltip("최대 회전 속도 (도/초)")]
        public float turnRate = 100f;
        [Tooltip("속도(최고 속도 대비 0~1)에 따른 조향 배율")]
        public AnimationCurve steerBySpeed = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.5f));
        [Tooltip("조향 입력이 따라오는 속도 (1/s). 낮을수록 부드럽다")]
        public float steerResponse = 5f;
        [Tooltip("손을 놓거나 반대로 꺾을 때 핸들이 돌아오는 속도 (1/s)")]
        public float steerReturn = 8f;
        [Tooltip("옆으로 미끄러지는 것을 잡아주는 힘 (1/s)")]
        public float lateralGrip = 10f;

        [Header("빗길 (마른 길 대비 배율)")]
        [Tooltip("낮을수록 커브에서 옆으로 미끄러진다")]
        [Range(0.05f, 1f)] public float wetGrip = 0.25f;
        [Tooltip("낮을수록 늦게 선다")]
        [Range(0.1f, 1f)] public float wetBrake = 0.8f;

        [Header("드리프트 (Space)")]
        [Tooltip("이 속도(m/s)보다 빨라야 시작된다")]
        public float driftMinSpeed = 7f;
        [Tooltip("드리프트할 때 회전 속도 (도/초). 안쪽으로 꺾으면 더, 바깥쪽으로 꺾으면 덜 돈다")]
        public float driftTurnRate = 80f;
        [Tooltip("달리는 방향이 차체 방향을 따라오는 빠르기 (1/s). 낮을수록 많이 미끄러진다")]
        public float driftAlign = 3.6f;
        [Tooltip("드리프트 중 국물이 느끼는 옆 쏠림의 비율. 몸을 기울여서 냄비가 수평을 지킨다")]
        [Range(0f, 1f)] public float driftSlosh = 0.35f;
        [Tooltip("불꽃 1, 2, 3단계가 되는 시간 (초)")]
        public float[] driftSteps = { 0.45f, 1f, 1.7f };
        [Tooltip("단계별로 차는 부스터 (0~1)")]
        public float[] driftFuel = { 0.12f, 0.28f, 0.5f };

        [Header("부스터 (Shift)")]
        public float boostSpeed = 28f;
        public float boostAcceleration = 13f;
        [Tooltip("1초에 쓰는 양 (가득 = 1)")]
        public float boostUse = 0.42f;

        [Header("서스펜션 (바퀴 스프링)")]
        [Tooltip("출렁임 빠르기 (Hz). 높을수록 단단하다")]
        public float suspensionFrequency = 3f;
        [Tooltip("출렁임이 멎는 정도 (0~1). 1이면 한 번에 멎는다")]
        [Range(0f, 1f)] public float suspensionDamping = 0.6f;

        [Header("모양")]
        [Tooltip("커브에서 차체가 기우는 최대 각도")]
        public float maxLean = 25f;
        [Tooltip("드리프트할 때 기우는 각도와, 안쪽으로 더 틀어 보이는 각도")]
        public float driftLean = 34f, driftSkew = 12f;
        public float leanResponse = 6f;
        [Tooltip("가속하면 앞이 들리고 멈추면 숙이는 정도 (가속도 1 m/s²당 도)")]
        public float pitchPerAccel = 0.45f;
    }
}
