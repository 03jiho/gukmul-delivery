using UnityEngine;

namespace Gukmul
{
    /// <summary>뒤에서 따라가는 단순 카메라.</summary>
    // ponytail: 1단계용 임시 카메라. 2단계에서 Cinemachine(속도별 FOV, 흔들림)으로 바꾸면서 지운다.
    public class FollowCamera : MonoBehaviour
    {
        public Transform target;
        [Tooltip("대상 기준 위치 (대상의 방향만 따름)")]
        public Vector3 offset = new Vector3(0f, 3.5f, -7f);
        public float lookHeight = 1.2f;
        [Tooltip("따라가는 빠르기 (1/s)")]
        public float follow = 6f;

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 want = target.position + Quaternion.Euler(0f, target.eulerAngles.y, 0f) * offset;
            transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-follow * Time.deltaTime));
            transform.LookAt(target.position + Vector3.up * lookHeight);
        }
    }
}
