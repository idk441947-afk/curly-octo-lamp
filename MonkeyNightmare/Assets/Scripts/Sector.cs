using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mines
{
    // One opaque, flat-shaded mesh per room or passage. Generate it once in local
    // space, with baked pools of light. Only substantial solid shapes need proxies.
    internal sealed class Sector
    {
        struct Beacon { public Vector3 point; public float falloff; public Color hue; }

        readonly List<Beacon> lights = new List<Beacon>();
        readonly List<Vector3> points = new List<Vector3>(4096);
        readonly List<int> indices = new List<int>(6144);
        readonly List<Color> colors = new List<Color>(4096);
        readonly System.Random rng;
        readonly Transform signs;
        readonly Vector3[] ringA = new Vector3[18], ringB = new Vector3[18];
        readonly Vector3[] cube = new Vector3[8];
        public readonly Transform root;

        public Sector(Transform parent, string name, Vector3 pos, Quaternion rotation, int seed)
        {
            rng = new System.Random(seed);
            root = Art.Group(parent, name, pos);
            root.localRotation = rotation;
            signs = Art.Group(root, "Wayfinding", Vector3.zero);
        }

        public float R(float min, float max) => min + (float)rng.NextDouble() * (max - min);
        public void Glow(Vector3 point, int color, float distance, float intensity = 1)
        {
            lights.Add(new Beacon {point = point, falloff = 1f/(distance*distance), hue = Art.C(color) * intensity});
        }

        public void Finish()
        {
            // Palette and attenuation are specified by artists in display space.
            var vertex = new Color32[points.Count];
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (int i = 0; i < points.Count; ++i)
            {
                Color c = colors[i];
                float emit = c.a;
                if (emit < 1)
                {
                    Color spill = Color.black;
                    for (int j = 0; j < lights.Count; ++j)
                    {
                        var l = lights[j];
                        float f = 1f - (l.point - points[i]).sqrMagnitude * l.falloff;
                        if (f > 0) spill += l.hue * (f * f);
                    }
                    c += (c * .42f + Color.white * .25f) * spill * (1f - emit);
                }
                c.a = emit;
                vertex[i] = linear ? c.linear : c;
            }
            var mesh = new Mesh {name = root.name};
            if (points.Count > 65534) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetTriangles(indices, 0);
            mesh.colors32 = vertex;
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Art.VertexMat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Label(Vector3 center, float yaw, string message, float size, int color)
        {
            var sign = Art.Text(signs, message, center, size, Art.C(color));
            sign.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        // A box aligned to a parent can share the static collider compound.
        public void Solid(Vector3 center, Vector3 size, Quaternion rot = default)
        {
            Transform host = root;
            if (!rot.Equals(default(Quaternion)) && rot != Quaternion.identity)
            {
                host = Art.Group(root, "Solid", center);
                host.localRotation = rot;
                center = Vector3.zero;
            }
            var collider = host.gameObject.AddComponent<BoxCollider>();
            collider.center = center;
            collider.size = size;
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, int hex, float value = 1, float emit = 0)
        {
            Color tint = Art.C(hex) * value;
            tint.a = emit;
            int start = points.Count;
            points.Add(a); points.Add(b); points.Add(c);
            colors.Add(tint); colors.Add(tint); colors.Add(tint);
            indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
        }

        public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int hex, float value = 1, float emit = 0)
        {
            Color tint = Art.C(hex) * value;
            tint.a = emit;
            int start = points.Count;
            points.Add(a); points.Add(b); points.Add(c); points.Add(d);
            colors.Add(tint); colors.Add(tint); colors.Add(tint); colors.Add(tint);
            indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
            indices.Add(start); indices.Add(start + 2); indices.Add(start + 3);
        }

        public void Box(Vector3 p, Vector3 size, int hex, bool solid = false, float emit = 0, Quaternion q = default)
        {
            if (q.Equals(default(Quaternion))) q = Quaternion.identity;
            if (solid) Solid(p, size, q);
            var u = q * Vector3.right * (size.x * .5f);
            var v = q * Vector3.up * (size.y * .5f);
            var w = q * Vector3.forward * (size.z * .5f);
            cube[0] = p-u-v-w; cube[1] = p-u+v-w; cube[2] = p+u+v-w; cube[3] = p+u-v-w;
            cube[4] = p-u-v+w; cube[5] = p-u+v+w; cube[6] = p+u+v+w; cube[7] = p+u-v+w;
            Side(0, 1, 2, 3, hex, emit); Side(7, 6, 5, 4, hex, emit);
            Side(4, 5, 1, 0, hex, emit); Side(3, 2, 6, 7, hex, emit);
            Side(1, 5, 6, 2, hex, emit); Side(0, 3, 7, 4, hex, emit);
        }

        void Side(int a, int b, int c, int d, int hex, float emit)
        {
            Face(cube[a], cube[b], cube[c], cube[d], hex, 1, emit);
        }

        public void Beam(Vector3 a, Vector3 b, float width, int color, bool solid = false, float emit = 0)
        {
            Box((a + b) * .5f, new Vector3(width, width, (b-a).magnitude), color, solid, emit,
                Quaternion.FromToRotation(Vector3.forward, b - a));
        }

        // Two rings with optional pointed ends, reused for crystals, machinery
        // and organic rocks. The visual silhouettes don't require MeshColliders.
        public void Rod(Vector3 a, Vector3 b, float radius, int color, float emit = 0, int n = 8, bool solid = false)
        {
            Shape(a, b, radius, color, emit, n, 0, 1, 1, 0);
            if (!solid) return;
            var host = Art.Group(root, "Handhold", (a+b)*.5f);
            host.localRotation = Quaternion.FromToRotation(Vector3.up, b-a);
            var body = host.gameObject.AddComponent<CapsuleCollider>();
            body.height = Mathf.Max(2*radius, (b-a).magnitude);
            body.radius = radius;
        }

        public void Crystal(Vector3 basePoint, Vector3 tip, float radius, int color, float emit = .46f)
        {
            Shape(basePoint, tip, radius, color, emit, 5, 0, R(.59f,.82f), .80f, .15f);
        }

        public void Stone(Vector3 center, float height, float radius, int color, float emit = 0)
        {
            var h = Vector3.up * (height * .5f);
            Shape(center-h, center+h, radius, color, emit, 6, .23f, .72f, .85f, .28f);
        }

        void Shape(Vector3 a, Vector3 b, float r, int hex, float emit, int n, float lower, float upper, float taper, float irregular)
        {
            var q = Quaternion.FromToRotation(Vector3.up, b-a);
            var u = q * Vector3.right;
            var v = q * Vector3.forward;
            float spin = irregular > 0 ? R(0, 6.28f) : 0;
            for (int i = 0; i < n; ++i)
            {
                float angle = i * Mathf.PI * 2 / n + spin;
                var ray = (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * r;
                ringA[i] = Vector3.Lerp(a,b,lower) + ray * (1 + R(-irregular,irregular));
                ringB[i] = Vector3.Lerp(a,b,upper) + ray * (taper + R(-irregular,irregular));
            }
            for (int i = 0; i < n; ++i)
            {
                int j = (i+1) % n;
                float tone = irregular > 0 ? R(.69f,1.15f) : 1;
                Face(ringA[i], ringB[i], ringB[j], ringA[j], hex, tone, emit);
                Triangle(ringA[j], a, ringA[i], hex, .8f * tone, emit);
                Triangle(ringB[i], b, ringB[j], hex, upper < 1 ? 1.28f * tone : 1, emit);
            }
        }
    }
}
