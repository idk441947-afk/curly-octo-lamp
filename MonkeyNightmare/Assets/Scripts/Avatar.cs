// Original "pit macaque" model. All coordinates in metres relative to the eyes.
// One batched mesh per rigid segment. No imported characters or animation clips.
using UnityEngine;

namespace Mines
{
    public sealed class Avatar
    {
        public Transform Root { get; private set; }

        readonly bool firstPerson;
        readonly Transform[] upper = new Transform[2], lower = new Transform[2], palms = new Transform[2];
        readonly Transform[] fingers = new Transform[2];
        Transform chest, face;
        Color fur, shade, skin, bib;
        int hat;
        bool beast, lamp;
        Vector3 front = Vector3.forward;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Color Hex(int c) => Art.C(c);
        static readonly Color Ink = Hex(0x191922), Coal = Hex(0x333047), Brass = Hex(0xfab440);
        static readonly Color Ice = Hex(0x6afaea), Leather = Hex(0x703931), Lining = Hex(0xdf8240);

        public Avatar(Transform parent, bool firstPerson = false)
        {
            this.firstPerson = firstPerson;
            Root = Art.Group(parent, firstPerson ? "First person" : "Pit macaque", Vector3.zero);
        }

        Transform Part(string label) => Art.Group(Root, label, Vector3.zero);

        static void Bake(Transform part)
        {
            Art.Batch(part);
            // The source details have no colliders or behaviours, avoid carrying them through IK.
            if (!part.GetComponent<MeshFilter>()) return;
            for (int i = 0; i < part.childCount; i++)
                Object.Destroy(part.GetChild(i).gameObject);
        }

        static void Remove(Transform part)
        {
            if (!part) return;
            part.gameObject.SetActive(false);
            MeshFilter filter = part.GetComponent<MeshFilter>();
            if (filter && filter.sharedMesh) Object.Destroy(filter.sharedMesh);
            Object.Destroy(part.gameObject);
        }

        void RemoveBody()
        {
            Remove(chest);
            for (int i = 0; i < 2; i++)
            {
                Remove(upper[i]); Remove(lower[i]); Remove(palms[i]); Remove(fingers[i]);
            }
        }

        public void Dispose()
        {
            if (!Root) return;
            RemoveBody();
            Remove(face);
            Object.Destroy(Root.gameObject);
        }

        public void Dress(Color color, int headwear, bool monster, bool light = false)
        {
            bool change = !chest || color != fur || monster != beast;
            if (!change && headwear == hat && lamp == light) return;
            fur = color;
            hat = headwear;
            beast = monster;
            lamp = light;
            Color coat = beast ? Hex(0x352944) : fur;
            shade = Color.Lerp(coat, Ink, beast ? .68f : .37f);
            skin = beast ? Hex(0x665064) : Color.Lerp(Hex(0xffbf84), fur, .12f);
            bib = beast ? Hex(0x513956) : Color.Lerp(Hex(0xffdf98), fur, .16f);
            if (change)
            {
                RemoveBody();
                chest = Part("Vest & rucksack");
                Torso(coat);
                Bake(chest);
                for (int i = 0; i < 2; i++)
                {
                    int s = i == 0 ? -1 : 1;
                    upper[i] = Arm(coat, true);
                    lower[i] = Arm(coat, false);
                    palms[i] = Part("Palm");
                    fingers[i] = Part("Knuckles");
                    Paw(palms[i], fingers[i], s, coat);
                    Bake(palms[i]); Bake(fingers[i]);
                    fingers[i].SetParent(palms[i], false);
                    fingers[i].localPosition = V(0, .003f, .034f);
                }
            }
            if (firstPerson) return;
            Remove(face);
            face = Part("Mask & headgear");
            Features(coat);
            Headwear();
            Bake(face);
        }

        void Torso(Color coat)
        {
            Art.Ball(chest, V(0, -.35f, -.07f), V(.44f, .49f, .328f), coat);
            Art.Ball(chest, V(0, -.385f, .018f), V(.292f, .343f, .187f), bib);
            Art.Ball(chest, V(0, -.225f, -.057f), V(.514f, .247f, .28f), coat);
            if (beast)
            {
                for (int i = -1; i <= 1; i++)
                {
                    Art.Spike(chest, V(.135f * i, -.26f, -.12f), V(.2f * i, -.035f, -.237f), .065f, Ink);
                    Art.Spike(chest, V(.065f * i, -.27f, .088f), V(.045f * i, -.411f, .108f),
                        .019f, Hex(0xff1536), false, .93f);
                }
                return;
            }

            // External-frame bag with leather straps and a luminous winch clasp.
            Art.Box(chest, V(0, -.324f, -.255f), V(.308f, .346f, .153f), Leather);
            Art.Box(chest, V(0, -.397f, -.339f), V(.263f, .119f, .055f), Lining);
            Art.Box(chest, V(0, -.236f, -.342f), V(.325f, .131f, .049f), Lining);
            Art.Box(chest, V(0, -.302f, -.37f), V(.058f, .087f, .02f), Brass);
            Art.Box(chest, V(0, -.297f, -.382f), V(.035f, .033f, .009f), Ice, false, .78f);
            for (int s = -1; s <= 1; s += 2)
            {
                Art.Rod(chest, V(s * .139f, -.17f, -.269f), V(s * .159f, -.166f, .026f), .029f, Leather);
                Art.Rod(chest, V(s * .159f, -.166f, .026f), V(s * .126f, -.413f, .076f), .028f, Leather);
                Art.Box(chest, V(s * .146f, -.302f, .069f), V(.06f, .036f, .029f), Brass);
                Art.Rod(chest, V(s * .156f, -.478f, -.302f), V(s * .156f, -.168f, -.302f), .014f, Coal);
            }
            Art.Rod(chest, V(-.17f, -.146f, -.273f), V(.17f, -.146f, -.273f), .044f, Hex(0x528e8a));
        }

        Transform Arm(Color coat, bool upperArm)
        {
            Transform limb = Part(upperArm ? "Shoulder" : "Forearm");
            // +Z gets scaled to joint distance. The elbow hides the seam at full flexion.
            float r = upperArm ? .085f : .065f;
            Art.Rod(limb, Vector3.zero, V(0, 0, 1), r, coat);
            Art.Ball(limb, V(0, 0, .045f), V(r * 2.26f, r * 2.26f, .43f), coat);
            if (!upperArm)
            {
                Art.Rod(limb, V(0, 0, .786f), V(0, 0, .97f), .07f, shade);
                Art.Rod(limb, V(0, 0, .89f), V(0, 0, .935f), .072f,
                    beast ? Hex(0xff2240) : Brass, false, beast ? .93f : .2f);
            }
            Bake(limb);
            return limb;
        }

        void Paw(Transform palm, Transform digits, int s, Color coat)
        {
            Art.Ball(palm, V(0, 0, -.015f), V(.138f, .091f, .144f), coat);
            Art.Ball(palm, V(0, -.022f, .004f), V(.113f, .051f, .104f), skin);
            Art.Rod(palm, V(-s * .04f, -.003f, -.028f), V(-s * .076f, -.031f, .033f), .023f, skin);
            Art.Ball(palm, V(-s * .075f, -.032f, .036f), V(.04f, .044f, .045f), skin);
            for (int i = 0; i < 4; i++)
            {
                float x = s * (i - 1.5f) * .027f, z = i == 3 ? .055f : .074f - Mathf.Abs(i - 1) * .004f;
                Art.Rod(digits, V(x, 0, 0), V(x, -.007f, z), .0156f, skin);
                Art.Rod(digits, V(x, -.007f, z), V(x, -.032f, z + .015f), .014f, skin);
                if (beast)
                    Art.Spike(digits, V(x, -.018f, z), V(x, -.05f, z + .05f), .013f, Hex(0xe8d4b4));
            }
        }

        void Features(Color coat)
        {
            Art.Ball(face, V(0, .004f, -.135f), V(.377f, .345f, .331f), coat);
            Art.Ball(face, V(0, -.071f, -.004f), V(.237f, .148f, .139f), skin);
            Art.Ball(face, V(0, -.049f, .058f), V(.082f, .042f, .039f), Ink);
            for (int s = -1; s <= 1; s += 2)
            {
                Art.Ball(face, V(s * .186f, -.014f, -.121f), V(.113f, .138f, .08f), shade);
                Art.Ball(face, V(s * .193f, -.013f, -.095f), V(.08f, .094f, .052f), skin);
                Art.Spike(face, V(s * .092f, -.052f, -.122f), V(s * .174f, -.167f, -.074f), .061f, shade);
                Art.Ball(face, V(s * .06f, .005f, -.029f), V(.133f, .15f, .101f), beast ? Ink : bib);
                Art.Ball(face, V(s * .061f, .004f, .019f), V(.063f, .081f, .04f), Ink);
                Art.Ball(face, V(s * .06f, .004f, .033f), V(.039f, .054f, .025f),
                    beast ? Hex(0xff072c) : Hex(0xc06c29), false, beast ? 1f : .3f);
                Art.Ball(face, V(s * .059f, .002f, .045f), V(.021f, .034f, .009f),
                    beast ? Hex(0xff5429) : Ink, false, beast ? 1f : 0f);
                Art.Ball(face, V(s * .053f, .015f, .05f), V(.013f, .016f, .009f), Color.white, false, 1);
                Art.Rod(face, V(s * .024f, beast ? .022f : .06f, .027f), V(s * .108f, .061f, .006f), .015f, shade);
                Art.Rod(face, V(0, -.099f, .056f), V(s * .048f, -.088f, .05f), .006f, Ink);
                if (beast)
                {
                    Art.Spike(face, V(s * .072f, -.079f, .047f), V(s * .067f, -.153f, .066f), .017f, Hex(0xffe7b5));
                    Art.Spike(face, V(s * .113f, .108f, -.135f), V(s * .18f, .271f, -.214f), .061f, Ink);
                    Art.Spike(face, V(s * .126f, .122f, -.099f), V(s * .169f, .234f, -.173f), .017f, Hex(0xff273d), false, .95f);
                }
            }
            if (!beast && hat == 0)
                Art.Spike(face, V(0, .131f, -.152f), V(.077f, .221f, -.091f), .075f, coat);
        }

        void Headwear()
        {
            if (beast) return;
            Vector3 axis = V(0, 0, -.134f);
            if (hat == 1)
            {
                Art.Ball(face, V(0, .125f, -.129f), V(.399f, .206f, .36f), Brass);
                Art.Ball(face, V(0, .094f, -.099f), V(.434f, .036f, .401f), Brass);
                Art.Box(face, V(0, .198f, -.133f), V(.054f, .066f, .202f), Hex(0xffca46));
            }
            if (hat == 2)
            {
                Art.Rod(face, axis + Vector3.up * .106f, axis + Vector3.up * .128f, .227f, Ink);
                Art.Rod(face, axis + Vector3.up * .124f, axis + Vector3.up * .318f, .145f, Coal);
                Art.Rod(face, axis + Vector3.up * .14f, axis + Vector3.up * .18f, .149f, Hex(0xde3450));
            }
            if (hat == 3)
            {
                Art.Rod(face, axis + Vector3.up * .09f, axis + Vector3.up * .147f, .16f, Brass);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 d = Quaternion.Euler(0, i * 45, 0) * Vector3.forward;
                    Art.Spike(face, axis + d * .13f + Vector3.up * .144f,
                        axis + d * .16f + Vector3.up * .24f, .042f, Brass);
                    Art.Ball(face, axis + d * .151f + Vector3.up * .135f, Vector3.one * .032f, Ice, false, .84f);
                }
            }
            if (hat == 4)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Color bone = Hex(0xffdaae);
                    Vector3 basePoint = V(s * .083f, .106f, -.13f), fork = V(s * .205f, .239f, -.141f);
                    Art.Rod(face, basePoint, fork, .029f, bone);
                    Art.Spike(face, fork, V(s * .174f, .364f, -.15f), .023f, bone);
                    Art.Spike(face, fork, V(s * .302f, .321f, -.216f), .023f, bone);
                    Art.Spike(face, Vector3.Lerp(basePoint, fork, .5f), V(s * .117f, .265f, -.129f), .02f, bone);
                }
            }
            if (lamp)
            {
                Art.Rod(face, V(0, .107f, -.08f), V(0, .107f, .086f), .046f, Coal);
                Art.Rod(face, V(0, .107f, .084f), V(0, .107f, .093f), .039f, Hex(0xffffce), false, 1f);
            }
        }

        public void Pose(Vector3 eye, Quaternion look, Vector3 left, Quaternion leftRot, Vector3 right, Quaternion rightRot,
                         bool gripLeft = false, bool gripRight = false)
        {
            if (!chest) Dress(Art.Fur(0), 0, false);
            Vector3 flat = Vector3.ProjectOnPlane(look * Vector3.forward, Vector3.up);
            if (flat.sqrMagnitude > .015f) front = flat.normalized;
            Quaternion yaw = Quaternion.LookRotation(front, Vector3.up);
            chest.SetPositionAndRotation(eye, yaw);
            if (face) face.SetPositionAndRotation(eye, look);
            ArmPose(0, eye, yaw, left, leftRot, gripLeft);
            ArmPose(1, eye, yaw, right, rightRot, gripRight);
        }

        void ArmPose(int i, Vector3 eye, Quaternion yaw, Vector3 hand, Quaternion rotation, bool close)
        {
            float side = i == 0 ? -1 : 1;
            Vector3 shoulder = eye + yaw * V(side * .214f, -.223f, -.062f);
            Vector3 wrist = hand - rotation * Vector3.forward * .057f;
            Vector3 span = wrist - shoulder;
            // Two-bone IK. Allow gentle extension for tall players to keep the hand on its anchor.
            Vector3 away = Vector3.ProjectOnPlane(yaw * V(side * .65f, -.8f, -.72f), span).normalized;
            Vector3 elbow = shoulder + span * .5f + away * Mathf.Sqrt(Mathf.Max(.0009f, .124f - .25f * span.sqrMagnitude));
            Link(upper[i], shoulder, elbow);
            Link(lower[i], elbow, wrist);
            palms[i].SetPositionAndRotation(hand, rotation);
            fingers[i].localRotation = Quaternion.Euler(close ? 63f : 0, 0, 0);
        }

        static void Link(Transform part, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float len = Mathf.Max(.001f, d.magnitude);
            part.SetPositionAndRotation(a, Quaternion.FromToRotation(Vector3.forward, d));
            part.localScale = V(1, 1, len);
        }
    }
}
