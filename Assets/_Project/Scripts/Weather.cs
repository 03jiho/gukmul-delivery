using UnityEngine;
using UnityEngine.Rendering;

namespace Gukmul
{
    /// <summary>비: 빗줄기와 물방울, 젖어서 비치는 길, 흐린 하늘과 안개. 미끄러운 정도는 BikeTuning, 더 쏟아지는 정도는 SoupTuning에서 정한다.</summary>
    public class Weather : MonoBehaviour
    {
        public Light sun;
        [Tooltip("비가 올 때만 켜지는 색보정")]
        public Volume rainVolume;
        public ParticleSystem rain, splash;
        public ReflectionProbe reflection;
        [Tooltip("비가 올 때만 보이는 것 (우산)")]
        public GameObject[] onlyInRain;
        [Tooltip("젖으면 바뀌는 재질. dry와 wet은 같은 순서")]
        public Material[] dry, wet;

        [Header("비 오는 하늘")]
        public Material rainSky;
        public Color rainFog = new Color(0.42f, 0.36f, 0.46f);
        public float rainFogDensity = 0.013f;
        public float rainSun = 0.9f;
        [Range(0f, 1f)] public float rainAmbient = 0.85f;

        public bool Raining { get; private set; }

        Renderer[][] surfaces;
        Material drySky;
        Color dryFog, skyLight, sideLight, groundLight;
        float dryFogDensity, drySun;
        Transform cam;

        void Awake()
        {
            drySky = RenderSettings.skybox;
            dryFog = RenderSettings.fogColor;
            dryFogDensity = RenderSettings.fogDensity;
            drySun = sun.intensity;
            skyLight = RenderSettings.ambientSkyColor;
            sideLight = RenderSettings.ambientEquatorColor;
            groundLight = RenderSettings.ambientGroundColor;
            cam = Camera.main.transform;
            var all = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            surfaces = System.Array.ConvertAll(dry, m => System.Array.FindAll(all, r => r.sharedMaterial == m));
            Apply(false);
        }

        public void Set(bool raining)
        {
            if (raining != Raining) Apply(raining);
        }

        void Apply(bool raining)
        {
            Raining = raining;
            for (int i = 0; i < dry.Length; i++)
                foreach (var r in surfaces[i]) r.sharedMaterial = raining ? wet[i] : dry[i];
            foreach (var g in onlyInRain) g.SetActive(raining);
            float k = raining ? rainAmbient : 1f;
            RenderSettings.skybox = raining ? rainSky : drySky;
            RenderSettings.fogColor = raining ? rainFog : dryFog;
            RenderSettings.fogDensity = raining ? rainFogDensity : dryFogDensity;
            RenderSettings.ambientSkyColor = skyLight * k;
            RenderSettings.ambientEquatorColor = sideLight * k;
            RenderSettings.ambientGroundColor = groundLight * k;
            sun.intensity = raining ? rainSun : drySun;
            rainVolume.weight = raining ? 1f : 0f;
            rain.gameObject.SetActive(raining);
            splash.gameObject.SetActive(raining);
            reflection.gameObject.SetActive(raining);
            if (!raining) return;
            Follow();
            reflection.RenderProbe();   // 거리 풍경을 한 번 찍어 젖은 길에 비춘다
        }

        void LateUpdate()
        {
            if (Raining) Follow();
        }

        void Follow()
        {
            Vector3 ahead = cam.forward;
            ahead.y = 0f;
            Vector3 p = cam.position + ahead.normalized * 14.5f;
            rain.transform.position = new Vector3(p.x, cam.position.y + 7f, p.z);
            splash.transform.position = new Vector3(p.x, 0.06f, p.z);
        }
    }
}
