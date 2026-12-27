using UnityEngine;

namespace Gukmul
{
    /// <summary>가게나 손님 자리를 알리는 빛기둥과 고리, 그리고 그 자리에서 손을 흔드는 사람.</summary>
    public class Beacon : MonoBehaviour
    {
        public BikeController bike;
        public Transform ring, pin, person, armL, armR;
        [Tooltip("빛기둥, 고리, 핀. 사람만 남길 때 끈다")]
        public GameObject marks;
        [Tooltip("전달받고 기뻐하는 시간 (초)")]
        public float cheerTime = 2.2f;

        public bool Shown => marks.activeSelf && gameObject.activeSelf;
        float cheer;
        bool happy, leaving;

        public void Show(Transform site)
        {
            // 기뻐하던 손님이 있어도 새 자리로 바로 옮긴다
            transform.SetPositionAndRotation(site.position, site.rotation);
            person.localPosition = new Vector3(0f, 0f, 1.7f);
            leaving = false;
            marks.SetActive(true);
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (!leaving) gameObject.SetActive(false);
        }

        /// <summary>전달받은 손님이 잠깐 남아서 뛰거나 실망한다.</summary>
        public void Leave(bool pleased)
        {
            leaving = true;
            happy = pleased;
            cheer = cheerTime;
            marks.SetActive(false);
        }

        void Update()
        {
            float t = Time.time;
            if (leaving && (cheer -= Time.deltaTime) <= 0f)
            {
                leaving = false;
                gameObject.SetActive(false);
                return;
            }
            ring.localScale = Vector3.one * (8.4f + Mathf.Sin(t * 4f) * 0.5f);
            pin.localPosition = Vector3.up * (4.4f + Mathf.Sin(t * 3f) * 0.25f);
            pin.localRotation = Quaternion.Euler(0f, t * 90f, 0f);

            Vector3 to = bike.transform.position - person.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.1f) person.rotation = Quaternion.LookRotation(to);
            bool jump = leaving ? happy : to.sqrMagnitude < 900f;
            float hop = jump ? Mathf.Abs(Mathf.Sin(t * (leaving ? 11f : 6f))) * (leaving ? 0.55f : 0.18f) : 0f;
            person.localPosition = new Vector3(0f, hop, 1.7f);
            // 두 팔을 들고 흔든다. 실망하면 축 늘어뜨린다
            float raise = leaving && !happy ? 0f : 150f + Mathf.Sin(t * 12f) * 20f;
            armL.localRotation = Quaternion.Euler(0f, 0f, -raise);
            armR.localRotation = Quaternion.Euler(0f, 0f, raise);
        }
    }
}
