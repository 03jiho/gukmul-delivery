using UnityEngine;

namespace Gukmul
{
    public enum SpillCause { Accel, Brake, Turn, Bump, Crash }

    /// <summary>국물이 쏟아지는 규칙과 점수 계산. 값은 Inspector에서 조정한다 (플레이 중 변경도 즉시 반영).</summary>
    [CreateAssetMenu(menuName = "국물배달/Soup Tuning", fileName = "SoupTuning")]
    public class SoupTuning : ScriptableObject
    {
        [Header("국물")]
        [Tooltip("출발할 때 국물 양")]
        public float startAmount = 100f;

        [Header("급가속 (m/s², 지속 손실)")]
        public float accelThreshold = 6f;
        [Tooltip("임계값을 1 m/s² 넘을 때 초당 줄어드는 양")]
        public float accelLoss = 4f;

        [Header("급정거 (m/s², 지속 손실)")]
        public float brakeThreshold = 9f;
        public float brakeLoss = 2f;

        [Header("급커브 (횡가속도 m/s², 지속 손실)")]
        public float turnThreshold = 7f;
        public float turnLoss = 1.5f;

        [Header("방지턱·착지 (위로 튕기는 가속도 m/s², 지속 손실)")]
        public float bumpThreshold = 8f;
        public float bumpLoss = 30f;

        [Header("충돌 (속도 변화 m/s, 1회 손실)")]
        public float crashThreshold = 1.5f;
        public float crashLoss = 6f;

        [Header("비")]
        [Tooltip("비가 올 때 쏟아지는 양에 곱하는 값")]
        public float rainLoss = 1.2f;

        [Header("점수")]
        [Tooltip("남은 국물 1당 점수")]
        public float soupPoints = 10f;
        [Tooltip("제한시간이 1초 남을 때마다 받는 점수")]
        public float timePoints = 30f;
        [Tooltip("신호 위반이나 사람을 놀라게 할 때마다 깎는 점수")]
        public int violationPoints = 300;

        [Header("별점")]
        [Tooltip("별점에서 국물이 차지하는 비중. 나머지는 시간")]
        [Range(0f, 1f)] public float soupWeight = 0.7f;
        [Tooltip("제한시간이 이 비율만큼 남으면 시간은 만점")]
        [Range(0.05f, 1f)] public float fullTimeAt = 0.4f;
        [Tooltip("신호 위반이나 사람을 놀라게 할 때마다 깎이는 만족도 (0~1)")]
        [Range(0f, 1f)] public float violationWeight = 0.15f;
        [Tooltip("별 2, 3, 4, 5개를 받는 만족도 (0~1)")]
        public float[] starSteps = { 0.4f, 0.58f, 0.74f, 0.88f };

        /// <summary>그 원인으로 1초에 줄어드는 양. 임계값을 넘은 만큼만 센다. 급가속은 +, 급정거는 - 가속도.</summary>
        public float LossRate(SpillCause cause, float accel)
        {
            switch (cause)
            {
                case SpillCause.Accel: return Over(accel, accelThreshold) * accelLoss;
                case SpillCause.Brake: return Over(-accel, brakeThreshold) * brakeLoss;
                case SpillCause.Turn: return Over(Mathf.Abs(accel), turnThreshold) * turnLoss;
                // 위로 튕기는 충격만 센다. 아래쪽은 자유낙하(-9.8)에서 멈춰 속도와 상관없이 같은 값이 나온다
                case SpillCause.Bump: return Over(accel, bumpThreshold) * bumpLoss;
                default: return 0f;   // 충돌은 순간 손실이라 CrashLoss로 따로 센다
            }
        }

        public float CrashLoss(float deltaV) => Over(deltaV, crashThreshold) * crashLoss;

        public int Score(float soupLeft, float timeLeft, int violations = 0) => Mathf.Max(0,
            Mathf.RoundToInt(Mathf.Max(0f, soupLeft) * soupPoints + Mathf.Max(0f, timeLeft) * timePoints) - violations * violationPoints);

        /// <summary>배달에 성공했을 때 별 1~5개. 두 값 모두 0~1 비율.</summary>
        public int Stars(float soupRatio, float timeLeftRatio, int violations = 0)
        {
            float happy = soupWeight * soupRatio + (1f - soupWeight) * Mathf.Clamp01(timeLeftRatio / fullTimeAt) - violations * violationWeight;
            int n = 1;
            foreach (float step in starSteps) if (happy >= step) n++;
            return n;
        }

        static float Over(float value, float threshold) => Mathf.Max(0f, value - threshold);
    }
}
