using UnityEngine;

namespace Mines
{
    public sealed partial class World
    {
        void Interior(Sector s, Room room)
        {
            s.Solid(V(0,-.26f,0), V(22,.52f,22));
            s.Solid(V(0,Sky+.22f,0), V(22,.44f,22));
            Terrain(s, room);
            for (int i = 0; i < 4; ++i)
            {
                var q = Yaw(90*i);
                int address = room.exits[i];
                if (address < 0)
                {
                    Cliff(s, room.stone, q, -Half, Half, 0, Sky);
                    continue;
                }
                Cliff(s, room.stone, q, -Half, -Door, 0, Sky);
                Cliff(s, room.stone, q, Door, Half, 0, Sky);
                Cliff(s, room.stone, q, -Door, Door, Arch, Sky);
                Room neighbour = rooms[address];
                if (neighbour.secret)
                {
                    // Leftover survey tape and a broken seal betray the opening.
                    for (int k = -1; k <= 1; k += 2)
                    {
                        for (int j = 0; j < 5; j++)
                        {
                            s.Stone(q * V(k * 2.25f, j * .85f, 10.96f), 2.2f, s.R(.86f,1.13f), room.stone);
                        }
                        s.Solid(q * V(k * 2.15f,2.2f,11), V(1.38f,4.4f,1.2f), q);
                        s.Beam(q * V(k*1.7f,.1f,10), q * V(k*1.2f,3.8f,10.35f), .28f, Oak, true);
                        s.Beam(q * V(k*2.8f,.75f,10.1f), q * V(k*1.08f,1.14f,9.9f), .14f, Brass);
                        s.Box(q * V(k*1.48f,1.17f,9.86f), V(.14f,.08f,.08f), room.accent, false, .9f, q);
                    }
                    for (int j = -2; j <= 2; ++j)
                        s.Crystal(q*V(j*.54f,4.5f,10.9f), q*V(j*.57f,s.R(2.9f,3.8f),10.54f), .54f, room.stone, 0);
                    continue;
                }

                bool upward = neighbour.level < room.level || neighbour.depth < room.depth ||
                    (neighbour.depth == room.depth && neighbour.id < room.id);
                int light = upward ? Ice : Gold;
                Frame(s, q, 10.72f, light);
                s.Box(q * V(0,3.76f,10.34f), V(5.07f,.94f,.15f), Coal, true, 0, q);
                s.Box(q * V(0,3.28f,10.325f), V(4.88f,.046f,.17f), light, false, .87f, q);
                string dest = neighbour.name.ToUpperInvariant();
                if (neighbour.level > room.level) dest = "L" + neighbour.level + "   /   " + dest;
                s.Label(q * V(0,3.79f,10.245f), 90*i, dest, dest.Length > 16 ? .225f : .288f, Cream);
                s.Glow(q * V(0,2.45f,10), light, 5.5f, 1.36f);
                if (!room.safe || i == 0)
                {
                    var begin = q * V(0,0,room.safe ? 3.65f : 1.58f);
                    Rails(s, begin, q * V(0,0,Half), q, light);
                }
            }
            Fixtures(s, room);
        }

        static void Terrain(Sector s, Room room)
        {
            // The floor stays precisely planar so hands never snag on a facet.
            // Silhouettes and variation come from irregularly spaced stone facets.
            const int n = 16;
            var floor = new Vector3[n+1,n+1];
            var roof = new Vector3[n+1,n+1];
            for (int i = 0; i <= n; ++i)
            for (int j = 0; j <= n; ++j)
            {
                float x = -Half + 2*Half*i/n, z = -Half + 2*Half*j/n;
                var p = V(x + (i == 0 || i == n ? 0 : s.R(-.35f,.35f)), 0,
                    z + (j == 0 || j == n ? 0 : s.R(-.35f,.35f)));
                floor[i,j] = p;
                roof[i,j] = p + Up * (i == 0 || j == 0 || i == n || j == n ? Sky : Sky - s.R(0,.72f));
            }
            for (int i = 0; i < n; ++i)
            for (int j = 0; j < n; ++j)
            {
                int color = room.id == 7 ? 0x40303d : room.stone;
                s.Triangle(floor[i,j], floor[i,j+1], floor[i+1,j+1], color, s.R(.94f,1.16f));
                s.Triangle(floor[i,j], floor[i+1,j+1], floor[i+1,j], color, s.R(.95f,1.18f));
                s.Triangle(roof[i,j], roof[i+1,j+1], roof[i,j+1], room.stone, s.R(.5f,.95f));
                s.Triangle(roof[i,j], roof[i+1,j], roof[i+1,j+1], room.stone, s.R(.55f,.90f));
            }
            if (room.safe) return;
            for (int t = 0; t < 65; ++t)
            {
                Vector3 at = V(s.R(-10.2f,10.2f),0,s.R(-10.2f,10.2f));
                if (Mathf.Min(Mathf.Abs(at.x), Mathf.Abs(at.z)) < 1.5f) continue;
                s.Stone(at, s.R(.05f,.18f), s.R(.04f,.23f), t%5 == 0 ? Iron : room.stone);
            }
        }

        static void Cliff(Sector s, int stone, Quaternion yaw, float left, float right, float lower, float upper)
        {
            int nx = Mathf.CeilToInt((right-left)/1.55f), ny = Mathf.CeilToInt((upper-lower)/1.82f);
            s.Solid(yaw*V((left+right)*.5f,(lower+upper)*.5f,Half+.13f),
                V(right-left,upper-lower,.5f), yaw);
            var field = new Vector3[nx+1,ny+1];
            for (int ix = 0; ix <= nx; ++ix)
            for (int iy = 0; iy <= ny; ++iy)
            {
                float dx = Mathf.Lerp(left,right,ix/(float)nx);
                float dy = Mathf.Lerp(lower,upper,iy/(float)ny);
                bool edge = ix == 0 || iy == 0 || ix == nx || iy == ny;
                var v = edge ? Vector3.zero : V(s.R(-.33f,.33f), s.R(-.56f,.56f), s.R(-.32f,.035f));
                field[ix,iy] = yaw * (V(dx,dy,Half) + v);
            }
            for (int ix = 0; ix < nx; ++ix)
            for (int iy = 0; iy < ny; ++iy)
            {
                s.Triangle(field[ix,iy], field[ix,iy+1], field[ix+1,iy+1], stone, s.R(.73f,1.19f));
                s.Triangle(field[ix,iy], field[ix+1,iy+1], field[ix+1,iy], stone, s.R(.76f,1.18f));
            }
        }

        static void Rails(Sector s, Vector3 begin, Vector3 end, Quaternion q, int light)
        {
            var v = q * V(.58f,0,0);
            var lift = q * V(0,.035f,0);
            int steps = Mathf.RoundToInt((end-begin).magnitude/.82f);
            for (int i = 0; i < steps; ++i)
            {
                var p = Vector3.Lerp(begin, end, (i+.5f)/steps);
                s.Box(p+lift*.19f, V(1.65f,.028f,.17f), i%3 == 1 ? 0x663e31 : 0x4a3331, false, 0, q);
                if (i%4 != 2) continue;
                for (int k = -1; k <= 1; k += 2)
                {
                    s.Box(p+v*(k*1.26f)+lift*.64f, V(.11f,.047f,.07f), light, false, .87f, q);
                }
            }
            for (int k = -1; k <= 1; k += 2)
            {
                s.Box((begin+end)*.5f + lift + k*v, V(.073f,.055f,(begin-end).magnitude), Iron, false, 0, q);
                s.Box((begin+end)*.5f + lift*1.84f + k*v, V(.05f,.011f,(begin-end).magnitude), 0x928d85, false, 0, q);
            }
        }

        static void Frame(Sector s, Quaternion q, float z, int color)
        {
            for (int k = -1; k <= 1; k += 2)
            {
                s.Box(q * V(k*2.48f,2.2f,z), V(.38f,4.4f,.4f), Oak, true, 0, q);
                s.Box(q * V(k*2.48f,.43f,z), V(.53f,.86f,.55f), Coal, true, 0, q);
                s.Box(q * V(k*2.48f,.76f,z), V(.56f,.08f,.58f), Brass, false, 0, q);
                s.Beam(q * V(k*2.48f,2.86f,z), q * V(k*1.23f,4.18f,z), .26f, Oak, true);
                s.Box(q * V(k*2.48f,2.4f,z), V(.41f,.17f,.42f), color, false, .89f, q);
            }
            s.Box(q * V(0,4.23f,z), V(5.56f,.34f,.5f), Iron, true, 0, q);
        }

        void Passage(Room a, Room b)
        {
            int side = Bearing(a,b);
            var q = Yaw(90*side);
            var entry = a.spawn + q * V(0,0,Half);
            var exit = b.spawn - q * V(0,0,Half);
            var s = new Sector(network, a.name + " - " + b.name, (entry+exit)*.5f, q, a.id*1337+b.id);
            var chord = V(0,exit.y-entry.y,Pitch-2*Half);
            float length = chord.magnitude;
            var slope = Quaternion.FromToRotation(Vector3.forward, chord);
            s.Solid(slope*V(0,-.35f,0), V(Door*2,.70f,length+.04f), slope);
            // Use a vertical extrusion for tunnel walls so even steep portals
            // meet their room thresholds along the full height, without wedges.
            for (int f = -1; f <= 1; f += 2)
                s.Solid(V(f*(Door+.18f),Arch*.5f,0), V(.52f,Arch+Mathf.Abs(chord.y)+.4f,Pitch-2*Half));
            s.Solid(Up * (Arch+.25f), V(Door*2,.55f,length+3), slope);
            for (int i = 0; i < 12; ++i)
            {
                var p = chord * (i/12f-.5f);
                var r = chord * ((i+1)/12f-.5f);
                var sideV = V(Door,0,0);
                s.Face(p-sideV, r-sideV, r+sideV, p+sideV, b.stone, s.R(.95f,1.17f));
                var top = Up * Arch;
                s.Face(p+sideV+top, r+sideV+top, r-sideV+top, p-sideV+top, b.stone, s.R(.48f,.78f));
                for (int f = -1; f <= 1; f += 2)
                {
                    var v = sideV * f;
                    var c = (p+r)*.5f + v * .89f + Up*s.R(1.3f,3.2f);
                    var p0 = (f > 0 ? p : r) + v;
                    var p1 = (f > 0 ? r : p) + v;
                    s.Triangle(p0, p1, c, b.stone, s.R(.77f,1.06f));
                    s.Triangle(p1, p1+top, c, b.stone, s.R(.65f,1.05f));
                    s.Triangle(p1+top, p0+top, c, b.stone, s.R(.61f,.82f));
                    s.Triangle(p0+top, p0, c, b.stone, s.R(.7f,1.1f));
                }
            }

            if (!b.secret) Rails(s, chord*-.5f, chord*.5f, slope, b.accent);
            for (int i = 1; i < 8; i+=2)
            {
                float t = i/8f-.5f;
                var p = chord*t;
                int f = i%4 == 1 ? 1 : -1;
                if (!b.secret)
                {
                    for (int k = -1; k <= 1; k += 2)
                    {
                        s.Box(p+V(k*2.49f,2.1f,0), V(.28f,4.32f,.29f), Oak, true);
                        s.Beam(p+V(k*2.5f,2.82f,0), p+V(k*1.31f,4.31f,0), .2f, Oak, true);
                    }
                    s.Box(p+V(0,4.25f,0), V(5.41f,.27f,.31f), Oak, true);
                    Lantern(s, p + V(1.72f*f,2.31f,0), p + V(1.72f*f,4.23f,0), i<=3 ? Gold : b.accent);
                }
                else
                {
                    s.Crystal(p+V(f*2.45f,4.56f,0), p+V(f*1.8f,1.68f,0), .7f, b.stone, .02f);
                    s.Crystal(p+V(-f*1.9f,-.12f,0),p+V(-f*1.55f,1.21f,.23f),.27f,b.accent);
                    s.Glow(p+V(-f*1.75f,1.06f,.25f), b.accent, 4, 1.6f);
                }
            }
            int last = a.portals[side];
            for (int step = 1; step < 6; ++step)
                last = Point(step < 3 ? a : b, Vector3.Lerp(entry, exit, step/6f), last);
            Edge(last,b.portals[(side+2)%4]);

            if (a.level != b.level)
            {
                int minimum = Mathf.Max(a.level,b.level);
                // Gate is a separate movable group: opening does not rebuild the
                // static passage. Both thresholds remain traversable after unlock.
                var barrier = Art.Group(s.root, "Level " + minimum + " seal", V(0,0,-.4f));
                Art.Box(barrier, V(0,2,0), V(Door*2,5,.21f), Art.C(Coal), true);
                for (int i = -4; i <= 4; ++i)
                {
                    Art.Box(barrier, V(i*.58f,2,-.13f), V(.51f,4.4f,.08f), Art.C(Iron));
                    Art.Box(barrier, V(i*.58f,.62f,-.2f), V(.35f,.15f,.06f), Art.C(Red), false, .95f);
                }
                Art.Box(barrier, V(0,1.6f,-.2f), V(4.3f,1.25f,.11f), Art.C(Coal));
                Art.Text(barrier, "LEVEL " + minimum + " REQUIRED", V(0,1.79f,-.27f), .22f, Art.C(Gold));
                Art.Text(barrier, b.name.ToUpperInvariant(), V(0,1.37f,-.27f), .16f, Art.C(Cream));
                Art.Batch(barrier);
                meshes.Add(barrier.GetComponent<MeshFilter>().sharedMesh);
                gates.Add(new Gate {barrier = barrier.gameObject, minimum = minimum});
            }
            Register(s);
        }

        static void Lantern(Sector s, Vector3 p, Vector3 hook, int color)
        {
            s.Rod(p + Up*.27f,hook,.022f,Coal,0,5);
            s.Rod(p - Up*.19f,p + Up*.19f,.128f,color,1,6);
            for (int k = -1; k <= 1; k += 2)
            {
                s.Rod(p + Up*(.19f*k),p + Up*(.285f*k),.19f,Brass,0,6);
                s.Beam(p + V(k*.12f,-.19f,0),p + V(k*.12f,.19f,0),.024f,Coal);
            }
            s.Glow(p,color,4.65f,1.68f);
        }
    }
}
