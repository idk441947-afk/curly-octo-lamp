using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mines
{
    // All primitives share four unit meshes. A batch is an independent chunk,
    // so zone streaming never disables neighbouring rooms or collision shapes.
    public static class Art
    {
        static readonly Dictionary<Color32, Material> paints = new Dictionary<Color32, Material>();
        static readonly Dictionary<Material, Color> swatches = new Dictionary<Material, Color>();
        static readonly int[] fur = { 0xad5538, 0x269ba5, 0x885bb3, 0x73934c, 0x69758b, 0xe4a347 };
        static readonly Mesh[] unit = new Mesh[4];
        static Shader shader;
        static Material vertex, ink;
        static Font font;

        public static Color C(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        public static Color Fur(int i) => C(fur[Mathf.Clamp(i, 0, fur.Length - 1)]);
        static Shader Rock => shader ? shader : (shader = Resources.Load<Shader>("Basalt"));
        public static Material VertexMat
        {
            get
            {
                if (!vertex)
                {
                    vertex = new Material(Rock) { name = "Facet colors" };
                    vertex.SetFloat("_PerVertex", 1);
                }
                return vertex;
            }
        }

        public static Material Mat(Color color, float glow = 0)
        {
            color.a = Mathf.Clamp01(glow);
            Color32 key = color;
            if (!paints.TryGetValue(key, out Material mat) || !mat)
            {
                mat = new Material(Rock) { name = "Swatch " + ColorUtility.ToHtmlStringRGBA(color) };
                mat.SetColor("_Swatch", color);
                paints[key] = mat;
                swatches[mat] = QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;
            }
            return mat;
        }

        public static Transform Group(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            if (parent) t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }
        public static Transform Box(Transform parent, Vector3 pos, Vector3 size, Color color,
            bool solid = false, float glow = 0, string name = "Box") =>
            Shape(parent, pos, size, color, solid, glow, name, 0);
        public static Transform Ball(Transform parent, Vector3 pos, Vector3 size, Color color,
            bool solid = false, float glow = 0, string name = "Ball") =>
            Shape(parent, pos, size, color, solid, glow, name, 1);

        public static Transform Rod(Transform parent, Vector3 start, Vector3 end, float radius, Color color,
            bool solid = false, float glow = 0, string name = "Rod") =>
            Between(parent, start, end, radius, color, solid, glow, name, 2);
        public static Transform Spike(Transform parent, Vector3 start, Vector3 end, float radius, Color color,
            bool solid = false, float glow = 0, string name = "Spike") =>
            Between(parent, start, end, radius, color, solid, glow, name, 3);

        static Transform Between(Transform parent, Vector3 a, Vector3 b, float radius, Color color,
            bool solid, float glow, string name, int kind)
        {
            Vector3 v = b - a;
            Transform t = Shape(parent, (a + b) * .5f, new Vector3(2 * radius, Mathf.Max(.0001f, v.magnitude), 2 * radius),
                color, solid, glow, name, kind);
            if (v.sqrMagnitude > .000001f) t.localRotation = Quaternion.FromToRotation(Vector3.up, v);
            return t;
        }
        static Transform Shape(Transform parent, Vector3 pos, Vector3 size, Color color, bool solid,
            float glow, string name, int kind)
        {
            var t = Group(parent, name, pos);
            t.localScale = size;
            if (!unit[kind]) unit[kind] = BuildUnit(kind);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = unit[kind];
            RendererFor(t, Mat(color, glow));
            if (solid)
            {
                if (kind == 0) t.gameObject.AddComponent<BoxCollider>().size = Vector3.one;
                else if (kind == 2)
                {
                    var c = t.gameObject.AddComponent<CapsuleCollider>();
                    c.direction = 1;
                    c.radius = .5f;
                    c.height = 1;
                }
                else t.gameObject.AddComponent<MeshCollider>().sharedMesh = unit[kind];
            }
            return t;
        }
        static MeshRenderer RendererFor(Transform t, Material material)
        {
            if (!t.TryGetComponent(out MeshRenderer r)) r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = true;
            return r;
        }
        static Mesh BuildUnit(int kind)
        {
            var pts = new List<Vector3>();
            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-10f) return;
                bool reverse = Vector3.Dot(n, a + b + c) < 0;
                pts.Add(a);
                pts.Add(reverse ? c : b);
                pts.Add(reverse ? b : c);
            }
            if (kind == 0)
            {
                for (int i = 0; i < 3; ++i)
                {
                    Vector3 center = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                    center[i] = u[(i + 1) % 3] = v[(i + 2) % 3] = .5f;
                    for (int j = -1; j <= 1; j += 2)
                    {
                        Vector3 p = center * j;
                        Face(p - u - v, p + u - v, p + u + v);
                        Face(p - u - v, p + u + v, p - u + v);
                    }
                }
            }
            else
            {
                int sides = kind == 3 ? 6 : 8;
                Vector3 Point(int i, float h, float r)
                {
                    float a = i * 2 * Mathf.PI / sides;
                    return new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
                }
                void Band(float h, float r, float top, float radius)
                {
                    for (int i = 0; i < sides; i++)
                    {
                        var a = Point(i,h,r); var b = Point(i+1,h,r);
                        var c = Point(i,top,radius); var d = Point(i+1,top,radius);
                        Face(a,b,d); Face(a,d,c);
                    }
                }
                if (kind == 1)
                {
                    Band(-.5f,0,-.36f,.35f); Band(-.36f,.35f,0,.5f);
                    Band(0,.5f,.36f,.35f); Band(.36f,.35f,.5f,0);
                }
                else
                {
                    float cut = kind == 2 ? .5f : .21f;
                    Band(-.5f,0,-.5f,.5f); Band(-.5f,.5f,cut,.5f); Band(cut,.5f,.5f,0);
                }
            }
            Mesh mesh = new Mesh { name = "Cut " + kind };
            int[] ids = new int[pts.Count];
            for (int i = 0; i < ids.Length; ++i) ids[i] = i;
            mesh.SetVertices(pts);
            mesh.triangles = ids;
            mesh.RecalculateNormals();
            return mesh;
        }

        public static TextMesh Text(Transform parent, string text, Vector3 pos, float height, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            if (!font)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                Font.textureRebuilt += Rebind;
            }
            if (!ink)
            {
                ink = new Material(Resources.Load<Shader>("Letterpress")) { name = "Letterpress" };
                Rebind(font);
            }
            var t = Group(parent, "Label", pos);
            TextMesh label = t.gameObject.AddComponent<TextMesh>();
            label.font = font;
            label.fontSize = 52;
            label.anchor = anchor;
            label.alignment = (TextAlignment)((int)anchor % 3);
            label.characterSize = height * 10f / 38f;
            label.color = color;
            label.richText = false;
            label.text = text;
            RendererFor(t, ink);
            return label;
        }
        static void Rebind(Font f)
        {
            if (f == font && ink) ink.mainTexture = f.material.mainTexture;
        }

        public static void Batch(Transform root)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color32>();
            var indices = new List<int>();
            var local = root.worldToLocalMatrix;
            foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!f.sharedMesh || !f.TryGetComponent(out MeshRenderer r) || !r.enabled ||
                    !r.sharedMaterial || !swatches.TryGetValue(r.sharedMaterial, out Color color)) continue;
                Mesh mesh = f.sharedMesh;
                Matrix4x4 m = local * f.transform.localToWorldMatrix;
                Matrix4x4 mn = m.inverse.transpose;
                int start = verts.Count;
                Vector3[] vs = mesh.vertices, ns = mesh.normals;
                for (int i = 0; i < vs.Length; i++)
                {
                    verts.Add(m.MultiplyPoint3x4(vs[i]));
                    normals.Add(mn.MultiplyVector(ns[i]).normalized);
                    colors.Add(color);
                }
                int[] tri = mesh.triangles;
                bool flipped = m.determinant < 0;
                for (int i = 0; i < tri.Length; i += 3)
                {
                    indices.Add(start + tri[i]);
                    indices.Add(start + tri[i + (flipped ? 2 : 1)]);
                    indices.Add(start + tri[i + (flipped ? 1 : 2)]);
                }
                r.enabled = false;
            }
            if (verts.Count == 0) return;
            var baked = new Mesh { name = root.name + " facets" };
            if (verts.Count > 65535) baked.indexFormat = IndexFormat.UInt32;
            baked.SetVertices(verts);
            baked.SetNormals(normals);
            baked.SetColors(colors);
            baked.SetTriangles(indices,0);
            if (!root.TryGetComponent(out MeshFilter target)) target = root.gameObject.AddComponent<MeshFilter>();
            target.sharedMesh = baked;
            RendererFor(root, VertexMat);
        }

        public static void Dispose()
        {
            Font.textureRebuilt -= Rebind;
            font = null;
            foreach (var paint in paints.Values) if (paint) Object.Destroy(paint);
            paints.Clear();
            swatches.Clear();
            foreach (var m in unit) if (m) Object.Destroy(m);
            if (ink) Object.Destroy(ink);
            if (vertex) Object.Destroy(vertex);
        }
    }
}
