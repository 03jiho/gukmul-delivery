using System.Collections.Generic;
using System.IO;
using System.Linq;
using Gukmul;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static GameplayBuilder;

/// <summary>
/// 해 질 녘 동네 씬. 남북 도로 3줄(x 0, 60, 120)과 동서 도로 3줄(z 0, 80, 160)이 블록 4개를 나눈다.
/// 메뉴: 국물배달 > 동네 씬(Town) 다시 만들기. 배치 모드: -executeMethod TownSceneBuilder.Build
/// </summary>
public static partial class TownSceneBuilder
{
    const string TownPath = Root + "/Scenes/Town.unity";
    const string Models = Root + "/Art/Kenney/", Tex = Root + "/Art/Textures/", Mats = Root + "/Art/Materials/";
    const float House = 7f, Shop = 6.5f, Street = 8f, Car = 1.45f;   // Kenney 모델마다 다른 축척을 맞추는 배율

    static Transform town, loose;   // 움직이지 않는 것, 치면 날아가는 것
    static System.Random rng;

    [MenuItem("국물배달/동네 씬(Town) 다시 만들기")]
    static void BuildFromMenu()
    {
        if (EditorUtility.DisplayDialog("동네 씬 다시 만들기",
                TownPath + "를 새로 만들어 덮어씁니다. 씬에서 손으로 바꾼 것은 사라지고, 튜닝·후처리 에셋 값은 그대로 둡니다.", "만들기", "취소"))
            Build();
    }

    public static void Build()
    {
        signIndex = carIndex = 0;
        rng = new System.Random(7);   // 다시 만들어도 같은 거리
        ConfigureImports();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildDusk();

        town = new GameObject("Town").transform;
        loose = new GameObject("Loose").transform;
        var (start, foods, customers) = MakeSites();
        BuildGround();
        BuildObstacles();
        BuildRows();
        BuildStreetFurniture();
        BuildSkyline();
        foreach (var t in town.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;

        var (bike, cam) = BuildGameplay(start, foods, customers, BuildBeacons);
        BuildLife(bike);
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        EditorSceneManager.SaveScene(scene, TownPath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(TownPath, true) };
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

    // ---- 가게와 손님 ----

    static readonly List<(Vector3 at, string sign)> orderShops = new();
    static readonly List<Vector3> keepClear = new();   // 주차된 차나 장애물을 두지 않을 자리

    static (Transform start, Food[] foods, Customer[] customers) MakeSites()
    {
        orderShops.Clear();
        keepClear.Clear();
        var root = new GameObject("Sites").transform;
        // yaw: 사장님이나 손님이 서는 쪽 (인도 쪽)
        Transform Site(string name, float x, float z, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, yaw, 0));
            keepClear.Add(t.position);
            return t;
        }
        // 그 가게에 맞는 간판이 걸리게 한다
        Food Shop(string name, string sign, float x, float z, float yaw, int price, float sensitivity, Color color, float fuel = 1f, string note = "")
        {
            var t = Site("Shop - " + name, x, z, yaw);
            orderShops.Add((t.position + t.forward * 7.4f, sign));
            return new Food { name = name, shop = t, price = price, sensitivity = sensitivity, color = color, fuel = fuel, note = note };
        }
        Customer Guest(string name, float x, float z, float yaw) => new Customer { name = name, spot = Site("Customer - " + name, x, z, yaw) };

        var start = Site("Start", 2.2f, 16, 0);
        var foods = new[]
        {
            Shop("만둣국", "mandu", 2.6f, 34, 90, 2500, 0.75f, new Color(0.96f, 0.84f, 0.58f), 1f, "걸쭉해요"),
            Shop("국밥", "gukbap", 62.6f, 108, 90, 3500, 1f, new Color(0.93f, 0.42f, 0.12f)),
            Shop("어묵탕", "bunsik", 99, -2.6f, 180, 5500, 1.45f, new Color(0.86f, 0.62f, 0.26f), 1f, "잘 쏟아져요!"),
            Shop("짬뽕", "bunsik", 2.6f, 132, 90, 4500, 1.2f, new Color(0.88f, 0.2f, 0.08f), 2f, "부스터 2배!"),
            Shop("닭한마리", "chicken", 90, 157.4f, 180, 4000, 0.9f, new Color(0.98f, 0.88f, 0.62f), 1f, "든든해요"),
            Shop("떡국", "super", 30, 82.6f, 0, 3500, 0.9f, new Color(0.97f, 0.94f, 0.84f)),
            Shop("순두부찌개", "gukbap", 26, -2.6f, 180, 5000, 1.3f, new Color(0.95f, 0.32f, 0.14f), 1.5f, "부스터 1.5배"),
        };
        var customers = new[]
        {
            Guest("민지네 집", 57.4f, 102, 270), Guest("공원 건너편 집", 122.6f, 52, 90), Guest("골목 끝 할머니 댁", -2.6f, 144, 270),
            Guest("야근하는 사무실", 57.4f, 18, 270), Guest("파란 지붕 집", -2.6f, 64, 270), Guest("쌍둥이네", 122.6f, 104, 90),
            Guest("만화가 작업실", 57.4f, 62, 270), Guest("새벽반 헬스장", 122.6f, 142, 90), Guest("낚시 아저씨", -2.6f, 100, 270),
            Guest("재수생 고시원", 24, 162.6f, 0), Guest("택시 기사님", 40, 77.4f, 180), Guest("빵집 사장님", 104, 162.6f, 0),
            Guest("공원 산책 커플", 82, 40, 0), Guest("신혼부부", 117.4f, 98, 270), Guest("기타 치는 청년", 57.4f, 142, 270),
        };
        return (start, foods, customers);
    }

    // ---- 바닥과 길 ----

    static readonly float[] RoadX = { 0f, 60f, 120f }, RoadZ = { 0f, 80f, 160f };
    const float HalfRoad = 4.4f, Building = 10f;   // 도로 중심에서 도로 끝, 건물 앞면까지

    /// <summary>블록 4개의 건물 영역 (도로와 인도 안쪽)</summary>
    static IEnumerable<(int ix, int iz, UnityEngine.Rect area)> Blocks()
    {
        for (int ix = 0; ix < 2; ix++)
        for (int iz = 0; iz < 2; iz++)
            yield return (ix, iz, UnityEngine.Rect.MinMaxRect(RoadX[ix] + Building, RoadZ[iz] + Building, RoadX[ix + 1] - Building, RoadZ[iz + 1] - Building));
    }

    /// <summary>골목이나 공원 길이 큰길과 만나는 곳</summary>
    static bool AtAlley(float z, float distance) => Mathf.Abs(z - 40f) < distance || Mathf.Abs(z - 120f) < distance;

    static bool Clear(Vector3 p, float distance) => keepClear.All(k => Vector3.Distance(k, p) > distance);

    static void BuildGround()
    {
        var road = Textured("RoadTex", "road.png", 0.42f);
        var pave = Textured("PaveTex", "pave.png", 0.2f);
        var grass = Textured("GrassTex", "grass.png", 0.05f);
        var line = Mat("RoadLine", new Color(0.96f, 0.92f, 0.84f));
        var yellow = Mat("RoadYellow", new Color(1f, 0.74f, 0.2f));
        var edge = Mat("CurbStone", new Color(0.78f, 0.72f, 0.72f));

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "GroundCollider";
        ground.transform.SetParent(town, false);
        ground.transform.localPosition = new Vector3(60, 0, 80);
        ground.transform.localScale = new Vector3(20, 1, 24);
        ground.GetComponent<Renderer>().enabled = false;

        const float h = HalfRoad;
        float x1 = RoadX[2], z1 = RoadZ[2];
        Slab("Grass", -170, -170, 290, 330, -0.03f, grass, 9f);
        Slab("Pave", -14, -14, x1 + 14, z1 + 14, 0f, pave, 4f);
        foreach (float x in RoadX)
        {
            Slab("Road", x - h, -h, x + h, z1 + h, 0.012f, road, 7f);
            for (int i = 0; i < 2; i++)
            for (float z = RoadZ[i] + 12; z < RoadZ[i + 1] - 13; z += 5) Slab("Dash", x - 0.08f, z, x + 0.08f, z + 2.6f, 0.02f, yellow, 1f);
        }
        foreach (float z in RoadZ)
        for (int i = 0; i < 2; i++)
        {
            Slab("Road", RoadX[i] + h, z - h, RoadX[i + 1] - h, z + h, 0.012f, road, 7f);
            for (float x = RoadX[i] + 12; x < RoadX[i + 1] - 13; x += 5) Slab("Dash", x, z - 0.08f, x + 2.6f, z + 0.08f, 0.02f, yellow, 1f);
        }
        foreach (var (_, _, a) in Blocks())
        {
            // 인도와 도로 사이 경계석: 바퀴가 걸리지 않게 납작하게
            float l = a.xMin - Building + h, r = a.xMax + Building - h, b = a.yMin - Building + h, t = a.yMax + Building - h;
            Slab("Edge", l, b, l + 0.3f, t, 0.03f, edge, 1f);
            Slab("Edge", r - 0.3f, b, r, t, 0.03f, edge, 1f);
            Slab("Edge", l, b, r, b + 0.3f, 0.031f, edge, 1f);
            Slab("Edge", l, t - 0.3f, r, t, 0.031f, edge, 1f);
        }
        Slab("Line", -4.1f, -4.1f, -3.98f, z1 + 4.1f, 0.02f, line, 1f);
        Slab("Line", x1 + 3.98f, -4.1f, x1 + 4.1f, z1 + 4.1f, 0.02f, line, 1f);
        Slab("Line", -4.1f, -4.1f, x1 + 4.1f, -3.98f, 0.02f, line, 1f);
        Slab("Line", -4.1f, z1 + 3.98f, x1 + 4.1f, z1 + 4.1f, 0.02f, line, 1f);

        // 횡단보도: 교차로에서 뻗어 나가는 모든 길
        foreach (float x in RoadX) foreach (float z in RoadZ) foreach (int side in new[] { -1, 1 })
        for (int i = 0; i < 8; i++)
        {
            float s = -3.6f + i * 0.95f;
            if (z + side * 9 > 0 && z + side * 9 < z1) Slab("Crosswalk", x + s, z + side * 7f - 1.5f, x + s + 0.5f, z + side * 7f + 1.5f, 0.021f, line, 1f);
            if (x + side * 9 > 0 && x + side * 9 < x1) Slab("Crosswalk", x + side * 7f - 1.5f, z + s, x + side * 7f + 1.5f, z + s + 0.5f, 0.021f, line, 1f);
        }
    }

    static void BuildObstacles()
    {
        // 동네를 두르는 담장
        float x1 = RoadX[2], z1 = RoadZ[2];
        Wall(new Vector3(-5, 0, z1 / 2), new Vector3(0.6f, 0.8f, z1 + 10.6f));
        Wall(new Vector3(x1 + 5, 0, z1 / 2), new Vector3(0.6f, 0.8f, z1 + 10.6f));
        Wall(new Vector3(x1 / 2, 0, -5), new Vector3(x1 + 9.4f, 0.8f, 0.6f));
        Wall(new Vector3(x1 / 2, 0, z1 + 5), new Vector3(x1 + 9.4f, 0.8f, 0.6f));

        var stripes = Textured("BumpStripes", "bump.png", 0.3f);
        foreach (var (x, z) in new[] { (0, 46), (0, 118), (60, 34), (60, 134), (120, 112), (120, 20) }) Bump(town, new Vector3(x, 0, z), 0f, stripes);
        foreach (var (x, z) in new[] { (30, 0), (76, 0), (30, 80), (90, 80), (32, 160), (90, 160) }) Bump(town, new Vector3(x, 0, z), 90f, stripes);

        // 택배 상자와 고깔: 치면 날아간다. 큰길에서는 차가 다니지 않는 가장자리에만 둔다
        foreach (var (x, z) in new[] { (56.4f, 26f), (56.4f, 50f), (63.6f, 146f), (44f, 76.4f), (20f, 76.4f), (76f, 83.6f), (104f, 83.6f), (-3.4f, 22f), (-3.4f, 84f), (123.4f, 72f), (16f, 163.4f), (70f, -3.4f) })
        {
            SmashBox(x, z);
            Smash("Cars/cone", "Cone", new Vector3(x, 0, z + 1.4f), 1f);
            Smash("Cars/cone", "Cone", new Vector3(x, 0, z - 1.4f), 1f);
        }
        // 골목에는 쌓인 상자, 가운데에는 점프대
        foreach (var (x, z) in new[] { (30f, 40f), (30f, 120f), (90f, 120f) })
        {
            Ramp(new Vector3(x, 0, z), 90f, stripes);
            foreach (int side in new[] { -1, 1 })
            {
                SmashBox(x + side * 13f, z + side * 2.3f);
                SmashBox(x + side * 14.3f, z + side * 2.1f);
                SmashBox(x + side * 13.6f, z + side * 2.2f, 1.2f);
            }
        }
        Ramp(new Vector3(90, 0, 24), 0f, stripes);
        Ramp(new Vector3(90, 0, 57), 0f, stripes);
    }

    static void SmashBox(float x, float z, float y = 0f) => Smash("Cars/box", "Crate", new Vector3(x, y, z), 1.2f / 0.71f);

    static void Smash(string model, string name, Vector3 at, float scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(loose, false);
        go.transform.localPosition = at;
        var m = Place(model, go.transform, at, rng.Next(30) - 15, scale, Kenney("Cars", 0));
        Bounds b = BoundsOf(m);
        var box = go.AddComponent<BoxCollider>();
        box.center = b.center - at;
        box.size = b.size * 0.94f;
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 1.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        go.AddComponent<Smashable>();
        SetLayer(go.transform, Smashable.Layer);
    }

    /// <summary>양쪽에서 탈 수 있는 점프대: 세모 기둥 하나.</summary>
    static void Ramp(Vector3 at, float yaw, Material m)
    {
        const float w = 2.1f, l = 4.6f, h = 0.92f;
        var go = new GameObject("Ramp", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
        go.transform.SetParent(town, false);
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
        Vector3 a = new(-w, 0, -l), b = new(w, 0, -l), c = new(-w, h, 0), d = new(w, h, 0), e = new(-w, 0, l), f = new(w, 0, l);
        // 면마다 꼭짓점을 따로 둬서 각지게 보인다
        var v = new[] { a, c, d, b, c, e, f, d, a, e, c, b, d, f };
        var mesh = new Mesh
        {
            name = "Ramp", vertices = v,
            uv = v.Select(p => new Vector2(p.x / 2f, p.z / 1.4f)).ToArray(),
            triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7, 8, 9, 10, 11, 12, 13 },
        };
        mesh.RecalculateNormals();
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<Renderer>().sharedMaterial = m;
        var hit = go.GetComponent<MeshCollider>();
        hit.sharedMesh = mesh;
        hit.convex = true;
    }

    static void Wall(Vector3 at, Vector3 size)
    {
        Box("Wall", town, at + Vector3.up * size.y / 2, size, Mat("Plaster", new Color(0.93f, 0.80f, 0.70f)));
        Part(PrimitiveType.Cube, "Cap", town, at + Vector3.up * (size.y + 0.05f), new Vector3(size.x + 0.16f, 0.12f, size.z + 0.16f), Mat("WallCap", new Color(0.62f, 0.40f, 0.36f)));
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
        foreach (var (ix, iz, a) in Blocks())
        {
            if (ix == 1 && iz == 0) { BuildPark(a); continue; }
            // 블록 가운데를 가로지르는 시장 골목. 건물은 골목 남쪽과 북쪽 두 덩어리로 나뉜다
            float mid = a.center.y;
            foreach (int side in new[] { -1, 1 })
            {
                float z0 = side < 0 ? a.yMin : mid + AlleyHalf, z1b = side < 0 ? mid - AlleyHalf : a.yMax, depth = z1b - z0, zc = (z0 + z1b) / 2f;
                var solid = new GameObject("BlockCollider").AddComponent<BoxCollider>();
                solid.transform.SetParent(town, false);
                solid.transform.localPosition = new Vector3(a.center.x, 2f, zc);
                solid.size = new Vector3(a.width, 4f, depth);
                // 앞면을 충돌 상자에 맞춘다. 서쪽 면은 가게 거리, 나머지는 집
                Row(Shops, Shop, new Vector3(a.xMin + 0.1f, 0, z0), Vector3.forward, depth, Vector3.left, true);
                Row(Houses, House, new Vector3(a.xMax - 0.1f, 0, z0), Vector3.forward, depth, Vector3.right, false);
                Row(Shops, Shop, new Vector3(a.xMin + 9.5f, 0, mid + side * (AlleyHalf + 0.1f)), Vector3.right, a.width - 18.5f, Vector3.back * side, true);
                // 건물 틈으로 보이는 안쪽
                Part(PrimitiveType.Cube, "Backyard", town, new Vector3(a.center.x, 1.4f, zc), new Vector3(a.width - 3, 2.8f, depth - 3), Mat("WallCap", new Color(0.62f, 0.40f, 0.36f)));
            }
            string[] north = ix == 1 ? Shops : Houses;
            Row(north, north == Shops ? Shop : House, new Vector3(a.xMin + 9.5f, 0, a.yMax - 0.1f), Vector3.right, a.width - 18.5f, Vector3.forward, ix == 1);
            Row(Shops, Shop, new Vector3(a.xMin + 9.5f, 0, a.yMin + 0.1f), Vector3.right, a.width - 18.5f, Vector3.back, true);
            Lanterns(a.xMin, a.xMax, mid);
        }
        // 담장 너머: 앞줄과, 집 사이가 비어 보이지 않게 뒷줄
        float x1 = RoadX[2], z1 = RoadZ[2];
        Row(Shops, Shop, new Vector3(-6, 0, -9f), Vector3.right, x1 + 12, Vector3.forward, true);
        Row(Houses, House, new Vector3(-6, 0, z1 + 7.6f), Vector3.right, x1 + 12, Vector3.back, false);
        Row(Houses, House, new Vector3(-7.6f, 0, -10), Vector3.forward, z1 + 20, Vector3.right, false);
        Row(Houses, House, new Vector3(x1 + 7.6f, 0, -10), Vector3.forward, z1 + 20, Vector3.left, false);
        Row(Houses, House, new Vector3(-16, 0, z1 + 20), Vector3.right, x1 + 32, Vector3.back, false);
        Row(Houses, House, new Vector3(-20, 0, -14), Vector3.forward, z1 + 28, Vector3.right, false);
        Row(Houses, House, new Vector3(x1 + 20, 0, -14), Vector3.forward, z1 + 28, Vector3.left, false);
    }

    const float AlleyHalf = 3.8f;

    /// <summary>골목 위를 지그재그로 건너는 전구 줄. 전구는 그림 한 장씩이라 가볍다.</summary>
    static void Lanterns(float x0, float x1, float z)
    {
        var bulb = BikeModel.Glow("Lantern", new Color(1f, 0.42f, 0.12f), 2.6f);
        Vector3 prev = new Vector3(x0 + 1f, 5.2f, z - AlleyHalf);
        int side = 1;
        for (float x = x0 + 7.5f; x <= x1 - 0.5f; x += 6.5f, side = -side)
        {
            var next = new Vector3(x, 5.2f, z + side * AlleyHalf);
            Wire(prev, next, 0.5f);
            for (int i = 1; i < 5; i++)
            {
                float t = i / 5f;
                Part(PrimitiveType.Sphere, "Bulb", town, Vector3.Lerp(prev, next, t) + Vector3.down * (2f * t * (1f - t) + 0.16f), new Vector3(0.26f, 0.34f, 0.26f), bulb)
                    .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            if ((int)((x - x0) / 6.5f) % 2 == 0) Decal("LampPool", new Vector3(x - 3f, 0, z), new Vector2(9f, 9f), new Color(1f, 0.6f, 0.28f, 0.5f));
            prev = next;
        }
    }

    /// <summary>산울타리로 두른 공원. 네 방향으로 들어와 가로지를 수 있다.</summary>
    static void BuildPark(UnityEngine.Rect a)
    {
        var hedge = Mat("Hedge", new Color(0.36f, 0.47f, 0.27f));
        Slab("ParkGrass", a.xMin, a.yMin, a.xMax, a.yMax, 0.02f, Textured("ParkGrassTex", "grass.png", 0.05f), 6f);
        Slab("ParkPath", a.center.x - 2.4f, a.yMin, a.center.x + 2.4f, a.yMax, 0.03f, Textured("PaveTex", "pave.png", 0.2f), 4f);
        Slab("ParkPath", a.xMin, a.center.y - 2.4f, a.xMax, a.center.y + 2.4f, 0.034f, Textured("PaveTex", "pave.png", 0.2f), 4f);
        void Hedge(float x, float z, float w, float d)
        {
            BikeModel.Rounded("Hedge", town, new Vector3(x, 0.5f, z), new Vector3(w, 1f, d), 0.25f, hedge);
            Solid("HedgeCollider", new Bounds(new Vector3(x, 0.6f, z), new Vector3(w, 1.2f, d)));
        }
        const float gate = 3.4f;   // 입구의 절반 폭
        foreach (int side in new[] { -1, 1 })
        {
            float d = a.height / 2f - gate, w = a.width / 2f - gate;
            foreach (float x in new[] { a.xMin + 0.5f, a.xMax - 0.5f }) Hedge(x, a.center.y + side * (gate + d / 2f), 1f, d);
            foreach (float z in new[] { a.yMin + 0.5f, a.yMax - 0.5f }) Hedge(a.center.x + side * (gate + w / 2f), z, w, 1f);
        }
        for (int i = 0; i < 46; i++)
        {
            var p = new Vector3(Mathf.Lerp(a.xMin + 3, a.xMax - 3, (float)rng.NextDouble()), 0, Mathf.Lerp(a.yMin + 3, a.yMax - 3, (float)rng.NextDouble()));
            if (Mathf.Abs(p.x - a.center.x) < 4.6f || Mathf.Abs(p.z - a.center.y) < 4.6f || !Clear(p, 5f)) continue;
            Tree(p);
            Solid("TreeCollider", new Bounds(p + Vector3.up, new Vector3(0.5f, 2f, 0.5f)));
        }
        for (float z = a.yMin + 8; z < a.yMax; z += 12)
        {
            if (Mathf.Abs(z - a.center.y) > 5f) Place("Commercial/detail-parasol-a", town, new Vector3(a.center.x + 5.4f, 0, z), 0, 5.5f, Kenney("Commercial", 0));
            if (Mathf.Abs(z + 5 - a.center.y) > 4f) Lamp(new Vector3(a.center.x - 3.4f, 0, z + 5), Vector3.right, true);
        }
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
        int wanted = orderShops.FindIndex(o => Vector3.Distance(o.at, at) < 6f);
        string name = wanted >= 0 ? orderShops[wanted].sign : Signs[signIndex++ % Signs.Length];
        if (wanted >= 0) orderShops.RemoveAt(wanted);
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
        float x1 = RoadX[2], z1 = RoadZ[2];
        // 가로등: 바깥쪽은 담장 너머에, 가운데 길은 인도 끝에 세운다 (충돌함)
        for (float z = 12; z < z1; z += 21)
        {
            Lamp(new Vector3(-5.7f, 0, z), Vector3.right);
            Lamp(new Vector3(x1 + 5.7f, 0, z + 8), Vector3.left);
            if (Mathf.Abs(z + 4 - RoadZ[1]) > 12 && !AtAlley(z + 4, 6f)) Lamp(new Vector3(RoadX[1] - 5.3f, 0, z + 4), Vector3.right, true);
        }
        for (float x = 14; x < x1; x += 21)
        {
            Lamp(new Vector3(x, 0, -5.7f), Vector3.forward);
            Lamp(new Vector3(x + 6, 0, z1 + 5.7f), Vector3.back);
            if (Mathf.Abs(x - RoadX[1]) > 12) Lamp(new Vector3(x, 0, RoadZ[1] + 5.3f), Vector3.back, true);
        }

        foreach (var (ix, iz, a) in Blocks())
        {
            bool park = ix == 1 && iz == 0;
            PoleLine(a.xMin - 0.5f, a.yMin, a.yMax, a.xMin - 19f);
            if (!park) PoleLine(a.xMax + 0.6f, a.yMin + 4, a.yMax, 0f);

            // 주차된 차 (충돌함). 교차로 가까이와 주문 자리는 비운다
            for (float z = a.yMin + 9; z < a.yMax - 8; z += 13)
            {
                if (rng.NextDouble() < 0.6 && !AtAlley(z, 9f)) ParkedCar(new Vector3(a.xMin - 2.4f, 0, z), 0);
                if (rng.NextDouble() < 0.45 && !AtAlley(z + 3, 9f)) ParkedCar(new Vector3(a.xMax + 2.5f, 0, z + 3), 180);
            }
            if (!park) foreach (float x in new[] { a.xMin + 13, a.xMax - 11 })
                if (rng.NextDouble() < 0.6) ParkedCar(new Vector3(x, 0, a.yMax + 2.5f), 90);

            for (float z = a.yMin + 2; z < a.yMax; z += 15)
            {
                if (!AtAlley(z, 5f)) Place("Suburban/planter", town, new Vector3(a.xMin - 0.6f, 0, z), 90, 3.4f, Kenney("Suburban", rng.Next(4)));
                if (!AtAlley(z + 6, 5f)) Place("Suburban/planter", town, new Vector3(a.xMax + 0.7f, 0, z + 6), 90, 3.4f, Kenney("Suburban", rng.Next(4)));
            }
            if (!park) Place("Commercial/detail-parasol-a", town, new Vector3(a.xMin - 1.4f, 0, a.yMin + 17), 0, 5.5f, Kenney("Commercial", 0));
        }

        // 담장 너머 나무
        for (float z = -2; z < z1 + 4; z += 6.5f)
        {
            if (rng.NextDouble() < 0.75) Tree(new Vector3(-6.7f, 0, z + (float)rng.NextDouble() * 2));
            if (rng.NextDouble() < 0.75) Tree(new Vector3(x1 + 6.7f, 0, z + (float)rng.NextDouble() * 2));
        }
        for (float x = 2; x < x1; x += 6) if (rng.NextDouble() < 0.7) Tree(new Vector3(x, 0, z1 + 6.8f));
        Place("Roads/road-sign-warning", town, new Vector3(-5.6f, 0, 38), 90, Street * 0.75f, Kenney("Roads", 0));
        Place("Roads/dumpster", town, new Vector3(9.2f, 0, 66), 90, 5f, Kenney("Roads", 0));
    }

    /// <summary>전봇대 한 줄과 전선. crossTo가 0이 아니면 길 건너로 가는 전선도 건다.</summary>
    static void PoleLine(float x, float z0, float z1, float crossTo)
    {
        Vector3? prev = null;
        for (float z = z0; z < z1; z += 17.5f)
        {
            Vector3 top = Pole(new Vector3(x, 0, z), true);
            if (prev is Vector3 p) foreach (float dy in new[] { 0f, -0.5f, -0.9f }) Wire(p + Vector3.up * dy, top + Vector3.up * dy, 0.7f);
            if (crossTo != 0f) Wire(top + Vector3.down * 0.3f, new Vector3(crossTo, 6.2f, z + 5f), 0.9f);
            prev = top;
        }
    }

    static readonly string[] CarModels = { "sedan", "van", "hatchback-sports", "suv", "truck", "taxi", "delivery" };
    static int carIndex;

    static void ParkedCar(Vector3 at, float yaw)
    {
        if (!Clear(at, 9f)) return;
        var car = Place("Cars/" + CarModels[carIndex++ % CarModels.Length], town, at, yaw, Car, Kenney("Cars", 0));
        Solid("CarCollider", BoundsOf(car));
    }

    static void Solid(string name, Bounds b)
    {
        var c = new GameObject(name).AddComponent<BoxCollider>();
        c.transform.SetParent(town, false);
        c.transform.position = b.center;
        c.size = b.size;
    }

    static void Tree(Vector3 pos) =>
        Place(rng.Next(3) == 0 ? "Suburban/tree-small" : "Suburban/tree-large", town, pos, rng.Next(360), 5.5f + (float)rng.NextDouble() * 2f, Kenney("Suburban", rng.Next(4)));

    static void Lamp(Vector3 pos, Vector3 toRoad, bool solid = false)
    {
        if (solid) Solid("LampCollider", new Bounds(pos + Vector3.up, new Vector3(0.3f, 2f, 0.3f)));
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
            Part(PrimitiveType.Sphere, "Hill", town, new Vector3(60, -2f, 80) + dir * (190 + rng.Next(25)), new Vector3(w, 24f + (float)rng.NextDouble() * 22f, w), hill)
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
            Place(far[rng.Next(far.Length)], town, new Vector3(60, 0, 80) + dir * (150 + rng.Next(40)), rng.Next(4) * 90, scale, Kenney("Commercial", rng.Next(4), rng.Next(3) > 0));
        }
    }

    /// <summary>가게 표시 3개(주황)와 손님 표시(초록). 그 자리마다 사람이 서서 손을 흔든다.</summary>
    static Beacon[] BuildBeacons(BikeController bike) => Enumerable.Range(0, 4).Select(i =>
    {
        bool shop = i < 3;
        string key = shop ? "Shop" : "";
        var tint = shop ? new Color(1f, 0.56f, 0.16f) : new Color(0.4f, 1f, 0.6f);
        var glow = shop ? BikeModel.Glow("ShopMarker", new Color(1f, 0.42f, 0.08f), 0.8f) : BikeModel.Glow("GoalMarker", new Color(0.3f, 0.95f, 0.5f), 0.55f);
        var beacon = new GameObject(shop ? "ShopBeacon" : "CustomerBeacon").AddComponent<Beacon>();
        beacon.bike = bike;
        var marks = new GameObject("Marks").transform;
        marks.SetParent(beacon.transform, false);
        beacon.marks = marks.gameObject;
        beacon.ring = Part(PrimitiveType.Quad, "Ring", marks, new Vector3(0, 0.06f, 0), Vector3.one * 8.4f, Additive("Ring" + key, "ring.png", tint));
        beacon.ring.localRotation = Quaternion.Euler(90, 0, 0);
        // 지붕 너머로도 보이는 빛기둥
        Part(PrimitiveType.Cylinder, "Beam", marks, new Vector3(0, 14f, 0), new Vector3(1.6f, 14f, 1.6f), Additive("Beam" + key, "beam.png", new Color(tint.r, tint.g, tint.b, 0.5f)))
            .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        beacon.pin = new GameObject("Pin").transform;
        beacon.pin.SetParent(marks, false);
        beacon.pin.localPosition = Vector3.up * 4.4f;
        Part(PrimitiveType.Sphere, "Head", beacon.pin, Vector3.zero, Vector3.one * 1.15f, glow);
        Part(PrimitiveType.Cube, "Tip", beacon.pin, Vector3.down * 0.6f, Vector3.one * 0.6f, glow).localRotation = Quaternion.FromToRotation(new Vector3(1, 1, 1).normalized, Vector3.up);
        Part(PrimitiveType.Sphere, "Dot", beacon.pin, new Vector3(0, 0, 0.32f), Vector3.one * 0.62f, Mat("PinDot", Color.white));

        // 사장님(흰 모자, 앞치마) 또는 손님
        beacon.person = Figure(beacon.transform, shop ? 1 + i : 0, out beacon.armL, out beacon.armR, out _, out _);
        if (shop)
        {
            var white = Mat("Bowl", new Color(0.97f, 0.95f, 0.9f));
            Part(PrimitiveType.Cylinder, "Hat", beacon.person, new Vector3(0, 1.74f, -0.02f), new Vector3(0.4f, 0.13f, 0.4f), white);
            Part(PrimitiveType.Sphere, "HatTop", beacon.person, new Vector3(0, 1.9f, -0.02f), new Vector3(0.52f, 0.28f, 0.52f), white);
            BikeModel.Rounded("Apron", beacon.person, new Vector3(0, 0.78f, 0.13f), new Vector3(0.38f, 0.5f, 0.12f), 0.05f, white);
        }
        beacon.person.localScale = Vector3.one * 1.2f;   // 멀리서도 보이게 조금 크게
        SetLayer(beacon.transform, IgnoreRaycastLayer);
        beacon.gameObject.SetActive(false);
        return beacon;
    }).ToArray();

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

    internal static Material Additive(string name, string texture, Color color)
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
