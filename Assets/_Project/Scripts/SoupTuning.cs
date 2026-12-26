using UnityEngine;

namespace Gukmul
{
    /// <summary>국물이 쏟아지는 규칙과 점수 계산. 값은 Inspector에서 조정한다 (플레이 중 변경도 즉시 반영).</summary>
    [CreateAssetMenu(menuName = "국물배달/Soup Tuning", fileName = "SoupTuning")]
    public class SoupTuning : ScriptableObject
    {
        [Header("국물")]
        [Tooltip("출발할 때 국물 양")]
        public float startAmount = 100f;

        [Header("급가속 (m/s², 지속 손실)")]
        public float accelThreshold = 6.5f;
        [Tooltip("임계값을 1 m/s² 넘을 때 초당 줄어드는 양")]
        public float accelLoss = 2f;

        [Header("급정거 (m/s², 지속 손실)")]
        public float brakeThreshold = 9f;
        public float brakeLoss = 2f;

        [Header("급커브 (횡가속도 m/s², 지속 손실)")]
        public float turnThreshold = 7f;
        public float turnLoss = 1.5f;

        [Header("방지턱·착지 (수직 가속도 m/s², 지속 손실)")]
        public float bumpThreshold = 6f;
        public float bumpLoss = 8f;

        [Header("충돌 (속도 변화 m/s, 1회 손실)")]
        public float crashThreshold = 1.5f;
        public float crashLoss = 6f;

        [Header("점수")]
        [Tooltip("남은 국물 1당 점수")]
        public float soupPoints = 10f;
        [Tooltip("이 시간보다 빨리 도착하면 남은 초만큼 보너스")]
        public float parTime = 60f;
        [Tooltip("기준 시간보다 1초 빠를 때마다 받는 점수")]
        public float timePoints = 10f;

        /// <summary>가속도로 인해 이번 프레임에 줄어드는 양. longAccel: +가속 / -감속, vertAccel: 중력을 뺀 위아래 가속도.</summary>
        public float ContinuousLoss(float longAccel, float latAccel, float vertAccel, float dt)
        {
            float rate = longAccel >= 0f
                ? Over(longAccel, accelThreshold) * accelLoss
                : Over(-longAccel, brakeThreshold) * brakeLoss;
            rate += Over(Mathf.Abs(latAccel), turnThreshold) * turnLoss;
            rate += Over(Mathf.Abs(vertAccel), bumpThreshold) * bumpLoss;
            return rate * dt;
        }

        public float CrashLoss(float deltaV) => Over(deltaV, crashThreshold) * crashLoss;

        public int Score(float soupLeft, float seconds) =>
            Mathf.RoundToInt(Mathf.Max(0f, soupLeft) * soupPoints + Mathf.Max(0f, parTime - seconds) * timePoints);

        static float Over(float value, float threshold) => Mathf.Max(0f, value - threshold);
    }
}
