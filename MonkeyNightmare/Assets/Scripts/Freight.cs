using System.Collections.Generic;
using UnityEngine;

namespace Mines
{
    public sealed partial class Mining
    {
        // A dropped sample always has a matching pending entry on disk. A sample taken
        // from the pack, in contrast, is a reservation whose balance changes only on sale.
        // This allows grip release, tracking loss and app suspension without item loss.
        sealed class Sample
        {
            public int ore;
            public int hand = -1;
            public bool reserved, release;
            public Rigidbody body;
            public float created, looseSince;
        }

        readonly List<Sample> cargo = new List<Sample>();
        readonly Sample[] hands = new Sample[2];
        Transform hopper, locker;
        TextMesh lockerTag;
        float hintAt;

        void ResetCargo()
        {
            for (int i = cargo.Count - 1; i >= 0; --i) Clear(cargo[i]);
            RefreshLocker();
        }

        void Clear(Sample s)
        {
            if (s.hand >= 0)
            {
                hands[s.hand] = null;
                g.rig.hands[s.hand].busy = false;
            }
            cargo.Remove(s);
            Object.Destroy(s.body.gameObject);
        }

        void RefreshLocker()
        {
            int pending = 0;
            foreach (var count in g.p.pending) pending += count;
            lockerTag.text = pending == 0 ? "No loose ore" : "Grip to recover   x " + pending;
        }

        public void Spawn(int ore)
        {
            if ((uint)ore >= Catalog.Ore.Length) return;
            var head = g.rig.head;
            var forward = Vector3.ProjectOnPlane(head.forward, up).normalized;
            var pos = head.position + forward * .65f - up * .32f;
            CreateLoose(ore, pos);
            Burst(pos, ore, 6);
            g.Sound(Cue.Grab, pos);
            g.Say(Catalog.Ore[ore] + " sample dropped");
        }

        Sample SampleAt(int ore, Vector3 at)
        {
            // Bound active rigidbodies. Overflow stays available at the home locker.
            if (cargo.Count >= 32)
            {
                foreach (var candidate in cargo)
                {
                    if (candidate.hand != -1) continue;
                    Clear(candidate);
                    break;
                }
            }
            var t = OreArt.Make(scene, Catalog.Ore[ore] + " sample", OreArt.Gem(ore));
            t.gameObject.layer = 2;
            t.position = at;
            t.gameObject.AddComponent<SphereCollider>().radius = .105f;
            var body = t.gameObject.AddComponent<Rigidbody>();
            body.mass = .16f;
            body.drag = .9f;
            body.angularDrag = 1.84f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var item = new Sample { ore = ore, body = body, created = Time.time, looseSince = Time.time };
            cargo.Add(item);
            return item;
        }

        void CreateLoose(int ore, Vector3 at)
        {
            if (g.p.pending[ore] >= 100000) { g.Say("Recover loose ore at the Lift House"); return; }
            var s = SampleAt(ore, at);
            s.body.velocity = up * 1.35f + Vector3.ProjectOnPlane(g.rig.head.position - at, up).normalized * .36f;
            s.body.angularVelocity = Random.onUnitSphere * 4f;
            g.p.pending[ore]++;
            g.Dirty();
            RefreshLocker();
        }

        public void RecallWithdrawal()
        {
            foreach (var s in hands) if (s != null && s.reserved) Clear(s);
        }

        public bool Withdraw(int ore)
        {
            if ((uint)ore >= Catalog.Ore.Length || g.p.ores[ore] == 0) return false;
            RecallWithdrawal();
            if (toolHand >= 0 && hands[1 - toolHand] != null) Stow();
            int i = IsHolding(1) ? 0 : 1;
            if (IsHolding(i)) { g.Say("Free a hand to take ore"); return false; }
            var s = SampleAt(ore, g.rig.hands[i].palm.position);
            s.reserved = true;
            Hold(s, i);
            g.Say("Place in hopper to sell\nRelease grip elsewhere to return");
            return true;
        }

        void Hold(Sample s, int i)
        {
            var h = g.rig.hands[i];
            s.hand = i;
            hands[i] = s;
            s.release = h.grip;
            h.busy = true;
            s.body.isKinematic = true;
            s.body.detectCollisions = false;
            h.Buzz(.31f, .06f);
            g.Sound(Cue.Grab, h.palm.position);
            if (!s.reserved && Time.time >= hintAt)
            {
                g.Say("Trigger or lift to shoulder to pack\nRelease grip to drop");
                hintAt = Time.time + 12;
            }
        }

        bool InReach(int i, Vector3 target, float radius)
        {
            Transform palm = g.rig.hands[i].palm;
            Vector3 delta = target - palm.position;
            if (delta.sqrMagnitude < radius * radius) return true;
            if (!g.rig.Desktop) return false;
            var eye = g.rig.head;
            var sight = target - eye.position;
            return sight.sqrMagnitude <= 3.6f && Vector3.Dot(eye.forward, sight.normalized) > .955f &&
                !Physics.Linecast(eye.position, target, 1, QueryTriggerInteraction.Ignore);
        }

        bool TryGrab(int i)
        {
            Sample best = null;
            float d = float.PositiveInfinity;
            foreach (var s in cargo)
            {
                if (s.hand >= 0 || !InReach(i, s.body.position, .285f)) continue;
                float delta = (s.body.position - g.rig.hands[i].palm.position).sqrMagnitude;
                if (delta >= d) continue;
                best = s; d = delta;
            }
            if (best != null) { Hold(best, i); return true; }
            if (InReach(i, locker.TransformPoint(0,.88f,-.24f), .41f))
            {
                Recover();
                return true;
            }
            return false;
        }

        // Reconcile held units and undeployed stock before reclaiming any visible samples.
        void Recover()
        {
            int added = 0;
            for (int ore = Catalog.Ore.Length - 1; ore >= 0; --ore)
            {
                int held = 0;
                foreach (var s in hands) if (s != null && !s.reserved && s.ore == ore) ++held;
                while (g.p.pending[ore] > held && g.p.Add(ore))
                {
                    --g.p.pending[ore];
                    ++added;
                }
                int available = g.p.pending[ore] - held;
                for (int i = cargo.Count - 1; i >= 0; --i)
                {
                    var s = cargo[i];
                    if (s.hand < 0 && s.ore == ore && available-- <= 0) Clear(s);
                }
            }
            if (added == 0)
            {
                g.Say(g.p.Count >= g.p.Capacity ? "Sell first to free pack space" : "No unclaimed ore");
                return;
            }
            RefreshLocker();
            g.Dirty();
            g.Say("Recovered " + added + " ore");
            g.Sound(Cue.Grab, locker.position + up);
        }

        void Pack(Sample s)
        {
            if (s.reserved) { Clear(s); g.Say("Returned to pack"); return; }
            if (!g.p.Add(s.ore))
            {
                if (Time.time >= hintAt - 9)
                {
                    g.Say("Pack full • carry to sell or upgrade");
                    hintAt = Time.time + 12;
                }
                return;
            }
            --g.p.pending[s.ore];
            g.rig.hands[s.hand].Buzz(.34f, .055f);
            g.Sound(Cue.Rustle, s.body.transform.position);
            g.Say(Catalog.Ore[s.ore] + " packed   " + g.p.Count + "/" + g.p.Capacity);
            Clear(s);
            RefreshLocker();
            g.Dirty();
        }

        void SellOne(Sample s)
        {
            if (s.reserved)
            {
                if (g.p.ores[s.ore] == 0) { Clear(s); return; }
                --g.p.ores[s.ore];
            }
            else --g.p.pending[s.ore];
            int price = Catalog.Price[s.ore];
            g.p.Credit(price);
            g.Sound(Cue.Sell, hopper.position + up);
            g.Say(Catalog.Ore[s.ore] + "   +$" + price);
            Burst(hopper.position + up, 5, 7);
            if (s.hand >= 0) g.rig.hands[s.hand].Buzz(.47f, .09f);
            Clear(s);
            RefreshLocker();
            g.Sold(price);
        }

        public void SellAll()
        {
            RecallWithdrawal();
            if (g.p.Count == 0) { g.Ping(Cue.Denied); g.Say("Pack is empty"); return; }
            int earned = g.p.SellAll();
            g.Ping(Cue.Sell);
            g.Say("Sold all ore   +$" + earned);
            Burst(hopper.position + up, 5, 12);
            g.Sold(earned);
        }

        void MoveOre()
        {
            for (int j = cargo.Count - 1; j >= 0; j--)
            {
                var s = cargo[j];
                int i = s.hand;
                var t = s.body.transform;
                if (i >= 0)
                {
                    var palm = g.rig.hands[i].palm;
                    t.SetPositionAndRotation(palm.position + palm.forward * .078f, palm.rotation);
                }
                var point = hopper.InverseTransformPoint(t.position);
                if (point.y > .76f && point.y < 1.19f && Mathf.Abs(point.x) < .35f &&
                    Mathf.Abs(point.z) < .31f && Time.time - s.created > .18f)
                {
                    SellOne(s);
                    continue;
                }
                if (i < 0)
                {
                    float far = (t.position - g.rig.head.position).sqrMagnitude;
                    if (far > 2500 || t.position.y < -34 || (far > 81 && Time.time - s.looseSince > 80))
                        Clear(s);
                    continue;
                }
                var h = g.rig.hands[i];
                if (!h.tracked) continue;
                if (h.gripDown) s.release = true;
                bool stash = NearBag(i) || (h.triggerDown && !g.ui.Blocking && Time.time - s.created > .13f);
                if (stash)
                {
                    Pack(s);
                    if (hands[i] == null) continue;
                }
                if (s.release && h.gripUp)
                {
                    if (s.reserved) { Clear(s); g.Say("Returned to pack"); continue; }
                    s.hand = -1;
                    hands[i] = null;
                    h.busy = false;
                    s.looseSince = Time.time;
                    s.body.isKinematic = false;
                    s.body.detectCollisions = true;
                    s.body.velocity = Vector3.ClampMagnitude(h.velocity, 4f);
                    g.Sound(Cue.Drop, t.position, .63f);
                }
            }
        }

        void BuildStations()
        {
            var iron = Art.C(0x263449);
            var cobalt = Art.C(0x415677);
            var brass = Art.C(0xbe6b3c);
            var amber = Art.C(0xffbd5e);
            var mint = Art.C(0x67fff0);
            var black = Art.C(0x0b1823);
            for (int i = 0; i < 2; ++i)
            {
                bool sell = i == 0;
                Vector3 p = sell ? g.world.chute : new Vector3(4.5f, 0,-1.5f);
                var frame = Art.Group(scene, sell ? "Weigh hopper" : "Recovery locker", p);
                frame.rotation = Quaternion.LookRotation(p.normalized);
                if (sell) hopper = frame; else locker = frame;
                Art.Box(frame, up * .075f, new Vector3(.89f,.15f,.82f), iron);
                Art.Box(frame, up * .42f, new Vector3(.74f,.71f,.65f), cobalt, true);
                Art.Box(frame, up * .19f, new Vector3(.78f,.045f,.7f), brass);
                for (int j = -1; j <= 1; j += 2)
                {
                    for (int k = -1; k <= 1; k += 2)
                    {
                        var a = new Vector3(j * .35f, .12f, k * .32f);
                        Art.Rod(frame, a, a + up * .7f, .045f, brass);
                        Art.Ball(frame, a + up * .044f, Vector3.one * .092f, amber, false, .5f);
                    }
                    Art.Box(frame, new Vector3(j * .411f,.855f,0), new Vector3(.098f,.21f,.83f), iron);
                    Art.Box(frame, new Vector3(0,.855f,j * .369f), new Vector3(.92f,.21f,.094f), iron);
                    Art.Box(frame, new Vector3(j * .402f,.963f,0), new Vector3(.02f,.018f,.79f), sell ? mint : amber, false, 1);
                    Art.Box(frame, new Vector3(0,.963f,j * .36f), new Vector3(.805f,.018f,.02f), sell ? mint : amber, false, 1);
                }
                Art.Box(frame, up * .775f, new Vector3(.75f,.015f,.66f), black);
                for (int j = -3; j <= 3; ++j)
                    Art.Rod(frame, new Vector3(j * .086f,.793f,-.31f), new Vector3(j * .086f,.793f,.31f), .015f, brass);
                Art.Box(frame, new Vector3(0,.54f,-.333f), new Vector3(.64f,.235f,.036f), black);
                Art.Text(frame, sell ? "ORE  IN" : "LOST  ORE", new Vector3(0,.535f,-.358f), .07f, sell ? mint : amber);
                Art.Box(frame, new Vector3(0,1.225f,.31f), new Vector3(.96f,.333f,.066f), iron);
                Art.Box(frame, new Vector3(0,1.39f,.31f), new Vector3(1,.035f,.09f), brass);
                Art.Text(frame, sell ? "ASSAY   /   SELL" : "RECOVERY", new Vector3(0,1.277f,.265f), .064f, sell ? mint : amber);
                var tag = Art.Text(frame, sell ? "Place ore in the hopper" : "", new Vector3(0,1.155f,.265f), .043f, Color.white);
                if (!sell) lockerTag = tag;
                Art.Batch(frame);
            }
        }
    }
}
