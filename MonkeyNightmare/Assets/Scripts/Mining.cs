using System.Collections.Generic;
using UnityEngine;

namespace Mines
{
    // Held tools follow the actual hand. Damage is caused by a swept pick head,
    // so even fast swings between two display frames can break a seam.
    public sealed partial class Mining
    {
        readonly Game g;
        readonly Transform scene, pick, marker;
        readonly Rigidbody pickBody;
        readonly TextMesh nameTag, hpTag;
        readonly Transform health;
        readonly List<Node> nodes = new List<Node>();
        readonly Shard[] shards = new Shard[24];
        static readonly Vector3 up = Vector3.up;

        sealed class Node
        {
            public Transform rock;
            public SphereCollider collider;
            public int ore, hp;
            public bool playerHit;
            public float ready;
            public Vector3 Center => rock.position + .431f * up;
        }

        sealed class Shard
        {
            public Transform t;
            public MeshRenderer renderer;
            public Vector3 velocity;
            public float life, size;
        }

        int shardIndex, toolHand = -1, tier = -1;
        bool armRelease, validSample;
        float nextSwing, mouseStart = -1, visibleAt;
        Vector3 oldLeft, oldRight, oldHead;
        Node contact, shown;
        int shownHp = -1;

        public Mining(Game game)
        {
            g = game;
            scene = Art.Group(game.transform, "Prospecting", Vector3.zero);
            foreach (var spot in g.world.deposits)
            {
                var n = new Node { ore = spot.ore, hp = Catalog.Hardness[spot.ore] };
                n.rock = OreArt.Make(scene, Catalog.Ore[spot.ore], OreArt.Deposit(spot.ore));
                n.rock.position = spot.pos;
                n.rock.localRotation = Quaternion.Euler(0, nodes.Count * 137.5f, 0);
                n.collider = n.rock.gameObject.AddComponent<SphereCollider>();
                n.collider.center = up * .431f;
                n.collider.radius = .463f;
                nodes.Add(n);
            }
            marker = Art.Group(scene, "Seam assay", Vector3.zero);
            Art.Box(marker, Vector3.zero, new Vector3(.89f,.219f,.018f), Art.C(0x101c2b), false, .52f);
            Art.Box(marker, new Vector3(0,-.091f,-.01f), new Vector3(.835f,.011f,.008f), Art.C(0x354258), false, 1);
            health = Art.Box(marker, new Vector3(0,-.091f,-.014f), new Vector3(.835f,.011f,.008f), Art.C(0x5ceecb), false, 1);
            nameTag = Art.Text(marker, "", new Vector3(0,.045f,-.013f), .049f, Color.white);
            hpTag = Art.Text(marker, "", new Vector3(0,-.035f,-.013f), .035f, Art.C(0xffbc69));
            marker.gameObject.SetActive(false);
            for (int i = 0; i < shards.Length; ++i)
            {
                var t = Art.Ball(scene, Vector3.zero, Vector3.one, Color.white);
                shards[i] = new Shard { t = t, renderer = t.GetComponent<MeshRenderer>() };
                t.gameObject.SetActive(false);
            }
            pick = MakePick(g.p.pick, scene);
            pick.gameObject.layer = 2;
            var shaft = pick.gameObject.AddComponent<CapsuleCollider>();
            shaft.center = up * .1f; shaft.radius = .033f; shaft.height = .64f;
            var bit = pick.gameObject.AddComponent<BoxCollider>();
            bit.center = up * .36f; bit.size = new Vector3(.08f, .11f, .51f);
            pickBody = pick.gameObject.AddComponent<Rigidbody>();
            pickBody.mass = 1.2f;
            BuildStations();
            Reset();
        }

        public static Transform MakePick(int tier, Transform parent)
            => OreArt.Make(parent, Catalog.Pick[tier] + " pick", OreArt.Pick(tier));
        public Transform HeldPick => toolHand >= 0 ? pick : null;
        public Transform HeldGem(int hand) => hands[hand]?.body.transform;

        public void Dispose() => OreArt.Dispose();

        public void Reset()
        {
            Stow();
            ResetCargo();
            foreach (var n in nodes)
            {
                n.hp = Catalog.Hardness[n.ore]; n.ready = 0; n.playerHit = false;
                n.rock.gameObject.SetActive(true);
            }
            visibleAt = 0;
            shown = null;
            marker.gameObject.SetActive(false);
            foreach (var s in shards) { s.life = 0; s.t.gameObject.SetActive(false); }
        }

        public bool IsHolding(int hand) => toolHand == hand || hands[hand] != null;

        void Stow()
        {
            if (toolHand >= 0) g.rig.hands[toolHand].busy = false;
            toolHand = -1;
            pickBody.isKinematic = true;
            pickBody.detectCollisions = false;
            pick.gameObject.SetActive(false);
            validSample = false;
            contact = null;
        }

        public void Equip()
        {
            if (toolHand >= 0 && tier == g.p.pick)
            {
                g.Sound(Cue.Drop, pick.position);
                Stow();
                return;
            }
            int i = hands[1] == null ? 1 : 0;
            if (hands[i] != null) { g.Say("Free one hand to equip a pick"); return; }
            Draw(i);
        }

        void Draw(int i)
        {
            Stow();
            var h = g.rig.hands[i];
            tier = g.p.pick;
            toolHand = i;
            h.busy = true;
            armRelease = h.grip;
            pick.GetComponent<MeshFilter>().sharedMesh = OreArt.Pick(tier);
            pick.SetPositionAndRotation(h.palm.position, h.palm.rotation);
            pick.gameObject.SetActive(true);
            nextSwing = Time.time + .09f;
            mouseStart = -1;
            shownHp = -1;
            h.Buzz(.33f, .07f);
            g.Sound(Cue.Grab, h.palm.position);
        }

        void DropPick()
        {
            var h = g.rig.hands[toolHand];
            g.Sound(Cue.Drop, h.palm.position, .64f);
            if (NearBag(toolHand)) { Stow(); return; }
            h.busy = false;
            toolHand = -1;
            pickBody.isKinematic = false;
            pickBody.detectCollisions = true;
            pickBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            pickBody.velocity = Vector3.ClampMagnitude(h.velocity, 3.4f);
            pickBody.angularVelocity = h.palm.right * 2f;
        }

        bool NearBag(int i) => (g.rig.hands[i].palm.position - g.rig.Backpack).sqrMagnitude < .156f;

        public void Tick()
        {
            if (g.rig.right.primaryDown) Equip();
            if (toolHand >= 0 && tier != g.p.pick) Draw(toolHand);
            for (int i = 0; i < 2; i++)
            {
                var h = g.rig.hands[i];
                if (!h.tracked || IsHolding(i) || !h.gripDown) continue;
                if (TryGrab(i)) continue;
                if (toolHand < 0 && (NearBag(i) || (pick.gameObject.activeSelf && InReach(i, pick.position, .34f))))
                    Draw(i);
            }
            if (toolHand >= 0) MoveTool();
            else if (pick.gameObject.activeSelf && (pick.position - g.rig.head.position).sqrMagnitude > 625)
                Stow();
            MoveOre();
            RefreshRocks();
            UpdateShards();
        }

        void MoveTool()
        {
            var h = g.rig.hands[toolHand];
            if (!h.tracked) { validSample = false; return; }
            if (h.gripDown) armRelease = true;
            if (armRelease && h.gripUp) { DropPick(); return; }

            float angle = 14f;
            // Mouse is only an editor fallback. In VR, no buttons ever deal damage.
            if (g.rig.Desktop)
            {
                if (!g.ui.Blocking && h.triggerDown && Time.time - mouseStart > .31f)
                {
                    mouseStart = Time.time;
                    contact = null;
                    validSample = false;
                }
                float t = (Time.time - mouseStart) / .32f;
                if (t < .56f) angle = Mathf.Lerp(-16, 119, t / .56f);
                else if (t < 1) angle = Mathf.Lerp(119, 14, (t - .56f) / .44f);
            }
            pick.SetPositionAndRotation(h.palm.position, h.palm.rotation * Quaternion.Euler(angle, 0, 0));
            var front = pick.TransformPoint(new Vector3(0,.315f,.244f));
            var back = pick.TransformPoint(new Vector3(0,.315f,tier < 3 ? -.195f : -.244f));
            var head = g.rig.head.position;
            var delta = head - oldHead;
            if (contact != null && (front - contact.Center).sqrMagnitude > .36f &&
                (back - contact.Center).sqrMagnitude > .36f) contact = null;
            if (validSample && Time.time >= nextSwing && delta.sqrMagnitude < .15f &&
                !g.ui.Blocking && (!g.rig.Desktop || Time.time - mouseStart <= .2f))
            {
                if (!Swing(oldRight, front, delta)) Swing(oldLeft, back, delta);
            }
            oldHead = head;
            oldLeft = back;
            oldRight = front;
            validSample = true;
        }

        bool Swing(Vector3 from, Vector3 to, Vector3 bodyMotion)
        {
            var path = to - from;
            var motion = path - bodyMotion;
            float dist = path.magnitude;
            // Ignore simple walking, resting the pick on rock and tracking discontinuities.
            if (dist < .001f || dist > .72f || motion.magnitude < .83f * Mathf.Max(.004f, Time.deltaTime))
                return false;
            var dir = path / dist;
            float first = float.PositiveInfinity;
            Node target = null;
            foreach (var n in nodes)
            {
                if (n == contact || n.ready > 0) continue;
                var offset = n.Center - from;
                if (offset.sqrMagnitude > 2.1f || Vector3.Dot(offset, motion) <= 0) continue;
                float projection = Vector3.Dot(offset, dir);
                const float radius = .525f;
                float det = radius * radius - (offset.sqrMagnitude - projection * projection);
                if (projection <= 0 || det < 0) continue;
                float entry = Mathf.Max(0, projection - Mathf.Sqrt(det));
                if (entry > dist || first <= entry) continue;
                first = entry;
                target = n;
            }
            if (target == null) return false;
            var at = from + dir * first;
            if (Physics.Linecast(pick.position, at, out RaycastHit obstacle, 1, QueryTriggerInteraction.Ignore) &&
                obstacle.collider != target.collider) return false;
            contact = target;
            nextSwing = Time.time + .274f - tier * .016f;
            g.rig.hands[toolHand].Buzz(.53f, .06f);
            int needed = Catalog.RequiredPick[target.ore];
            if (tier < needed)
            {
                g.Say("Requires " + Catalog.Pick[needed] + " pick");
                g.Sound(Cue.Denied, at);
            }
            else Strike(target, Catalog.Damage[tier], at, true);
            return true;
        }

        public bool TryNpcMine(Vector3 oreFoot, int power, Vector3 hit)
        {
            foreach (var n in nodes)
            {
                if ((n.rock.position - oreFoot).sqrMagnitude > .04f) continue;
                if (n.ready > 0) return false;
                Strike(n, Mathf.Max(power, 1), hit, false);
                return n.ready == 0;
            }
            return false;
        }

        void Strike(Node n, int damage, Vector3 hit, bool player)
        {
            n.playerHit |= player;
            // Keep a nearby seam available when the player is learning the controls.
            bool shared = !player && !n.playerHit && (n.Center - g.rig.head.position).sqrMagnitude < 6.25f;
            n.hp = Mathf.Max(shared ? 1 : 0, n.hp - damage);
            bool broke = n.hp == 0;
            if ((hit - g.rig.head.position).sqrMagnitude < 256)
            {
                g.Sound(broke ? Cue.Break : n.hp <= damage ? Cue.Crack : Cue.Pick,
                    hit, player ? .95f : .32f, .85f + n.ore * .045f);
                Burst(hit, n.ore, broke ? 15 : 5);
            }
            if (!broke) return;
            n.ready = Time.time + (g.Sandbox ? 3f : 15f + n.ore * 2.4f);
            n.rock.gameObject.SetActive(false);
            if (!n.playerHit) return;
            if (player) g.rig.hands[toolHand].Buzz(.93f, .11f);
            CreateLoose(n.ore, n.Center + up * .17f);
            g.Mined(n.ore);
        }

        void RefreshRocks()
        {
            var head = g.rig.head.position;
            Node near = null;
            float best = 7f;
            bool cull = Time.time >= visibleAt;
            foreach (var n in nodes)
            {
                if (n.ready > 0)
                {
                    if (Time.time < n.ready || (n.Center - head).sqrMagnitude < .95f) continue;
                    n.ready = 0;
                    n.hp = Catalog.Hardness[n.ore];
                    n.playerHit = false;
                    n.rock.gameObject.SetActive(true);
                }
                float d = (n.Center - head).sqrMagnitude;
                if (cull && n.rock.gameObject.activeSelf != (d < 1600f))
                    n.rock.gameObject.SetActive(d < 1600f);
                if (d >= best || Vector3.Dot(g.rig.head.forward, n.Center - head) <= 0) continue;
                near = n;
                best = d;
            }
            if (cull) visibleAt = Time.time + .45f;
            bool show = near != null && !g.ui.Blocking;
            if (marker.gameObject.activeSelf != show) marker.gameObject.SetActive(show);
            if (!show) return;
            marker.position = near.rock.position + up * 1.24f;
            marker.rotation = Quaternion.LookRotation(marker.position - head);
            int equipped = g.p.pick;
            if (near == shown && near.hp == shownHp && equipped == shownTier) return;
            shown = near; shownHp = near.hp; shownTier = equipped;
            nameTag.text = Catalog.Ore[near.ore] + "   $" + Catalog.Price[near.ore];
            int need = Catalog.RequiredPick[near.ore], total = Catalog.Hardness[near.ore];
            hpTag.text = equipped < need ? "Requires " + Catalog.Pick[need] + " pick" :
                near.hp + " / " + total + "   •   " + Catalog.OreXP[near.ore] + " XP";
            float pct = (float)near.hp / total;
            health.localPosition = new Vector3((pct - 1) * .4175f,-.091f,-.014f);
            health.localScale = new Vector3(pct * .835f,.011f,.008f);
        }
        int shownTier;

        void Burst(Vector3 pos, int ore, int count)
        {
            for (int i = 0; i < count; ++i)
            {
                var s = shards[shardIndex++ % shards.Length];
                s.t.position = pos;
                s.t.gameObject.SetActive(true);
                s.renderer.sharedMaterial = i % 3 == 0 ? Art.Mat(Art.C(0xf6e3ad), 1) : Art.Mat(OreArt.Tint(ore), .63f);
                s.size = Random.Range(.022f, .084f);
                s.life = Random.Range(.26f, .58f);
                s.velocity = Random.insideUnitSphere * 1.75f + up * 1.65f;
            }
        }

        void UpdateShards()
        {
            foreach (var s in shards)
            {
                if (s.life <= 0) continue;
                s.life -= Time.deltaTime;
                if (s.life <= 0) { s.t.gameObject.SetActive(false); continue; }
                s.velocity -= up * (Time.deltaTime * 9.8f);
                s.t.position += s.velocity * Time.deltaTime;
                s.t.Rotate(165 * Time.deltaTime, 325 * Time.deltaTime, 0);
                s.t.localScale = new Vector3(.64f, 1, .43f) * (Mathf.Min(1, s.life * 6) * s.size);
            }
        }
    }
}
