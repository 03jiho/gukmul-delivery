using System.Collections.Generic;
using System.Linq;
using Gukmul;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static GameplayBuilder;

/// <summary>동네에 생기 넣기: 신호등, 도는 차, 보행자, 비.</summary>
public static partial class TownSceneBuilder
{
    const float Lane = 2.2f;   // 도로 중심에서 차선 가운데까지

    static void BuildLife(GameObject bike)
    {
        var root = new GameObject("Traffic");
        var traffic = root.AddComponent<Traffic>();
        traffic.bike = bike.GetComponent<BikeController>();
        traffic.signals = BuildSignals();
        traffic.cars = BuildCars(root.transform);
        traffic.people = BuildPeople(root.transform, traffic.signals, out var umbrellas);
        var gm = Object.FindAnyObjectByType<GameManager>();
        gm.traffic = traffic;
        gm.weather = BuildWeather(umbrellas);
        gm.weather.headLight = bike.GetComponentInChildren<Light>();
    }

    // ---- 신호등 ----

    static TrafficSignal[] BuildSignals()
    {
        // 모서리는 한 방향뿐이라 신호가 없다
        var at = new[] { (60, 80, 0f), (0, 80, 4f), (120, 80, 9f), (60, 0, 12f), (60, 160, 6f) };
        var lit = new[]
        {
            BikeModel.Glow("SignalRed", new Color(1f, 0.015f, 0.01f), 1.7f),
            BikeModel.Glow("SignalYellow", new Color(1f, 0.36f, 0.005f), 1.7f),
            BikeModel.Glow("SignalGreen", new Color(0.01f, 0.85f, 0.2f), 1.5f),
        };
        var unlit = Mat("SignalOff", new Color(0.1f, 0.09f, 0.11f), 0.5f);
        var line = Mat("RoadLine", new Color(0.96f, 0.92f, 0.84f));
        return at.Select(j =>
        {
            var s = new GameObject("Signal").AddComponent<TrafficSignal>();
            s.transform.SetParent(town, false);
            s.transform.localPosition = new Vector3(j.Item1, 0, j.Item2);
            s.offset = j.Item3;
            s.lit = lit;
            s.unlit = unlit;
            var ns = new List<Renderer>();
            var ew = new List<Renderer>();
            foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
            {
                Vector3 c = s.transform.position, right = Vector3.Cross(Vector3.up, dir);
                if (!OnRoad(c - dir * 20f)) continue;
                // 건너편 오른쪽에 기둥을 세우고 차선 위로 팔을 뻗는다. 막다른 쪽은 담장 뒤에
                Vector3 foot = c + dir * (OnRoad(c + dir * 20f) ? 9.4f : 5.7f) + right * 4.75f;
                (dir.x == 0 ? ns : ew).AddRange(SignalHead(foot, dir, right, unlit));
                Vector3 a = c - dir * 9.05f + right * 0.15f, b = c - dir * 9.45f + right * 4f;
                Slab("StopLine", Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z), 0.022f, line, 1f);
            }
            s.northSouth = ns.ToArray();
            s.eastWest = ew.ToArray();
            return s;
        }).ToArray();
    }

    static bool OnRoad(Vector3 p) => p.x > -5 && p.x < RoadX[2] + 5 && p.z > -5 && p.z < RoadZ[2] + 5;

    static IEnumerable<Renderer> SignalHead(Vector3 foot, Vector3 dir, Vector3 right, Material unlit)
    {
        const float height = 4.9f;
        var metal = Mat("SignalPole", new Color(0.42f, 0.4f, 0.46f), 0.4f);
        Part(PrimitiveType.Cylinder, "SignalPole", town, foot + Vector3.up * height / 2, new Vector3(0.18f, height / 2, 0.18f), metal);
        Solid("SignalCollider", new Bounds(foot + Vector3.up, new Vector3(0.2f, 2f, 0.2f)));
        var arm = Part(PrimitiveType.Cylinder, "SignalArm", town, foot - right * 1.9f + Vector3.up * (height - 0.1f), new Vector3(0.11f, 1.9f, 0.11f), metal);
        arm.localRotation = Quaternion.FromToRotation(Vector3.up, right);

        var head = new GameObject("SignalHead").transform;
        head.SetParent(town, false);
        head.SetPositionAndRotation(foot - right * 2.7f + Vector3.up * (height - 0.1f) - dir * 0.15f, Quaternion.LookRotation(-dir));
        BikeModel.Rounded("Case", head, Vector3.zero, new Vector3(2.1f, 0.78f, 0.3f), 0.12f, Mat("SignalCase", new Color(0.2f, 0.2f, 0.26f), 0.3f));
        // 왼쪽부터 빨강, 노랑, 초록 (head의 +x가 운전자의 왼쪽)
        return new[] { 0.64f, 0f, -0.64f }.Select(x =>
            Part(PrimitiveType.Sphere, "Lamp", head, new Vector3(x, 0, 0.13f), new Vector3(0.54f, 0.54f, 0.18f), unlit).GetComponent<Renderer>()).ToArray();
    }

    // ---- 차 ----

    static TrafficCar[] BuildCars(Transform root)
    {
        float x0 = RoadX[0], xm = RoadX[1], x1 = RoadX[2], z0 = RoadZ[0], zm = RoadZ[1], z1 = RoadZ[2];
        // 우측통행이라 안쪽 고리는 시계 방향(우회전만), 바깥 고리는 반대로 돈다. 서로 가로지르지 않는다
        var inner = LoopPath(5f, (x0 + Lane, z0 + Lane), (x0 + Lane, z1 - Lane), (x1 - Lane, z1 - Lane), (x1 - Lane, z0 + Lane));
        var outer = LoopPath(7f, (x0 - Lane, z0 - Lane), (x1 + Lane, z0 - Lane), (x1 + Lane, z1 + Lane), (x0 - Lane, z1 + Lane));
        var southEast = LoopPath(5f, (xm + Lane, z0 + Lane), (xm + Lane, zm - Lane), (x1 - Lane, zm - Lane), (x1 - Lane, z0 + Lane));
        var northWest = LoopPath(5f, (x0 + Lane, zm + Lane), (x0 + Lane, z1 - Lane), (xm - Lane, z1 - Lane), (xm - Lane, zm + Lane));
        var southWest = LoopPath(5f, (x0 + Lane, z0 + Lane), (x0 + Lane, zm - Lane), (xm - Lane, zm - Lane), (xm - Lane, z0 + Lane));
        var northEast = LoopPath(5f, (xm + Lane, zm + Lane), (xm + Lane, z1 - Lane), (x1 - Lane, z1 - Lane), (x1 - Lane, zm + Lane));
        // 앞에 있는 차부터 나온다. 뒤쪽은 날이 갈수록 늘어나는 차
        var start = new[]
        {
            (inner, x0 + Lane, 58f), (inner, 92f, z1 - Lane), (inner, x1 - Lane, 120f), (inner, 30f, z0 + Lane),
            (outer, x0 - Lane, 110f), (outer, x0 - Lane, 40f), (outer, 80f, z0 - Lane), (outer, x1 + Lane, 52f), (outer, 70f, z1 + Lane),
            (southEast, xm + Lane, 30f), (southEast, 95f, zm - Lane), (northWest, xm - Lane, 130f), (northWest, 25f, zm + Lane),
            (southWest, 30f, zm - Lane), (northEast, 88f, zm + Lane), (outer, 30f, z0 - Lane), (outer, 105f, z1 + Lane),
            (southWest, xm - Lane, 45f), (northEast, xm + Lane, 118f), (outer, x1 + Lane, 105f), (outer, x0 - Lane, 75f),
        };
        return start.Select((c, i) =>
        {
            var go = new GameObject("Car");
            go.transform.SetParent(root, false);
            var model = Place("Cars/" + CarModels[i % CarModels.Length], go.transform, Vector3.zero, 0, Car, Kenney("Cars", 0));
            Bounds b = BoundsOf(model);
            var box = go.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = b.size;
            go.AddComponent<Rigidbody>().isKinematic = true;
            go.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.Interpolate;
            var car = go.AddComponent<TrafficCar>();
            car.path = c.Item1;
            car.nose = b.max.z;
            car.wheels = model.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("wheel")).ToArray();
            go.transform.localPosition = new Vector3(c.Item2, 0, c.Item3);
            foreach (float x in new[] { -0.5f, 0.5f })
                Part(PrimitiveType.Sphere, "HeadLamp", go.transform, new Vector3(x, 0.62f, b.max.z - 0.02f), new Vector3(0.28f, 0.2f, 0.1f), BikeModel.Glow("CarLamp", new Color(1f, 0.85f, 0.55f), 2.4f));
            NoSmallShadows(go.transform, 1f);   // 바퀴와 전조등
            SetLayer(go.transform, IgnoreRaycastLayer);
            return car;
        }).ToArray();
    }

    /// <summary>모서리를 둥글린 고리 길.</summary>
    static Vector3[] LoopPath(float radius, params (float x, float z)[] corners)
    {
        var p = corners.Select(c => new Vector3(c.x, 0, c.z)).ToArray();
        var path = new List<Vector3>();
        for (int i = 0; i < p.Length; i++)
        {
            Vector3 c = p[i], a = c + (p[(i + p.Length - 1) % p.Length] - c).normalized * radius, b = c + (p[(i + 1) % p.Length] - c).normalized * radius;
            for (int k = 0; k <= 8; k++)
                path.Add(Vector3.Lerp(Vector3.Lerp(a, c, k / 8f), Vector3.Lerp(c, b, k / 8f), k / 8f));
        }
        return path.ToArray();
    }

    // ---- 보행자 ----

    static Pedestrian[] BuildPeople(Transform root, TrafficSignal[] signals, out List<GameObject> umbrellas)
    {
        var people = new List<Pedestrian>();
        var tops = new List<GameObject>();
        void Add(Vector3 a, Vector3 b, float at, TrafficSignal s)
        {
            var p = Person(root, people.Count, tops);
            p.a = a;
            p.b = b;
            p.signal = s;
            p.transform.position = Vector3.Lerp(a, b, at);
            people.Add(p);
        }
        // 횡단보도: 가운데 교차로는 네 곳, 나머지는 안쪽 길에 한 곳씩
        foreach (var s in signals)
        foreach (var side in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
        {
            Vector3 c = s.transform.position, across = Vector3.Cross(Vector3.up, side);
            bool center = c.x == RoadX[1] && c.z == RoadZ[1];
            // 바깥 길은 담장에 붙어 있어 건너편에 설 자리가 없다
            bool inside = side.x == 0 ? c.x == RoadX[1] : c.z == RoadZ[1];
            if (!inside || !OnRoad(c + side * 20f)) continue;
            float half = 5.3f;
            Add(c + side * 6.6f - across * half, c + side * 6.6f + across * half, 0f, s);
            if (center && side.z != 0) Add(c + side * 7.4f + across * half, c + side * 7.4f - across * half, 0f, s);
        }
        // 인도를 오가는 사람
        float w = HalfRoad + 1f;
        Add(new Vector3(w, 0, 14), new Vector3(w, 0, 66), 0.55f, null);
        Add(new Vector3(w, 0, 94), new Vector3(w, 0, 146), 0.3f, null);
        Add(new Vector3(RoadX[1] + w, 0, 14), new Vector3(RoadX[1] + w, 0, 66), 0.7f, null);
        Add(new Vector3(RoadX[1] + w, 0, 94), new Vector3(RoadX[1] + w, 0, 146), 0.75f, null);
        Add(new Vector3(RoadX[2] - w, 0, 14), new Vector3(RoadX[2] - w, 0, 66), 0.4f, null);
        Add(new Vector3(RoadX[2] - w, 0, 94), new Vector3(RoadX[2] - w, 0, 146), 0.6f, null);
        Add(new Vector3(14, 0, w), new Vector3(46, 0, w), 0.5f, null);
        Add(new Vector3(74, 0, RoadZ[2] - w), new Vector3(106, 0, RoadZ[2] - w), 0.35f, null);
        umbrellas = tops;
        return people.ToArray();
    }

    static readonly Color[] Clothes =
    {
        new(0.86f, 0.36f, 0.3f), new(0.96f, 0.72f, 0.3f), new(0.3f, 0.56f, 0.56f), new(0.5f, 0.42f, 0.66f), new(0.94f, 0.88f, 0.78f), new(0.32f, 0.42f, 0.62f),
    };

    /// <summary>머리가 큰 귀여운 사람. 배달원과 같은 도형으로 만든다.</summary>
    static Pedestrian Person(Transform root, int i, List<GameObject> umbrellas)
    {
        var go = new GameObject("Person");
        go.transform.SetParent(root, false);
        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        var p = go.AddComponent<Pedestrian>();
        var body = p.body = Figure(go.transform, i, out _, out _, out p.legL, out p.legR);
        p.speed = 1.8f + i % 3 * 0.15f;
        p.rest = 1.5f + i % 4 * 0.5f;

        var umbrella = new GameObject("Umbrella").transform;
        umbrella.SetParent(body, false);
        Part(PrimitiveType.Cylinder, "Stick", umbrella, new Vector3(0.3f, 1.4f, 0.12f), new Vector3(0.035f, 0.55f, 0.035f), Mat("Metal", new Color(0.72f, 0.72f, 0.76f), 0.6f));
        Part(PrimitiveType.Sphere, "Top", umbrella, new Vector3(0.16f, 1.93f, 0.05f), new Vector3(1.25f, 0.42f, 1.25f), Mat("Clothes" + (i + 2) % Clothes.Length, Clothes[(i + 2) % Clothes.Length]));
        umbrellas.Add(umbrella.gameObject);

        var hit = go.AddComponent<CapsuleCollider>();
        hit.isTrigger = true;   // 부딪혀도 다치지 않는다: 폴짝 놀라고 점수가 깎인다
        hit.center = new Vector3(0, 0.85f, 0);
        hit.height = 1.7f;
        hit.radius = 0.3f;
        NoSmallShadows(go.transform, 0.48f);
        SetLayer(go.transform, IgnoreRaycastLayer);
        return p;
    }

    /// <summary>머리가 큰 귀여운 사람 모형. 팔과 다리는 어깨와 엉덩이를 축으로 돌릴 수 있다.</summary>
    static Transform Figure(Transform root, int i, out Transform armL, out Transform armR, out Transform legL, out Transform legR)
    {
        var top = Mat("Clothes" + i % Clothes.Length, Clothes[i % Clothes.Length]);
        var pants = Mat("Pants", new Color(0.24f, 0.24f, 0.36f));
        var skin = Mat("Skin", new Color(1f, 0.8f, 0.64f));
        var hair = i % 4 == 3 ? Mat("HairGray", new Color(0.78f, 0.76f, 0.78f)) : Mat("Hair", new Color(0.2f, 0.13f, 0.13f));
        var body = new GameObject("Body").transform;
        body.SetParent(root, false);
        Transform Joint(string name, Vector3 at, float down, Vector3 size, Material m)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(body, false);
            joint.localPosition = at;
            Part(PrimitiveType.Capsule, "Limb", joint, new Vector3(0, -down, 0), size, m);
            return joint;
        }
        legL = Joint("Leg", new Vector3(-0.11f, 0.55f, 0), 0.26f, new Vector3(0.17f, 0.3f, 0.17f), pants);
        legR = Joint("Leg", new Vector3(0.11f, 0.55f, 0), 0.26f, new Vector3(0.17f, 0.3f, 0.17f), pants);
        BikeModel.Rounded("Torso", body, new Vector3(0, 0.84f, 0), new Vector3(0.48f, 0.66f, 0.34f), 0.15f, top);
        armL = Joint("Arm", new Vector3(-0.27f, 1.06f, 0.02f), 0.2f, new Vector3(0.14f, 0.27f, 0.14f), top);
        armR = Joint("Arm", new Vector3(0.27f, 1.06f, 0.02f), 0.2f, new Vector3(0.14f, 0.27f, 0.14f), top);
        Part(PrimitiveType.Sphere, "Face", body, new Vector3(0, 1.38f, 0.03f), Vector3.one * 0.46f, skin);
        Part(PrimitiveType.Sphere, "Hair", body, new Vector3(0, 1.45f, -0.05f), new Vector3(0.5f, 0.44f, 0.48f), hair);
        var eye = Mat("Tire", new Color(0.13f, 0.12f, 0.15f));
        foreach (float x in new[] { -0.09f, 0.09f }) Part(PrimitiveType.Sphere, "Eye", body, new Vector3(x, 1.39f, 0.245f), new Vector3(0.05f, 0.075f, 0.03f), eye);
        return body;
    }

    // ---- 비 ----

    static Weather BuildWeather(List<GameObject> umbrellas)
    {
        var w = new GameObject("Weather").AddComponent<Weather>();
        w.sun = RenderSettings.sun;
        w.onlyInRain = umbrellas.ToArray();
        w.dry = new[] { Textured("RoadTex", "road.png", 0.42f), Textured("PaveTex", "pave.png", 0.2f) };
        w.wet = new[] { Wet("WetRoad", "road.png", 0.8f), Wet("WetPave", "pave.png", 0.75f) };
        w.rainSky = LoadOrMake(Mats + "RainSky.mat", () =>
        {
            var m = new Material(AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Art/Shaders/DuskSky.shader"));
            m.SetColor("_Horizon", new Color(0.62f, 0.44f, 0.46f));
            m.SetColor("_Middle", new Color(0.4f, 0.33f, 0.45f));
            m.SetColor("_Top", new Color(0.18f, 0.18f, 0.3f));
            m.SetColor("_Sun", new Color(0.5f, 0.28f, 0.2f));
            m.SetColor("_CloudLit", new Color(0.55f, 0.45f, 0.52f));
            m.SetFloat("_CloudAmount", 0.8f);
            return m;
        });

        w.nightSky = LoadOrMake(Mats + "NightSky.mat", () =>
        {
            var m = new Material(AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Art/Shaders/DuskSky.shader"));
            m.SetColor("_Horizon", new Color(0.42f, 0.2f, 0.36f));
            m.SetColor("_Middle", new Color(0.13f, 0.1f, 0.28f));
            m.SetColor("_Top", new Color(0.03f, 0.04f, 0.14f));
            m.SetColor("_Sun", new Color(0.3f, 0.14f, 0.2f));
            m.SetColor("_CloudLit", new Color(0.24f, 0.18f, 0.36f));
            m.SetFloat("_CloudAmount", 0.45f);
            return m;
        });

        w.rainVolume = new GameObject("Rain Color").AddComponent<Volume>();
        w.rainVolume.transform.SetParent(w.transform, false);
        w.rainVolume.isGlobal = true;
        w.rainVolume.priority = 1;
        w.rainVolume.weight = 0f;
        const string path = Root + "/Settings/RainVolume.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var color = profile.Add<ColorAdjustments>();
            color.name = nameof(ColorAdjustments);
            color.colorFilter.Override(new Color(0.88f, 0.92f, 1f));
            color.saturation.Override(0f);
            AssetDatabase.AddObjectToAsset(color, profile);
            EditorUtility.SetDirty(profile);
        }
        w.rainVolume.sharedProfile = profile;

        // 빗줄기: 카메라 앞 위쪽에서 떨어진다
        w.rain = NewParticles("Rain", w.transform, Additive("Rain", null, new Color(0.62f, 0.66f, 0.85f, 0.3f)));
        var main = w.rain.main;
        main.startLifetime = 0.75f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.04f);
        main.maxParticles = 1200;
        var emission = w.rain.emission;
        emission.rateOverTime = 1300f;
        var shape = w.rain.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(26f, 2f, 26f);
        var fall = w.rain.velocityOverLifetime;
        fall.enabled = true;
        fall.space = ParticleSystemSimulationSpace.World;
        fall.x = -1.5f;
        fall.y = -17f;
        fall.z = 0f;
        var streak = w.rain.GetComponent<ParticleSystemRenderer>();
        streak.renderMode = ParticleSystemRenderMode.Stretch;
        streak.lengthScale = 1f;
        streak.velocityScale = 0.05f;

        // 바닥에 번지는 동그라미
        w.splash = NewParticles("Splash", w.transform, Additive("RainRing", "ring.png", new Color(0.7f, 0.72f, 0.9f, 0.4f)));
        main = w.splash.main;
        main.startLifetime = 0.35f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
        main.maxParticles = 200;
        emission = w.splash.emission;
        emission.rateOverTime = 420f;
        shape = w.splash.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(20f, 0f, 20f);
        var grow = w.splash.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.2f, 1, 1));
        var fade = w.splash.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
        fade.color = g;
        w.splash.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;

        w.reflection = new GameObject("Street Reflection").AddComponent<ReflectionProbe>();
        w.reflection.transform.SetParent(w.transform, false);
        w.reflection.transform.position = new Vector3(RoadX[1], 3f, RoadZ[1]);
        w.reflection.mode = ReflectionProbeMode.Realtime;
        w.reflection.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        w.reflection.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        w.reflection.resolution = 128;
        w.reflection.intensity = 1.6f;   // 비치는 느낌을 과장한다
        w.reflection.size = new Vector3(400, 100, 500);
        w.reflection.farClipPlane = 250f;
        return w;
    }

    /// <summary>젖은 재질: 어둡고, 물웅덩이 무늬대로 비친다.</summary>
    static Material Wet(string name, string texture, float dark)
    {
        var m = Textured(name, texture, 1f);
        m.SetColor("_BaseColor", new Color(dark, dark, dark * 1.08f));
        // Specular 방식: 물웅덩이의 반사 세기를 그림으로 직접 정한다
        m.SetFloat("_WorkflowMode", 0f);
        m.EnableKeyword("_SPECULAR_SETUP");
        m.SetTexture("_SpecGlossMap", Load<Texture2D>(Tex + "wet.png"));
        m.EnableKeyword("_METALLICSPECGLOSSMAP");
        return m;
    }
}
