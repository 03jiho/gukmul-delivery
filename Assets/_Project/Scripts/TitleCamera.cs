using UnityEngine;

namespace Gukmul
{
    /// <summary>시작 화면에서 오토바이를 비추며 천천히 움직이는 카메라. 꺼지면 Cinemachine이 추적 카메라로 부드럽게 넘어간다.</summary>
    public class TitleCamera : MonoBehaviour
    {
        public Transform bike;
        [Tooltip("오토바이 기준 카메라 자리와 바라보는 점 (m)")]
        public Vector3 offset = new Vector3(3f, 1.5f, 4.4f), look = new Vector3(1.2f, 1.25f, -0.8f);
        [Tooltip("좌우로 도는 각도와 한 번 도는 시간 (초)")]
        public float swing = 7f, period = 16f;

        void OnEnable() => Move();
        void Update() => Move();

        void Move()
        {
            var turn = Quaternion.Euler(0f, Mathf.Sin(Time.time * 2f * Mathf.PI / period) * swing, 0f);
            transform.position = bike.TransformPoint(turn * offset);
            transform.LookAt(bike.TransformPoint(look));
        }
    }
}
