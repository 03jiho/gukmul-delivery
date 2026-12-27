using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gukmul
{
    /// <summary>일시정지 창. 시간을 멈추는 것(timeScale 0)이 곧 일시정지라서 다른 스크립트는 그 값만 보면 된다.</summary>
    public class PauseMenu : MonoBehaviour
    {
        public GameManager gm;
        public GameAudio sound;
        public GameObject panel;
        public Button resume, retry, title, music, effects;
        public Text musicLabel, effectsLabel;

        public bool Paused { get; private set; }
        float timeScale = 1f;

        void Awake()
        {
            resume.onClick.AddListener(() => Set(false));
            retry.onClick.AddListener(() => { Set(false); gm.Prepare(); });
            title.onClick.AddListener(() => { Set(false); gm.ShowTitle(); });
            music.onClick.AddListener(() => { GameAudio.MusicOn = !GameAudio.MusicOn; Labels(); sound.Click(); });
            effects.onClick.AddListener(() => { GameAudio.EffectsOn = !GameAudio.EffectsOn; Labels(); sound.Click(); });
            Labels();
        }

        void OnDestroy()
        {
            if (Paused) Time.timeScale = timeScale;   // 멈춘 채로 씬이 바뀌어도 다음 씬은 흘러야 한다
        }

        void Update()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            // 브라우저 전체 화면에서는 Esc를 브라우저가 가져가서 P도 받는다
            if (k != null && (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame) || g != null && g.startButton.wasPressedThisFrame)
                Set(!Paused);
        }

        /// <summary>영업 준비나 운전하는 중에만 멈출 수 있다.</summary>
        public void Set(bool paused)
        {
            if (paused == Paused || paused && gm.Phase != Phase.Ready && gm.Phase != Phase.Drive) return;
            if (paused) timeScale = Time.timeScale;
            Time.timeScale = paused ? 0f : timeScale;
            Paused = paused;
            panel.SetActive(paused);
            sound.Click();
        }

        void Labels()
        {
            musicLabel.text = GameAudio.MusicOn ? "음악 켜짐" : "음악 꺼짐";
            effectsLabel.text = GameAudio.EffectsOn ? "효과음 켜짐" : "효과음 꺼짐";
        }
    }
}
