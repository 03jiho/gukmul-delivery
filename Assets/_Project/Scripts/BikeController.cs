using UnityEngine;
using UnityEngine.InputSystem;

namespace Gukmul
{
    /// <summary>
    /// 아케이드식 오토바이 주행. 바퀴 충돌체 대신 앞뒤 레이캐스트 스프링(서스펜션)으로 떠 있고,
    /// Rigidbody에 가속도를 직접 준다. 단단한 바퀴 충돌은 방지턱에서 튀는 정도가 들쭉날쭉해서 쓰지 않는다.
    /// 앞뒤로 기울거나 넘어지지 않도록 Rigidbody의 X/Z 회전은 잠가 두고, 기울기는 visual 자식에만 보여준다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BikeController : MonoBehaviour
    {
        public BikeTuning tuning;
        [Tooltip("커브에서 기울어 보일 자식 (모델)")]
        public Transform visual;
        [Tooltip("끄면 키보드/패드를 읽지 않고 throttle, steer 값을 그대로 쓴다 (결과 화면, 테스트용)")]
        public bool readDevices = true;

        /// <summary>-1(브레이크/후진) ~ 1(가속)</summary>
        [System.NonSerialized] public float throttle;
        /// <summary>-1(왼쪽) ~ 1(오른쪽)</summary>
        [System.NonSerialized] public float steer;
        /// <summary>살살 몰기 (Shift). 패드는 트리거와 스틱으로 세기를 직접 조절한다.</summary>
        [System.NonSerialized] public bool gentle;

        /// <summary>드리프트, 부스터 단추를 누르고 있나</summary>
        [System.NonSerialized] public bool drift, boost;
        /// <summary>정비로 좋아지는 정도 (1 = 처음 상태)</summary>
        [System.NonSerialized] public float enginePower = 1f, tirePower = 1f, boostPower = 1f;

        /// <summary>드리프트하는 방향. -1 왼쪽, 1 오른쪽, 0이면 드리프트가 아니다</summary>
        public int DriftDir { get; private set; }
        public float DriftTime { get; private set; }
        /// <summary>불꽃 단계 0~3</summary>
        public int DriftLevel { get; private set; }
        public bool Boosting { get; private set; }
        /// <summary>남은 부스터 0~1</summary>
        public float Fuel { get; private set; }
        /// <summary>공중에 떠 있던 시간 (땅에 있으면 0)</summary>
        public float AirTime { get; private set; }
        /// <summary>점프대 위에 있나</summary>
        public bool OnRamp { get; private set; }
        /// <summary>드리프트가 끝날 때 (단계)</summary>
        public event System.Action<int> Drifted;
        /// <summary>땅에 내려올 때 (떠 있던 시간)</summary>
        public event System.Action<float> Landed;

        public void AddFuel(float amount) => Fuel = Mathf.Clamp01(Fuel + amount);

        /// <summary>젖은 길: 덜 잡히고 늦게 선다.</summary>
        [System.NonSerialized] public bool wet;

        public float ForwardSpeed { get; private set; }
        /// <summary>오토바이가 내서 실제로 속도가 바뀐 만큼의 앞뒤 가속도 (m/s², 감속은 음수). 벽에 막혀 있으면 0</summary>
        public float LongAccel { get; private set; }
        /// <summary>커브로 생긴 옆 가속도 (m/s²)</summary>
        public float LatAccel { get; private set; }
        public bool Grounded { get; private set; }

        // 바퀴 위치 (피벗 = 바퀴 바닥). 레이는 바퀴 위 ProbeHeight에서 쏘고, 쉴 때 길이 = ProbeHeight
        static readonly Vector3[] Wheels = { new Vector3(0f, 0f, 0.65f), new Vector3(0f, 0f, -0.65f) };
        const float ProbeHeight = 0.6f;
        const float Droop = 0.25f;        // 바퀴가 쉴 때보다 더 내려가도 땅에 닿은 것으로 치는 거리

        Rigidbody rb;
        float throttleSmoothed;
        float steerSmoothed;
        float lean, pitch, skew;
        float recover, blocked, backOff;   // 드리프트가 끝난 뒤 속도를 잃지 않고 자세를 잡는 시간

        void Awake() => rb = GetComponent<Rigidbody>();

        /// <summary>그 자리에 멈춘 상태로 옮긴다 (새 주문을 시작할 때).</summary>
        public void Place(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            rb.position = position;
            rb.rotation = rotation;
            rb.linearVelocity = rb.angularVelocity = Vector3.zero;
            throttleSmoothed = steerSmoothed = lean = pitch = 0f;
            ForwardSpeed = LongAccel = LatAccel = 0f;
            DriftDir = DriftLevel = 0;
            DriftTime = AirTime = recover = skew = blocked = backOff = 0f;
            Boosting = drift = boost = false;
        }

        void Update()
        {
            if (readDevices) ReadDevices();
            if (visual == null) return;
            float speedFactor = Mathf.Clamp01(Mathf.Abs(ForwardSpeed) / tuning.maxSpeed * 2f);
            float target = DriftDir != 0 ? -DriftDir * tuning.driftLean * (0.75f + 0.25f * steerSmoothed * DriftDir) : -steerSmoothed * speedFactor * tuning.maxLean;
            float k = 1f - Mathf.Exp(-tuning.leanResponse * Time.deltaTime);
            lean = Mathf.Lerp(lean, target, k);
            pitch = Mathf.Lerp(pitch, -LongAccel * tuning.pitchPerAccel, k);
            skew = Mathf.Lerp(skew, DriftDir * tuning.driftSkew, k);
            visual.localRotation = Quaternion.Euler(pitch, skew, lean);
        }

        void ReadDevices()
        {
            float t = 0f, s = 0f;
            gentle = drift = boost = false;
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) t += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) t -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) s += 1f;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) s -= 1f;
                boost = k.shiftKey.isPressed;
                drift = k.spaceKey.isPressed;
            }
            var g = Gamepad.current;
            if (g != null)
            {
                t += g.rightTrigger.ReadValue() - g.leftTrigger.ReadValue();
                s += g.leftStick.x.ReadValue();
                drift |= g.rightShoulder.isPressed || g.buttonSouth.isPressed;
                boost |= g.leftShoulder.isPressed || g.buttonWest.isPressed;
            }
            throttle = Mathf.Clamp(t, -1f, 1f);
            steer = Mathf.Clamp(s, -1f, 1f);
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            float strength = gentle ? tuning.gentleFactor : 1f;
            float steerTarget = steer * strength;
            bool returning = steerSmoothed * steerTarget < 0f || Mathf.Abs(steerTarget) < Mathf.Abs(steerSmoothed);
            steerSmoothed = Mathf.MoveTowards(steerSmoothed, steerTarget,
                (returning ? tuning.steerReturn : tuning.steerResponse) * dt);
            // 손을 떼면 바로 0: 떼었는데 계속 가속·제동되면 답답하다
            float throttleTarget = throttle * strength;
            throttleSmoothed = throttleTarget == 0f || throttleTarget * throttleSmoothed < 0f
                ? 0f
                : Mathf.MoveTowards(throttleSmoothed, throttleTarget, tuning.throttleResponse * dt);

            Grounded = Suspension();
            if (!Grounded) AirTime += dt;
            else if (AirTime > 0f) { float air = AirTime; AirTime = 0f; Landed?.Invoke(air); }

            Vector3 fwd = transform.forward, right = transform.right;
            Vector3 v = rb.linearVelocity;
            float speed = Vector3.Dot(v, fwd);
            float gained = (speed - ForwardSpeed) / dt;
            ForwardSpeed = speed;
            LongAccel = 0f;
            LatAccel = 0f;
            UpdateDrift(speed, dt);
            // 가득 쓰고 바로 다시 눌러 찔끔찔끔 나가지 않게, 켤 때만 조금 남아 있어야 한다
            Boosting = boost && throttle >= 0f && Fuel > (Boosting ? 0f : 0.08f);
            if (Boosting) Fuel = Mathf.Max(0f, Fuel - tuning.boostUse / boostPower * dt);
            if (!Grounded)
            {
                rb.angularVelocity = new Vector3(0f, steerSmoothed * 0.7f, 0f);
                return;
            }

            // 차나 벽에 코를 박고 멈췄을 때 가속하면서 꺾으면, 살짝 물러나며 그쪽으로 돌아 빠져나온다
            blocked = throttleSmoothed > 0.9f && Mathf.Abs(speed) < 0.7f && Mathf.Abs(steer) > 0.3f ? blocked + dt : 0f;
            backOff -= dt;
            if (blocked > 0.2f)
            {
                blocked = 0f;
                backOff = 0.5f;
                rb.linearVelocity = v - fwd * 2.5f;
            }

            float a = backOff > 0f ? 0f : LongitudinalAccel(speed);
            LongAccel = Mathf.Clamp(gained, Mathf.Min(0f, a), Mathf.Max(0f, a));
            rb.AddForce(fwd * a, ForceMode.Acceleration);

            // 옆 미끄러짐을 잡아 바퀴가 굴러가는 방향으로 달리게 한다
            recover -= dt;
            if (DriftDir != 0 || recover > 0f)
            {
                // 옆으로 미끄러지는 힘을 버리지 않고 방향만 돌린다: 드리프트해도 느려지지 않는다
                float align = (DriftDir != 0 ? tuning.driftAlign * (wet ? 0.75f : 1f) : 9f) * dt;
                Vector3 flat = new Vector3(v.x, 0f, v.z), turned = Vector3.Slerp(flat, fwd * flat.magnitude, align);
                rb.linearVelocity = new Vector3(turned.x, v.y, turned.z);
            }
            else rb.AddForce(-right * (Vector3.Dot(v, right) * tuning.lateralGrip * (wet ? tuning.wetGrip : 1f)), ForceMode.Acceleration);

            float grip = tuning.steerBySpeed.Evaluate(Mathf.Abs(speed) / tuning.maxSpeed);
            if (backOff > 0f) grip = 0.9f;
            float yawRate = steerSmoothed * tuning.turnRate * Mathf.Deg2Rad * grip * (speed < 0f && backOff <= 0f ? -1f : 1f);
            if (DriftDir != 0) yawRate = DriftDir * tuning.driftTurnRate * Mathf.Deg2Rad * (0.8f + 0.6f * steerSmoothed * DriftDir);
            rb.angularVelocity = new Vector3(0f, yawRate, 0f);
            LatAccel = speed * yawRate * (DriftDir != 0 ? tuning.driftSlosh : 1f);
        }

        void UpdateDrift(float speed, float dt)
        {
            if (DriftDir == 0)
            {
                if (drift && Grounded && speed > tuning.driftMinSpeed && Mathf.Abs(steer) > 0.3f)
                {
                    DriftDir = steer > 0f ? 1 : -1;
                    DriftTime = 0f;
                    DriftLevel = 0;
                }
                return;
            }
            DriftTime += dt * tirePower;
            while (DriftLevel < tuning.driftSteps.Length && DriftTime >= tuning.driftSteps[DriftLevel]) DriftLevel++;
            if (drift && speed > tuning.driftMinSpeed * 0.6f && AirTime < 0.3f) return;
            int level = DriftLevel;
            DriftDir = DriftLevel = 0;
            recover = 0.45f;
            if (level == 0) return;
            AddFuel(tuning.driftFuel[level - 1]);
            Drifted?.Invoke(level);
        }

        /// <summary>앞뒤 바퀴마다 땅까지 레이를 쏴서 스프링 힘을 준다. 하나라도 닿으면 true.</summary>
        bool Suspension()
        {
            float omega = 2f * Mathf.PI * tuning.suspensionFrequency;
            bool any = false;
            OnRamp = false;
            foreach (var wheel in Wheels)
            {
                Vector3 origin = transform.TransformPoint(wheel) + Vector3.up * ProbeHeight;
                // 땅과 건물(Default)만 밟는다. 자기 자신, 차, 부서지는 상자는 다른 레이어라 걸리지 않는다
                if (!Physics.Raycast(origin, Vector3.down, out var hit, ProbeHeight + Droop,
                        1, QueryTriggerInteraction.Ignore))
                    continue;
                any = true;
                OnRamp |= hit.collider is MeshCollider;   // 동네에서 메시 충돌체는 점프대뿐이다
                float compression = ProbeHeight - hit.distance;
                float pointVy = rb.GetPointVelocity(hit.point).y;
                // 바퀴 두 개가 무게를 나눠 든다. 스프링은 밀기만 하고 당기지 않는다.
                float accel = 0.5f * (omega * omega * compression - 2f * tuning.suspensionDamping * omega * pointVy);
                if (accel > 0f) rb.AddForceAtPosition(Vector3.up * (accel * rb.mass), hit.point);
            }
            return any;
        }

        float LongitudinalAccel(float speed)
        {
            float brake = tuning.brakeDeceleration * (wet ? tuning.wetBrake : 1f);
            if (throttleSmoothed > 0.01f)
                return speed < -0.5f
                    ? brake * throttleSmoothed                      // 후진 중 앞으로 = 브레이크
                    : Mathf.Max(throttleSmoothed * Pull(speed), 0f) + Push(speed);
            if (throttleSmoothed < -0.01f)
                return speed > 0.5f
                    ? brake * throttleSmoothed                      // 전진 중 뒤로 = 브레이크
                    : tuning.reverseAcceleration * throttleSmoothed * Mathf.Clamp01(1f + speed / tuning.reverseMaxSpeed);
            return Boosting ? Push(speed) : -speed * tuning.coastDrag;
        }

        /// <summary>최고 속도 (정비 포함)</summary>
        public float TopSpeed => tuning.maxSpeed * (1f + (enginePower - 1f) * 0.5f);

        // 부스터가 끝나면 최고 속도까지 서서히 느려진다
        float Pull(float speed) => tuning.acceleration * enginePower * (1f - speed / TopSpeed) * (speed > TopSpeed ? 0.6f : 1f);

        float Push(float speed)
        {
            if (!Boosting) return throttleSmoothed > 0f ? Mathf.Min(0f, Pull(speed)) * throttleSmoothed : 0f;
            return tuning.boostAcceleration * Mathf.Clamp01(1.6f * (1f - speed / tuning.boostSpeed));
        }
    }
}
