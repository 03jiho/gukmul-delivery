using UnityEngine;
using UnityEngine.Rendering;

namespace Gukmul
{
    /// <summary>하늘과 날씨. 영업하는 동안 노을에서 밤으로 바뀌고, 비가 오는 날도 있다. 비: 빗줄기와 물방울, 젖어서 비치는 길, 흐린 하늘과 안개. 미끄러운 정도는 BikeTuning, 더 쏟아지는 정도는 SoupTuning에서 정한다.</summary>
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

        [Header("밤")]
        public Material nightSky;
        public Color nightFog = new Color(0.15f, 0.11f, 0.27f);
        public Color nightSunColor = new Color(0.52f, 0.6f, 1f);
        public float nightSun = 0.75f;
        [Tooltip("밤의 주변 빛: 하늘, 옆, 땅")]
        public Color nightSkyLight = new Color(0.34f, 0.33f, 0.6f), nightSideLight = new Color(0.36f, 0.27f, 0.45f), nightGroundLight = new Color(0.24f, 0.18f, 0.28f);
        [Tooltip("오토바이 전조등과 밝기 (노을, 밤)")]
        public Light headLight;
        public float headDusk = 10f, headNight = 34f;

        public bool Raining { get; private set; }
        /// <summary>0 노을 ~ 1 밤</summary>
        public float Night { get; private set; }

        Renderer[][] surfaces;
        Material drySky, sky;
        Color drySunColor, dryFog, skyLight, sideLight, groundLight;
        float dryFogDensity, drySun;
        Transform cam;

        void Awake()
        {
            drySky = RenderSettings.skybox;
            sky = new Material(drySky);
            RenderSettings.skybox = sky;
            drySunColor = sun.color;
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
            Light();
            rainVolume.weight = raining ? 1f : 0f;
            rain.gameObject.SetActive(raining);
            splash.gameObject.SetActive(raining);
            reflection.gameObject.SetActive(raining);
            if (!raining) return;
            Follow();
            reflection.RenderProbe();   // 거리 풍경을 한 번 찍어 젖은 길에 비춘다
        }

        /// <summary>밤이 된 정도를 정한다. 조금씩 바뀔 때마다 불러도 가볍다.</summary>
        public void SetNight(float night)
        {
            if (Mathf.Abs(night - Night) < 0.004f && night > 0f && night < 1f || night == Night) return;
            Night = night;
            Light();
        }

        void Light()
        {
            float n = Mathf.SmoothStep(0f, 1f, Night), k = Raining ? rainAmbient : 1f;
            sky.Lerp(Raining ? rainSky : drySky, nightSky, n);
            RenderSettings.fogColor = Color.Lerp(Raining ? rainFog : dryFog, nightFog, n);
            RenderSettings.fogDensity = Raining ? rainFogDensity : dryFogDensity;
            RenderSettings.ambientSkyColor = Color.Lerp(skyLight, nightSkyLight, n) * k;
            RenderSettings.ambientEquatorColor = Color.Lerp(sideLight, nightSideLight, n) * k;
            RenderSettings.ambientGroundColor = Color.Lerp(groundLight, nightGroundLight, n) * k;
            sun.intensity = Mathf.Lerp(Raining ? rainSun : drySun, nightSun, n);
            sun.color = Color.Lerp(drySunColor, nightSunColor, n);
            headLight.intensity = Mathf.Lerp(headDusk, headNight, n);
        }

        void OnDestroy() => Destroy(sky);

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
