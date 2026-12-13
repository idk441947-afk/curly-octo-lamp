using UnityEngine;

namespace Mines
{
    public sealed partial class World
    {
        static void Cluster(Sector s, Vector3 p, float size, int color)
        {
            s.Crystal(p-Up*.15f,p+V(.083f,size,-.11f),size*.157f,color,.76f);
            for (int i = 0; i < 6; ++i)
            {
                var v = Yaw(i*60+s.R(-11,11))*V(0,0,size);
                float h = size*s.R(.27f,.78f);
                s.Crystal(p+v*.093f-Up*.08f,p+v*s.R(.22f,.38f)+Up*h,h*.157f,color,s.R(.28f,.86f));
            }
            s.Glow(p+Up*(size*.51f),color,size*1.68f,1.23f);
        }

        static void Geode(Sector s, Room room)
        {
            // Radial facets meet a dark seam overhead. Drifts fall from the
            // roof, with an icy core hidden inside the violet outer crystals.
            for (int i = 0; i < 4; ++i)
            {
                var q = Yaw(i*90);
                var p = q*V(3.25f,0,3.25f);
                int hue = i%2 == 0 ? 0xe899ff : 0x7cbfff;
                Cluster(s,p,3.13f,hue);
                s.Solid(p+Up*.97f,V(1.19f,1.95f,1.19f));
                s.Rod(p+Up*1.4f,p+Up*3.01f,.33f,hue,.65f,6,true);
                s.Glow(p+Up*.37f,hue,4.6f,1.36f);
                for (int k = -1; k <= 1; k+=2)
                {
                    var drift = q*V(6.51f*k,0,10.12f);
                    Cluster(s,drift,1.36f,hue);
                    s.Crystal(drift+Up*8.84f,drift+q*V(.21f,3.56f,-1.28f),.64f,hue,.48f);
                }
            }
            for (int i = 0; i < 18; ++i)
            {
                var q = Yaw(20*i);
                var a = q * V(0,8.95f,s.R(1.14f,4.8f));
                s.Crystal(a, a+q*V(.26f,-s.R(2.75f,4.42f),-.39f), s.R(.26f,.71f),
                    i%3==0 ? 0x65c5ff : room.accent,.62f);
            }
            s.Crystal(Up*8.88f,Up*3.49f,1.31f,0x94ebff,.95f);
            s.Glow(Up*6.36f,0x71ccff,7f,1.48f);
            s.Glow(Up*.87f,0xcd67ff,4.22f,.97f);
            Ring(s,Up*.013f,1.91f,.048f,0xbe9eff,.62f,24,3);
        }

        static void Foundry(Sector s)
        {
            for (int i = 0; i < 4; ++i)
            {
                var q = Yaw(i*90);
                var p = q*V(3.25f,0,3.25f);
                // Each pool occupies a gap between two safe rails. The visible
                // yellow rind corresponds to the heat boundary tested in Tick.
                s.Rod(p,p+Up*.027f,1.96f,0xff7424,1,14);
                s.Rod(p+Up*.028f,p+Up*.032f,1.75f,0xffbb45,1,15);
                for (int j = 0; j < 9; ++j)
                {
                    var r = Yaw(j*40);
                    var d = r*V(0,0,s.R(1.13f,1.79f));
                    s.Stone(p+d,.25f,s.R(.14f,.31f),0x7a2a26,.42f);
                    s.Beam(p+d*.5f+Up*.052f,p+d+Up*.052f,.038f,0xffff9a,false,1);
                }
                Ring(s,p+Up*.045f,1.84f,.081f,0xffed79,1,18,3);
                s.Glow(p+Up*.5f,0xff7022,5.62f,2.18f);
                // Heavy ore carriers hang on opposing overhead conveyor runs.
                var bucket = p+Up*(i%2 == 0 ? 3.15f : 4.36f);
                s.Rod(bucket,bucket+Up*1.18f,.79f,Iron,0,8);
                s.Rod(bucket+Up*.28f,bucket+Up*.42f,.86f,0xff8738,.83f,8);
                s.Rod(bucket+Up*1.04f,bucket+Up*1.26f,.88f,Brass,0,8);
                s.Solid(bucket+Up*.64f,V(1.44f,1.28f,1.44f));
                for (int k = -1; k <= 1; k+=2)
                {
                    var a = bucket+q*V(k*.68f,1.15f,0);
                    var b = p+q*V(k*.54f,7.25f,0);
                    s.Rod(a,b,.061f,Coal,0,5,true);
                    s.Box(q*V(0,7.28f,3.25f+k*.57f),V(7.66f,.31f,.27f),Coal,true,0,q);
                    var furnace = q*V(k*6.61f,0,10.23f);
                    s.Rod(furnace,furnace+Up*6,.48f,Oak,0,8,true);
                    for (int j = 0; j < 4; ++j)
                    {
                        var v = furnace+Up*(.83f+1.55f*j);
                        s.Rod(v,v+Up*.36f,.55f,0xff6929,.98f);
                    }
                    s.Beam(furnace+Up*5.94f,q*V(k*3.6f,7.28f,3.25f+k*.57f),.63f,Oak,true);
                    s.Glow(furnace+Up*2,Red,4.2f,1.28f);
                }
            }
            s.Glow(Up*6.81f,Red,8,1.13f);
        }

        static void Fungus(Sector s, Vector3 p, float height, int lamp)
        {
            var cap = p+Up*height;
            s.Rod(p,cap,.104f*height,0x7e8b9d,.26f,6);
            s.Rod(cap-Up*(.1f*height),cap,.38f*height,lamp,1);
            s.Stone(cap+Up*(.05f*height),.42f*height,.51f*height,0x68538c,.46f);
            s.Glow(cap,lamp,2.56f*height,1.81f);
        }

        static void Marsh(Sector s)
        {
            // Travertine pools and an inverted growth of hanging vines. The
            // moon pools are shallow, walkable surfaces unlike the lava below.
            for (int i = 0; i < 4; ++i)
            {
                var q = Yaw(i*90);
                var p = q*V(3.25f,0,3.25f);
                int color = i%2==0 ? 0x49e6dc : 0x79b4ff;
                s.Rod(p,p+Up*.019f,2.1f,0x107c8b,.69f,12);
                Ring(s,p+Up*.033f,2.08f,.076f,color,.92f,12);
                Ring(s,p+Up*.032f,1.13f,.033f,color,.76f,12,4);
                Fungus(s,p,1.89f,color);
                Fungus(s,p+q*V(-.71f,0,-.81f),.76f,0xcf66ff);
                Fungus(s,p+q*V(.43f,0,-.79f),.94f,0x5eeed9);
                s.Solid(p+Up*.91f,V(.49f,1.89f,.49f));
                s.Solid(p+Up*1.94f,V(1.34f,.48f,1.34f));
                for (int j = 0; j < 5; ++j)
                {
                    var a = q*V(s.R(-4,4),8.87f,s.R(4,6));
                    var b = a+q*V(s.R(-.71f,.71f),-s.R(3.71f,5.81f),0);
                    s.Rod(a,b,.066f,0x35746a,0,5,true);
                    for (int k = 1; k < 5; ++k)
                    {
                        var v = Vector3.Lerp(a,b,k*.19f);
                        s.Crystal(v,v+q*V(k%2==0?.28f:-.28f,-.28f,.09f),.09f,0x40948b,.22f);
                    }
                    s.Stone(b,.29f,.091f,j%2==0 ? color : 0xb66aff,.91f);
                }
                s.Glow(p+Up*4.6f,0xcb4fff,6.8f,1.01f);
            }
            s.Glow(Up*.51f,0x46ddff,4.2f,1.17f);
        }

        static void Abyss(Sector s)
        {
            // The missing expedition named this place for its four watching eyes.
            for (int i = 0; i < 4; ++i)
            {
                var q = Yaw(i*90);
                var p = q*V(3.25f,0,3.25f);
                int vein = i%2==0 ? 0xff2754 : 0xf355a9;
                s.Stone(p+Up*.57f,1.78f,1.06f,0x2a192c);
                s.Crystal(p,p+Up*4.52f,.69f,0x771d3b,.35f);
                s.Solid(p+Up*1.7f,V(1.24f,3.42f,1.24f));
                s.Beam(p+q*V(-.49f,.32f,-.37f),p+q*V(-.25f,3.29f,-.35f),.12f,vein,false,.91f);
                var v = p+Up*3.26f;
                var w = q*V(.82f,5.88f,.82f);
                s.Rod(v,w,.43f,0x401d35,0,6,true);
                s.Rod(w,w+Up*2.93f,.64f,0x492034,0,6,true);
                for (int j = 0; j < 7; ++j)
                {
                    var a = q*V(j*.77f-2.31f,7.59f,3.21f);
                    s.Crystal(a,a+q*V(.12f,s.R(-2.71f,-.93f),-.43f),.34f,0x96425d,.38f);
                }
                for (int j = 0; j < 4; ++j)
                {
                    var a = p+Yaw(j*90)*V(.35f,.2f,0);
                    var b = p+Yaw(j*90)*V(1.61f,.07f,.25f);
                    s.Crystal(a,b,.26f,vein,.72f);
                }
                var eye = q*V(0,5.25f,1.68f);
                s.Box(eye,V(3.56f,1.88f,.46f),0x241526,false,0,q);
                s.Rod(eye-q*V(0,0,.18f),eye-q*V(0,0,.3f),.73f,vein,.99f,12);
                var iris = eye - q*V(0,0,.34f);
                s.Box(iris,V(.18f,1.35f,.055f),Coal,false,0,q);
                for (int k = -1; k <= 1; k += 2)
                for (int h = -1; h <= 1; h += 2)
                    s.Beam(eye+q*V(k*1.53f,0,-.36f),eye+q*V(0,h*.78f,-.36f),.12f,vein,false,.86f);
                s.Glow(eye,vein,6.3f,1.2f);
                s.Glow(p+Up*1.09f,vein,4.8f,1.53f);
            }
            Ring(s,Up*.019f,1.87f,.073f,0xff245a,.85f,24,3);
            s.Glow(Up*.54f,Red,3.14f,.88f);
        }

        static void Relic(Sector s, Room room)
        {
            // Four lost survey stations each enclose a single humming artefact.
            Ring(s,Up*.018f,1.81f,.083f,room.accent,.93f,28,7);
            Ring(s,Up*.017f,2.15f,.064f,Brass,.46f,28);
            s.Crystal(Up*6.3f,Up*2.96f,.86f,room.accent,.94f);
            s.Crystal(Up*6.3f,Up*7.66f,.86f,room.accent,.69f);
            s.Glow(Up*3.68f,room.accent,7.51f,1.26f);
            s.Glow(Up*.52f,room.accent,4.31f,.85f);
            for (int i = 0; i < 8; ++i)
            {
                var q = Yaw(i*45);
                var a = q*V(0,5.04f,2.68f);
                s.Rod(a+Up*3.5f,a,.032f,Coal,0,5);
                s.Rod(a-Up*s.R(.64f,2f),a,.145f,Brass,.34f,6,true);
                s.Rod(a-Up*.16f,a,.19f,room.accent,.86f,6);
            }
            if (room.id == 10) return;
            for (int i = 0; i < 4; ++i)
            {
                var q = Yaw(i*90);
                var p = q*V(3.25f,0,3.25f);
                s.Box(p+Up*.42f,V(1.39f,.84f,1.39f),Iron,true);
                s.Box(p+Up*.87f,V(1.48f,.075f,1.48f),Brass);
                Cluster(s,p+Up*.91f,s.R(1.32f,2.55f),room.accent);
                s.Solid(p+Up*1.42f,V(.76f,1.12f,.76f));
            }
        }
    }
}
