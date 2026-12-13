using System.Collections.Generic;
using UnityEngine;

namespace Mines
{
    public sealed class Wildlife
    {
        enum Task { Explore, Work, Flee, Hide, Track }

        sealed class Actor
        {
            public readonly Avatar avatar;
            public readonly Transform tool;
            public readonly Stack<int> path = new Stack<int>(24);
            public readonly bool hunter;
            public readonly int id;
            public Task task;
            public Vector3 pos, aim, heading, danger;
            public int goal, victim, blows;
            public bool active, direct;
            public float phase, thinkAt, waitUntil, resumeAt, impactAt, poseAt, stiffUntil, pace;

            public Actor(int id, bool hunter, Transform root)
            {
                this.id = id;
                this.hunter = hunter;
                avatar = new Avatar(root);
                avatar.Dress(hunter ? Art.C(0x240e2c) : Art.C(coats[id]), hunter ? 0 : 1, hunter);
                if (!hunter) tool = Mining.MakePick(1 + id % 3, avatar.Root);
                avatar.Root.gameObject.SetActive(false);
            }

            public void Place(int node, Vector3 feet, float now)
            {
                active = true;
                task = Task.Explore;
                goal = node;
                victim = -1;
                heading = Vector3.forward;
                pos = feet;
                path.Clear();
                direct = false;
                poseAt = stiffUntil = waitUntil = pace = 0;
                thinkAt = now + id * .047f;
            }

            public void Despawn(float until)
            {
                active = false;
                avatar.Root.gameObject.SetActive(false);
                resumeAt = until;
            }
        }

        static readonly int[] coats = { 0xbf602d, 0x2e9b9b, 0xb48ed9, 0xd8a949 };
        static readonly Vector3 chest = Vector3.up * .95f;
        const int Nobody = -1, Player = -2;
        const float WaveDuration = 45f, Stroke = .8f;
        readonly Actor[] miners = new Actor[4], hunters = new Actor[5];
        readonly Game g;
        readonly Transform root;
        readonly List<NavNode> nav;
        readonly TunnelPaths paths;
        readonly bool[] allowed;
        readonly System.Random dice = new System.Random(9349);
        float now, roarAt, vanishAt, visibleAt, warpAt, nextCheck, nextBeat, waveTime;
        float lostAt, chaseBegan, rewardAt, scareEnd;
        int wave;
        Actor scare;
        Room room;
        bool manualPeace, chased;
        Vector3 feet;

        public bool IsMonster { get; private set; }
        public bool NightVision { get; private set; }
        public bool Invisible => IsMonster && now < visibleAt;
        public int Kills { get; private set; }

        public Wildlife(Game game)
        {
            g = game;
            root = Art.Group(g.transform, "Shaft patrol", Vector3.zero);
            nav = g.world.nav;
            paths = new TunnelPaths(nav.ConvertAll(n => n.room), nav.ConvertAll(n => n.links));
            allowed = new bool[g.world.rooms.Count];
            for (int i = 0; i < miners.Length; i++) miners[i] = new Actor(i, false, root);
        }

        public void Dispose()
        {
            foreach (Actor m in miners) m.avatar.Dispose();
            foreach (Actor h in hunters) h?.avatar.Dispose();
        }

        string Cooldown(float t) => t <= now ? "OK" : Mathf.CeilToInt(t - now) + "s";

        public string Status
        {
            get
            {
                if (IsMonster)
                    return "Hunt " + Kills + "   Roar " + Cooldown(roarAt) +
                           "   " + (Invisible ? "Hidden " + Cooldown(visibleAt) : "Veil " + Cooldown(vanishAt)) +
                           "   Warp " + Cooldown(warpAt);
                if (manualPeace) return "Hunters cleared";
                if (g.mode == Mode.Survival)
                    return room.safe ? "Leave camp to start wave 1" : g.god ? "Wave paused during invincibility" :
                        "Wave " + wave + "   Hold out " + Mathf.CeilToInt(waveTime) + "s";
                if (chased) return "Pursued! Break line of sight";
                if (g.mode == Mode.Horror) return room.safe ? "Sheltered" : "Stay out of sight";
                if (g.mode == Mode.Monster) return "Miner form";
                return room.safe ? "Safe camp" : room.name;
            }
        }

        void ReadWorld()
        {
            now = Time.time;
            feet = g.rig.Feet;
            room = g.world.At(feet);
            foreach (Room r in g.world.rooms)
                allowed[r.id] = !r.safe && (g.Free || g.p.CanEnter(r.level));
        }

        public void Reset()
        {
            ReadWorld();
            foreach (Actor h in hunters) h?.Despawn(0);
            foreach (Actor m in miners) m.Despawn(0);
            wave = 1;
            waveTime = WaveDuration;
            Kills = 0;
            chased = manualPeace = false;
            scare = null;
            nextCheck = rewardAt = nextBeat = roarAt = vanishAt = warpAt = visibleAt = 0;
            IsMonster = NightVision = g.mode == Mode.Monster;
        }

        public void SetMonster(bool value)
        {
            if (IsMonster == value) return;
            IsMonster = NightVision = value;
            visibleAt = 0;
            chased = false;
            scare = null;
            nextCheck = 0;
            g.Ping(Cue.Warp);
            g.Say(value ? "Hunt miners. Tag one with either hand." : "Miner form restored");
        }

        bool Ready(float readyAt)
        {
            if (!IsMonster) return false;
            if (now >= readyAt) return true;
            g.Say("Ready in " + Cooldown(readyAt));
            return false;
        }

        public void Roar()
        {
            if (!Ready(roarAt)) return;
            roarAt = now + 6;
            g.Ping(Cue.Roar);
            foreach (Actor m in miners)
            {
                if (!m.active || (m.pos - feet).sqrMagnitude > 18 * 18) continue;
                Panic(m, feet);
                m.stiffUntil = now + 1.15f;
                g.Sound(Cue.Rustle, m.pos, 1, 1.4f);
            }
        }

        public void Vanish()
        {
            if (!Ready(vanishAt)) return;
            visibleAt = now + 5;
            vanishAt = now + 15;
            g.Ping(Cue.Rustle);
            g.Say("Hidden from miners for 5s");
        }

        public void ToggleVision()
        {
            if (!IsMonster) return;
            NightVision = !NightVision;
            g.Say(NightVision ? "Night vision on" : "Night vision off");
        }

        Room FindDen()
        {
            var rooms = g.world.rooms;
            int current = g.world.At(g.rig.Feet).id;
            for (int i = 1; i < rooms.Count; i++)
            {
                Room r = rooms[(current + i) % rooms.Count];
                if (!r.safe && !r.secret && (g.Free || g.p.CanEnter(r.level))) return r;
            }
            return null;
        }

        public string NextDen => FindDen()?.name ?? "next den";

        public void Warp()
        {
            if (!Ready(warpAt)) return;
            Room destination = FindDen();
            if (destination == null) { g.Say("No other open hunting ground"); return; }
            warpAt = now + 5;
            g.Warp(destination.spawn);
            g.Ping(Cue.Warp);
            g.Say(destination.name);
            nextCheck = 0;
        }

        public void Purge()
        {
            foreach (Actor h in hunters) h?.Despawn(0);
            manualPeace = true;
            scare = null;
            chased = false;
            g.Say("Hunters cleared. Spawn to resume.");
        }

        public void Spawn()
        {
            ReadWorld();
            if (AddHunter(true))
            {
                manualPeace = false;
                g.Say(room.safe ? "Hunter waiting outside camp" : "Hunter nearby");
            }
            else g.Say("No space for another hunter");
        }

        bool AddHunter(bool close)
        {
            for (int i = 0; i < hunters.Length; i++)
            {
                if (hunters[i] != null && hunters[i].active) continue;
                int n = SpawnPoint(close ? 4f : 10f, close ? 6f : 15f);
                if (n < 0) return false;
                Actor h = hunters[i] ?? (hunters[i] = new Actor(i, true, root));
                h.Place(n, nav[n].pos, now);
                g.Sound(Cue.Threat, h.pos + chest, .85f, .9f);
                return true;
            }
            return false;
        }

        float Dice() => (float)dice.NextDouble();

        int SpawnPoint(float minimum, float ideal)
        {
            int best = -1;
            float score = float.NegativeInfinity;
            foreach (NavNode n in nav)
            {
                if (!allowed[n.room]) continue;
                Vector3 delta = n.pos - feet;
                float dist = delta.magnitude;
                if (dist < minimum) continue;
                float s = Dice() * 6 - Mathf.Abs(dist - ideal);
                if (Vector3.Dot(delta, g.rig.head.forward) < 0) s += 3;
                if (s <= score || Occupied(n.index)) continue;
                score = s;
                best = n.index;
            }
            return best;
        }

        bool Occupied(int node)
        {
            foreach (Actor m in miners) if (m.active && m.goal == node) return true;
            foreach (Actor h in hunters) if (h != null && h.active && h.goal == node) return true;
            return false;
        }

        // Keep activity within earshot after using the lift, but never move a
        // visible actor. Hunting and survival both stop at the camp boundary.
        void Populate()
        {
            nextCheck = now + 1.25f;
            foreach (Actor m in miners)
            {
                if (m.active && allowed[nav[m.goal].room] && (m.pos - feet).sqrMagnitude < 42 * 42) continue;
                if (now < m.resumeAt) continue;
                int n = SpawnPoint(7f, 9f + 2f * m.id);
                if (n >= 0) m.Place(n, nav[n].pos, now);
                else m.Despawn(now + 1);
            }
            bool auto = !manualPeace && !room.safe && !IsMonster &&
                        (g.mode == Mode.Horror || g.mode == Mode.Survival);
            int count = 0;
            foreach (Actor h in hunters)
            {
                if (h == null || !h.active) continue;
                if (!allowed[nav[h.goal].room] || (auto && (h.pos - feet).sqrMagnitude > 42 * 42))
                    h.Despawn(0);
                else count++;
            }
            if (!auto) return;
            int desired = 1 + room.depth / 2 + (g.mode == Mode.Survival ? (wave - 1) / 2 : 0);
            if (count < desired) AddHunter(false);
        }

        void Search(Actor a)
        {
            int start = a.path.Count == 0 ? g.world.Nearest(a.pos) : a.path.Peek();
            paths.Search(start, allowed);
            a.direct = false;
        }

        void Route(Actor a, int goal)
        {
            paths.Trace(a.path, goal);
            if (a.path.Count > 0) a.goal = goal;
        }

        // Work crews favor nearby unoccupied strikes. A fleeing miner biases
        // escape routes toward cover and away from the last threat location.
        void Plan(Actor a, bool flee)
        {
            Search(a);
            bool work = !a.hunter && !flee && Dice() < .78f;
            float best = float.NegativeInfinity;
            int goal = -1;
            foreach (NavNode n in nav)
            {
                int hops = paths.Steps(n.index);
                if (hops < 1 || hops > 9) continue;
                float s = 7f * Dice() - .42f * hops;
                if (flee)
                {
                    s += Mathf.Min(15, Vector3.Distance(n.pos, a.danger)) + (n.cover ? 6f : 0);
                    s -= Mathf.Max(0, Vector3.Distance(n.pos, a.pos) - 15);
                }
                else
                {
                    if (work && n.oreSpot >= 0) s += 10;
                    if (a.hunter) s -= .5f * Vector3.Distance(n.pos, feet);
                }
                if (s <= best || Occupied(n.index)) continue;
                best = s;
                goal = n.index;
            }
            Route(a, goal);
            a.task = flee ? Task.Flee : Task.Explore;
            a.waitUntil = now + .2f;
        }

        static bool Clear(Vector3 a, Vector3 b)
        {
            return !Physics.Linecast(a, b, 1, QueryTriggerInteraction.Ignore);
        }

        void Panic(Actor a, Vector3 danger)
        {
            a.danger = danger;
            if (a.task == Task.Flee && a.path.Count > 0) return;
            Plan(a, true);
        }

        void SenseMiner(Actor a)
        {
            float limit = a.task == Task.Hide ? 3 : 8;
            Vector3 threat = feet;
            bool seen = IsMonster && !Invisible && !room.safe &&
                        (feet - a.pos).sqrMagnitude < limit * limit && Clear(a.pos + chest, g.rig.head.position);
            if (!seen)
            {
                foreach (Actor h in hunters)
                {
                    if (h == null || !h.active || (h.pos - a.pos).sqrMagnitude >= limit * limit ||
                        !Clear(a.pos + chest, h.pos + chest)) continue;
                    seen = true;
                    threat = h.pos;
                    break;
                }
            }
            if (seen) Panic(a, threat);
        }

        Vector3 Target(int id) => id == Player ? feet : miners[id].pos;

        void SenseHunter(Actor a)
        {
            int target = Nobody;
            float range = 9 + room.depth * 1.6f;
            if (!room.safe && !IsMonster &&
                (g.mode == Mode.Survival ||
                 ((feet - a.pos).sqrMagnitude < range * range && Clear(a.pos + chest, g.rig.head.position))))
                target = Player;
            if (target == Nobody)
            {
                float distance = 8 * 8;
                foreach (Actor m in miners)
                {
                    if (!m.active) continue;
                    float d = (a.pos - m.pos).sqrMagnitude;
                    if (d >= distance || (m.task == Task.Hide && d > 4) ||
                        !Clear(m.pos + chest, a.pos + chest)) continue;
                    target = m.id;
                    distance = d;
                }
            }
            a.victim = target;
            a.direct = false;
            if (target == Nobody)
            {
                // Continue to the last known location if sight was lost.
                if (a.task == Task.Track) a.task = Task.Explore;
                return;
            }

            Vector3 destination = Target(target);
            Vector3 delta = destination - a.pos;
            a.task = Task.Track;
            a.aim = Vector3.MoveTowards(destination, a.pos, .48f);
            // Only leave the graph for the last few steps where the body can fit, including on ramps.
            if (Mathf.Abs(delta.y) < 1.15f && delta.sqrMagnitude < 16 &&
                !Physics.SphereCast(a.pos + chest, .24f, delta.normalized, out _, (a.aim - a.pos).magnitude,
                                    1, QueryTriggerInteraction.Ignore))
            {
                a.path.Clear();
                a.direct = true;
                return;
            }
            int goal = g.world.Nearest(destination);
            if (goal != a.goal || a.path.Count == 0)
            {
                Search(a);
                Route(a, goal);
            }
        }

        void AtGoal(Actor a)
        {
            if (a.task == Task.Track || now < a.waitUntil) return;
            if (a.task == Task.Flee)
            {
                a.task = Task.Hide;
                a.waitUntil = now + 3 + Dice() * 2;
                a.aim = a.danger;
                return;
            }
            if (a.task == Task.Explore && !a.hunter && nav[a.goal].oreSpot >= 0)
            {
                a.task = Task.Work;
                a.aim = g.world.deposits[nav[a.goal].oreSpot].pos;
                a.blows = dice.Next(3, 7);
                a.impactAt = now + Stroke * .5f;
                return;
            }
            if (a.task == Task.Work)
            {
                if (now < a.impactAt) return;
                a.impactAt += Stroke;
                bool visible = (feet - a.pos).sqrMagnitude < 24 * 24;
                if (visible && !g.mining.TryNpcMine(a.aim, 1, a.aim + Vector3.up * .65f)) a.blows = 0;
                if (--a.blows > 0) return;
            }
            Plan(a, false);
        }

        void Move(Actor a, float dt)
        {
            bool run = a.task == Task.Flee || a.task == Task.Track;
            float top = a.hunter ? (run ? 1.95f + .22f * room.depth + .12f * Mathf.Min(wave - 1, 6) : 1.2f)
                                 : (run ? 2.35f : 1.02f);
            float speed = 0;
            Vector3 toward = a.heading;
            if (a.direct || a.path.Count != 0)
            {
                Vector3 next = a.direct ? a.aim : nav[a.path.Peek()].pos;
                toward = next - a.pos;
                if (now >= a.stiffUntil)
                {
                    speed = top;
                    a.pos = Vector3.MoveTowards(a.pos, next, speed * dt);
                    if (!a.direct && (next - a.pos).sqrMagnitude < .0001f) a.path.Pop();
                }
            }
            else
            {
                AtGoal(a);
                if (a.task == Task.Work || a.task == Task.Hide) toward = a.aim - a.pos;
            }
            toward.y = 0;
            if (toward.sqrMagnitude > .0001f)
                a.heading = Vector3.RotateTowards(a.heading, toward.normalized, dt * 7, 0);
            float oldPhase = a.phase;
            a.pace = Mathf.MoveTowards(a.pace, speed, dt * 8);
            a.phase += dt * (1.75f + a.pace * 3.8f);
            if (a.hunter && speed > 1 && (feet - a.pos).sqrMagnitude < 12 * 12 &&
                Mathf.FloorToInt(oldPhase / Mathf.PI) != Mathf.FloorToInt(a.phase / Mathf.PI))
                g.Sound(Cue.Step, a.pos, .48f, .78f);
        }

        // Rig coordinates are world-space. The right hand follows an arc so
        // the forward blade of the same pick used by the player meets the seam.
        void Pose(Actor a, bool scarePose = false)
        {
            float distance2 = (a.pos - feet).sqrMagnitude;
            bool visible = scarePose || distance2 < 32 * 32;
            if (a.avatar.Root.gameObject.activeSelf != visible) a.avatar.Root.gameObject.SetActive(visible);
            if (!visible || (!scarePose && now < a.poseAt)) return;
            a.poseAt = now + (distance2 > 12 * 12 ? 1f / 24f : 0);
            float swing = Mathf.Sin(a.phase) * Mathf.Clamp01(a.pace) * .38f;
            bool hiding = a.task == Task.Hide;
            bool work = a.task == Task.Work;
            float height = hiding ? .72f : a.hunter ? 1.44f : 1.27f;
            height += Mathf.Cos(a.phase * 2) * (.018f + a.pace * .016f);
            Quaternion body = Quaternion.LookRotation(a.heading);
            Vector3 eye = a.pos + Vector3.up * height;
            Quaternion look = body * Quaternion.Euler(work ? 22 : 0, hiding ? Mathf.Sin(a.phase) * 30 : 0, 0);
            Vector3 left = new Vector3(-.35f, -.82f, .28f + swing);
            Vector3 right = new Vector3(.35f, -.82f, .28f - swing);
            Quaternion hand = body;
            if (hiding)
            {
                left = new Vector3(-.24f, -.09f, .22f);
                right = new Vector3(.24f, -.09f, .22f);
            }
            if (work)
            {
                float t = .5f + .5f * Mathf.Cos((a.impactAt - now) * (Mathf.PI * 2 / Stroke));
                right = Vector3.Lerp(new Vector3(.32f, .12f, .06f), new Vector3(.14f, -.45f, .68f), t);
                hand = body * Quaternion.Euler(Mathf.Lerp(-40, 83, t), -8, 0);
            }
            if (a.hunter && a.task == Task.Track)
            {
                left.y = -.54f + swing;
                right.y = -.54f - swing;
                left.z += .32f;
                right.z += .32f;
            }
            if (scarePose)
            {
                Vector3 direction = g.rig.head.forward;
                eye = g.rig.head.position + direction * .82f;
                look = Quaternion.LookRotation(-direction, g.rig.head.up);
                body = look;
                left = new Vector3(-.32f, -.14f, .27f);
                right = new Vector3(.32f, -.14f, .27f);
            }
            Vector3 palm = eye + body * right;
            a.avatar.Pose(eye, look, eye + body * left, body, palm, hand, hiding, work || hiding);
            if (a.tool != null)
            {
                if (a.tool.gameObject.activeSelf != work) a.tool.gameObject.SetActive(work);
                if (work) a.tool.SetPositionAndRotation(palm, hand);
            }
        }

        void Capture(Actor m, bool byPlayer)
        {
            m.Despawn(now + 7);
            if (!byPlayer)
            {
                g.Sound(Cue.Rustle, m.pos);
                return;
            }
            Kills++;
            g.p.caught++;
            int xp = 30 + room.depth * 12;
            g.Ping(Cue.Chime);
            g.Say("Miner caught!  " + Kills + " tags   +" + xp + " XP");
            g.XP(xp);
        }

        void TryTag(Actor m)
        {
            if (!IsMonster || room.safe || g.ui.Blocking || (m.pos - feet).sqrMagnitude > 9) return;
            float height = m.task == Task.Hide ? .54f : .99f;
            foreach (Hand hand in g.rig.hands)
            {
                if (!hand.tracked) continue;
                Vector3 at = hand.palm.position;
                Vector3 body = m.pos + Vector3.up * Mathf.Clamp(at.y - m.pos.y, height - .31f, height + .31f);
                if ((at - body).sqrMagnitude > .46f * .46f || !Clear(at, body)) continue;
                hand.Buzz(.65f, .14f);
                Capture(m, true);
                return;
            }
        }

        void Caught(Actor h)
        {
            if (g.god || IsMonster || room.safe || scare != null) return;
            if (g.p.scares)
            {
                scare = h;
                scareEnd = now + .38f;
                g.Ping(Cue.Scare);
                foreach (Hand hand in g.rig.hands) hand.Buzz(.35f, .2f);
            }
            else ReturnHome();
        }

        void ReturnHome()
        {
            foreach (Actor h in hunters) h?.Despawn(0);
            scare = null;
            chased = false;
            nextCheck = 0;
            g.Warp(g.world.rooms[0].spawn);
            g.Say("Caught! Back at camp with your cargo.");
        }

        void UpdateHunt(bool pursuit, float dt)
        {
            if (pursuit && !room.safe && !IsMonster)
            {
                if (!chased)
                {
                    chaseBegan = now;
                    g.Ping(Cue.Threat);
                }
                chased = true;
                lostAt = now + 3.5f;
                if (now >= nextBeat)
                {
                    nextBeat = now + .93f;
                    g.Ping(Cue.Heart);
                }
            }
            else if (chased && (now >= lostAt || room.safe))
            {
                chased = false;
                if (now >= rewardAt && now - chaseBegan >= 3.5f && !g.god && g.mode != Mode.Survival)
                {
                    rewardAt = now + 22;
                    int xp = 35 + 10 * room.depth;
                    g.Say("Pursuit escaped   +" + xp + " XP");
                    g.Survived(xp);
                }
            }

            if (room.safe)
            {
                wave = 1;
                waveTime = WaveDuration;
            }
            else if (g.mode == Mode.Survival && !manualPeace && !IsMonster && !g.god)
            {
                waveTime -= dt;
                if (waveTime <= 0)
                {
                    int xp = 60 + room.depth * 20 + Mathf.Min(200, wave * 10);
                    g.Ping(Cue.Chime);
                    g.Say("Wave " + wave + " survived   +" + xp + " XP");
                    g.p.bestWave = Mathf.Max(g.p.bestWave, wave);
                    g.Survived(xp);
                    wave++;
                    waveTime = WaveDuration;
                }
            }
        }

        void Step(Actor a, float dt)
        {
            if (now >= a.thinkAt)
            {
                a.thinkAt = now + .20f + Dice() * .12f;
                if (a.hunter) SenseHunter(a);
                else SenseMiner(a);
            }
            Move(a, dt);
            Pose(a);
        }

        public void Tick()
        {
            ReadWorld();
            if (scare != null)
            {
                if (now < scareEnd) Pose(scare, true);
                else ReturnHome();
                return;
            }
            if (IsMonster && !g.ui.Blocking && g.rig.right.secondaryDown) Roar();
            if (now >= nextCheck) Populate();
            float dt = Mathf.Min(Time.deltaTime, .1f);
            foreach (Actor m in miners)
            {
                if (!m.active) continue;
                Step(m, dt);
                TryTag(m);
            }
            bool pursuit = false;
            foreach (Actor h in hunters)
            {
                if (h == null || !h.active) continue;
                Step(h, dt);
                if (h.victim == Nobody) continue;
                bool player = h.victim == Player;
                if (!player && !miners[h.victim].active) continue;
                Vector3 delta = Target(h.victim) - h.pos;
                if (player && delta.sqrMagnitude < 14 * 14) pursuit = true;
                if (delta.sqrMagnitude > 1.05f || !Clear(h.pos + chest, h.pos + delta + chest)) continue;
                if (player && !g.god && !IsMonster && !room.safe)
                {
                    Caught(h);
                    return;
                }
                if (!player) Capture(miners[h.victim], false);
            }
            UpdateHunt(pursuit, dt);
        }
    }
}
