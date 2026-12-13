using UnityEngine;
using UnityEngine.Rendering;

namespace Mines
{
    // A true-depth fitting mirror. Reflect the skeleton and equipment into a closed
    // alcove so each eye sees the right parallax, without an extra pair of cameras.
    internal sealed class Mirror
    {
        readonly Transform booth;
        readonly Avatar twin;
        readonly Vector3 glass;
        readonly Reflection pick, leftOre, rightOre;

        sealed class Reflection
        {
            readonly MeshFilter mesh;
            readonly MeshRenderer renderer;
            Transform source;
            MeshFilter original;
            MeshRenderer paint;

            public Reflection(Transform root)
            {
                Transform model = Art.Group(root, "Equipment in mirror", Vector3.zero);
                mesh = model.gameObject.AddComponent<MeshFilter>();
                renderer = model.gameObject.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
            }

            public void Show(Transform item, float z)
            {
                if (!item || !item.gameObject.activeInHierarchy)
                {
                    renderer.enabled = false;
                    return;
                }
                if (item != source)
                {
                    source = item;
                    original = item.GetComponent<MeshFilter>();
                    paint = item.GetComponent<MeshRenderer>();
                }
                if (!original || !paint) { renderer.enabled = false; return; }
                mesh.sharedMesh = original.sharedMesh;
                renderer.sharedMaterial = paint.sharedMaterial;
                renderer.enabled = paint.enabled;
                mesh.transform.SetPositionAndRotation(Image(item.position, z), Turn(item));
                Vector3 size = item.lossyScale;
                mesh.transform.localScale = new Vector3(-size.x, size.y, size.z);
            }
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public Mirror(Vector3 basePoint, Transform parent)
        {
            glass = basePoint;
            booth = Art.Group(parent, "Fitting bay", basePoint);
            var shell = booth.gameObject.AddComponent<BoxCollider>();
            shell.center = V(0, 1.455f, -2.55f);
            shell.size = V(3.95f, 2.91f, 5.1f);
            Color ink = Art.C(0x162332), steel = Art.C(0x334454), gold = Art.C(0xf3af4e), mint = Art.C(0x64fbe2);
            Art.Box(booth, V(0, 1.44f, -5.04f), V(3.91f, 2.9f, .12f), ink);
            Art.Box(booth, V(0, 2.81f, -2.53f), V(3.92f, .18f, 5.02f), steel);
            Art.Box(booth, V(0, 2.74f, .039f), V(3.93f, .35f, .21f), ink);
            Art.Box(booth, V(0, .058f, .048f), V(3.91f, .116f, .24f), steel);
            Art.Box(booth, V(0, .12f, .043f), V(3.64f, .013f, .044f), mint, false, .85f);
            for (int s = -1; s <= 1; s += 2)
            {
                Art.Box(booth, V(1.91f * s, 1.37f, -2.56f), V(.14f, 2.74f, 5.12f), ink);
                Art.Box(booth, V(1.862f * s, 1.34f, .05f), V(.216f, 2.58f, .205f), steel);
                Art.Box(booth, V(1.784f * s, 1.34f, .155f), V(.019f, 2.38f, .014f), mint, false, 1f);
                Art.Box(booth, V(1.44f * s, 2.74f, .158f), V(.64f, .031f, .02f), gold, false, .76f);
                for (int j = 0; j < 21; j++)
                    Art.Box(booth, V(1.72f * s, .3f + .1f * j, .064f), V(j % 5 == 0 ? .12f : .061f, .012f, .01f),
                        gold, false, .68f);
                for (int j = 0; j < 3; j++)
                {
                    float at = .53f + j * 1.92f;
                    Art.Box(booth, V(1.82f * s, 1.42f, -at), V(.06f, 2.75f, .22f), steel);
                    Art.Box(booth, V(1.785f * s, 1.42f, -at), V(.01f, 1.7f, .046f), mint, false, .76f);
                    Art.Box(booth, V(.84f * s, .019f, .55f + .56f * j), V(.28f, .016f, .066f), gold, false, .48f);
                }
            }
            Art.Box(booth, V(0, 2.54f, .009f), V(3.68f, .035f, .021f), mint, false, .85f);
            Art.Text(booth, "F I T T I N G   /   0 1", V(0, 2.75f, .16f), .142f, gold).transform.localRotation =
                Quaternion.Euler(0, 180, 0);
            Art.Batch(booth);

            twin = new Avatar(parent);
            pick = new Reflection(twin.Root);
            leftOre = new Reflection(twin.Root);
            rightOre = new Reflection(twin.Root);
            twin.Root.gameObject.SetActive(false);
        }

        static Vector3 Image(Vector3 point, float z) => V(point.x, point.y, 2 * z - point.z);
        static Vector3 Flip(Vector3 d) => V(d.x, d.y, -d.z);
        static Quaternion Turn(Transform source) => Quaternion.LookRotation(Flip(source.forward), Flip(source.up));

        public void Draw(Rig rig, Game game, bool monster, bool hidden)
        {
            Vector3 d = rig.head.position - glass;
            bool nearby = d.sqrMagnitude < 34f * 34f;
            if (booth.gameObject.activeSelf != nearby) booth.gameObject.SetActive(nearby);
            bool visible = !hidden && d.z > 0 && d.z < 4.67f && Mathf.Abs(d.x) < 1.87f && d.y < 2.8f;
            if (twin.Root.gameObject.activeSelf != visible) twin.Root.gameObject.SetActive(visible);
            if (!visible) return;

            var p = game.p;
            twin.Dress(Art.Fur(p.fur), p.hat, monster, p.flashlight && p.lightOn);
            Hand l = rig.left, r = rig.right;
            twin.Pose(Image(rig.head.position, glass.z), Turn(rig.head),
                Image(r.palm.position, glass.z), Turn(r.palm),
                Image(l.palm.position, glass.z), Turn(l.palm),
                r.grip || r.busy, l.grip || l.busy);
            if (game.mining == null) return;
            pick.Show(game.mining.HeldPick, glass.z);
            leftOre.Show(game.mining.HeldGem(0), glass.z);
            rightOre.Show(game.mining.HeldGem(1), glass.z);
        }

        public void Dispose()
        {
            twin.Dispose();
            if (booth && booth.TryGetComponent(out MeshFilter filter))
                Object.Destroy(filter.sharedMesh);
        }
    }
}
