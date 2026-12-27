using System.IO;
using Gukmul;
using UnityEditor;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>오토바이, 카메라, HUD를 코드로 만든다. TownSceneBuilder가 동네를 만든 뒤에 부른다.</summary>
public static class GameplayBuilder
{
    internal const string Root = "Assets/_Project";
    internal const int IgnoreRaycastLayer = 2;

    /// <summary>오토바이, 카메라, HUD, 게임 규칙.</summary>
    internal static (GameObject bike, Camera cam) BuildGameplay(Transform start, Food[] foods, Customer[] customers, System.Func<BikeController, Beacon[]> makeBeacons)
    {
        var bike = BuildBike(start.position, LoadOrCreate<BikeTuning>(Root + "/Settings/BikeTuning.asset"),
            LoadOrCreate<SoupTuning>(Root + "/Settings/SoupTuning.asset"));

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.farClipPlane = 400f;
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<CinemachineBrain>().UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
        var chase = BuildChaseCamera(bike);
        camGo.transform.SetPositionAndRotation(chase.position, chase.rotation);

        BuildUI(bike, makeBeacons(bike.GetComponent<BikeController>()), chase.GetComponent<ChaseCamera>(), foods, customers, start);
        return (bike, cam);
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

    internal static void BuildUI(GameObject bike, Beacon[] beacons, ChaseCamera chase, Food[] foods, Customer[] customers, Transform start)
    {
        // 웹에는 OS 폰트가 없어서, 이 폰트에 없는 글자(화살표, 가운뎃점, 줄임표)는 화면 글자에 쓰면 안 된다
        var font = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/Fonts/Jua-Regular.ttf");
        var rounded = UISprite("ui_rounded", 24);
        var dark = new Color(0.25f, 0.17f, 0.12f);
        var ink = new Color(0.17f, 0.08f, 0.15f, 0.72f);
        var paper = new Color(1f, 0.96f, 0.9f);
        Vector2 middle = new(0.5f, 0.5f), topLeft = new(0, 1), top = new(0.5f, 1), topRight = Vector2.one, bottomRight = new(1, 0), bottom = new(0.5f, 0);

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
            i.raycastTarget = false;
            return i;
        }
        Text Words(string name, Transform parent, string text, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 rect, bool line = true)
        {
            var t = Label(name, parent, font, text, size, align, anchor, anchor, pos, rect);
            if (!line) { t.color = dark; t.lineSpacing = 1.12f; return t; }
            // 밝은 노을 위에서도 읽히게 HUD 글자에 어두운 테두리를 준다
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.2f, 0.08f, 0.16f, 0.8f);
            o.effectDistance = new Vector2(2.5f, -2.5f);
            return t;
        }
        // 줄어드는 막대. 폭은 안쪽 영역의 비율로 준다 (여백을 fill에 주면 0%에서 폭이 음수가 된다)
        RectTransform Bar(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color, float pad, out RectTransform back, out Image image)
        {
            back = Rect(name, parent, anchor, anchor, pos, size);
            Panel(back, ink);
            var inner = Rect("Inner", back, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-pad, -pad));
            inner.gameObject.AddComponent<RectMask2D>();
            var fill = Rect("Fill", inner, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            image = Panel(fill, color);
            return fill;
        }
        Button Confirm(Transform card, out Text label, string text, float y = 40f, bool quiet = false)
        {
            var rt = Rect("Button", card, bottom, bottom, new Vector2(0, y), new Vector2(420, 84));
            var img = Panel(rt, quiet ? new Color(0.62f, 0.45f, 0.38f) : new Color(1f, 0.5f, 0.16f));
            img.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            // Enter는 GameManager가 받는다. 버튼도 Enter에 반응하면 두 번 넘어간다
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            label = Label("Text", rt, font, text, 38, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return b;
        }
        RectTransform Card(string name, Vector2 size, out GameObject panel)
        {
            var back = Rect(name, c, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            back.gameObject.AddComponent<Image>().color = new Color(0.12f, 0.05f, 0.12f, 0.55f);
            var card = Rect("Card", back, middle, middle, Vector2.zero, size);
            Panel(card, paper);
            panel = back.gameObject;
            return card;
        }

        var gm = new GameObject("GameManager").AddComponent<GameManager>();
        var tricks = gm.gameObject.AddComponent<Tricks>();
        tricks.gm = gm;
        gm.tricks = tricks;

        // ---- 영업 중 화면 ----
        var play = Rect("PlayHud", c, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var hud = canvasGo.AddComponent<Hud>();
        hud.gm = gm;

        // 주문 표시 4개 (가게 3, 손님 1). 다른 글자보다 뒤에 그린다
        var orange = new Color(1f, 0.52f, 0.16f);
        var green = new Color(0.2f, 0.72f, 0.42f);
        hud.markers = new Marker[4];
        for (int i = 0; i < 4; i++)
        {
            var color = i < 3 ? orange : green;
            var root = Rect("Marker", play, middle, middle, Vector2.zero, new Vector2(310, 88));
            Panel(root, new Color(color.r, color.g, color.b, 0.92f));
            var arrow = Rect("Arrow", root, middle, middle, Vector2.zero, new Vector2(40, 40));
            var img = arrow.gameObject.AddComponent<Image>();
            img.sprite = UISprite("ui_arrow", 0);
            img.color = color;
            img.raycastTarget = false;
            hud.markers[i] = new Marker
            {
                root = root, arrow = arrow,
                title = Label("Title", root, font, "", 34, TextAnchor.MiddleCenter, middle, middle, new Vector2(0, 17), new Vector2(300, 44)),
                detail = Label("Detail", root, font, "", 25, TextAnchor.MiddleCenter, middle, middle, new Vector2(0, -21), new Vector2(300, 34)),
            };
        }

        // 시간 (가운데 위)
        var clockBack = Rect("Clock", play, top, top, new Vector2(0, -24), new Vector2(190, 112));
        Panel(clockBack, ink);
        hud.clock = Words("Time", clockBack, "60", 84, TextAnchor.MiddleCenter, middle, Vector2.zero, new Vector2(190, 110));
        hud.clockPop = Words("Added", play, "", 52, TextAnchor.MiddleLeft, top, new Vector2(225, -46), new Vector2(230, 70));
        hud.clockPop.color = new Color(0.55f, 1f, 0.6f);

        // 돈과 목표 (오른쪽 위)
        hud.money = Words("Money", play, "0원", 64, TextAnchor.UpperRight, topRight, new Vector2(-40, -22), new Vector2(500, 76));
        hud.goalFill = Bar("Goal", play, topRight, new Vector2(-40, -102), new Vector2(340, 28), new Color(1f, 0.78f, 0.24f), 8, out _, out _);
        hud.goal = Words("GoalText", play, "", 30, TextAnchor.UpperRight, topRight, new Vector2(-40, -136), new Vector2(400, 40));

        // 실은 음식 (왼쪽 위): 국물과 따뜻함
        var carry = Rect("OrderCard", play, topLeft, topLeft, new Vector2(36, -28), new Vector2(480, 236));
        hud.orderCard = carry.gameObject;
        hud.orderText = Words("Order", carry, "", 36, TextAnchor.UpperLeft, topLeft, new Vector2(8, 0), new Vector2(560, 92));
        var soupFill = Bar("SoupGauge", carry, topLeft, new Vector2(0, -98), new Vector2(480, 62), Color.white, 14, out var gauge, out var soupImage);
        var ghost = Rect("Ghost", soupFill.parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Panel(ghost, new Color(1f, 0.93f, 0.8f, 0.85f));
        ghost.SetAsFirstSibling();
        var soupText = Words("Label", gauge, "국물 100%", 32, TextAnchor.MiddleCenter, middle, Vector2.zero, new Vector2(480, 60));
        hud.warmFill = Bar("Warmth", carry, topLeft, new Vector2(0, -168), new Vector2(480, 40), new Color(1f, 0.55f, 0.2f), 10, out var warmBack, out hud.warmImage);
        Words("Label", warmBack, "따뜻함", 24, TextAnchor.MiddleCenter, middle, Vector2.zero, new Vector2(400, 40));

        var popup = Label("SpillPopup", play, font, "", 56, TextAnchor.MiddleCenter, top, top, new Vector2(0, -150), new Vector2(700, 80));
        var outline = popup.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.97f, 0.9f);
        outline.effectDistance = new Vector2(3f, -3f);
        var soupHud = canvasGo.AddComponent<SoupHud>();
        soupHud.soup = bike.GetComponent<SoupTank>();
        soupHud.gauge = gauge;
        soupHud.fill = soupFill;
        soupHud.ghost = ghost;
        soupHud.fillImage = soupImage;
        soupHud.label = soupText;
        soupHud.popup = popup;

        // 속도와 부스터 (오른쪽 아래)
        hud.speed = Words("Speed", play, "0", 96, TextAnchor.LowerRight, bottomRight, new Vector2(-124, 78), new Vector2(300, 110));
        Words("Unit", play, "km/h", 34, TextAnchor.LowerRight, bottomRight, new Vector2(-40, 94), new Vector2(100, 44));
        hud.boostFill = Bar("Boost", play, bottomRight, new Vector2(-40, 34), new Vector2(360, 44), Color.white, 10, out var boostBack, out hud.boostImage);
        Words("Label", boostBack, "부스터 (Shift)", 25, TextAnchor.MiddleCenter, middle, Vector2.zero, new Vector2(360, 40));

        // 콤보 (오른쪽 가운데)
        var right = new Vector2(1, 0.5f);
        hud.combo = Words("Combo", play, "", 66, TextAnchor.MiddleRight, right, new Vector2(-40, 190), new Vector2(560, 84));
        hud.combo.color = new Color(1f, 0.82f, 0.3f);
        hud.comboFill = Bar("ComboTime", play, right, new Vector2(-40, 136), new Vector2(300, 18), new Color(1f, 0.82f, 0.3f), 6, out var comboBack, out _);
        hud.comboBar = comboBack.gameObject;
        hud.trick = Words("Trick", play, "", 42, TextAnchor.MiddleRight, right, new Vector2(-40, 86), new Vector2(700, 60));
        hud.banner = Words("Banner", play, "", 68, TextAnchor.MiddleCenter, top, new Vector2(0, -240), new Vector2(1200, 90));

        // 작은 지도 (왼쪽 아래)
        const float mapScale = 1.55f;
        var map = Rect("Map", play, Vector2.zero, Vector2.zero, new Vector2(36, 34), hud.mapSize * mapScale);
        Panel(map, new Color(0.17f, 0.08f, 0.15f, 0.78f));
        hud.map = map;
        void Road(float x0, float z0, float x1, float z1, Color color)
        {
            Vector2 a = (new Vector2(x0, z0) - hud.mapOrigin) * mapScale, b = (new Vector2(x1, z1) - hud.mapOrigin) * mapScale;
            var i = Rect("Road", map, Vector2.zero, Vector2.zero, a, b - a).gameObject.AddComponent<Image>();
            i.color = color;
            i.raycastTarget = false;
        }
        var alley = new Color(0.95f, 0.75f, 0.6f, 0.32f);
        foreach (float z in new[] { 40f, 120f }) Road(4, z - 2.4f, 116, z + 2.4f, alley);
        Road(88, 4, 92, 76, alley);
        var roadColor = new Color(1f, 0.92f, 0.86f, 0.55f);
        foreach (float x in Streets.X) Road(x - 4.4f, -4.4f, x + 4.4f, 164.4f, roadColor);
        foreach (float z in new[] { 0f, 80f, 160f }) foreach (float x in new[] { 4.4f, 64.4f }) Road(x, z - 4.4f, x + 51.2f, z + 4.4f, roadColor);
        for (int i = 0; i < 4; i++)
        {
            var blip = Rect("Blip", map, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one * 24);
            blip.pivot = middle;
            Panel(blip, i < 3 ? orange : new Color(0.3f, 0.95f, 0.5f));
            hud.markers[i].blip = blip;
        }
        hud.mapBike = Rect("Me", map, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one * 34);
        hud.mapBike.pivot = middle;
        var me = hud.mapBike.gameObject.AddComponent<Image>();
        me.sprite = UISprite("ui_arrow", 0);
        me.raycastTarget = false;
        Words("Controls", play, "W 가속   S 브레이크   A D 방향   Space 드리프트   Shift 부스터   R 길로   Esc 멈춤", 25, TextAnchor.LowerCenter, bottom, new Vector2(0, 24), new Vector2(1000, 40));

        // 손님 한마디 (지도 옆)
        var bubble = Rect("Bubble", play, Vector2.zero, Vector2.zero, new Vector2(290, 120), new Vector2(400, 128));
        Panel(bubble, paper);
        hud.bubble = bubble.gameObject;
        hud.bubbleText = Words("Text", bubble, "", 34, TextAnchor.MiddleCenter, middle, Vector2.zero, new Vector2(380, 116), false);

        var route = new GameObject("RouteLine").AddComponent<LineRenderer>();
        route.sharedMaterial = LineMaterial();
        route.widthMultiplier = 0.75f;
        route.alignment = LineAlignment.TransformZ;
        route.transform.rotation = Quaternion.Euler(90, 0, 0);
        route.numCornerVertices = 4;
        route.shadowCastingMode = ShadowCastingMode.Off;
        route.startColor = route.endColor = new Color(0.35f, 1f, 0.55f, 0.5f);
        hud.route = route;

        // ---- 영업 준비 ----
        var ready = Card("ReadyPanel", new Vector2(1240, 800), out gm.readyPanel);
        gm.readyTitle = Words("Title", ready, "", 64, TextAnchor.MiddleCenter, top, new Vector2(0, -26), new Vector2(1100, 84), false);
        gm.readyBody = Words("Body", ready, "", 36, TextAnchor.UpperCenter, top, new Vector2(0, -122), new Vector2(1140, 150), false);
        gm.readyMoney = Words("Money", ready, "", 38, TextAnchor.MiddleCenter, top, new Vector2(0, -286), new Vector2(900, 50), false);
        gm.readyMoney.color = new Color(0.82f, 0.36f, 0.08f);
        gm.upgradeButtons = new Button[4];
        gm.upgradeLabels = new Text[4];
        for (int i = 0; i < 4; i++)
        {
            var rt = Rect("Upgrade", ready, top, top, new Vector2(i % 2 == 0 ? -290 : 290, -350 - i / 2 * 158), new Vector2(560, 142));
            var img = Panel(rt, new Color(0.99f, 0.86f, 0.68f));
            img.raycastTarget = true;
            var b = gm.upgradeButtons[i] = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = b.colors;
            colors.disabledColor = new Color(0.86f, 0.86f, 0.86f, 0.75f);
            b.colors = colors;
            gm.upgradeLabels[i] = Words("Text", rt, "", 32, TextAnchor.MiddleCenter, middle, Vector2.zero, new Vector2(540, 134), false);
        }
        gm.goButton = Confirm(ready, out _, "영업 시작! (Enter)", 26f);

        // ---- 정산 ----
        var card = Card("ResultPanel", new Vector2(860, 740), out gm.resultPanel);
        gm.resultTitle = Words("Title", card, "", 64, TextAnchor.MiddleCenter, top, new Vector2(0, -30), new Vector2(820, 90), false);
        gm.resultBody = Words("Body", card, "", 35, TextAnchor.MiddleCenter, middle, new Vector2(0, -62), new Vector2(820, 300), false);
        gm.stars = new Image[5];
        for (int i = 0; i < gm.stars.Length; i++)
        {
            var rt = Rect("Star", card, top, top, new Vector2((i - 2) * 112, -190), new Vector2(108, 108));
            rt.pivot = middle;
            gm.stars[i] = rt.gameObject.AddComponent<Image>();
            gm.stars[i].sprite = UISprite("ui_star", 0);
        }
        gm.nextButton = Confirm(card, out gm.nextLabel, "");

        // 첫날 안내 (왼쪽 가운데)
        var tip = Rect("Tutorial", c, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(36, 110), new Vector2(690, 124));
        Panel(tip, new Color(1f, 0.96f, 0.9f, 0.95f));
        var tipText = Words("Text", tip, "", 34, TextAnchor.MiddleCenter, middle, Vector2.zero, new Vector2(670, 116), false);

        // ---- 시작 화면 ----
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
        Words("Tagline", titlePanel, "식기 전에, 쏟기 전에!", 46, TextAnchor.LowerLeft, Vector2.zero, new Vector2(8, 122), new Vector2(800, 60));
        gm.titleBest = Words("Best", titlePanel, "", 32, TextAnchor.UpperLeft, Vector2.zero, new Vector2(8, -56), new Vector2(1000, 44));
        gm.startButton = Confirm(titlePanel, out _, "영업 준비! (Enter)", 0f);
        var startRect = (RectTransform)gm.startButton.transform;
        startRect.anchorMin = startRect.anchorMax = startRect.pivot = Vector2.zero;
        startRect.anchoredPosition = new Vector2(8, 10);

        // ---- 일시정지 ----
        var pauseCard = Card("PausePanel", new Vector2(560, 690), out var pausePanel);
        Words("Title", pauseCard, "잠깐 쉬기", 60, TextAnchor.MiddleCenter, top, new Vector2(0, -28), new Vector2(500, 90), false);

        new GameObject("RenderQuality").AddComponent<RenderQuality>();   // 웹 페이지가 이름으로 찾는다
        var sound = AudioBuilder.Build(gm);
        var pause = gm.gameObject.AddComponent<PauseMenu>();
        pause.gm = gm;
        pause.sound = sound;
        pause.panel = pausePanel;
        pause.resume = Confirm(pauseCard, out _, "계속하기 (Esc)", 460f);
        pause.retry = Confirm(pauseCard, out _, "오늘 다시 시작", 358f);
        pause.title = Confirm(pauseCard, out _, "처음 화면으로", 256f);
        pause.music = Confirm(pauseCard, out pause.musicLabel, "", 142f, true);
        pause.effects = Confirm(pauseCard, out pause.effectsLabel, "", 40f, true);
        var tutorial = gm.gameObject.AddComponent<Tutorial>();
        tutorial.gm = gm;
        tutorial.panel = tip.gameObject;
        tutorial.text = tipText;

        var titleCam = new GameObject("Title Camera");
        var titleLens = titleCam.AddComponent<CinemachineCamera>();
        titleLens.Priority = 10;
        titleLens.Lens.FieldOfView = 46f;
        titleLens.Lens.FarClipPlane = 400f;
        titleCam.AddComponent<TitleCamera>().bike = bike.transform;
        gm.titleOnly = new[] { titlePanel.gameObject, titleCam };
        gm.playHud = play.gameObject;
        gm.bike = bike.GetComponent<BikeController>();
        gm.soup = bike.GetComponent<SoupTank>();
        gm.soupVisual = bike.GetComponentInChildren<SoupVisual>();
        gm.pot = gm.soupVisual.transform.parent.gameObject;
        gm.chase = chase;
        gm.start = start;
        gm.foods = foods;
        gm.customers = customers;
        gm.shopBeacons = new[] { beacons[0], beacons[1], beacons[2] };
        gm.customerBeacon = beacons[3];
        BuildEffects(gm, bike.transform);
        foreach (var g in new[] { tip.gameObject, pausePanel, gm.resultPanel, gm.readyPanel, bubble.gameObject }) g.SetActive(false);
    }

    /// <summary>불꽃, 연기, 불길, 속도선, 동전, 바퀴 자국</summary>
    static void BuildEffects(GameManager gm, Transform bike)
    {
        var fx = gm.gameObject.AddComponent<BikeEffects>();
        fx.gm = gm;
        var soft = TownSceneBuilder.Additive("Spark", null, Color.white);
        ParticleSystem Make(string name, Transform parent, Vector3 at, Material m, float life, float speed, Vector2 size, int max, float gravity = 0f, float cone = 25f)
        {
            var ps = NewParticles(name, parent, m);
            ps.transform.localPosition = at;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.maxParticles = max;
            main.gravityModifier = gravity;
            var e = ps.emission;
            e.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = cone;
            shape.radius = 0.12f;
            return ps;
        }
        void Shrink(ParticleSystem ps, float from, float to)
        {
            var s = ps.sizeOverLifetime;
            s.enabled = true;
            s.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, to));
        }

        fx.sparks = Make("Sparks", bike, new Vector3(0, 0.12f, -0.75f), soft, 0.45f, 6.5f, new Vector2(0.06f, 0.16f), 160, 0.8f, 38f);
        fx.sparks.transform.localRotation = Quaternion.Euler(-145f, 0, 0);
        var stretch = fx.sparks.GetComponent<ParticleSystemRenderer>();
        stretch.renderMode = ParticleSystemRenderMode.Stretch;
        stretch.lengthScale = 1.6f;
        stretch.velocityScale = 0.04f;
        Shrink(fx.sparks, 1f, 0.2f);

        fx.smoke = Make("Smoke", bike, new Vector3(0, 0.15f, -0.7f), SteamMaterial(), 0.8f, 1.4f, new Vector2(0.45f, 0.85f), 70);
        fx.smoke.transform.localRotation = Quaternion.Euler(-120f, 0, 0);
        var smoke = fx.smoke.main;
        smoke.startColor = new Color(1f, 0.92f, 0.88f, 0.26f);
        Shrink(fx.smoke, 0.6f, 1.9f);
        Fade(fx.smoke);

        fx.flame = Make("BoostFlame", gm.bike.visual, new Vector3(0.23f, 0.36f, -0.85f), soft, 0.3f, 6f, new Vector2(0.35f, 0.65f), 60, 0f, 7f);
        fx.flame.transform.localRotation = Quaternion.Euler(0, 180, 0);
        var flame = fx.flame.main;
        flame.simulationSpace = ParticleSystemSimulationSpace.Local;
        flame.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.5f, 0.12f), new Color(0.4f, 0.75f, 1f));
        Shrink(fx.flame, 1f, 0.1f);

        // 카메라 앞 둘레에서 카메라 쪽으로 스쳐 가는 선
        fx.wind = Make("Wind", null, Vector3.zero, soft, 0.35f, -34f, new Vector2(0.03f, 0.06f), 60);
        var windMain = fx.wind.main;
        windMain.simulationSpace = ParticleSystemSimulationSpace.Local;
        windMain.startColor = new Color(1f, 0.95f, 0.9f, 0.55f);
        var ringShape = fx.wind.shape;
        ringShape.angle = 0f;
        ringShape.radius = 6.5f;
        ringShape.radiusThickness = 0.35f;
        var lines = fx.wind.GetComponent<ParticleSystemRenderer>();
        lines.renderMode = ParticleSystemRenderMode.Stretch;
        lines.velocityScale = 0.06f;

        fx.coins = Make("Coins", bike, new Vector3(0, 1.2f, 0), Mat("Coin", new Color(1f, 0.78f, 0.2f), 0.7f), 1f, 6f, new Vector2(0.14f, 0.22f), 60, 1.6f, 32f);
        fx.coins.transform.localRotation = Quaternion.Euler(-90, 0, 0);
        BikeModel.Emit(Mat("Coin", new Color(1f, 0.78f, 0.2f), 0.7f), null, new Color(0.25f, 0.13f, 0.01f));
        var coin = fx.coins.GetComponent<ParticleSystemRenderer>();
        coin.renderMode = ParticleSystemRenderMode.Mesh;
        coin.mesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        var coinMain = fx.coins.main;
        coinMain.startSize3D = true;
        coinMain.startSizeX = coinMain.startSizeZ = 0.17f;
        coinMain.startSizeY = 0.018f;
        coinMain.startRotation3D = true;
        coinMain.startRotationX = coinMain.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);

        var skid = new GameObject("Skid").AddComponent<TrailRenderer>();
        skid.transform.SetParent(bike, false);
        skid.transform.localPosition = new Vector3(0, 0.05f, -0.65f);
        skid.transform.localRotation = Quaternion.Euler(90, 0, 0);
        skid.alignment = LineAlignment.TransformZ;
        skid.time = 3.5f;
        skid.widthMultiplier = 0.17f;
        skid.minVertexDistance = 0.35f;
        skid.sharedMaterial = LineMaterial();
        skid.startColor = new Color(0.08f, 0.05f, 0.09f, 0.55f);
        skid.endColor = new Color(0.08f, 0.05f, 0.09f, 0f);
        skid.shadowCastingMode = ShadowCastingMode.Off;
        skid.emitting = false;
        fx.skid = skid;
    }

    static void Fade(ParticleSystem ps)
    {
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        color.color = g;
    }

    /// <summary>정점 색을 그대로 쓰는 반투명 선 (길 안내, 바퀴 자국)</summary>
    static Material LineMaterial()
    {
        const string path = Root + "/Art/Materials/Line.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(SteamMaterial());
        m.SetTexture("_BaseMap", null);
        AssetDatabase.CreateAsset(m, path);
        return m;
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
