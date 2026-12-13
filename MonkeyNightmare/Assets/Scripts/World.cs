using System.Collections.Generic;
using UnityEngine;

namespace Mines
{
    public sealed class Room
    {
        public int id, level, depth;
        public string name;
        public Vector3 spawn;
        public bool secret, safe;
        internal int stone, accent, fog;
        internal readonly int[] exits = { -1, -1, -1, -1 };
        internal readonly int[] portals = new int[4];
    }

    public sealed class NavNode
    {
        public int index, room, oreSpot = -1;
        public Vector3 pos;
        public bool cover;
        public readonly List<int> links = new List<int>(4);
    }

    public struct Deposit
    {
        public Vector3 pos;
        public int ore;
    }

    public sealed partial class World : System.IDisposable
    {
        readonly Game g;
        readonly Transform network;
        readonly List<Transform> sectors = new List<Transform>();
        readonly List<Gate> gates = new List<Gate>();
        readonly List<Vector2Int> routes = new List<Vector2Int>();
        public readonly List<Room> rooms = new List<Room>();
        public readonly List<NavNode> nav = new List<NavNode>();
        public readonly List<Deposit> deposits = new List<Deposit>();
        public readonly Vector3 shop = new Vector3(-3,0,3);
        public readonly Vector3 sell = new Vector3(3,0,3);
        public readonly Vector3 chute = new Vector3(4.5f,0,1.5f);
        public readonly Vector3 mirror = new Vector3(0,0,-5);
        const float Pitch = 40, Half = 11, Sky = 9, Door = 2.8f, Arch = 4.5f;
        const int Coal = 0x172031, Iron = 0x45506a, Brass = 0xca7941, Oak = 0x81452e,
            Ice = 0x6de7dc, Gold = 0xffb25d, Cream = 0xffedc5, Red = 0xff4739;
        static readonly Vector3 Up = Vector3.up;
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Quaternion Yaw(float degrees) => Quaternion.Euler(0, degrees, 0);
        float nextHazard, nextBeacon;

        struct Gate { public GameObject barrier; public int minimum; }
        readonly List<Mesh> meshes = new List<Mesh>();

        void Register(Sector sector)
        {
            sector.Finish();
            sectors.Add(sector.root);
            meshes.Add(sector.root.GetComponent<MeshFilter>().sharedMesh);
        }

        public void Dispose()
        {
            foreach (var mesh in meshes) if (mesh) Object.Destroy(mesh);
            meshes.Clear();
        }

        public World(Game game)
        {
            g = game;
            network = Art.Group(g.transform, "Forgotten Mines", Vector3.zero);
            // Positions are measured in grid cells, elevations in metres. New
            // routes must be orthogonal and span exactly one grid interval.
            Add("Lift House",      0,   0, 0,  1, 0, 0x384664, Ice,      0x23354b);
            Add("Rustworks",       0,   0, 1,  1, 0, 0x39404f, Gold,     0x372a31);
            Add("Dark Forest",    -1,   0, 0,  1, 0, 0x203f3e, 0x74e5ac, 0x10262f);
            Add("Sunken Lab",      1,  -3, 0,  1, 0, 0x49566b, 0x77dafc, 0x193246);
            Add("Containment",     1,  -5, 1,  1, 1, 0x3f394a, Red,      0x361d32);
            Add("Abandoned Mines", 0,  -5, 2,  1, 1, 0x574349, Gold,     0x382833);
            Add("Crystal Caverns", 0, -10, 3, 10, 2, 0x493e72, 0xd48aff, 0x342055);
            Add("Lava Depths",     1, -15, 3, 20, 3, 0x682e30, 0xff7531, 0x561d19);
            Add("Void Tunnels",    1, -20, 4, 35, 4, 0x204352, 0x38ffd9, 0x103442);
            Add("Nightmare Abyss", 0, -25, 4, 50, 5, 0x3c213b, 0xff224d, 0x2b0923);
            Add("Root Cellar",    -1,  -4, 1,  1, 1, 0x263c42, 0xa0fccc, 0x1b3734, true);
            Add("Cold Storage",    1,  -8, 2,  1, 1, 0x324554, 0x74d8ff, 0x133040, true);
            Add("Singing Vault",  -1, -12, 3, 10, 2, 0x373561, 0x79bcff, 0x281b45, true);
            Add("Last Sanctuary", -1, -25, 4, 50, 5, 0x412139, 0xff6494, 0x3a1124, true);

            Connect(0,1); Connect(0,2); Connect(0,3);
            Connect(1,4); Connect(1,5); Connect(2,10); Connect(3,4);
            Connect(1,10); Connect(4,11); Connect(5,11);
            Connect(5,6); Connect(6,7); Connect(6,12);
            Connect(7,8); Connect(8,9); Connect(9,13);

            foreach (var room in rooms)
            {
                var sector = new Sector(network, room.name, room.spawn, Quaternion.identity, 7013 + room.id);
                Interior(sector, room);
                Pathways(room);
                Register(sector);
            }
            foreach (var route in routes) Passage(rooms[route.x], rooms[route.y]);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 7;
            RenderSettings.fogEndDistance = 36;
            RenderSettings.fogColor = Art.C(rooms[0].fog);
            Focus(Vector3.zero);
        }

        void Add(string name, int x, int y, int z, int level, int depth, int stone, int accent, int fog, bool secret = false)
        {
            rooms.Add(new Room {
                id = rooms.Count, name = name, spawn = V(x * Pitch, y, z * Pitch), level = level,
                depth = depth, safe = rooms.Count == 0, secret = secret, stone = stone, accent = accent, fog = fog
            });
        }

        static int Bearing(Room a, Room b)
        {
            Vector3 d = b.spawn - a.spawn;
            if (d.x > 1) return 1;
            if (d.x < -1) return 3;
            return d.z > 0 ? 0 : 2;
        }

        void Connect(int a, int b)
        {
            int side = Bearing(rooms[a], rooms[b]);
            rooms[a].exits[side] = b;
            rooms[b].exits[(side+2)%4] = a;
            routes.Add(new Vector2Int(a,b));
        }

        public Room At(Vector3 pos)
        {
            Room nearest = rooms[0];
            float distance = float.MaxValue;
            for (int i = 0; i < rooms.Count; ++i)
            {
                var diff = rooms[i].spawn - pos;
                float d = diff.x * diff.x + diff.z * diff.z;
                if (d < distance) { distance = d; nearest = rooms[i]; }
            }
            return nearest;
        }

        public int Nearest(Vector3 pos)
        {
            int result = 0;
            float distance = float.MaxValue;
            for (int i = 0; i < nav.Count; ++i)
            {
                float d = (nav[i].pos - pos).sqrMagnitude;
                if (d < distance) { distance = d; result = i; }
            }
            return result;
        }

        int Point(Room room, Vector3 p, int from = -1, bool cover = false)
        {
            int index = nav.Count;
            nav.Add(new NavNode {index = index, room = room.id, pos = p, cover = cover});
            if (from >= 0) Edge(from, index);
            return index;
        }

        void Edge(int a, int b)
        {
            nav[a].links.Add(b);
            nav[b].links.Add(a);
        }

        // Eight seams per chamber. The first pick always has workable seams on
        // the upper loop. The two top ores occur only at the last two depths.
        static readonly int[][] Seams = {
            new[] {0,0,1,0,0,1,0,0}, new[] {0,1,2,0,3,1,0,2},
            new[] {1,0,0,2,0,0,1,0}, new[] {0,3,1,0,2,1,1,0},
            new[] {1,0,3,4,1,2,1,0}, new[] {0,2,4,3,1,2,3,0},
            new[] {3,5,4,6,3,5,4,6}, new[] {5,6,7,5,4,7,6,8},
            new[] {7,6,8,9,6,7,9,8}, new[] {8,9,10,8,9,10,9,8},
            new[] {2,3,0,1,4,2,3,0}, new[] {2,3,4,4,0,1,2,3},
            new[] {4,5,6,5,6,5,4,5}, new[] {8,9,10,10,9,10,8,9}
        };

        void Pathways(Room room)
        {
            Vector3 c = room.spawn;
            int middle = Point(room, c);
            var axis = new int[4];
            var corners = new int[4];
            for (int i = 0; i < 4; ++i)
            {
                var q = Yaw(90*i);
                axis[i] = Point(room, c + q * V(0,0,5.7f), middle);
                if (room.exits[i] >= 0)
                    room.portals[i] = Point(room, c + q * V(0,0,Half), axis[i]);
                if (!room.safe)
                    corners[i] = Point(room, c + q * V(5.7f,0,5.7f), axis[i]);
            }
            if (room.safe)
            {
                // Three easily reached practice seams. The home hub is excluded
                // from all autonomous movement, including the merchant area.
                deposits.Add(new Deposit { pos = V(-1.35f,0,5.2f), ore = 0 });
                deposits.Add(new Deposit { pos = V( 1.35f,0,5.2f), ore = 0 });
                deposits.Add(new Deposit { pos = V( 2.0f,0,7.2f), ore = 1 });
                return;
            }
            for (int i = 0; i < 4; ++i)
            {
                var q = Yaw(90*i);
                int next = (i+1)%4;
                Edge(corners[i], axis[next]);
                // Four cover pockets, each hidden by a load-bearing pillar.
                int cover = Point(room, c + q * V(9.2f,0,9.2f), -1, true);
                for (int side = 0; side < 2; ++side)
                {
                    int spot = Point(room, c + q * (side == 0 ? V(5.7f,0,8.35f) : V(8.35f,0,5.7f)), corners[i]);
                    int bypass = Point(room, c + q * (side == 0 ? V(6,0,9.2f) : V(9.2f,0,6)), spot);
                    Edge(bypass, cover);
                    var rock = c + q * (side == 0 ? V(4.6f,0,8.35f) : V(8.35f,0,4.6f));
                    nav[spot].oreSpot = deposits.Count;
                    deposits.Add(new Deposit {pos = rock, ore = Seams[room.id][i*2+side]});
                }
            }
        }

        public void Focus(Vector3 pos)
        {
            // Fog is opaque by 36 m. Leave enough space for a room's diagonal,
            // even on a jump. Actor navigation data is independent of rendering.
            for (int i = 0; i < sectors.Count; ++i)
            {
                var s = sectors[i];
                bool active = (s.position - pos).sqrMagnitude < 56*56;
                if (active != s.gameObject.activeSelf) s.gameObject.SetActive(active);
            }
            for (int i = 0; i < gates.Count; ++i)
            {
                var d = gates[i];
                bool locked = !g.Free && !g.p.CanEnter(d.minimum);
                if (d.barrier.activeSelf != locked) d.barrier.SetActive(locked);
            }
        }

        public void Tick()
        {
            Vector3 pos = g.rig.Feet;
            var room = At(pos);
            Focus(pos);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, Art.C(room.fog), Time.deltaTime * 2.5f);
            if (Time.time > nextBeacon)
            {
                nextBeacon = Time.time + Random.Range(7f,15f);
                Vector3 source = room.spawn + V(Random.Range(-8f,8f), 2.6f, Random.Range(-8f,8f));
                g.Sound(room.safe ? Cue.Chime : room.id == 2 || room.id == 8 ? Cue.Rustle : Cue.Crack, source,
                    room.safe ? .15f : .37f, Random.Range(.32f,.57f));
            }
            if (pos.y < -33 || (!g.Free && !g.p.CanEnter(room.level)))
            {
                g.Warp(rooms[0].spawn);
                g.Say("Lift recalled to safety");
                return;
            }
            if (room.id != 7 || g.god || g.Sandbox || g.wildlife.IsMonster || Time.time < nextHazard) return;
            Vector3 local = pos - room.spawn;
            float dx = Mathf.Abs(local.x)-3.25f, dz = Mathf.Abs(local.z)-3.25f;
            if (local.y < .28f && dx*dx + dz*dz < 1.85f*1.85f)
            {
                nextHazard = Time.time + 1.5f;
                g.Sound(Cue.Crack, pos);
                g.Warp(room.spawn);
                g.Say("Molten rock! Follow the black rails.");
            }
        }
    }
}
