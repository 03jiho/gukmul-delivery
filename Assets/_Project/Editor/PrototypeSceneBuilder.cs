using System.IO;
using Gukmul;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// 1단계 테스트 씬(기본 도형)을 코드로 만든다. 메뉴: 국물배달 > 1단계 테스트 씬 다시 만들기.
/// 배치 모드: -executeMethod PrototypeSceneBuilder.Build
/// </summary>
// ponytail: 1~2단계용 생성기. 3단계부터 씬을 손으로 다듬으므로 그때는 쓰지 않는다 (다시 돌리면 덮어씀).
public static class PrototypeSceneBuilder
{
    const string Root = "Assets/_Project";
    const string ScenePath = Root + "/Scenes/Prototype.unity";
    const int IgnoreRaycastLayer = 2;

    [MenuItem("국물배달/1단계 테스트 씬 다시 만들기")]
    static void BuildFromMenu()
    {
        if (EditorUtility.DisplayDialog("테스트 씬 다시 만들기",
                ScenePath + "를 새로 만들어 덮어씁니다. 튜닝 에셋 값은 그대로 둡니다.", "만들기", "취소"))
            Build();
    }

    public static void Build()
    {
        Directory.CreateDirectory(Root + "/Scenes");
        Directory.CreateDirectory(Root + "/Settings");
        Directory.CreateDirectory(Root + "/Art/Materials");
        var bikeTuning = LoadOrCreate<BikeTuning>(Root + "/Settings/BikeTuning.asset");
        var soupTuning = LoadOrCreate<SoupTuning>(Root + "/Settings/SoupTuning.asset");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildLighting();

        var grass = Mat("Grass", new Color(0.47f, 0.66f, 0.4f));
        var road = Mat("Road", new Color(0.3f, 0.3f, 0.34f));
        var bumpMat = Mat("Bump", new Color(1f, 0.8f, 0.15f));
        var wall = Mat("Wall", new Color(0.9f, 0.8f, 0.68f));
        var crate = Mat("Crate", new Color(0.78f, 0.52f, 0.3f));

        // 땅과 바깥 벽 (200 x 200)
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(20f, 1f, 20f);
        ground.GetComponent<Renderer>().sharedMaterial = grass;
        var course = new GameObject("Course").transform;
        Box("Wall N", course, new Vector3(0, 1, 100), new Vector3(200, 2, 1), wall);
        Box("Wall S", course, new Vector3(0, 1, -100), new Vector3(200, 2, 1), wall);
        Box("Wall E", course, new Vector3(100, 1, 0), new Vector3(1, 2, 200), wall);
        Box("Wall W", course, new Vector3(-100, 1, 0), new Vector3(1, 2, 200), wall);

        // U자 코스: 출발(0,0) → 북쪽 직선 → 동쪽 → 남쪽 지그재그 → 목적지(60,6)
        Visual(Box("Road A (직선, 방지턱)", course, new Vector3(0, 0.01f, 40), new Vector3(8, 0.02f, 88), road));
        Visual(Box("Road B (커브 구간)", course, new Vector3(30, 0.01f, 80), new Vector3(68, 0.02f, 8), road));
        Visual(Box("Road C (지그재그)", course, new Vector3(60, 0.01f, 40), new Vector3(8, 0.02f, 88), road));
        Box("Block (가운데 건물)", course, new Vector3(30, 2, 31.75f), new Vector3(40, 4, 72.5f), wall);
        Box("Curb A", course, new Vector3(-5, 0.4f, 40.25f), new Vector3(0.6f, 0.8f, 90.1f), wall);
        Box("Curb C", course, new Vector3(65, 0.4f, 40.25f), new Vector3(0.6f, 0.8f, 90.1f), wall);
        Box("Curb B", course, new Vector3(30, 0.4f, 85), new Vector3(70, 0.8f, 0.6f), wall);

        // 남쪽을 막지 않으면 출발점에서 목적지로 곧장 가는 지름길이 생긴다
        Box("Curb S", course, new Vector3(30, 0.4f, -4.5f), new Vector3(70, 0.8f, 0.6f), wall);

        Bump(course, new Vector3(0, 0, 25), 0f, bumpMat);
        Bump(course, new Vector3(0, 0, 45), 0f, bumpMat);
        Bump(course, new Vector3(30, 0, 80), 90f, bumpMat);
        Bump(course, new Vector3(60, 0, 62), 0f, bumpMat);
        Box("Crate 1", course, new Vector3(58.2f, 0.6f, 45), Vector3.one * 1.2f, crate);
        Box("Crate 2", course, new Vector3(61.8f, 0.6f, 33), Vector3.one * 1.2f, crate);
        Box("Crate 3", course, new Vector3(58.2f, 0.6f, 21), Vector3.one * 1.2f, crate);

        var goal = BuildGoal(new Vector3(60, 0, 6));
        var bike = BuildBike(new Vector3(0, 0, 2), bikeTuning, soupTuning);

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.78f, 0.92f);
        cam.fieldOfView = 60f;
        cam.farClipPlane = 400f;
        camGo.AddComponent<AudioListener>();
        var follow = camGo.AddComponent<FollowCamera>();
        follow.target = bike.transform;
        camGo.transform.position = bike.transform.position + follow.offset;
        camGo.transform.LookAt(bike.transform.position + Vector3.up * follow.lookHeight);

        BuildUI(bike, goal);

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[PrototypeSceneBuilder] 저장: " + ScenePath);

        if (Application.isBatchMode)
        {
            Capture(cam, "Logs/proto_chase.png");
            camGo.transform.SetPositionAndRotation(new Vector3(30, 120, -30), Quaternion.Euler(62, 0, 0));
            Capture(cam, "Logs/proto_overview.png");
        }
    }

    static void BuildLighting()
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.92f, 0.8f);
        sun.intensity = 1.3f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
        RenderSettings.sun = sun;
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.7f, 0.78f, 0.9f);
        RenderSettings.ambientEquatorColor = new Color(0.6f, 0.62f, 0.6f);
        RenderSettings.ambientGroundColor = new Color(0.35f, 0.33f, 0.3f);
    }

    static GameObject BuildBike(Vector3 pos, BikeTuning bikeTuning, SoupTuning soupTuning)
    {
        var bike = new GameObject("Bike");
        bike.transform.position = pos;

        var rb = bike.AddComponent<Rigidbody>();
        rb.mass = 150f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

        // 바퀴는 충돌체 없이 BikeController의 레이캐스트 스프링으로 뜬다. 차체 상자는 벽·장애물용이고
        // 마찰 0이라 벽을 긁어도 달라붙지 않는다.
        var body = bike.AddComponent<BoxCollider>();
        body.center = new Vector3(0, 0.95f, 0);
        body.size = new Vector3(0.6f, 0.7f, 1.7f);
        body.sharedMaterial = LoadOrCreatePhysicsMaterial(Root + "/Settings/BikeSlick.physicMaterial");

        var visual = new GameObject("Visual").transform;
        visual.SetParent(bike.transform, false);
        var red = Mat("BikeRed", new Color(0.92f, 0.27f, 0.22f));
        var tire = Mat("Tire", new Color(0.13f, 0.13f, 0.15f));
        Part(PrimitiveType.Cube, "Body", visual, new Vector3(0, 0.62f, 0.05f), new Vector3(0.34f, 0.32f, 1.3f), red);
        Part(PrimitiveType.Cube, "Seat", visual, new Vector3(0, 0.84f, -0.15f), new Vector3(0.32f, 0.1f, 0.6f), tire);
        Part(PrimitiveType.Cube, "Handle", visual, new Vector3(0, 1.05f, 0.6f), new Vector3(0.7f, 0.06f, 0.06f), tire);
        Part(PrimitiveType.Cube, "Fork", visual, new Vector3(0, 0.75f, 0.62f), new Vector3(0.08f, 0.6f, 0.08f), red);
        foreach (float z in new[] { 0.65f, -0.65f })
        {
            var w = Part(PrimitiveType.Cylinder, "Wheel", visual, new Vector3(0, 0.3f, z), new Vector3(0.6f, 0.06f, 0.6f), tire);
            w.localRotation = Quaternion.Euler(0, 0, 90);
        }
        Part(PrimitiveType.Capsule, "Rider", visual, new Vector3(0, 1.3f, -0.05f), new Vector3(0.45f, 0.45f, 0.4f),
            Mat("Rider", new Color(0.3f, 0.45f, 0.82f)));
        Part(PrimitiveType.Sphere, "Helmet", visual, new Vector3(0, 1.85f, 0.02f), Vector3.one * 0.34f,
            Mat("Helmet", new Color(1f, 0.85f, 0.25f)));
        Part(PrimitiveType.Cube, "DeliveryBox", visual, new Vector3(0, 1.05f, -0.68f), new Vector3(0.6f, 0.42f, 0.5f),
            Mat("DeliveryBox", new Color(1f, 0.58f, 0.18f)));
        Part(PrimitiveType.Cylinder, "Bowl", visual, new Vector3(0, 1.31f, -0.68f), new Vector3(0.36f, 0.05f, 0.36f),
            Mat("Bowl", new Color(0.97f, 0.95f, 0.9f)));
        Part(PrimitiveType.Cylinder, "SoupSurface", visual, new Vector3(0, 1.365f, -0.68f), new Vector3(0.3f, 0.005f, 0.3f),
            Mat("Soup", new Color(0.95f, 0.5f, 0.15f)));

        SetLayer(bike.transform, IgnoreRaycastLayer);

        var controller = bike.AddComponent<BikeController>();
        controller.tuning = bikeTuning;
        controller.visual = visual;
        bike.AddComponent<SoupTank>().tuning = soupTuning;
        return bike;
    }

    static Transform BuildGoal(Vector3 pos)
    {
        var goal = new GameObject("Goal").transform;
        goal.position = pos;
        var m = Mat("Goal", new Color(0.25f, 0.85f, 0.55f));
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", new Color(0.1f, 0.5f, 0.3f));
        Part(PrimitiveType.Cylinder, "Zone", goal, new Vector3(0, 0.03f, 0), new Vector3(6f, 0.02f, 6f), m);
        Part(PrimitiveType.Cube, "Pole", goal, new Vector3(3.2f, 2f, 0), new Vector3(0.25f, 4f, 0.25f), m);
        Part(PrimitiveType.Cube, "Sign", goal, new Vector3(3.2f, 4.2f, 0), new Vector3(0.15f, 0.9f, 1.6f), m);
        return goal;
    }

    static void BuildUI(GameObject bike, Transform goal)
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var c = canvasGo.transform;

        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

        // 국물 게이지 (왼쪽 위)
        var gaugeBg = Rect("SoupGauge", c, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -40), new Vector2(460, 44));
        gaugeBg.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
        var fill = Rect("Fill", gaugeBg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        fill.offsetMin = new Vector2(4, 4);
        fill.offsetMax = new Vector2(-4, -4);
        var fillImage = fill.gameObject.AddComponent<Image>();
        var soupText = Label("Label", gaugeBg, font, "국물 100%", 26, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var timeText = Label("Time", c, font, "0.0초", 40, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -36), new Vector2(320, 60));
        var speedText = Label("Speed", c, font, "0 km/h", 52, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 36), new Vector2(360, 80));
        var hintText = Label("Hint", c, font, "", 32, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(900, 60));
        Label("Controls", c, font, "W/↑ 가속   S/↓ 브레이크·후진   A D/← → 방향   Shift 살살", 22, TextAnchor.LowerLeft,
            Vector2.zero, Vector2.zero, new Vector2(40, 36), new Vector2(900, 40));

        // 결과 화면
        var panel = Rect("ResultPanel", c, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        panel.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.03f, 0.08f, 0.6f);
        var card = Rect("Card", panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680, 500));
        card.gameObject.AddComponent<Image>().color = new Color(1f, 0.96f, 0.9f);
        var dark = new Color(0.25f, 0.17f, 0.12f);
        var title = Label("Title", card, font, "배달 완료!", 60, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -70), new Vector2(0, 100));
        title.color = dark;
        var body = Label("Body", card, font, "", 34, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 10), new Vector2(-60, 220));
        body.color = dark;
        var btnRt = Rect("Retry", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(320, 76));
        var btnImg = btnRt.gameObject.AddComponent<Image>();
        btnImg.color = new Color(1f, 0.58f, 0.18f);
        var button = btnRt.gameObject.AddComponent<Button>();
        button.targetGraphic = btnImg;
        Label("Text", btnRt, font, "다시 하기 (Enter)", 32, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var gm = new GameObject("GameManager").AddComponent<GameManager>();
        gm.bike = bike.GetComponent<BikeController>();
        gm.soup = bike.GetComponent<SoupTank>();
        gm.goal = goal;
        gm.soupFill = fill;
        gm.soupFillImage = fillImage;
        gm.soupText = soupText;
        gm.timeText = timeText;
        gm.speedText = speedText;
        gm.hintText = hintText;
        gm.resultPanel = panel.gameObject;
        gm.resultTitle = title;
        gm.resultBody = body;
        gm.retryButton = button;
    }

    // ---- 도우미 ----

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    static PhysicsMaterial LoadOrCreatePhysicsMaterial(string path)
    {
        var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
        if (m != null) return m;
        m = new PhysicsMaterial("BikeSlick")
        {
            dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum,
        };
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material Mat(string name, Color color)
    {
        string path = $"{Root}/Art/Materials/Proto_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", 0.25f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    static void Visual(GameObject go) => Object.DestroyImmediate(go.GetComponent<Collider>());

    /// <summary>
    /// 도로를 가로지르는 과속방지턱: 8° 경사로 두 개 (꼭대기 약 0.2m). yaw 0 = 남북 도로용.
    /// 둥근 막대는 바퀴가 연석처럼 걸려 속도와 상관없이 크게 튀어서 경사로로 만든다.
    /// </summary>
    static void Bump(Transform parent, Vector3 pos, float yaw, Material m)
    {
        const float length = 1.4f, angle = 8f, thickness = 0.1f;
        var bump = new GameObject("Bump").transform;
        bump.SetParent(parent, false);
        bump.localPosition = pos;
        bump.localRotation = Quaternion.Euler(0, yaw, 0);
        float run = length * Mathf.Cos(angle * Mathf.Deg2Rad) * 0.5f;
        float rise = length * Mathf.Sin(angle * Mathf.Deg2Rad) * 0.5f;
        foreach (int side in new[] { -1, 1 })
        {
            var ramp = Box(side < 0 ? "Up" : "Down", bump, new Vector3(0, rise - thickness * 0.5f, side * run),
                new Vector3(8.4f, thickness, length), m);
            ramp.transform.localRotation = Quaternion.Euler(side * angle, 0, 0);
        }
    }

    static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go.transform;
    }

    static void SetLayer(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform child in t) SetLayer(child, layer);
    }

    static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(anchorMin.x == anchorMax.x ? anchorMin.x : 0.5f, anchorMin.y == anchorMax.y ? anchorMin.y : 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static Text Label(string name, Transform parent, Font font, string text, int size, TextAnchor align,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 rectSize)
    {
        var t = Rect(name, parent, anchorMin, anchorMax, pos, rectSize).gameObject.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        return t;
    }

    static void Capture(Camera cam, string path)
    {
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        cam.Render();   // 배치 모드 첫 프레임은 머티리얼 상수가 안 올라가 한 색으로 나와서 한 번 버린다
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        RenderTexture.active = null;
        cam.targetTexture = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
    }
}
