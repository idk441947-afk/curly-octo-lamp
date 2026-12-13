using UnityEngine;

namespace Mines
{
    public sealed partial class World
    {
        // The centre and the square at radius 5.7 are reserved for navigation.
        // Large props sit in one of two rings of islands between the pathways.
        static void Fixtures(Sector s, Room room)
        {
            bool workshop = room.id == 0 || room.id == 1 || room.id == 3 || room.id == 4 ||
                room.id == 5 || room.id == 7 || room.id == 11;
            bool woodland = room.id == 2 || room.id == 10;
            for (int i = 0; i < 4; ++i)
            {
                var q = Yaw(i*90);
                var corner = q * V(7.5f,0,7.5f);
                var inner = q * V(3.25f,0,3.25f);
                if (workshop)
                {
                    Column(s,corner,room.accent,room.id==5);
                    s.Box(q * V(0,7.45f,7.5f), V(15,.46f,.55f), Iron, true, 0, q);
                    s.Box(q * V(0,7.74f,7.5f), V(15,.08f,.69f), Brass, false, 0, q);
                    Lantern(s,q*V(4,2.65f,7.25f),q*V(4,7.45f,7.25f),room.accent);
                }
                else if (woodland)
                {
                    Tree(s, corner, q, 1.05f);
                    Tree(s, inner, q, .83f);
                    for (int k = 0; k < 14; k++)
                    {
                        var p = q * V(s.R(2.7f,9.3f),0,s.R(2.7f,9.3f));
                        if ((p-inner).sqrMagnitude > 3f && (p-corner).sqrMagnitude > 1.25f) continue;
                        s.Crystal(p,p+V(.22f,s.R(.21f,.77f),-.13f),.1f,0x589565,.1f);
                    }
                    Fungus(s,inner+q*V(.2f,0,-.76f),.62f,room.accent);
                    Fungus(s,corner+q*V(-.4f,0,-.71f),.81f,0x89f5cd);
                }
                else
                {
                    int glow = i%2 == 0 && room.depth == 2 ? 0x71dbff : room.accent;
                    s.Solid(corner+Up*1.53f,V(1.35f,3.06f,1.35f));
                    s.Stone(corner+Up*.76f,2.42f,1.1f,room.stone);
                    s.Stone(corner+Up*1.8f,2.24f,.86f,room.stone);
                    Cluster(s,corner+Up*1.8f,3.22f,glow);
                    s.Crystal(corner + Up*8.9f, corner + Up*4.2f, 1.27f, room.stone, .05f);
                    s.Glow(corner+Up*1.3f,glow,5.4f,1.7f);
                }
                if (!workshop || room.id == 5)
                {
                    // A broken rocky lip along the ceiling, with pendant quartz.
                    for (int j = 0; j < 12; ++j)
                    {
                        var p = q*V(s.R(-10,10),8.97f,s.R(8.5f,10.56f));
                        bool lit = (j % 6 == 0) && !woodland;
                        s.Crystal(p, p+V(.21f, -s.R(1.1f,3.1f),.08f),s.R(.27f,.95f),
                            lit ? room.accent : room.stone,lit ? .46f : 0);
                    }
                }
            }

            switch (room.id)
            {
                case 0: Home(s); break;
                case 1: Works(s); break;
                case 2: Forest(s); break;
                case 3: Lab(s,false); break;
                case 4: Lab(s,true); break;
                case 5: Mine(s); break;
                case 6: Geode(s,room); break;
                case 7: Foundry(s); break;
                case 8: Marsh(s); break;
                case 9: Abyss(s); break;
                default: Relic(s,room); break;
            }
        }

        static void Column(Sector s, Vector3 p, int light, bool wood)
        {
            s.Box(p+Up*4.45f,V(1,8.9f,1),wood ? Oak : Iron,true);
            foreach (float h in new[] {.44f, 3.5f, 6.6f, 8.2f})
            {
                s.Box(p+Up*h,V(1.23f,.65f,1.23f),Coal,true);
                s.Box(p+Up*(h+.25f),V(1.27f,.13f,1.27f),Brass);
                s.Box(p+Up*(h-.14f),V(1.24f,.075f,1.24f),light,false,.75f);
            }
        }

        static void Ring(Sector s, Vector3 center, float radius, float width, int color, float glow, int count = 20, int skip = 0)
        {
            for (int i = 0; i < count; ++i)
            {
                if (skip > 0 && i%skip == 0) continue;
                var q = Yaw(i*360f/count);
                s.Box(center+q*V(0,0,radius),V(2*radius*Mathf.Tan(Mathf.PI/count)*.975f,.022f,width),color,false,glow,q);
            }
        }

        static void Home(Sector s)
        {
            // Brass lift dial inlaid into the floor. A suspended clock face and
            // two crossed pick heads form the survey company's original badge.
            Ring(s,Up*.014f,1.31f,.067f,Brass,.27f,32);
            Ring(s,Up*.013f,1.46f,.1f,Ice,.78f,32,4);
            s.Box(V(0,4.30f,6.6f),V(7.32f,1.65f,.28f),Coal,true);
            s.Box(V(0,4.3f,6.42f),V(7.03f,1.4f,.13f),0x293647);
            s.Box(V(0,3.55f,6.39f),V(7.27f,.053f,.12f),Brass,false,.61f);
            s.Box(V(0,5.05f,6.39f),V(7.27f,.053f,.12f),Brass,false,.61f);
            s.Label(V(0,4.53f,6.34f),0,"MONKEY NIGHTMARE",.395f,Cream);
            s.Label(V(0,3.97f,6.34f),0,"THE   FORGOTTEN   MINES",.205f,Gold);
            for (int k = -1; k <= 1; k += 2)
            {
                s.Rod(V(k*2.89f,5,6.6f),V(k*2.89f,8.9f,6.6f),.064f,Brass);
                s.Box(V(k*3.34f,4.29f,6.34f),V(.13f,.13f,.1f),Ice,false,.83f,Quaternion.Euler(0,0,45));
                s.Rod(V(k*3.26f,8.86f,3.55f),V(k*3.26f,3.52f,3.55f),.075f,Coal);
                Lantern(s,V(k*3.26f,2.83f,3.55f),V(k*3.26f,3.55f,3.55f),k > 0 ? Ice : Gold);
                s.Glow(V(k*2.15f,.99f,2.3f),k > 0 ? Ice : Gold,5.35f,1.08f);
                // Heavy winding drums and ore sacks behind the counters.
                for (int z = -1; z <= 1; z += 2)
                {
                    var p = V(k*7.48f,0,z*4.64f);
                    s.Rod(p+Up*.08f,p+Up*2.21f,1.12f,Iron,0,10);
                    s.Solid(p+Up*1.2f,V(1.96f,2.4f,1.96f));
                    for (int j = 0; j < 6; j++)
                        s.Rod(p+Up*(.31f+j*.31f),p+Up*(.47f+j*.31f),1.19f,Brass,0,10);
                    s.Rod(p+Up*2.25f,p+Up*8.86f,.18f,Coal,0,8,true);
                    s.Glow(p+Up*2.0f,Gold,5.8f,.98f);
                }
            }
            var eye = V(0,5.82f,6.6f);
            s.Rod(eye,eye-V(0,0,.23f),1.08f,Brass,0,12);
            s.Rod(eye-V(0,0,.24f),eye-V(0,0,.28f),.96f,Coal,0,12);
            for (int k = -1; k <= 1; k += 2)
            {
                s.Beam(eye+V(-k*.46f,-.58f,-.33f),eye+V(k*.43f,.48f,-.33f),.105f,Gold,false,.73f);
                s.Beam(eye+V(k*.17f,.65f,-.34f),eye+V(k*.47f,.46f,-.34f),.13f,Cream,false,.88f);
                s.Beam(eye+V(k*.47f,.46f,-.34f),eye+V(k*.69f,.18f,-.34f),.13f,Cream,false,.88f);
            }
            s.Glow(eye-V(0,0,.5f),Gold,5,.91f);
            s.Glow(V(0,1.1f,0),Ice,4.7f,.64f);
            s.Glow(V(0,1.05f,5.78f),Gold,3.95f,1.35f);
            s.Glow(V(0,1.1f,-4.4f),Ice,5.3f,1.2f);
        }

        static void Works(Sector s)
        {
            // Gantry chains, belt drums, hand-over-hand lateral traverse.
            for (int i = 0; i < 4; ++i)
            {
                var q = Yaw(i*90);
                var p = q*V(3.25f,0,3.25f);
                s.Box(p+Up*.32f,V(2.06f,.64f,2.06f),Coal,true);
                s.Box(p+Up*.74f,V(2.12f,.21f,2.12f),Brass,true);
                s.Rod(p+Up*1.7f-q*V(0,0,.8f),p+Up*1.7f+q*V(0,0,.8f),.96f,Iron,0,10);
                for (int j = -1; j <= 1; j+=2)
                {
                    var center = p+Up*1.7f+q*V(0,0,j*.87f);
                    s.Rod(center-q*V(0,0,.08f),center+q*V(0,0,.08f),1.08f,Oak,0,10);
                    s.Rod(center-q*V(0,0,.14f),center+q*V(0,0,.14f),.38f,Gold,.6f);
                    for (int d = 0; d < 3; ++d)
                    {
                        var v = q * (Quaternion.Euler(0,0,d*60) * V(.96f,0,0));
                        s.Beam(center-v+q*V(0,0,j*.095f),center+v+q*V(0,0,j*.095f),.12f,Brass);
                    }
                    s.Rod(p+q*V(j*.48f,2.38f,0),p+q*V(j*.48f,8.7f,0),.084f,Iron,0,6,true);
                }
                s.Solid(p+Up*1.7f,V(1.89f,2.08f,1.88f));
                s.Glow(p+Up*1.25f,Gold,4.8f,1.5f);
                s.Rod(p+Up*5,q*V(3.25f,5,-3.25f),.125f,Brass,0,8,true);
            }
        }

        static void Forest(Sector s)
        {
            // An old rope walk weaves between the trees. Crossed trunks and
            // draping lianas are actual grip surfaces.
            for (int i = 0; i < 4; ++i)
            {
                var q = Yaw(i*90);
                var a = q*V(3.25f,4.04f,3.25f); var b = q*V(3.25f,4.04f,-3.25f);
                s.Rod(a,b,.135f,Oak,0,7,true);
                var top = q*V(3.25f,4.11f,.8f);
                s.Rod(top,top-Up*2.68f,.069f,0x96a358,0,6,true);
                s.Glow(q*V(2.34f,4,2.34f),0x63e4ac,5.5f,.87f);
                for (int j = 0; j < 12; j++)
                {
                    var p = q*V(s.R(-7,7),s.R(.5f,6),s.R(3.7f,9));
                    s.Rod(p,p+Up*.037f,.025f,0xd3f780,.97f,4);
                }
            }
        }

        static void Tree(Sector s, Vector3 p, Quaternion q, float scale)
        {
            var mid = p + q*V(.05f,3.6f,.16f);
            var crown = p+q*V(-.42f,6.97f,.16f);
            s.Rod(p-Up*.52f,mid+Up*.24f,.53f*scale,0x57352e,0,7,true);
            s.Rod(mid-Up*.17f,crown,.42f*scale,0x492f2b,0,7,true);
            for (int i = 0; i < 4; ++i)
            {
                var frame = q*Yaw(i*90+s.R(-22,22));
                var a = mid+Up*(i*.59f-1.32f);
                var b = a+frame*V(0,.42f,1.68f);
                s.Rod(a,b,.16f*scale,Oak,0,6,true);
                s.Crystal(b-frame*V(0,0,.3f),b+frame*V(.25f,.73f,.26f),.15f,Oak,0);
                s.Crystal(p+Up*.69f,p+frame*V(0,-.04f,.98f),.22f,0x56352c,0);
                s.Stone(crown+frame*V(0,s.R(-.71f,.98f),1.46f),2.1f,s.R(1.52f,2.26f),
                    i%2==0 ? 0x264937 : 0x337151);
            }
            s.Stone(crown+Up*.78f,2.06f,1.98f,0x25533d);
        }

        static void Lab(Sector s, bool breach)
        {
            int lamp = breach ? Red : 0x66f5ff;
            for (int i = 0; i < 4; ++i)
            {
                var q = Yaw(i*90);
                var p = q*V(3.25f,0,3.25f);
                s.Box(p+Up*.35f,V(1.87f,.7f,1.87f),Iron,true);
                s.Box(p+Up*.69f,V(1.9f,.067f,1.9f),lamp,false,.86f);
                s.Rod(p+Up*.84f,p+Up*3.65f,.73f,breach ? Coal : 0x2c969d,.42f,10);
                s.Solid(p+Up*2.25f,V(1.48f,3.06f,1.48f));
                for (int j = 0; j < 8; ++j)
                {
                    var d = Yaw(j*45)*V(.78f,0,0);
                    s.Rod(p+d+Up*.76f,p+d+Up*3.68f,.063f,j%2==0 ? Iron : lamp,j%2==0 ? 0 : .92f,5);
                }
                s.Rod(p+Up*3.63f,p+Up*4.3f,.95f,Iron,0,10);
                s.Rod(p+Up*4.2f,p+Up*8.72f,.25f,Coal,0,8,true);
                s.Rod(p+Up*4.07f,p+Up*4.18f,.97f,lamp,.86f,10);
                s.Glow(p+Up*1.57f,lamp,5.1f,1.73f);
                s.Box(q*V(0,5.82f,3.25f),V(6.86f,.36f,.52f),Iron,true,0,q);
                s.Box(q*V(0,5.59f,3.25f),V(5.42f,.15f,.32f),lamp,false,.9f,q);
                if (breach)
                {
                    var eye = p+q*V(-.56f,1.84f,-.56f);
                    for (int k = -1; k <= 1; k+=2)
                    {
                        var e = eye+q*V(k*.129f,.06f,-k*.129f);
                        s.Stone(e,.14f,.089f,Red,1);
                    }
                }
            }
            Ring(s,Up*.015f,2.23f,.16f,lamp,.65f,24,3);
            s.Glow(Up*.97f,lamp,4.9f,.72f);
            if (!breach) return;
            // A bent, broken suspension cage, hanging clear of the traversal lane.
            for (int k = 0; k < 12; ++k)
            {
                var p = Yaw(k*30)*V(0,0,1.66f);
                var t = Yaw((k+1)*30)*V(0,0,1.66f);
                s.Beam(p+Up*4.3f,t+Up*4.3f,.19f,Brass,true);
                s.Beam(p+Up*7,t+Up*7,.19f,Iron,true);
                if (k > 4 && k < 8)
                    s.Beam(p+Up*7,p*1.17f+Up*5.9f,.11f,Iron);
                else s.Beam(p+Up*7,p+Up*4.3f,.11f,Iron,true);
            }
            s.Label(V(0,3.67f,1.74f),0,"CONTAINMENT BREACH",.186f,Cream);
            s.Box(V(0,3.67f,1.82f),V(3.15f,.63f,.14f),0x811f2b,true);
        }

        static void Mine(Sector s)
        {
            for (int i = 0; i < 4; ++i)
            {
                var q = Yaw(90*i);
                var p = q*V(3.25f,0,3.25f);
                if (i%2 == 0)
                {
                    s.Box(p+Up*.75f,V(1.67f,.96f,1.21f),Iron,true,0,q);
                    s.Box(p+Up*1.25f,V(1.86f,.13f,1.38f),Brass,false,0,q);
                    for (int x = -1; x <= 1; x += 2)
                    {
                        for (int z = -1; z <= 1; z += 2)
                        {
                            s.Rod(p+q*V(x*.55f,.29f,z*.52f),p+q*V(x*.55f,.29f,z*.74f),.3f,Coal);
                            s.Stone(p+q*V(x*.4f,1.24f,z*.25f),.68f,.41f,Coal);
                        }
                    }
                }
                else
                {
                    Cluster(s,p,2.69f,0xff6951);
                    s.Solid(p+Up*.81f,V(1.04f,1.62f,1.04f));
                }
                s.Glow(p+Up*1.6f,i%2==0 ? Gold : 0xfc5251,5.8f,1.65f);
                var beam = q*V(3.25f,5.02f,3.25f);
                s.Box(beam,V(.55f,6.7f,.55f),Oak,true);
                s.Box(q*V(0,4.63f,3.25f),V(7.19f,.31f,1.02f),Oak,true,0,q);
                Lantern(s,q*V(1.34f,3.37f,3.25f),q*V(1.34f,4.57f,3.25f),Gold);
                var rope = q*V(-1.68f,4.49f,3.25f);
                s.Rod(rope,rope-Up*3.42f,.067f,Brass,0,6,true);
            }
        }
    }
}
