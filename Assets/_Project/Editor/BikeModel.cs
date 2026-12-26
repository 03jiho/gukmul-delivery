using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static PrototypeSceneBuilder;

/// <summary>배달 스쿠터와 배달원. 모서리가 둥근 상자와 기본 도형을 조합한다 (Kenney 팩에는 오토바이가 없다).</summary>
static class BikeModel
{
    const string MeshPath = Root + "/Art/Materials/BikeMeshes.asset";

    public static void Build(Transform v)
    {
        var red = Mat("BikeRed", new Color(0.9f, 0.25f, 0.2f), 0.6f);
        var cream = Mat("BikeCream", new Color(1f, 0.93f, 0.8f), 0.5f);
        var tire = Mat("Tire", new Color(0.13f, 0.12f, 0.15f));
        var metal = Mat("Metal", new Color(0.72f, 0.72f, 0.76f), 0.6f);
        var jacket = Mat("Rider", new Color(0.2f, 0.42f, 0.62f));
        var pants = Mat("Pants", new Color(0.24f, 0.24f, 0.36f));
        var skin = Mat("Skin", new Color(1f, 0.8f, 0.64f));
        var helmet = Mat("Helmet", new Color(1f, 0.8f, 0.22f), 0.65f);
        var box = Mat("DeliveryBox", new Color(1f, 0.55f, 0.16f), 0.35f);
        var headGlow = Glow("HeadLamp", new Color(1f, 0.9f, 0.65f), 3f);
        var tailGlow = Glow("TailLamp", new Color(1f, 0.12f, 0.08f), 2.2f);

        // 차체
        Rounded("Floor", v, new Vector3(0, 0.42f, 0.12f), new Vector3(0.36f, 0.14f, 0.7f), 0.05f, cream);
        Rounded("RearBody", v, new Vector3(0, 0.62f, -0.42f), new Vector3(0.4f, 0.4f, 0.8f), 0.14f, red);
        Rounded("Seat", v, new Vector3(0, 0.86f, -0.24f), new Vector3(0.34f, 0.12f, 0.56f), 0.05f, tire);
        Rounded("Shield", v, new Vector3(0, 0.76f, 0.5f), new Vector3(0.46f, 0.72f, 0.14f), 0.06f, red, -14f);
        Rounded("ShieldInner", v, new Vector3(0, 0.74f, 0.43f), new Vector3(0.34f, 0.56f, 0.08f), 0.035f, cream, -14f);
        Rounded("Handlebar", v, new Vector3(0, 1.13f, 0.48f), new Vector3(0.74f, 0.07f, 0.07f), 0.03f, tire);
        Rounded("HeadCowl", v, new Vector3(0, 1.12f, 0.54f), new Vector3(0.28f, 0.2f, 0.2f), 0.08f, red);
        Part(PrimitiveType.Sphere, "HeadLamp", v, new Vector3(0, 1.12f, 0.64f), new Vector3(0.17f, 0.15f, 0.08f), headGlow);
        Rounded("TailLamp", v, new Vector3(0, 0.68f, -0.83f), new Vector3(0.3f, 0.08f, 0.05f), 0.02f, tailGlow);
        Rounded("Plate", v, new Vector3(0, 0.53f, -0.84f), new Vector3(0.2f, 0.13f, 0.02f), 0.008f, cream);
        Part(PrimitiveType.Cylinder, "Fork", v, new Vector3(0, 0.55f, 0.62f), new Vector3(0.07f, 0.28f, 0.07f), metal).localRotation = Quaternion.Euler(-14, 0, 0);
        var exhaust = Part(PrimitiveType.Capsule, "Exhaust", v, new Vector3(0.23f, 0.36f, -0.55f), new Vector3(0.11f, 0.26f, 0.11f), metal);
        exhaust.localRotation = Quaternion.Euler(82, 0, 0);
        foreach (float z in new[] { 0.68f, -0.62f })
        {
            Part(PrimitiveType.Cylinder, "Wheel", v, new Vector3(0, 0.3f, z), new Vector3(0.6f, 0.075f, 0.6f), tire).localRotation = Quaternion.Euler(0, 0, 90);
            Part(PrimitiveType.Cylinder, "Hub", v, new Vector3(0, 0.3f, z), new Vector3(0.32f, 0.085f, 0.32f), cream).localRotation = Quaternion.Euler(0, 0, 90);
        }
        Rounded("FrontFender", v, new Vector3(0, 0.57f, 0.68f), new Vector3(0.22f, 0.12f, 0.5f), 0.055f, red);
        foreach (float x in new[] { -1f, 1f })
        {
            Part(PrimitiveType.Cylinder, "MirrorStem", v, new Vector3(x * 0.3f, 1.25f, 0.47f), new Vector3(0.02f, 0.11f, 0.02f), metal);
            Rounded("Mirror", v, new Vector3(x * 0.33f, 1.38f, 0.47f), new Vector3(0.17f, 0.11f, 0.03f), 0.014f, tire);
            Limb("Arm", v, new Vector3(x * 0.2f, 1.42f, -0.1f), new Vector3(x * 0.29f, 1.16f, 0.4f), 0.13f, jacket);
            Part(PrimitiveType.Sphere, "Glove", v, new Vector3(x * 0.3f, 1.16f, 0.45f), Vector3.one * 0.13f, cream);
            Limb("Thigh", v, new Vector3(x * 0.11f, 0.96f, -0.18f), new Vector3(x * 0.15f, 0.88f, 0.22f), 0.17f, pants);
            Limb("Shin", v, new Vector3(x * 0.15f, 0.88f, 0.22f), new Vector3(x * 0.14f, 0.54f, 0.2f), 0.14f, pants);
            Rounded("Shoe", v, new Vector3(x * 0.14f, 0.52f, 0.27f), new Vector3(0.12f, 0.09f, 0.25f), 0.04f, cream);
        }

        // 배달원
        Rounded("Torso", v, new Vector3(0, 1.22f, -0.14f), new Vector3(0.42f, 0.58f, 0.3f), 0.14f, jacket, 6f);
        Rounded("VestStripe", v, new Vector3(0, 1.24f, -0.15f), new Vector3(0.435f, 0.07f, 0.315f), 0.03f, Glow("Reflector", new Color(1f, 0.92f, 0.55f), 0.5f), 6f);
        Part(PrimitiveType.Sphere, "Face", v, new Vector3(0, 1.68f, 0.03f), Vector3.one * 0.3f, skin);
        Part(PrimitiveType.Sphere, "Helmet", v, new Vector3(0, 1.75f, -0.03f), new Vector3(0.42f, 0.4f, 0.44f), helmet);
        Part(PrimitiveType.Sphere, "HelmetStripe", v, new Vector3(0, 1.755f, -0.03f), new Vector3(0.1f, 0.415f, 0.455f), cream);

        // 배달통
        Rounded("DeliveryBox", v, new Vector3(0, 1.03f, -0.7f), new Vector3(0.64f, 0.44f, 0.54f), 0.06f, box);
        Rounded("BoxBand", v, new Vector3(0, 1.17f, -0.7f), new Vector3(0.66f, 0.05f, 0.56f), 0.02f, cream);

        var lamp = new GameObject("HeadLight").AddComponent<Light>();
        lamp.transform.SetParent(v, false);
        lamp.transform.localPosition = new Vector3(0, 1.12f, 0.75f);
        lamp.transform.localRotation = Quaternion.Euler(9, 0, 0);
        lamp.type = LightType.Spot;
        lamp.color = new Color(1f, 0.86f, 0.6f);
        lamp.intensity = 14f;
        lamp.range = 24f;
        lamp.spotAngle = 62f;
        lamp.innerSpotAngle = 20f;
    }

    internal static Material Glow(string name, Color color, float strength)
    {
        var m = Mat(name, color);
        Emit(m, null, color * strength);
        return m;
    }

    internal static void Emit(Material m, Texture map, Color color)
    {
        m.EnableKeyword("_EMISSION");
        // None으로 두면 URP가 저장할 때 _EMISSION 키워드를 지운다
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        m.SetTexture("_EmissionMap", map);
        m.SetColor("_EmissionColor", color);
        EditorUtility.SetDirty(m);
    }

    static void Limb(string name, Transform parent, Vector3 a, Vector3 b, float width, Material m)
    {
        var t = Part(PrimitiveType.Capsule, name, parent, (a + b) / 2f, new Vector3(width, (b - a).magnitude / 2f + width * 0.35f, width), m);
        t.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
    }

    internal static Transform Rounded(string name, Transform parent, Vector3 pos, Vector3 size, float radius, Material m, float pitch = 0f)
    {
        var t = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        t.localRotation = Quaternion.Euler(pitch, 0, 0);
        t.GetComponent<MeshFilter>().sharedMesh = RoundedMesh(size, radius);
        t.GetComponent<Renderer>().sharedMaterial = m;
        return t;
    }

    /// <summary>모서리가 둥근 상자. 크기별 메시를 에셋 하나에 모아 두고 다시 쓴다.</summary>
    static Mesh RoundedMesh(Vector3 size, float radius)
    {
        string key = $"R_{size.x:0.###}_{size.y:0.###}_{size.z:0.###}_{radius:0.###}";
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(MeshPath))
            if (o is Mesh found && found.name == key) return found;

        Vector3 inner = size / 2f - Vector3.one * radius;
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var t = new List<int>();
        const int k = 3;   // 모서리 한쪽을 나누는 수
        var steps = new List<(float side, float bend)>();
        for (int i = 0; i <= k; i++) steps.Add((-1, 1f - i / (float)k));
        for (int i = 0; i <= k; i++) steps.Add((1, i / (float)k));
        int w = steps.Count;
        for (int axis = 0; axis < 3; axis++)
        foreach (float sign in new[] { -1f, 1f })
        {
            int start = v.Count, u = (axis + 1) % 3, r = (axis + 2) % 3;
            foreach (var a in steps)
            foreach (var b in steps)
            {
                Vector3 core = Vector3.zero, dir = Vector3.zero;
                core[axis] = sign * inner[axis]; dir[axis] = sign;
                core[u] = a.side * inner[u]; dir[u] = a.side * Mathf.Tan(a.bend * Mathf.PI / 4f);
                core[r] = b.side * inner[r]; dir[r] = b.side * Mathf.Tan(b.bend * Mathf.PI / 4f);
                dir.Normalize();
                v.Add(core + dir * radius);
                n.Add(dir);
            }
            for (int i = 0; i < w - 1; i++)
            for (int j = 0; j < w - 1; j++)
            {
                int p = start + i * w + j;
                if (sign > 0) t.AddRange(new[] { p, p + w, p + w + 1, p, p + w + 1, p + 1 });
                else t.AddRange(new[] { p, p + w + 1, p + w, p, p + 1, p + w + 1 });
            }
        }
        var mesh = new Mesh { name = key };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();
        if (AssetDatabase.LoadMainAssetAtPath(MeshPath) == null) AssetDatabase.CreateAsset(mesh, MeshPath);
        else AssetDatabase.AddObjectToAsset(mesh, MeshPath);
        return mesh;
    }
}
