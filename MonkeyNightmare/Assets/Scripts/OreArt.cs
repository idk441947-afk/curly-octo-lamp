using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mines
{
    // Solid, flat-shaded cuts. Each deposit, loose gem or pick is one draw with no texture reads.
    internal static class OreArt
    {
        static readonly int[] veins = { 0xc9c0af, 0x30334b, 0xf58148, 0x939db8, 0xeeffff,
            0xffb20e, 0x27ee8f, 0x4cddff, 0xff2652, 0x9c45ff, 0xff4213 };
        static readonly int[] blades = { 0xad6534, 0xbab8a9, 0x92b0c6, 0xfda814,
            0x46d4ff, 0xe62150, 0x8038db, 0xc10c32 };
        static readonly Mesh[] rocks = new Mesh[11], gems = new Mesh[11], tools = new Mesh[8];
        static readonly Vector3 up = Vector3.up;
        public static Color Tint(int ore) => Art.C(veins[ore]);
        public static Color ToolTint(int pick) => Art.C(blades[pick]);
        public static void Dispose()
        {
            foreach (var mesh in rocks) if (mesh) Object.Destroy(mesh);
            foreach (var mesh in gems) if (mesh) Object.Destroy(mesh);
            foreach (var mesh in tools) if (mesh) Object.Destroy(mesh);
        }

        public static Transform Make(Transform parent, string name, Mesh mesh)
        {
            var t = Art.Group(parent, name, Vector3.zero);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = Art.VertexMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return t;
        }

        sealed class Cutter
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Color32> c = new List<Color32>();
            readonly System.Random rand;
            public Cutter(int seed) { rand = new System.Random(seed); }
            public float R(float scale) => (2f * (float)rand.NextDouble() - 1f) * scale;

            public void Face(Vector3 a, Vector3 b, Vector3 d, Color color, float glow)
            {
                v.Add(a); v.Add(b); v.Add(d);
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) color = color.linear;
                color.a = glow;
                var shade = (Color32)color;
                c.Add(shade); c.Add(shade); c.Add(shade);
            }

            public void Side(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color color, float glow, float texture)
            {
                Face(a, b, d, color * (1 + R(texture)), glow);
                Face(d, e, a, color * (1 + R(texture)), glow);
            }

            // Sweep a profile along an arbitrary axis. Each face owns its vertices to keep sharp normals.
            static readonly Vector2[] crystal = { new Vector2(0,.35f),new Vector2(.19f,.98f),
                new Vector2(.72f,1),new Vector2(.94f,.57f),new Vector2(1,.26f) };
            static readonly Vector2[] boulder = { new Vector2(0,.86f),new Vector2(.25f,1),
                new Vector2(.71f,.86f),new Vector2(.93f,.55f),new Vector2(1,.3f) };
            static readonly Vector2[] prism = { new Vector2(0,1),new Vector2(1,1) };

            public void Turn(Vector3 a, Vector3 b, float radius, Color color, float glow,
                             int n = 7, bool rock = false, bool jewel = false)
            {
                var line = b - a;
                var axis = line.normalized;
                var x = Vector3.Cross(axis, Mathf.Abs(axis.y) > .85f ? Vector3.forward : up).normalized;
                var z = Vector3.Cross(x, axis);
                var shape = rock ? boulder : jewel ? crystal : prism;
                float rough = rock ? .145f : 0f;
                float tex = rock ? .094f : jewel ? .155f : .03f;
                float angle = R(.6f);
                var ring = new Vector3[n];
                for (int j = 0; j < shape.Length; ++j)
                {
                    var prev = ring;
                    ring = new Vector3[n];
                    var centre = a + line * shape[j].x;
                    float shade = rock || jewel ? .72f + .1f * j : 1f;
                    for (int i = 0; i < n; ++i)
                    {
                        var phi = angle + i * 2f * Mathf.PI / n + R(rough);
                        var pos = centre + (x * Mathf.Sin(phi) + z * Mathf.Cos(phi)) * (radius * shape[j].y * (1 + R(rough)));
                        if (j > 0 && j < shape.Length - 1) pos += line * R(rough * .48f);
                        ring[i] = pos;
                    }
                    for (int i = 0; i < n; ++i)
                    {
                        int k = (i + 1) % n;
                        if (j == 0) Face(centre, ring[k], ring[i], color * .62f, glow);
                        else Side(prev[i], prev[k], ring[k], ring[i], color * shade, glow, tex);
                        if (j == shape.Length - 1) Face(centre, ring[i], ring[k], color * 1.11f, glow);
                    }
                    angle += rock ? .16f : 0;
                }
            }

            public Mesh Finish(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(v);
                mesh.SetColors(c);
                int[] triangles = new int[v.Count];
                for (int i = 0; i < v.Count; ++i) triangles[i] = i;
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }

        static float Glow(int ore) => ore <= 1 ? .18f : ore <= 5 ? .37f : .61f;

        public static Mesh Deposit(int ore)
        {
            if (rocks[ore]) return rocks[ore];
            var m = new Cutter(117 + ore);
            var tint = Tint(ore);
            var slate = Color.Lerp(Art.C(0x42445a), tint, .14f);
            if (ore == 1) slate = Art.C(0x696881);
            if (ore >= 9) slate = Art.C(0x302138);
            m.Turn(-up * .045f, up * .81f, .46f, slate, .07f, 9, true);
            for (int i = 0; i < 7; i++)
            {
                Quaternion q = Quaternion.Euler(0, i * (360f / 7) + m.R(8f), 0);
                var outward = q * Vector3.forward;
                var foot = outward * .35f;
                m.Turn(foot - up * .03f, foot + up * (.3f + m.R(.11f)), .156f,
                    slate * (1f + m.R(.16f)), .07f, 5, true);
                // Angled seam crossing the low rubble and erupting through the dark matrix.
                var shoulder = outward * .34f + up * (.57f + m.R(.12f));
                m.Turn(shoulder - outward * .125f - up * .22f, shoulder + outward * .109f + up * .058f,
                    .118f, tint, Glow(ore), 5, ore < 6, ore >= 6);
                var streak = q * Vector3.right * .065f;
                m.Turn(shoulder - up * .08f + outward * .051f, shoulder + up * .086f - outward * .071f + streak,
                    .027f, Color.Lerp(tint, Color.white, .42f), Glow(ore) + .16f, 4);
            }
            for (int i = 0; i < 4; ++i)
            {
                var radial = Quaternion.Euler(0, i * 90f + 15f, 0) * Vector3.forward;
                float h = .9f + m.R(.09f) + (ore >= 6 ? .065f : 0);
                m.Turn(radial * .087f + up * .57f, radial * .234f + up * h, .122f, tint, Glow(ore), 6, ore < 6, ore >= 6);
            }
            return rocks[ore] = m.Finish(Catalog.Ore[ore] + " • seam");
        }

        public static Mesh Gem(int ore)
        {
            if (gems[ore]) return gems[ore];
            var m = new Cutter(531 + ore);
            Color tint = Tint(ore);
            m.Turn(-up * .102f, up * .118f, .1f, tint, .63f, 7, ore < 6, ore >= 6);
            var band = Color.Lerp(tint, Color.white, ore == 1 ? .33f : .54f);
            m.Turn(-up * .004f, up * .005f, .105f, band, 1, 7);
            if (ore >= 9)
            {
                for (int i = 0; i < 3; ++i)
                {
                    var d = Quaternion.Euler(0, i * 120f, 0) * Vector3.forward;
                    m.Turn(-up * .083f, up * .088f + d * .105f, .036f, Art.C(0x311437), .13f, 5, false, true);
                }
            }
            return gems[ore] = m.Finish(Catalog.Ore[ore] + " • sample");
        }

        // One handed drift pick. The broad eye, wrapped grip, split ferrules and asymmetric
        // sharpened tips remain legible close to the user's face as well as on the AI crew.
        public static Mesh Pick(int tier)
        {
            if (tools[tier]) return tools[tier];
            var m = new Cutter(994 + tier);
            Color metal = Art.C(blades[tier]);
            Color wood = Art.C(tier < 3 ? 0x94492a : 0x3c262a);
            Color brass = Art.C(tier >= 6 ? 0xf37331 : 0xe2ac5e);
            Color dark = Art.C(0x242033);
            var edge = Color.Lerp(metal, Color.white, tier >= 4 ? .54f : .26f);
            var light = tier >= 4 ? .54f : .24f;
            m.Turn(-up * .2f, up * .43f, .025f, wood, .08f, 8);
            m.Turn(-up * .13f, up * .12f, .028f, dark, .13f, 8);
            for (int i = 0; i < 8; ++i)
                m.Turn(up * (-.119f + i * .031f), up * (-.103f + i * .031f), .029f, Art.C(0x694646), .08f, 8);
            foreach (float y in new [] { -.197f, -.14f, .118f, .274f, .423f })
                m.Turn(up * y, up * (y + .017f), .034f, brass, .22f, 8);
            m.Turn(up * .29f, up * .34f, .036f, dark, .1f, 8);
            m.Turn(up * .32f, up * .334f, .039f, metal, light, 8);
            var eye = up * .38f;
            m.Turn(eye - up * .051f, eye + up * .051f, .068f, dark, .09f, 8);
            m.Turn(eye - Vector3.right * .067f, eye + Vector3.right * .067f, .043f, brass, .21f, 6);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var right = sign * Vector3.right;
                m.Turn(eye + right * .065f, eye + right * .079f, .031f, metal, light + .23f, 6, false, true);
                // Tapered curved tang with beveled edge strips.
                var center = new [] { eye, eye + up * .012f, eye + up * .005f, eye - up * .019f, eye - up * .073f };
                float length = sign < 0 && tier < 3 ? .78f : 1;
                float[] reach = { .05f, .103f, .159f, .219f, .272f };
                var f = sign * Vector3.forward;
                Vector3[] prev = null;
                for (int j = 0; j < reach.Length; j++)
                {
                    var p = center[j] + f * (reach[j] * length);
                    float w = .036f - j * .007f;
                    float height = .049f - j * .008f;
                    if (j == 4) { w = .003f; height = .003f; }
                    var row = new [] { p + up * height, p + right * w + up * (.55f * height),
                        p + right * w - up * (.43f * height), p - up * height,
                        p - right * w - up * (.43f * height), p - right * w + up * (.55f * height) };
                    for (int s = 0; s < row.Length; ++s)
                    {
                        int t = (s + 1) % row.Length;
                        bool bevel = s == 2 || s == 3;
                        if (j > 0)
                            m.Side(prev[s], row[s], row[t], prev[t], bevel ? edge : metal * (s == 0 || s == 5 ? 1.12f : 1f),
                                bevel ? light : light * .7f, .02f);
                        if (j == 4) m.Face(p, row[t], row[s], edge, light);
                    }
                    prev = row;
                }
                if (tier >= 4)
                    m.Turn(eye + f * .097f, eye + f * .132f + up * (.085f + (tier - 4) * .014f),
                        .032f, tier == 7 ? dark : metal, light, 5, false, true);
            }
            return tools[tier] = m.Finish(Catalog.Pick[tier] + " • drift pick");
        }
    }
}
