using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mines
{
    // One mesh per screen, including type, diagrams and hit indicators.
    // Design coordinates start at the top left. Each panel has a physical width in metres.
    internal sealed class DispatchPanel : IDisposable
    {
        internal readonly Transform root;
        internal readonly int width, height;
        internal readonly float scale;
        readonly Mesh mesh;
        readonly Material material;
        readonly Font font;
        readonly CharacterInfo[] letters = new CharacterInfo[127];
        readonly List<Vector3> vertices = new List<Vector3>(2304);
        readonly List<Color> colors = new List<Color>(2304);
        readonly List<Vector3> uv = new List<Vector3>(2304);
        readonly List<int> triangles = new List<int>(4096);
        readonly List<Rect> hitboxes = new List<Rect>(24);
        readonly List<Action> actions = new List<Action>(24);
        readonly string charset;
        const int FontSize = 48;
        float cap;
        bool atlasDirty = true;
        internal bool Dirty => atlasDirty;

        internal DispatchPanel(string name, int w, int h, float metres, bool overlay = false, int order = 0)
        {
            width = w;
            height = h;
            scale = metres / width;
            root = Art.Group(null, name, Vector3.zero);
            root.localScale = Vector3.one * scale;
            root.gameObject.layer = 2;
            mesh = new Mesh { name = name + " display" };
            mesh.MarkDynamic();
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (char c = ' '; c <= '~'; ++c) charset += c;
            Font.textureRebuilt += OnAtlasChanged;
            material = new Material(Resources.Load<Shader>("Dispatch")) { name = name + " enamel" };
            material.SetFloat("_Depth", (float)(overlay ? CompareFunction.Always : CompareFunction.LessEqual));
            material.renderQueue = (int)RenderQueue.Transparent + order;
            var renderer = root.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        void OnAtlasChanged(Font changed)
        {
            if (changed == font) atlasDirty = true;
        }

        public void Dispose()
        {
            Font.textureRebuilt -= OnAtlasChanged;
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(root.gameObject);
        }

        internal void Begin()
        {
            if (atlasDirty)
            {
                font.RequestCharactersInTexture(charset, FontSize, FontStyle.Bold);
                foreach (char c in charset) font.GetCharacterInfo(c, out letters[c], FontSize, FontStyle.Bold);
                cap = Mathf.Max(1, letters['H'].maxY);
                material.mainTexture = font.material.mainTexture;
                atlasDirty = false;
            }
            hitboxes.Clear();
            actions.Clear();
            triangles.Clear();
            colors.Clear();
            uv.Clear();
            vertices.Clear();
        }

        internal void End()
        {
            mesh.Clear(false);
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
        }

        internal void Target(float x, float y, float w, float h, Action action)
        {
            hitboxes.Add(new Rect(x, y, w, h));
            actions.Add(action);
        }

        internal int At(Vector2 point)
        {
            for (int i = hitboxes.Count - 1; i >= 0; --i)
                if (hitboxes[i].Contains(point)) return i;
            return -1;
        }

        internal Rect Bounds(int index) => hitboxes[index];
        internal void Press(int index) => actions[index]();

        internal Vector2 Point(Vector3 world)
        {
            Vector3 local = root.InverseTransformPoint(world);
            return new Vector2(width * .5f + local.x, height * .5f - local.y);
        }

        internal Vector3 World(float x, float y) => root.TransformPoint(new Vector3(x - width * .5f, height * .5f - y));

        void Vertex(float x, float y, Color color, Vector2 tex = default, float glyph = 0)
        {
            vertices.Add(new Vector3(x - width * .5f, height * .5f - y));
            colors.Add(color);
            uv.Add(new Vector3(tex.x, tex.y, glyph));
        }

        void AddQuad()
        {
            int a = vertices.Count - 4;
            triangles.Add(a); triangles.Add(a + 1); triangles.Add(a + 2);
            triangles.Add(a); triangles.Add(a + 2); triangles.Add(a + 3);
        }

        // Clockwise winding in design coordinates, viewed from the -Z side.
        internal void Quad(Color tint, float ax, float ay, float bx, float by,
            float cx, float cy, float dx, float dy)
        {
            Color c = tint.linear;
            Vertex(ax, ay, c); Vertex(bx, by, c); Vertex(cx, cy, c); Vertex(dx, dy, c);
            AddQuad();
        }

        internal void Box(float x, float y, float w, float h, Color tint, float cut = 0)
        {
            if (w <= 0 || h <= 0) return;
            float r = x + w, b = y + h;
            float d = Mathf.Min(cut, Mathf.Min(w, h) * .5f);
            if (d > 0)
            {
                Quad(tint, x + d, y, r - d, y, r, y + d, x, y + d);
                Quad(tint, x, b - d, r, b - d, r - d, b, x + d, b);
            }
            Quad(tint, x, y + d, r, y + d, r, b - d, x, b - d);
        }

        internal void Line(float ax, float ay, float bx, float by, float weight, Color tint)
        {
            Vector2 edge = new Vector2(by - ay, ax - bx).normalized * (.5f * weight);
            float x = edge.x, y = edge.y;
            Quad(tint, ax + x, ay + y, bx + x, by + y, bx - x, by - y, ax - x, ay - y);
        }

        internal void Label(float x, float y, float maxWidth, float heightPx, string text,
            Color tint, float align = 0)
        {
            if (string.IsNullOrEmpty(text)) return;
            float sum = 0;
            foreach (char c in text) sum += letters[Ascii(c)].advance;
            if (sum <= 0) return;
            float k = Mathf.Min(maxWidth / sum, heightPx / cap);
            float pen = x + (maxWidth - sum * k) * align;
            float baseline = y + .5f * k * cap;
            Color color = tint.linear;
            foreach (char c in text)
            {
                var ch = letters[Ascii(c)];
                if (c != ' ')
                {
                    float l = pen + ch.minX * k, r = pen + ch.maxX * k;
                    float t = baseline - ch.maxY * k, b = baseline - ch.minY * k;
                    Vertex(l, t, color, ch.uvTopLeft, 1);
                    Vertex(r, t, color, ch.uvTopRight, 1);
                    Vertex(r, b, color, ch.uvBottomRight, 1);
                    Vertex(l, b, color, ch.uvBottomLeft, 1);
                    AddQuad();
                }
                pen += ch.advance * k;
            }
        }

        static int Ascii(char c) => c >= 32 && c <= 126 ? c : '?';
    }
}
