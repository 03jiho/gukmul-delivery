using System.IO;
using Gukmul;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// 손맛 시험용 씬(기본 도형)을 코드로 만든다. 오토바이·카메라·HUD·코스는 TownSceneBuilder도 같이 쓴다.
/// 메뉴: 국물배달 > 1단계 테스트 씬 다시 만들기.
/// 배치 모드: -executeMethod PrototypeSceneBuilder.Build
/// </summary>
public static class PrototypeSceneBuilder
{
    internal const string Root = "Assets/_Project";
    internal const string ScenePath = Root + "/Scenes/Prototype.unity";
    internal const int IgnoreRaycastLayer = 2;

    [MenuItem("국물배달/시험용 씬(Prototype) 다시 만들기")]
    static void BuildFromMenu()
    {
        if (EditorUtility.DisplayDialog("테스트 씬 다시 만들기",
                ScenePath + "를 새로 만들어 덮어씁니다. 튜닝 에셋 값은 그대로 둡니다.", "만들기", "취소"))
            Build();
    }

    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildLighting();
        BuildCourse();
        BuildGameplay(new[] { MakeOrder("국밥", "시험 손님", new Vector3(0, 0, 2), 0f, new Vector3(60, 0, 6), 60f, 1f, new Color(0.93f, 0.42f, 0.12f)) });
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[PrototypeSceneBuilder] 저장: " + ScenePath);
    }

    /// <summary>목적지, 오토바이, 카메라, HUD. 두 씬에 똑같이 들어간다.</summary>
    internal static (Transform goal, GameObject bike, Camera cam) BuildGameplay(Order[] orders)
    {
        var goal = BuildGoal(orders[0].spot.position);
        var bike = BuildBike(orders[0].shop.position, LoadOrCreate<BikeTuning>(Root + "/Settings/BikeTuning.asset"),
            LoadOrCreate<SoupTuning>(Root + "/Settings/SoupTuning.asset"));

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.78f, 0.92f);
        cam.farClipPlane = 400f;
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<CinemachineBrain>().UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
        var chase = BuildChaseCamera(bike);
        camGo.transform.SetPositionAndRotation(chase.position, chase.rotation);

        BuildUI(bike, goal, chase.GetComponent<ChaseCamera>(), orders);
        return (goal, bike, cam);
    }

    /// <summary>주행 코스 (바닥, 도로, 방지턱, 연석, 장애물). 두 씬이 같은 코스를 써야 튜닝과 점수 균형이 맞는다.</summary>
    internal static Transform BuildCourse()
    {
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
        return course;
    }

    internal static Transform BuildChaseCamera(GameObject bike)
    {
        var look = new GameObject("CameraLookPoint").transform;
        look.SetParent(bike.transform, false);
        look.localPosition = new Vector3(0f, 1.2f, 1.5f);

        var go = new GameObject("Chase Camera");
        var vcam = go.AddComponent<CinemachineCamera>();
        vcam.Follow = bike.transform;
        vcam.LookAt = look;
        vcam.Lens.FarClipPlane = 400f;
        var follow = go.AddComponent<CinemachineFollow>();
        follow.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.LockToTargetWithWorldUp;
        follow.TrackerSettings.PositionDamping = new Vector3(0.2f, 0.4f, 0.15f);
        follow.TrackerSettings.RotationDamping = new Vector3(0f, 0.9f, 0f);
        go.AddComponent<CinemachineRotationComposer>().Damping = new Vector2(0.3f, 0.4f);
        var source = go.AddComponent<CinemachineImpulseSource>();
        source.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
        source.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Rumble;
        source.ImpulseDefinition.ImpulseDuration = 0.35f;
        var listener = go.AddComponent<CinemachineImpulseListener>();
        listener.ChannelMask = 1;
        listener.Gain = 1f;
        listener.UseCameraSpace = true;

        var chase = go.AddComponent<ChaseCamera>();
        chase.bike = bike.GetComponent<BikeController>();
        chase.soup = bike.GetComponent<SoupTank>();
        chase.lookPoint = look;
        follow.FollowOffset = chase.slowOffset;
        go.transform.position = bike.transform.position + chase.slowOffset;
        go.transform.LookAt(look);
        return go.transform;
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

    internal static GameObject BuildBike(Vector3 pos, BikeTuning bikeTuning, SoupTuning soupTuning)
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
        BikeModel.Build(visual);

        var controller = bike.AddComponent<BikeController>();
        controller.tuning = bikeTuning;
        controller.visual = visual;
        var tank = bike.AddComponent<SoupTank>();
        tank.tuning = soupTuning;
        BuildPot(visual, controller, tank);
        NoSmallShadows(visual, 0.42f);
        SetLayer(bike.transform, IgnoreRaycastLayer);
        return bike;
    }

    /// <summary>배달통 위 냄비. 뒤에서 달리면서도 국물이 보이도록 일부러 크게 만든다.</summary>
    static void BuildPot(Transform visual, BikeController bike, SoupTank tank)
    {
        var potMat = Mat("Bowl", new Color(0.97f, 0.95f, 0.9f));
        var pot = new GameObject("Pot", typeof(MeshFilter), typeof(MeshRenderer)).transform;
        pot.SetParent(visual, false);
        pot.localPosition = new Vector3(0, 1.26f, -0.72f);
        pot.GetComponent<MeshFilter>().sharedMesh = PotMesh();
        pot.GetComponent<Renderer>().sharedMaterial = potMat;
        foreach (float x in new[] { -0.38f, 0.38f })
            Part(PrimitiveType.Cube, "PotHandle", pot, new Vector3(x, 0.2f, 0), new Vector3(0.1f, 0.05f, 0.18f), potMat);

        var soupMat = Mat("Soup", new Color(0.93f, 0.42f, 0.12f));
        soupMat.SetFloat("_Smoothness", 0.6f);
        var surface = new GameObject("SoupSurface", typeof(MeshFilter), typeof(MeshRenderer));
        surface.transform.SetParent(pot, false);
        surface.GetComponent<Renderer>().sharedMaterial = soupMat;
        var v = surface.AddComponent<SoupVisual>();
        v.bike = bike;
        v.soup = tank;

        var onion = Mat("GreenOnion", new Color(0.45f, 0.75f, 0.3f));
        var egg = Mat("Egg", new Color(1f, 0.96f, 0.86f));
        var yolk = Mat("Yolk", new Color(1f, 0.74f, 0.2f));
        var floaters = new System.Collections.Generic.List<Transform>();
        foreach (var p in new[] { new Vector2(-0.16f, 0.1f), new Vector2(-0.05f, 0.19f), new Vector2(-0.15f, -0.1f), new Vector2(0.17f, 0.14f), new Vector2(-0.02f, -0.2f) })
            floaters.Add(Part(PrimitiveType.Cylinder, "Onion", surface.transform, new Vector3(p.x, 0, p.y), new Vector3(0.06f, 0.008f, 0.06f), onion));
        var eggWhite = Part(PrimitiveType.Cylinder, "Egg", surface.transform, new Vector3(0.08f, 0, -0.04f), new Vector3(0.17f, 0.008f, 0.17f), egg);
        Part(PrimitiveType.Sphere, "Yolk", eggWhite, new Vector3(0, 0.6f, 0), new Vector3(0.55f, 4f, 0.55f), yolk);
        floaters.Add(eggWhite);
        v.floaters = floaters.ToArray();
        v.splash = Splash(surface.transform, soupMat);
        v.steam = Steam(pot);
    }

    static ParticleSystem Splash(Transform parent, Material m)
    {
        var ps = NewParticles("Splash", parent, m);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
        main.gravityModifier = 1.1f;
        main.maxParticles = 400;
        var emission = ps.emission;
        emission.enabled = false;   // SoupVisual이 쏟은 양만큼 직접 뿌린다
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        r.mesh = temp.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(temp);
        return ps;
    }

    static ParticleSystem Steam(Transform pot)
    {
        var ps = NewParticles("Steam", pot, SteamMaterial());
        ps.transform.localPosition = new Vector3(0, 0.25f, 0);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.maxParticles = 60;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = 0.18f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        // 달릴 때 뒤로 너무 흩어지지 않게 오토바이 속도를 일부 물려받는다
        var inherit = ps.inheritVelocity;
        inherit.enabled = true;
        inherit.mode = ParticleSystemInheritVelocityMode.Initial;
        inherit.curve = 0.95f;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.25f), new GradientAlphaKey(0f, 1f) });
        color.color = g;
        return ps;
    }

    internal static ParticleSystem NewParticles(string name, Transform parent, Material m)
    {
        var ps = new GameObject(name).AddComponent<ParticleSystem>();
        ps.transform.SetParent(parent, false);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var shape = ps.shape;
        shape.enabled = false;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return ps;
    }

    static Material SteamMaterial()
    {
        const string texPath = Root + "/Art/Materials/SoftCircle.png", matPath = Root + "/Art/Materials/Proto_Steam.mat";
        if (!File.Exists(texPath))
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f);
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(1f, 0f, d)));
            }
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
        }
        var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        m.SetFloat("_Surface", 1f);   // 투명
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(m, matPath);
        return m;
    }

    /// <summary>속이 빈 냄비: 옆모습 선을 한 바퀴 돌려 만든다. 면마다 꼭짓점을 따로 둬서 각진 로우폴리로 보인다.</summary>
    static Mesh PotMesh()
    {
        const string path = Root + "/Art/Materials/Pot.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        const int seg = 16;
        var line = new[] { new Vector2(0, 0), new Vector2(0.28f, 0), new Vector2(0.34f, 0.08f), new Vector2(0.34f, 0.27f),
            new Vector2(0.3f, 0.27f), new Vector2(0.3f, 0.02f), new Vector2(0, 0.02f) };
        var v = new System.Collections.Generic.List<Vector3>();
        var t = new System.Collections.Generic.List<int>();
        for (int s = 0; s < seg; s++)
        for (int i = 0; i < line.Length - 1; i++)
        {
            Vector3 At(int step, Vector2 p) => Quaternion.Euler(0, 360f / seg * step, 0) * new Vector3(0, p.y, p.x);
            int b = v.Count;
            v.Add(At(s, line[i])); v.Add(At(s + 1, line[i])); v.Add(At(s + 1, line[i + 1])); v.Add(At(s, line[i + 1]));
            t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
        }
        mesh = new Mesh { name = "Pot" };
        mesh.SetVertices(v);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    internal static Order MakeOrder(string food, string customer, Vector3 shop, float yaw, Vector3 spot, float limit, float sensitivity, Color soup, bool rain = false)
    {
        var a = new GameObject("Shop - " + food).transform;
        a.SetPositionAndRotation(shop, Quaternion.Euler(0, yaw, 0));
        var b = new GameObject("Customer - " + customer).transform;
        b.position = spot;
        return new Order { food = food, customer = customer, shop = a, spot = b, timeLimit = limit, sensitivity = sensitivity, soupColor = soup, rain = rain };
    }

    internal static Transform BuildGoal(Vector3 pos)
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

    internal static void BuildUI(GameObject bike, Transform goal, ChaseCamera chase, Order[] orders)
    {
        // 웹에는 OS 폰트가 없어서, 이 폰트에 없는 글자(화살표, 가운뎃점, 줄임표)는 화면 글자에 쓰면 안 된다
        var font = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/Fonts/Jua-Regular.ttf");
        var rounded = UISprite("ui_rounded", 24);
        var dark = new Color(0.25f, 0.17f, 0.12f);
        var ink = new Color(0.17f, 0.08f, 0.15f, 0.72f);

        var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var c = canvasGo.transform;

        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

        Image Panel(RectTransform rt, Color color)
        {
            var i = rt.gameObject.AddComponent<Image>();
            i.sprite = rounded;
            i.type = Image.Type.Sliced;
            i.color = color;
            return i;
        }

        // 운전 중에 보이는 것. 시작 화면에서는 통째로 숨긴다
        var play = Rect("PlayHud", c, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // 국물 게이지 (왼쪽 위)
        var gaugeBg = Rect("SoupGauge", play, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -36), new Vector2(480, 64));
        Panel(gaugeBg, ink);
        // 게이지 폭은 안쪽 영역의 비율로 준다 (여백을 fill에 주면 0%에서 폭이 음수가 된다)
        var inner = Rect("Inner", gaugeBg, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-14, -14));
        inner.gameObject.AddComponent<RectMask2D>();
        var ghost = Rect("Ghost", inner, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Panel(ghost, new Color(1f, 0.93f, 0.8f, 0.85f));
        var fill = Rect("Fill", inner, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var fillImage = Panel(fill, Color.white);
        var soupText = Label("Label", gaugeBg, font, "국물 100%", 32, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var popup = Label("SpillPopup", play, font, "", 60, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -190), new Vector2(700, 80));
        var outline = popup.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.97f, 0.9f);
        outline.effectDistance = new Vector2(3f, -3f);
        var hud = canvasGo.AddComponent<SoupHud>();
        hud.soup = bike.GetComponent<SoupTank>();
        hud.gauge = gaugeBg;
        hud.fill = fill;
        hud.ghost = ghost;
        hud.fillImage = fillImage;
        hud.label = soupText;
        hud.popup = popup;

        // 밝은 노을 위에서도 읽히게 HUD 글자에 어두운 테두리를 준다
        void Readable(Text t)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.2f, 0.08f, 0.16f, 0.75f);
            o.effectDistance = new Vector2(2f, -2f);
        }
        var timeText = Label("Time", play, font, "", 64, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-44, -30), new Vector2(320, 80));
        var speedText = Label("Speed", play, font, "0 km/h", 56, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-44, 32), new Vector2(360, 80));
        var hintText = Label("Hint", play, font, "", 38, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-44, -112), new Vector2(700, 60));
        var warnText = Label("Warn", play, font, "", 60, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -270), new Vector2(900, 80));
        warnText.color = new Color(1f, 0.86f, 0.3f);
        var controls = Label("Controls", play, font, "W 가속   S 브레이크, 후진   A D 방향   Shift 살살   R 다시   Esc 멈춤", 26, TextAnchor.LowerLeft,
            Vector2.zero, Vector2.zero, new Vector2(40, 32), new Vector2(1000, 40));
        foreach (var t in new[] { soupText, timeText, speedText, hintText, warnText, controls }) Readable(t);

        // 목적지 화살표 (시간 왼쪽. 가운데 위는 신호등이 보이는 자리라 비워 둔다)
        var arrow = Rect("Arrow", play, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-270, -68), new Vector2(84, 84));
        arrow.pivot = new Vector2(0.5f, 0.5f);
        var arrowImage = arrow.gameObject.AddComponent<Image>();
        arrowImage.sprite = UISprite("ui_arrow", 0);
        arrowImage.color = new Color(0.45f, 1f, 0.62f);
        arrowImage.raycastTarget = false;
        var arrowLine = arrow.gameObject.AddComponent<Outline>();
        arrowLine.effectColor = new Color(0.1f, 0.2f, 0.16f, 0.85f);
        arrowLine.effectDistance = new Vector2(4f, -4f);

        Button Confirm(Transform card, out Text label, string text, float y = 40f, bool quiet = false)
        {
            var rt = Rect("Button", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, y), new Vector2(420, 84));
            var img = Panel(rt, quiet ? new Color(0.62f, 0.45f, 0.38f) : new Color(1f, 0.5f, 0.16f));
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            // Enter는 GameManager가 받는다. 버튼도 Enter에 반응하면 두 번 넘어간다
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            label = Label("Text", rt, font, text, 38, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return b;
        }

        // 주문 창 (왼쪽: 오토바이와 가게가 보이게)
        var order = Rect("OrderPanel", c, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(40, 0), new Vector2(690, 460));
        Panel(order, new Color(1f, 0.96f, 0.9f));
        var orderTitle = Label("Title", order, font, "", 56, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -24), new Vector2(0, 80));
        var orderBody = Label("Body", order, font, "", 36, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 14), new Vector2(-60, 215));
        var accept = Confirm(order, out _, "출발! (Enter)");

        // 결과 창
        var panel = Rect("ResultPanel", c, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        panel.gameObject.AddComponent<Image>().color = new Color(0.12f, 0.05f, 0.12f, 0.55f);
        var card = Rect("Card", panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 660));
        Panel(card, new Color(1f, 0.96f, 0.9f));
        var title = Label("Title", card, font, "", 68, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -30), new Vector2(0, 90));
        var body = Label("Body", card, font, "", 36, TextAnchor.MiddleCenter, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -60), new Vector2(-60, 280));
        var stars = new Image[5];
        for (int i = 0; i < stars.Length; i++)
        {
            var rt = Rect("Star", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2((i - 2) * 112, -190), new Vector2(108, 108));
            rt.pivot = new Vector2(0.5f, 0.5f);
            stars[i] = rt.gameObject.AddComponent<Image>();
            stars[i].sprite = UISprite("ui_star", 0);
        }
        var next = Confirm(card, out var nextLabel, "");
        foreach (var t in new[] { orderTitle, orderBody, title, body }) { t.color = dark; t.lineSpacing = 1.15f; }

        // 첫 주문 안내 (주문 창이 있던 왼쪽)
        var tip = Rect("Tutorial", c, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(40, 60), new Vector2(560, 150));
        Panel(tip, new Color(1f, 0.96f, 0.9f, 0.95f));
        var tipText = Label("Text", tip, font, "", 34, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-30, -20));

        // 시작 화면
        var titlePanel = Rect("TitlePanel", c, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(110, 40), new Vector2(860, 560));
        var logo = Label("Logo", titlePanel, font, "국물 배달\n대작전", 168, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        logo.lineSpacing = 0.95f;
        logo.color = new Color(1f, 0.95f, 0.86f);
        var logoLine = logo.gameObject.AddComponent<Outline>();
        logoLine.effectColor = new Color(0.55f, 0.16f, 0.1f);
        logoLine.effectDistance = new Vector2(5f, -5f);
        var logoShadow = logo.gameObject.AddComponent<Shadow>();
        logoShadow.effectColor = new Color(0.2f, 0.06f, 0.12f, 0.6f);
        logoShadow.effectDistance = new Vector2(0f, -14f);
        Readable(Label("Tagline", titlePanel, font, "식기 전에, 쏟기 전에!", 46, TextAnchor.LowerLeft, Vector2.zero, new Vector2(1, 0), new Vector2(8, 122), new Vector2(0, 60)));
        var start = Confirm(titlePanel, out _, "배달 시작! (Enter)", 0f);
        var startRect = (RectTransform)start.transform;
        startRect.anchorMin = startRect.anchorMax = startRect.pivot = Vector2.zero;
        startRect.anchoredPosition = new Vector2(8, 10);

        // 일시정지
        var pausePanel = Rect("PausePanel", c, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        pausePanel.gameObject.AddComponent<Image>().color = new Color(0.12f, 0.05f, 0.12f, 0.55f);
        var pauseCard = Rect("Card", pausePanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560, 690));
        Panel(pauseCard, new Color(1f, 0.96f, 0.9f));
        var pauseTitle = Label("Title", pauseCard, font, "잠깐 쉬기", 60, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -28), new Vector2(0, 90));

        var gm = new GameObject("GameManager").AddComponent<GameManager>();
        new GameObject("RenderQuality").AddComponent<RenderQuality>();   // 웹 페이지가 이름으로 찾는다
        var sound = AudioBuilder.Build(gm);
        var pause = gm.gameObject.AddComponent<PauseMenu>();
        pause.gm = gm;
        pause.sound = sound;
        pause.panel = pausePanel.gameObject;
        pause.resume = Confirm(pauseCard, out _, "계속하기 (Esc)", 460f);
        pause.retry = Confirm(pauseCard, out _, "이 주문 다시", 358f);
        pause.title = Confirm(pauseCard, out _, "처음 화면으로", 256f);
        pause.music = Confirm(pauseCard, out pause.musicLabel, "", 142f, true);
        pause.effects = Confirm(pauseCard, out pause.effectsLabel, "", 40f, true);
        var tutorial = gm.gameObject.AddComponent<Tutorial>();
        tutorial.gm = gm;
        tutorial.panel = tip.gameObject;
        tutorial.text = tipText;
        tutorial.bumps = System.Array.FindAll(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None), t => t.name == "Bump");
        foreach (var t in new[] { tipText, pauseTitle }) { t.color = dark; t.lineSpacing = 1.15f; }
        tip.gameObject.SetActive(false);
        pausePanel.gameObject.SetActive(false);

        var titleCam = new GameObject("Title Camera");
        var titleLens = titleCam.AddComponent<CinemachineCamera>();
        titleLens.Priority = 10;
        titleLens.Lens.FieldOfView = 46f;
        titleLens.Lens.FarClipPlane = 400f;
        titleCam.AddComponent<TitleCamera>().bike = bike.transform;
        gm.titleOnly = new[] { titlePanel.gameObject, titleCam };
        gm.playHud = play.gameObject;
        gm.startButton = start;
        gm.bike = bike.GetComponent<BikeController>();
        gm.soup = bike.GetComponent<SoupTank>();
        gm.soupVisual = bike.GetComponentInChildren<SoupVisual>();
        gm.chase = chase;
        gm.goal = goal;
        gm.orders = orders;
        gm.timeText = timeText;
        gm.speedText = speedText;
        gm.hintText = hintText;
        gm.warnText = warnText;
        gm.arrow = arrow;
        gm.orderPanel = order.gameObject;
        gm.orderTitle = orderTitle;
        gm.orderBody = orderBody;
        gm.acceptButton = accept;
        gm.resultPanel = panel.gameObject;
        gm.resultTitle = title;
        gm.resultBody = body;
        gm.stars = stars;
        gm.nextLabel = nextLabel;
        gm.nextButton = next;
        panel.gameObject.SetActive(false);
    }

    static Sprite UISprite(string name, int border)
    {
        string path = $"{Root}/Art/Textures/{name}.png";
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (imp.textureType != TextureImporterType.Sprite)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spriteBorder = Vector4.one * border;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ---- 도우미 ----

    internal static T LoadOrCreate<T>(string path) where T : ScriptableObject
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

    internal static Material Mat(string name, Color color, float smoothness = 0.25f)
    {
        string path = $"{Root}/Art/Materials/Proto_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    internal static void Visual(GameObject go) => Object.DestroyImmediate(go.GetComponent<Collider>());

    /// <summary>
    /// 도로를 가로지르는 과속방지턱: 8° 경사로 두 개 (꼭대기 약 0.2m). yaw 0 = 남북 도로용.
    /// 둥근 막대는 바퀴가 연석처럼 걸려 속도와 상관없이 크게 튀어서 경사로로 만든다.
    /// </summary>
    internal static void Bump(Transform parent, Vector3 pos, float yaw, Material m)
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

    internal static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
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

    /// <summary>이 크기(m)보다 작은 부품은 그림자를 만들지 않는다. 부품마다 그림자까지 그리면 웹에서 무겁다.</summary>
    internal static void NoSmallShadows(Transform t, float size)
    {
        foreach (var r in t.GetComponentsInChildren<Renderer>())
            if (Mathf.Max(r.bounds.size.x, r.bounds.size.y, r.bounds.size.z) < size) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    internal static void SetLayer(Transform t, int layer)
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
}
