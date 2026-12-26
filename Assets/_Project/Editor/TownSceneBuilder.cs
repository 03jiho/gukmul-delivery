using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static PrototypeSceneBuilder;

/// <summary>
/// 해 질 녘 동네 씬. 시험용 씬과 같은 코스(충돌체) 위에 거리 모습만 입힌다.
/// 메뉴: 국물배달 > 동네 씬(Town) 다시 만들기. 배치 모드: -executeMethod TownSceneBuilder.BuildAll
/// </summary>
public static class TownSceneBuilder
{
    const string TownPath = Root + "/Scenes/Town.unity";
    const string Models = Root + "/Art/Kenney/", Tex = Root + "/Art/Textures/", Mats = Root + "/Art/Materials/";
    const float House = 7f, Shop = 6.5f, Street = 8f, Car = 1.45f;   // Kenney 모델마다 다른 축척을 맞추는 배율

    static Transform town;
    static System.Random rng;

    [MenuItem("국물배달/동네 씬(Town) 다시 만들기")]
    static void BuildFromMenu()
    {
        if (EditorUtility.DisplayDialog("동네 씬 다시 만들기",
                TownPath + "를 새로 만들어 덮어씁니다. 씬에서 손으로 바꾼 것은 사라지고, 튜닝·후처리 에셋 값은 그대로 둡니다.", "만들기", "취소"))
            Build();
    }

    /// <summary>배치 모드용: 같은 코드를 쓰는 두 씬을 함께 만든다.</summary>
    public static void BuildAll()
    {
        PrototypeSceneBuilder.Build();
        Build();
    }

    public static void Build()
    {
        signIndex = 0;
        rng = new System.Random(7);   // 다시 만들어도 같은 거리
        ConfigureImports();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildDusk();

        var course = BuildCourse();
        DressCourse(course);
        town = new GameObject("Town").transform;
        BuildGround();
        BuildRows();
        BuildStreetFurniture();
        BuildSkyline();
        foreach (var t in town.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;

        var (goal, _, cam) = BuildGameplay();
        DressGoal(goal);
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        EditorSceneManager.SaveScene(scene, TownPath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(TownPath, true), new EditorBuildSettingsScene(Root + "/Scenes/Prototype.unity", true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[TownSceneBuilder] 저장: " + TownPath);
    }

    // ---- 빛과 하늘 ----

    static void BuildDusk()
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.62f, 0.34f);
        sun.intensity = 3f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.8f;
        // 북쪽(첫 직선의 정면)에서 살짝 왼쪽으로 지는 해: 달리는 쪽이 역광이 된다
        sun.transform.rotation = Quaternion.LookRotation(-(Quaternion.Euler(-15f, -16f, 0f) * Vector3.forward));
        RenderSettings.sun = sun;

        var sky = LoadOrMake(Mats + "DuskSky.mat", () => new Material(AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Art/Shaders/DuskSky.shader")));
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.74f, 0.66f, 0.86f);
        RenderSettings.ambientEquatorColor = new Color(0.86f, 0.66f, 0.64f);
        RenderSettings.ambientGroundColor = new Color(0.52f, 0.40f, 0.42f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0085f;
        RenderSettings.fogColor = new Color(0.88f, 0.50f, 0.42f);

        var volume = new GameObject("Post Processing").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = DuskProfile();
    }

    /// <summary>후처리 값. 에셋이 이미 있으면 Inspector에서 바꾼 값을 지킨다.</summary>
    static VolumeProfile DuskProfile()
    {
        const string path = Root + "/Settings/DuskVolume.asset";
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (p != null) return p;
        p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, path);
        T Add<T>() where T : VolumeComponent
        {
            var c = p.Add<T>();
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }
        var bloom = Add<Bloom>();
        bloom.threshold.Override(1f);
        bloom.intensity.Override(0.7f);
        bloom.scatter.Override(0.65f);
        Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
        var color = Add<ColorAdjustments>();
        color.postExposure.Override(0.3f);
        color.contrast.Override(10f);
        color.saturation.Override(12f);
        var split = Add<SplitToning>();
        split.shadows.Override(new Color(0.46f, 0.43f, 0.58f));
        split.highlights.Override(new Color(0.56f, 0.5f, 0.42f));
        var vignette = Add<Vignette>();
        vignette.color.Override(new Color(0.16f, 0.06f, 0.16f));
        vignette.intensity.Override(0.22f);
        vignette.smoothness.Override(0.5f);
        EditorUtility.SetDirty(p);
        return p;
    }

    // ---- 바닥과 코스 ----

    static void DressCourse(Transform course)
    {
        var plaster = Mat("Plaster", new Color(0.93f, 0.80f, 0.70f));
        var cap = Mat("WallCap", new Color(0.62f, 0.40f, 0.36f));
        var stripes = Textured("BumpStripes", "bump.png", 0.3f);
        GameObject.Find("Ground").GetComponent<Renderer>().enabled = false;
        foreach (Transform t in course)
        {
            if (t.name.StartsWith("Bump"))
            {
                foreach (var r in t.GetComponentsInChildren<Renderer>()) r.sharedMaterial = stripes;
            }
            else if (t.name.StartsWith("Curb"))
            {
                // 연석은 낮은 담장으로
                t.GetComponent<Renderer>().sharedMaterial = plaster;
                var c = Part(PrimitiveType.Cube, "Cap", t, new Vector3(0, 0.54f, 0), Vector3.one, cap);
                Vector3 s = t.localScale;
                c.localScale = new Vector3((s.x + 0.16f) / s.x, 0.14f, (s.z + 0.16f) / s.z);
            }
            else if (t.name.StartsWith("Crate"))
            {
                // 상자 충돌체는 그대로 두고 택배 상자 모델로 바꾼다
                Object.DestroyImmediate(t.GetComponent<MeshRenderer>());
                var box = Model("Cars/box", t, Kenney("Cars", 0));
                box.localScale = Vector3.one * (1f / 0.71f);
                box.localPosition = new Vector3(0, -0.5f, 0);
            }
            else t.GetComponent<Renderer>().enabled = false;
        }
        foreach (var p in new[] { new Vector3(59.3f, 0, 45.4f), new Vector3(60.7f, 0, 32.6f), new Vector3(59.3f, 0, 20.6f) })
            Place("Cars/cone", course, p, 20f, 1f, Kenney("Cars", 0));
    }

    static void BuildGround()
    {
        var road = Textured("RoadTex", "road.png", 0.42f);
        var pave = Textured("PaveTex", "pave.png", 0.2f);
        var grass = Textured("GrassTex", "grass.png", 0.05f);
        var line = Mat("RoadLine", new Color(0.96f, 0.92f, 0.84f));
        var yellow = Mat("RoadYellow", new Color(1f, 0.74f, 0.2f));
        var edge = Mat("CurbStone", new Color(0.78f, 0.72f, 0.72f));

        Slab("Grass", -160, -160, 220, 240, -0.03f, grass, 9f);
        Slab("Pave", -14, -12, 74, 92, 0f, pave, 4f);
        Slab("Road", -4.4f, -4.2f, 4.4f, 84.4f, 0.012f, road, 7f);
        Slab("Road", 55.6f, -4.2f, 64.4f, 84.4f, 0.012f, road, 7f);
        Slab("Road", 4.4f, 75.6f, 55.6f, 84.4f, 0.012f, road, 7f);
        // 인도와 도로 사이 경계석: 바퀴가 걸리지 않게 납작하게
        Slab("Edge", 4.4f, -4.2f, 4.7f, 75.6f, 0.03f, edge, 1f);
        Slab("Edge", 55.3f, -4.2f, 55.6f, 75.6f, 0.03f, edge, 1f);
        Slab("Edge", 4.4f, 75.3f, 55.6f, 75.6f, 0.03f, edge, 1f);

        // 가운데 점선과 가장자리 선
        for (float z = 0; z < 72; z += 5)
        {
            if (z < 58) Slab("Dash", -0.08f, z, 0.08f, z + 2.6f, 0.02f, yellow, 1f);
            if (z < 58) Slab("Dash", 59.92f, z + 12, 60.08f, z + 14.6f, 0.02f, yellow, 1f);
        }
        for (float x = 9; x < 50; x += 5) Slab("Dash", x, 79.92f, x + 2.6f, 80.08f, 0.02f, yellow, 1f);
        Slab("Line", -4.1f, -4.2f, -3.98f, 84f, 0.02f, line, 1f);
        Slab("Line", 63.98f, -4.2f, 64.1f, 84f, 0.02f, line, 1f);
        Slab("Line", -4.1f, 83.98f, 64.1f, 84.1f, 0.02f, line, 1f);
        // 횡단보도 (커브 앞뒤)
        foreach (float z in new[] { 67f, 12.5f })
        foreach (float x0 in new[] { -3.6f, 56.4f })
        {
            if (z < 20 && x0 > 0) continue;
            for (int i = 0; i < 8; i++) Slab("Crosswalk", x0 + i * 0.95f, z, x0 + i * 0.95f + 0.5f, z + 3f, 0.021f, line, 1f);
        }
    }

    /// <summary>위를 보는 사각형. 무늬 크기를 월드 단위(tile m)로 맞춘다.</summary>
    static void Slab(string name, float x0, float z0, float x1, float z1, float y, Material m, float tile)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(town, false);
        go.transform.localPosition = new Vector3(x0, y, z0);
        float w = x1 - x0, d = z1 - z0;
        var mesh = new Mesh
        {
            name = "Slab",
            vertices = new[] { Vector3.zero, new Vector3(0, 0, d), new Vector3(w, 0, d), new Vector3(w, 0, 0) },
            uv = new[] { new Vector2(x0, z0) / tile, new Vector2(x0, z1) / tile, new Vector2(x1, z1) / tile, new Vector2(x1, z0) / tile },
            normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
            triangles = new[] { 0, 1, 2, 0, 2, 3 },
        };
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    // ---- 건물 ----

    static readonly string[] Houses = "abcdefgijklmnorstu".Select(c => "Suburban/building-type-" + c).ToArray();
    static readonly string[] Shops = "abcdefgh".Select(c => "Commercial/building-" + c).ToArray();

    static void BuildRows()
    {
        // 가운데 블록: 가게 거리. 앞면을 충돌 상자(x 10~50, z -4.5~68)에 맞춘다
        Row(Shops, Shop, new Vector3(10.1f, 0, -4), Vector3.forward, 71, Vector3.left, true);
        Row(Shops, Shop, new Vector3(18f, 0, 67.9f), Vector3.right, 25, Vector3.forward, true);
        Row(Houses, House, new Vector3(49.9f, 0, -4), Vector3.forward, 71, Vector3.right, false);
        // 담장 너머 집들
        Row(Houses, House, new Vector3(-7.6f, 0, -10), Vector3.forward, 98, Vector3.right, false);
        Row(Houses, House, new Vector3(-6, 0, 87.6f), Vector3.right, 74, Vector3.back, false);
        Row(Houses, House, new Vector3(67.6f, 0, -10), Vector3.forward, 98, Vector3.left, false);
        Row(Shops, Shop, new Vector3(-6, 0, -9f), Vector3.right, 74, Vector3.forward, false);
        // 집 사이가 비어 보이지 않게 뒷줄
        Row(Houses, House, new Vector3(-20f, 0, -14), Vector3.forward, 112, Vector3.right, false);
        Row(Houses, House, new Vector3(-16, 0, 100f), Vector3.right, 94, Vector3.back, false);
        Row(Houses, House, new Vector3(80f, 0, -14), Vector3.forward, 112, Vector3.left, false);
        // 건물 틈으로 보이는 안쪽
        Part(PrimitiveType.Cube, "Backyard", town, new Vector3(30, 1.4f, 31), new Vector3(28, 2.8f, 60), Mat("WallCap", new Color(0.62f, 0.40f, 0.36f)));
    }

    /// <summary>start에서 along 방향으로 건물을 이어 세운다. 앞면은 front를 보고 start의 선에 맞춘다.</summary>
    static void Row(string[] models, float scale, Vector3 start, Vector3 along, float length, Vector3 front, bool shops)
    {
        var row = new GameObject("Row").transform;
        row.SetParent(town, false);
        float at = 0;
        string last = null;
        for (int guard = 0; guard < 40; guard++)
        {
            string model;
            do model = models[rng.Next(models.Length)]; while (model == last);
            last = model;
            bool lit = shops || rng.NextDouble() < 0.6;
            var b = Place(model, row, Vector3.zero, Quaternion.LookRotation(front).eulerAngles.y, scale, Kenney(model.Split('/')[0], rng.Next(4), lit));
            Bounds box = BoundsOf(b);
            float width = Mathf.Abs(Vector3.Dot(box.size, along));
            if (at + width > length) { Object.DestroyImmediate(b.gameObject); break; }
            Vector3 center = start + along * (at + width / 2f) - front * Mathf.Abs(Vector3.Dot(box.extents, front));
            b.position += new Vector3(center.x - box.center.x, 0, center.z - box.center.z);
            if (shops) ShopFront(row, start + along * (at + width / 2f), front, width);
            at += width + 0.5f + (float)rng.NextDouble() * 0.9f;
        }
    }

    static readonly string[] Signs = { "coffee", "gukbap", "chicken", "super", "bunsik", "yakguk", "mandu", "setak" };
    static int signIndex;

    /// <summary>가게 간판: 정면 간판과, 달리면서 보이는 돌출 간판.</summary>
    static void ShopFront(Transform row, Vector3 at, Vector3 front, float width)
    {
        string name = Signs[signIndex++ % Signs.Length];
        var m = Textured("Sign_" + name, "sign_" + name + ".png", 0.3f);
        BikeModel.Emit(m, m.GetTexture("_BaseMap"), Color.white * 0.5f);
        var frame = Mat("SignFrame", new Color(0.28f, 0.2f, 0.24f));
        Vector3 side = Vector3.Cross(Vector3.up, front);

        SignBoard(row, at + Vector3.up * 3.05f + front * 0.12f, front, new Vector2(2.6f, 1.3f), m, frame, false);
        SignBoard(row, at + side * (width * 0.42f) + Vector3.up * 4.6f + front * 0.85f, side, new Vector2(1.5f, 0.75f), m, frame, true);
        Decal("ShopGlow", at + front * 1.6f, new Vector2(width * 1.1f, 5f), new Color(1f, 0.62f, 0.28f, 0.34f));
    }

    static void SignBoard(Transform parent, Vector3 pos, Vector3 facing, Vector2 size, Material m, Material frame, bool twoSided)
    {
        var t = new GameObject("Sign").transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(pos, Quaternion.LookRotation(facing));
        BikeModel.Rounded("Frame", t, Vector3.zero, new Vector3(size.x + 0.14f, size.y + 0.14f, 0.14f), 0.05f, frame);
        for (int i = 0; i < (twoSided ? 2 : 1); i++)
        {
            // Quad는 -Z 쪽에서 보인다
            var q = Part(PrimitiveType.Quad, "Face", t, new Vector3(0, 0, i == 0 ? 0.075f : -0.075f), new Vector3(size.x, size.y, 1), m);
            q.localRotation = Quaternion.Euler(0, i == 0 ? 180 : 0, 0);
        }
    }

    // ---- 거리 소품 ----

    static void BuildStreetFurniture()
    {
        var poles = new List<Vector3>();
        // 가로등: 담장 바깥에 서서 도로 쪽으로 팔을 뻗는다
        for (float z = 6; z < 84; z += 19) { Lamp(new Vector3(-5.7f, 0, z), Vector3.right); Lamp(new Vector3(65.7f, 0, z + 6), Vector3.left); }
        for (float x = 10; x < 62; x += 17) Lamp(new Vector3(x, 0, 85.7f), Vector3.back);

        // 전봇대와 전선
        for (float z = -2; z < 70; z += 17.5f) poles.Add(Pole(new Vector3(9.5f, 0, z), true));
        for (int i = 0; i < poles.Count; i++)
        {
            if (i > 0) foreach (float dy in new[] { 0f, -0.5f, -0.9f }) Wire(poles[i - 1] + Vector3.up * dy, poles[i] + Vector3.up * dy, 0.7f);
            Wire(poles[i] + Vector3.down * 0.3f, new Vector3(-9f, 6.2f, poles[i].z + 5f), 0.9f);
        }
        var east = new List<Vector3>();
        for (float z = 2; z < 70; z += 17.5f) east.Add(Pole(new Vector3(50.6f, 0, z), true));
        for (int i = 1; i < east.Count; i++) foreach (float dy in new[] { 0f, -0.5f }) Wire(east[i - 1] + Vector3.up * dy, east[i] + Vector3.up * dy, 0.7f);

        // 주차된 차 (충돌함). 커브 구간(z 55~76)은 비워 둔다
        string[] cars = { "sedan", "van", "hatchback-sports", "suv", "truck", "taxi", "delivery" };
        int k = 0;
        foreach (var p in new[] { new Vector3(7.6f, 0, 7), new Vector3(7.6f, 0, 22), new Vector3(7.6f, 0, 36), new Vector3(7.6f, 0, 50),
                     new Vector3(52.6f, 0, 14), new Vector3(52.6f, 0, 30), new Vector3(52.6f, 0, 41) })
        {
            var car = Place("Cars/" + cars[k++], town, p, p.x < 30 ? 0 : 180, Car, Kenney("Cars", 0));
            Bounds b = BoundsOf(car);
            var c = new GameObject("CarCollider").AddComponent<BoxCollider>();
            c.transform.SetParent(town, false);
            c.transform.position = b.center;
            c.size = b.size;
        }

        // 나무와 화단: 담장 바깥과 건물 앞
        for (float z = -2; z < 84; z += 6.5f)
        {
            if (rng.NextDouble() < 0.75) Tree(new Vector3(-6.7f, 0, z + (float)rng.NextDouble() * 2));
            if (rng.NextDouble() < 0.75) Tree(new Vector3(66.7f, 0, z + (float)rng.NextDouble() * 2));
        }
        for (float x = 2; x < 64; x += 6) if (rng.NextDouble() < 0.7) Tree(new Vector3(x, 0, 86.8f));
        foreach (float z in new[] { 13f, 28.5f, 43f, 57.5f })
        {
            Place("Suburban/planter", town, new Vector3(9.4f, 0, z), 90, 3.4f, Kenney("Suburban", rng.Next(4)));
            Place("Suburban/planter", town, new Vector3(50.7f, 0, z - 5), 90, 3.4f, Kenney("Suburban", rng.Next(4)));
        }
        Place("Roads/road-sign-warning", town, new Vector3(-5.6f, 0, 17), 90, Street * 0.75f, Kenney("Roads", 0));
        Place("Roads/dumpster", town, new Vector3(9.2f, 0, 61), 90, 5f, Kenney("Roads", 0));
        foreach (float z in new[] { 3.2f, 31f })
            Place("Commercial/detail-parasol-a", town, new Vector3(8.6f, 0, z), 0, 5.5f, Kenney("Commercial", 0));
    }

    static void Tree(Vector3 pos) =>
        Place(rng.Next(3) == 0 ? "Suburban/tree-small" : "Suburban/tree-large", town, pos, rng.Next(360), 5.5f + (float)rng.NextDouble() * 2f, Kenney("Suburban", rng.Next(4)));

    static void Lamp(Vector3 pos, Vector3 toRoad)
    {
        var lamp = Place("Roads/light-curved", town, pos, 0, Street, Kenney("Roads", 0, true));
        // 모델의 팔이 뻗은 방향을 재서 도로 쪽으로 돌린다
        Vector3 arm = BoundsOf(lamp).center - pos;
        arm.y = 0;
        lamp.rotation = Quaternion.FromToRotation(arm.normalized, toRoad) * lamp.rotation;
        Bounds b = BoundsOf(lamp);
        Vector3 head = new Vector3(pos.x, b.max.y - 0.35f, pos.z) + toRoad * 1.35f;
        Halo(head, 3f, new Color(1.5f, 0.62f, 0.2f, 0.85f));
        Decal("LampPool", pos + toRoad * 2.6f, new Vector2(9f, 9f), new Color(1f, 0.6f, 0.28f, 0.5f));
    }

    static Vector3 Pole(Vector3 pos, bool alongZ)
    {
        var p = Place("Roads/electricity-pole-single", town, pos, alongZ ? 90 : 0, 13f, Kenney("Roads", 0));
        return new Vector3(pos.x, BoundsOf(p).max.y - 0.15f, pos.z);
    }

    static void Wire(Vector3 a, Vector3 b, float sag)
    {
        var line = new GameObject("Wire").AddComponent<LineRenderer>();
        line.transform.SetParent(town, false);
        line.sharedMaterial = Mat("Wire", new Color(0.12f, 0.09f, 0.14f));
        line.widthMultiplier = 0.045f;
        line.shadowCastingMode = ShadowCastingMode.Off;
        const int n = 12;
        line.positionCount = n;
        for (int i = 0; i < n; i++)
        {
            float t = i / (n - 1f);
            line.SetPosition(i, Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t)));
        }
    }

    /// <summary>안개에 잠기는 먼 건물들.</summary>
    static void BuildSkyline()
    {
        // 동네를 둘러싼 낮은 산
        var hill = Mat("Hill", new Color(0.46f, 0.40f, 0.40f), 0f);
        for (int i = 0; i < 16; i++)
        {
            var dir = Quaternion.Euler(0, i * 22.5f + (float)rng.NextDouble() * 10f, 0) * Vector3.forward;
            float w = 70f + (float)rng.NextDouble() * 40f;
            Part(PrimitiveType.Sphere, "Hill", town, new Vector3(30, -2f, 40) + dir * (150 + rng.Next(25)), new Vector3(w, 24f + (float)rng.NextDouble() * 22f, w), hill)
                .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        string[] far = { "Commercial/building-skyscraper-a", "Commercial/building-skyscraper-b", "Commercial/building-skyscraper-e", "Commercial/building-m", "Commercial/building-l" };
        for (int i = 0; i < 34; i++)
        {
            float a = i / 34f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.12f;
            var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
            // 해가 지는 쪽은 낮게 비워 노을이 보이게 한다
            float toSun = Vector3.Dot(dir, Quaternion.Euler(0, -16, 0) * Vector3.forward);
            float scale = toSun > 0.85f ? 3.5f : 5f + (float)rng.NextDouble() * 3f;
            Place(far[rng.Next(far.Length)], town, new Vector3(30, 0, 40) + dir * (112 + rng.Next(40)), rng.Next(4) * 90, scale, Kenney("Commercial", rng.Next(4), rng.Next(3) > 0));
        }
    }

    static void DressGoal(Transform goal)
    {
        var glow = BikeModel.Glow("GoalMarker", new Color(0.3f, 0.95f, 0.5f), 0.55f);
        goal.Find("Zone").gameObject.SetActive(false);
        foreach (string n in new[] { "Pole", "Sign" }) goal.Find(n).gameObject.SetActive(false);
        var ring = Part(PrimitiveType.Quad, "Ring", goal, new Vector3(0, 0.05f, 0), new Vector3(6.4f, 6.4f, 1), Additive("Ring", "ring.png", new Color(0.4f, 1f, 0.6f)));
        ring.localRotation = Quaternion.Euler(90, 0, 0);
        // 지도 핀 모양
        Part(PrimitiveType.Sphere, "Pin", goal, new Vector3(0, 4.4f, 0), Vector3.one * 1.15f, glow);
        var tip = Part(PrimitiveType.Cube, "PinTip", goal, new Vector3(0, 3.8f, 0), Vector3.one * 0.6f, glow);
        tip.localRotation = Quaternion.FromToRotation(new Vector3(1, 1, 1).normalized, Vector3.up);
        Part(PrimitiveType.Sphere, "PinDot", goal, new Vector3(0, 4.4f, 0.32f), Vector3.one * 0.62f, Mat("PinDot", Color.white));
    }

    // ---- 빛 흉내: 실제 조명 대신 더해지는 그림을 써서 웹에서도 가볍다 ----

    static void Decal(string name, Vector3 pos, Vector2 size, Color color)
    {
        var q = Part(PrimitiveType.Quad, name, town, new Vector3(pos.x, 0.045f, pos.z), new Vector3(size.x, size.y, 1), Additive(name, null, color));
        q.localRotation = Quaternion.Euler(90, 0, 0);
        q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    static void Halo(Vector3 pos, float size, Color color)
    {
        // 어느 쪽에서 봐도 보이게 세 방향으로 겹친 판 대신, 항상 카메라를 보는 입자 하나를 쓴다
        var ps = NewParticles("Halo", town, Additive("Halo", null, color));
        ps.transform.position = pos;
        var main = ps.main;
        main.startLifetime = 100000f;
        main.startSpeed = 0f;
        main.startSize = size;
        main.maxParticles = 1;
        main.prewarm = false;
        var e = ps.emission;
        e.rateOverTime = 0f;
        e.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
    }

    static Material Additive(string name, string texture, Color color)
    {
        var m = LoadOrMake(Mats + "Add_" + name + ".mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texture == null ? Mats + "SoftCircle.png" : Tex + texture));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---- 에셋 ----

    static void ConfigureImports()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Models.TrimEnd('/') }))
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            if (imp.materialImportMode == ModelImporterMaterialImportMode.None) continue;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;   // 재질은 아래 Kenney()가 입힌다
            imp.importAnimation = false;
            imp.importCameras = imp.importLights = false;
            imp.SaveAndReimport();
        }
    }

    /// <summary>Kenney 팩별 공용 재질. variant는 색 조합, lit은 창문·전등이 켜진 상태.</summary>
    static Material Kenney(string kit, int variant, bool lit = false)
    {
        bool building = kit == "Suburban" || kit == "Commercial";
        string texture = building ? $"{kit.ToLower()}_{variant}.png" : kit.ToLower() + ".png";
        var m = Textured(building ? $"{kit}_{variant}{(lit ? "_Lit" : "")}" : kit + (lit ? "_Lit" : ""), texture, 0.12f);
        if (!lit && kit != "Cars") return m;
        BikeModel.Emit(m, Load<Texture2D>(Tex + (building ? "glow_windows.png" : kit == "Cars" ? "glow_cars.png" : "glow_lamp.png")),
            // 발광색은 선형 값이라 보이는 색보다 붉게 적는다
            building ? new Color(1f, 0.34f, 0.06f) * 2f : kit == "Cars" ? Color.white * 0.8f : new Color(1f, 0.55f, 0.2f) * 4f);
        return m;
    }

    static Material Textured(string name, string texture, float smoothness)
    {
        var m = Mat(name, Color.white, smoothness);
        m.SetTexture("_BaseMap", Load<Texture2D>(Tex + texture));
        return m;
    }

    static T Load<T>(string path) where T : Object
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null) throw new FileNotFoundException("에셋이 없습니다: " + path);
        return a;
    }

    static Material LoadOrMake(string path, System.Func<Material> make)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = make();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Transform Model(string model, Transform parent, Material m)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Models + model + ".fbx"), parent);
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = Enumerable.Repeat(m, r.sharedMaterials.Length).ToArray();
        return go.transform;
    }

    static Transform Place(string model, Transform parent, Vector3 pos, float yaw, float scale, Material m)
    {
        var t = Model(model, parent, m);
        t.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        t.localScale = Vector3.one * scale;
        return t;
    }

    static Bounds BoundsOf(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
