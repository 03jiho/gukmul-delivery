using UnityEngine;

namespace Gukmul
{
    /// <summary>오토바이로 치면 날아가는 가벼운 상자와 고깔. 속도는 거의 줄지 않는다.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Smashable : MonoBehaviour
    {
        /// <summary>땅과 건물에는 부딪히지만 오토바이 서스펜션과 차의 앞보기에는 걸리지 않는 레이어 (Water)</summary>
        public const int Layer = 4;

        Rigidbody rb;
        Vector3 home;
        Quaternion homeRotation;
        bool hit;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            home = transform.position;
            homeRotation = transform.rotation;
        }

        public void Restore()
        {
            hit = false;
            rb.linearVelocity = rb.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(home, homeRotation);
            rb.position = home;
            rb.rotation = homeRotation;
            rb.Sleep();
        }

        void OnCollisionEnter(Collision c)
        {
            if (hit || c.rigidbody == null || !c.rigidbody.TryGetComponent<BikeController>(out var bike) || Mathf.Abs(bike.ForwardSpeed) < 4f) return;
            hit = true;
            Vector3 away = transform.position - bike.transform.position;
            rb.linearVelocity = bike.transform.forward * bike.ForwardSpeed * 1.15f + away.normalized * 3f + Vector3.up * Random.Range(4f, 7f);
            rb.angularVelocity = Random.insideUnitSphere * 14f;
            FindAnyObjectByType<Tricks>().Smash();
        }
    }
}
