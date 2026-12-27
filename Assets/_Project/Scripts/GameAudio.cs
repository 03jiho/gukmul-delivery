using UnityEngine;

namespace Gukmul
{
    /// <summary>
    /// 모든 소리. 게임 상태를 읽어서 틀기만 하고 게임에는 영향을 주지 않는다.
    /// 엔진, 브레이크, 빗소리는 시작할 때 계산해서 만든다: 웹에서 압축된 파일은 반복할 때 이음새가 들리기 때문이다.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        public GameManager gm;
        [Tooltip("시작 화면과 정비, 정산 / 영업")]
        public AudioClip titleMusic, driveMusic;
        public AudioClip click, accept, star, delivered, failed, violation, tick;
        public AudioClip[] splashes, crashes, bumps;

        [Header("크기")]
        [Range(0f, 1f)] public float musicVolume = 0.35f;
        [Range(0f, 1f)] public float effectVolume = 0.7f;
        [Range(0f, 1f)] public float engineIdle = 0.1f, engineFull = 0.24f;
        [Range(0f, 1f)] public float brakeVolume = 0.12f, rainVolume = 0.3f, boostVolume = 0.35f, windVolume = 0.12f;

        [Header("엔진 음높이 (멈춤 → 최고 속도)")]
        public float idlePitch = 0.75f;
        public float topPitch = 2.3f;

        /// <summary>브라우저를 다시 열어도 남는 설정</summary>
        public static bool MusicOn { get => PlayerPrefs.GetInt("music", 1) == 1; set => PlayerPrefs.SetInt("music", value ? 1 : 0); }
        public static bool EffectsOn { get => PlayerPrefs.GetInt("effects", 1) == 1; set => PlayerPrefs.SetInt("effects", value ? 1 : 0); }

        AudioSource title, drive, engine, brake, rain, boost, ui, bike;
        AudioClip whoosh;
        Phase phase;
        int violations, lastSecond;
        float splashPending, splashWait, bumpWait;

        void Awake()
        {
            title = Source(titleMusic, true);
            drive = Source(driveMusic, true);
            engine = Source(EngineLoop(), true);
            brake = Source(BrakeLoop(), true);
            rain = Source(RainLoop(), true);
            boost = Source(BoostLoop(), true);
            whoosh = Whoosh();
            ui = Source(null, false);
            bike = Source(null, false);
            ui.volume = bike.volume = 1f;
        }

        AudioSource Source(AudioClip clip, bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.playOnAwake = false;
            s.volume = 0f;
            if (loop) s.Play();
            return s;
        }

        void OnEnable()
        {
            gm.soup.Spilled += OnSpilled;
            gm.soup.Crashed += OnCrashed;
            gm.StarShown += OnStar;
            gm.PickedUp += OnPickedUp;
            gm.Delivered += OnDelivered;
            gm.Spilled += OnLost;
            gm.GoalReached += OnGoal;
            gm.Bought += OnBought;
            gm.tricks.Done += OnTrick;
        }

        void OnDisable()
        {
            gm.soup.Spilled -= OnSpilled;
            gm.soup.Crashed -= OnCrashed;
            gm.StarShown -= OnStar;
            gm.PickedUp -= OnPickedUp;
            gm.Delivered -= OnDelivered;
            gm.Spilled -= OnLost;
            gm.GoalReached -= OnGoal;
            gm.Bought -= OnBought;
            gm.tricks.Done -= OnTrick;
        }

        void OnSpilled(SpillCause cause, float amount) => splashPending += amount / gm.soup.tuning.startAmount * 100f;

        void OnCrashed(float deltaV)
        {
            if (deltaV > 1f && gm.Phase == Phase.Drive) PlayBike(crashes, Mathf.Clamp(deltaV / 8f, 0.25f, 1f));
        }

        void OnStar(int index) => Play(star, 0.9f, 1f + index * 0.12f);

        void OnPickedUp(Order o) => Play(accept, 0.9f);
        void OnDelivered(Order o, int stars, int pay) { Play(delivered, 0.9f); Play(star, 0.7f, 0.9f + stars * 0.1f); }
        void OnLost(Order o) => Play(failed, 0.8f);
        void OnGoal() => Play(delivered, 1f, 1.2f);
        void OnBought(bool ok) => Play(ok ? star : violation, ok ? 0.9f : 0.5f);

        void OnTrick(Trick t, int level, int pay)
        {
            // 콤보가 쌓일수록 음이 올라간다
            float pitch = Mathf.Min(1.9f, 0.9f + gm.tricks.Combo * 0.07f);
            if (t == Trick.NearMiss) Play(whoosh, 0.9f, Random.Range(0.9f, 1.15f));
            if (t == Trick.Smash) PlayBike(crashes, 0.45f);
            Play(star, 0.4f, pitch);
        }

        /// <summary>버튼 소리</summary>
        public void Click() => Play(click, 0.8f);

        void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (!EffectsOn) return;
            ui.pitch = pitch;
            ui.PlayOneShot(clip, volume * effectVolume);
        }

        void PlayBike(AudioClip[] clips, float volume)
        {
            if (!EffectsOn) return;
            bike.pitch = Random.Range(0.9f, 1.12f);
            bike.PlayOneShot(clips[Random.Range(0, clips.Length)], volume * effectVolume);
        }

        void Update()
        {
            bool paused = Time.timeScale == 0f;
            PhaseSounds();

            // 음악은 두 곡을 서서히 바꾼다. 멈추면 작아진다
            bool titleSong = gm.Phase != Phase.Drive;
            float music = MusicOn ? musicVolume * (paused ? 0.4f : 1f) : 0f;
            Fade(title, titleSong ? music : 0f, 0.5f);
            Fade(drive, titleSong ? 0f : music, 0.5f);

            // 시간이 얼마 안 남으면 곡이 빨라진다
            drive.pitch = Mathf.MoveTowards(drive.pitch, gm.Phase == Phase.Drive && gm.TimeLeft < 15f ? 1.12f : 1f, 0.2f * Time.unscaledDeltaTime);

            float on = EffectsOn && !paused ? 1f : 0f;
            var b = gm.bike;
            float speed = Mathf.Clamp01(Mathf.Abs(b.ForwardSpeed) / b.tuning.maxSpeed), gas = Mathf.Max(0f, b.throttle) * (b.gentle ? 0.5f : 1f);
            engine.pitch = Mathf.Lerp(engine.pitch, Mathf.Lerp(idlePitch, topPitch, speed) + gas * 0.2f, 1f - Mathf.Exp(-8f * Time.deltaTime));
            Fade(engine, on * (gm.Phase == Phase.Title ? 0f : Mathf.Lerp(engineIdle, engineFull, Mathf.Max(speed * 0.7f, gas))), 1f);
            float braking = b.Grounded ? Mathf.InverseLerp(3f, 9f, -b.LongAccel) : 0f;
            brake.pitch = b.DriftDir != 0 ? 1.1f + b.DriftLevel * 0.12f : 1f;
            Fade(brake, on * brakeVolume * (b.DriftDir != 0 && b.Grounded ? 1.3f : braking), 1.5f);
            boost.pitch = b.Boosting ? 1.15f : 0.8f;
            Fade(boost, on * (b.Boosting ? boostVolume : windVolume * Mathf.InverseLerp(0.6f, 1.2f, Mathf.Abs(b.ForwardSpeed) / b.tuning.maxSpeed)), 1.4f);
            Fade(rain, on * (gm.weather != null && gm.weather.Raining ? rainVolume : 0f), 0.6f);
            if (paused) return;

            splashWait -= Time.deltaTime;
            if (splashPending >= 0.6f && splashWait <= 0f)
            {
                PlayBike(splashes, Mathf.Clamp(0.2f + splashPending * 0.08f, 0.2f, 1f));
                splashPending = 0f;
                splashWait = 0.22f;
            }
            bumpWait -= Time.deltaTime;
            if (gm.Phase == Phase.Drive && bumpWait <= 0f && gm.soup.VerticalAccel > gm.soup.tuning.bumpThreshold)
            {
                PlayBike(bumps, Mathf.Clamp(gm.soup.VerticalAccel / 60f, 0.2f, 0.7f));
                bumpWait = 0.35f;
            }
        }

        /// <summary>단계가 바뀌거나 규칙을 어겼을 때, 시간이 얼마 안 남았을 때</summary>
        void PhaseSounds()
        {
            if (gm.Phase != phase)
            {
                phase = gm.Phase;
                splashPending = 0f;
                if (phase == Phase.Drive) Play(accept, 0.8f);
                else if (phase == Phase.Result) Play(gm.Won ? delivered : failed, 1f);
                else Click();
            }
            if (gm.Violations > violations) Play(violation, 1f);
            violations = gm.Violations;
            int second = Mathf.CeilToInt(gm.TimeLeft);
            if (phase == Phase.Drive && second != lastSecond && second <= 10) Play(tick, 0.8f);
            lastSecond = second;
        }

        static void Fade(AudioSource s, float target, float perSecond) =>
            s.volume = Mathf.MoveTowards(s.volume, target, perSecond * Time.unscaledDeltaTime);

        // ---- 계산해서 만드는 반복음. 끝을 넘친 소리를 처음에 이어 붙여서 이음새가 없다 ----

        const int Rate = 22050;

        /// <summary>작은 단기통 엔진: 통, 통, 통 하는 폭발음을 1초에 28번</summary>
        public static AudioClip EngineLoop()
        {
            const int pulses = 28;
            var rnd = new System.Random(3);
            var x = new float[Rate];
            for (int p = 0; p < pulses; p++)
            {
                int start = p * Rate / pulses + rnd.Next(-25, 25) + Rate;
                float amp = 0.85f + 0.3f * (float)rnd.NextDouble();
                for (int i = 0; i < Rate / 8; i++)
                {
                    float t = i / (float)Rate, w = 2f * Mathf.PI * t;
                    float noise = (float)rnd.NextDouble() * 2f - 1f;
                    x[(start + i) % Rate] += amp * (Mathf.Sin(w * 95f) * Mathf.Exp(-28f * t) + 0.55f * Mathf.Sin(w * 210f) * Mathf.Exp(-38f * t)
                        + 0.3f * Mathf.Sin(w * 430f) * Mathf.Exp(-60f * t) + 0.25f * noise * Mathf.Exp(-110f * t));
                }
            }
            return Clip("Engine", x);
        }

        /// <summary>타이어가 끌리는 소리: 좁은 음역의 잡음</summary>
        public static AudioClip BrakeLoop()
        {
            var x = Noise(Rate, 5);
            Resonate(x, 1150f, 0.985f);
            return Clip("Brake", x);
        }

        /// <summary>부스터와 바람: 낮게 깔리는 잡음</summary>
        public static AudioClip BoostLoop()
        {
            var x = Noise(Rate * 2, 13);
            Resonate(x, 420f, 0.93f);
            return Clip("Boost", x);
        }

        /// <summary>차가 옆을 스치는 소리: 커졌다 작아지며 낮아지는 바람</summary>
        static AudioClip Whoosh()
        {
            var x = Noise(Rate / 2, 17);
            float y1 = 0f, y2 = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)x.Length, a = 2f * 0.97f * Mathf.Cos(2f * Mathf.PI * Mathf.Lerp(1500f, 450f, t) / Rate);
                float y = x[i] + a * y1 - 0.97f * 0.97f * y2;
                y2 = y1;
                y1 = y;
                x[i] = y * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Sqrt(t)), 2f);
            }
            return Clip("Whoosh", x);
        }

        /// <summary>빗소리: 쏴 하는 잡음 위에 물방울 소리</summary>
        public static AudioClip RainLoop()
        {
            var x = Noise(Rate * 4, 7);
            Resonate(x, 2600f, 0.55f);
            var rnd = new System.Random(11);
            for (int d = 0; d < 900; d++)
            {
                int start = rnd.Next(x.Length);
                float f = 1400f + 3200f * (float)rnd.NextDouble(), amp = 1.6f * Mathf.Pow((float)rnd.NextDouble(), 4f);
                for (int i = 0; i < 260; i++)
                    x[(start + i) % x.Length] += amp * Mathf.Sin(2f * Mathf.PI * f * i / Rate) * Mathf.Exp(-i / 45f);
            }
            return Clip("Rain", x);
        }

        static float[] Noise(int length, int seed)
        {
            var rnd = new System.Random(seed);
            var x = new float[length];
            for (int i = 0; i < length; i++) x[i] = (float)rnd.NextDouble() * 2f - 1f;
            return x;
        }

        /// <summary>한 음역만 남기는 필터. 한 바퀴 먼저 돌려서 끝과 처음이 이어지게 한다.</summary>
        static void Resonate(float[] x, float frequency, float r)
        {
            float a = 2f * r * Mathf.Cos(2f * Mathf.PI * frequency / Rate), y1 = 0f, y2 = 0f;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < x.Length; i++)
                {
                    float y = x[i] * (1f - r) + a * y1 - r * r * y2;
                    y2 = y1;
                    y1 = y;
                    if (pass == 1) x[i] = y;
                }
        }

        static AudioClip Clip(string name, float[] x)
        {
            float peak = 0f;
            foreach (float v in x) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (int i = 0; i < x.Length; i++) x[i] *= 0.9f / peak;
            var clip = AudioClip.Create(name, x.Length, 1, Rate, false);
            clip.SetData(x, 0);
            return clip;
        }
    }
}
