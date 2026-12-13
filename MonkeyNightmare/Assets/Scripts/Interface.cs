using System;
using UnityEngine;

namespace Mines
{
    // Dispatch terminals and wrist computer share the same layout and hit tests.
    public sealed partial class Interface : IDisposable
    {
        enum Page { Log, Guide, Kit, Cargo, Lift, Modes, Hunt, Options, Owner, Number, Ore }
        enum Stock { Picks, Gear, Clothes }
        enum Entry { Pin, Money, Experience, Level }

        readonly Game g;
        readonly DispatchPanel menu, wrist, shop, assay, crosshair, focus;
        readonly Transform beam;
        readonly bool[] contact = new bool[2];
        readonly Transform shopCase, assayCase;
        Profile P => g.p;
        bool open, pairing, dirty = true;
        int pending = -1, destinationPage;
        float installedAt, nextReadout, debounce;
        Page page;
        Stock stock, locker;
        Entry entry;
        string digits = "";
        Room here;
        DispatchPanel hovering;
        int pointed = -1;
        bool usedHands, wasMonster;
        public bool Open => open;
        public bool Blocking { get; private set; }

        static readonly Color Night = Art.C(0x0a161e), Slate = Art.C(0x172d37),
            Edge = Art.C(0x456471), Steel = Art.C(0x264652), White = Art.C(0xf9f5df),
            Muted = Art.C(0xb8d2d5), Bronze = Art.C(0xb27049), Gold = Art.C(0xffbf56),
            Ice = Art.C(0x6ef1d8), Coral = Art.C(0xff9277);

        public Interface(Game game)
        {
            g = game;
            installedAt = Time.unscaledTime;
            menu = new DispatchPanel("Wrist computer", 1000, 700, .70f, true, 20);
            wrist = new DispatchPanel("Wrist gauge", 400, 228, .212f, false, 1);
            shop = new DispatchPanel("Outfitter", 1000, 700, 1.84f);
            assay = new DispatchPanel("Assay office", 1000, 700, 1.84f);
            shopCase = Terminal(shop, g.world.shop, -45, Gold);
            assayCase = Terminal(assay, g.world.sell, 45, Ice);
            focus = new DispatchPanel("Selection", 1000, 700, 1000, true, 21);
            crosshair = new DispatchPanel("Pointer", 32, 32, 32, true, 22);
            crosshair.Begin();
            crosshair.Box(1, 1, 30, 30, Night, 9);
            crosshair.Box(5, 5, 22, 22, White, 7);
            crosshair.Box(10, 10, 12, 12, Gold, 4);
            crosshair.End();
            beam = Art.Box(null, Vector3.zero, Vector3.one, Ice, false, 1, "Panel ray");
            beam.gameObject.SetActive(false);
            menu.root.gameObject.SetActive(false);
            wrist.root.gameObject.SetActive(false);
            pairing = !P.tutorialDone;
        }

        public void Dispose()
        {
            focus.Dispose();
            crosshair.Dispose();
            menu.Dispose();
            wrist.Dispose();
            shop.Dispose();
            assay.Dispose();
            UnityEngine.Object.Destroy(beam.gameObject);
            UnityEngine.Object.Destroy(shopCase.gameObject);
            UnityEngine.Object.Destroy(assayCase.gameObject);
        }

        public void Invalidate() => dirty = true;

        void Show(Page target)
        {
            if (!open)
            {
                Transform eye = g.rig.cam.transform;
                // Pitch follows the gaze a little, but never tilt a panel sideways.
                Vector3 gaze = eye.forward;
                gaze.y = Mathf.Clamp(gaze.y, -.28f, .22f);
                gaze.Normalize();
                Vector3 center = eye.position + gaze * .735f - Vector3.up * .075f;
                menu.root.SetPositionAndRotation(center, Quaternion.LookRotation(center - eye.position));
            }
            open = true;
            page = target;
            destinationPage = 0;
            digits = "";
            dirty = true;
            pairing = false;
            if (page == Page.Guide && !P.tutorialDone)
            {
                P.tutorialDone = true;
                g.Dirty();
            }
        }

        void Close()
        {
            open = false;
            digits = "";
            dirty = true;
            menu.root.gameObject.SetActive(false);
        }

        void Home()
        {
            Close();
            g.Travel(0);
        }

        public void Tick()
        {
            float time = Time.unscaledTime;
            var rig = g.rig;
            var eye = rig.cam.transform;
            var left = rig.left;
            if (left.primaryDown)
            {
                if (open) Close();
                else Show(pairing ? Page.Guide : Page.Log);
            }
            else if (left.secondaryDown) Home();
            else if (pairing && time - installedAt > .95f && (rig.Desktop || left.tracked || rig.right.tracked))
                Show(Page.Guide);

            if (open && Vector3.Distance(menu.root.position, eye.position) > 1.4f) Close();
            bool visible = !open && !rig.Desktop && left.tracked &&
                Vector3.Dot(left.palm.up, Vector3.down) > .33f;
            if (visible)
            {
                Vector3 at = left.palm.position - left.palm.forward * .085f - left.palm.up * .095f;
                Vector3 line = at - eye.position;
                visible = line.sqrMagnitude > .033f && Vector3.Dot(line.normalized, eye.forward) > .45f;
                if (visible) wrist.root.SetPositionAndRotation(at, Quaternion.LookRotation(line));
            }
            bool nearby = (eye.position - shop.root.position).sqrMagnitude < 225 ||
                          (eye.position - assay.root.position).sqrMagnitude < 225;
            bool arrived = nearby && !shop.root.gameObject.activeSelf;
            bool checkWatch = visible && !wrist.root.gameObject.activeSelf;
            SetActive(shop.root, nearby);
            SetActive(assay.root, nearby);
            SetActive(wrist.root, visible);
            SetActive(menu.root, open);

            if (open && (here != g.world.At(rig.Feet) || rig.UsesHands != usedHands
                || g.wildlife.IsMonster != wasMonster)) dirty = true;
            if (nearby && (dirty || arrived || shop.Dirty || assay.Dirty))
            {
                Kit(shop, stock);
                Cargo(assay);
            }
            bool pulse = time >= nextReadout;
            if (pulse) nextReadout = time + .4f;
            if (open && (dirty || menu.Dirty || pulse))
            {
                here = g.world.At(rig.Feet);
                usedHands = rig.UsesHands;
                wasMonster = g.wildlife.IsMonster;
                PaintMenu();
            }
            if (visible && (dirty || checkWatch || pulse || wrist.Dirty)) Watch();
            if (dirty) hovering = null;
            dirty = false;

            Aim best = default;
            best.score = -1;
            bool touchingLeft = false, touchingRight = false;
            if (open) AimAt(menu, ref best, ref touchingLeft, ref touchingRight);
            else
            {
                if (visible) AimAt(wrist, ref best, ref touchingLeft, ref touchingRight);
                if (nearby)
                {
                    AimAt(shop, ref best, ref touchingLeft, ref touchingRight);
                    AimAt(assay, ref best, ref touchingLeft, ref touchingRight);
                }
            }
            contact[0] = touchingLeft;
            contact[1] = touchingRight;
            Blocking = open || best.panel != null;
            DrawPointer(best);
            if (best.panel != null && best.id >= 0 && best.press && time >= debounce)
            {
                debounce = time + .175f;
                g.Ping(Cue.Click);
                best.hand.Buzz(.32f, .035f);
                best.panel.Press(best.id);
                dirty = true;
                Blocking = true;
            }
        }

        static void SetActive(Transform t, bool state)
        {
            if (t.gameObject.activeSelf != state) t.gameObject.SetActive(state);
        }

        struct Aim
        {
            internal DispatchPanel panel;
            internal Hand hand;
            internal float score;
            internal Vector3 point;
            internal int id;
            internal bool press, poke;
        }

        void AimAt(DispatchPanel screen, ref Aim best, ref bool touchingLeft, ref bool touchingRight)
        {
            Project(screen, g.rig.right, 1, ref best, ref touchingRight);
            if (!g.rig.Desktop && screen != wrist)
                Project(screen, g.rig.left, 0, ref best, ref touchingLeft);
        }

        void Project(DispatchPanel screen, Hand hand, int side, ref Aim best, ref bool touching)
        {
            bool desktop = g.rig.Desktop;
            if (!hand.tracked && !desktop) return;
            Transform origin = desktop ? g.rig.cam.transform : hand.palm;
            Vector3 dir = origin.forward, normal = screen.root.forward;
            float cosine = Vector3.Dot(normal, dir);
            float gap = Vector3.Dot(normal, screen.root.position - origin.position);
            if (cosine < .07f || gap > 5 || gap < -.065f) return;
            float d = gap / cosine;
            bool poke = !desktop && gap <= .073f;
            // A poke stays latched until the user has moved their hand back.
            bool held = !desktop && contact[side] && gap < .117f;
            if (!poke && d > 5) return;
            Vector3 hit;
            if (poke)
            {
                hit = origin.position + dir * .07f;
                hit += normal * Vector3.Dot(screen.root.position - hit, normal);
            }
            else hit = origin.position + dir * d;
            Vector2 p = screen.Point(hit);
            if (p.x < 0 || p.x > screen.width || p.y < 0 || p.y > screen.height) return;
            if (screen != menu && d > .12f && Physics.Raycast(origin.position, dir, d - .06f, 1,
                QueryTriggerInteraction.Ignore)) return;
            touching |= poke || held;
            int id = screen.At(p);
            bool press = hand.triggerDown || (poke && !contact[side]);
            float score = (press ? 80 : 0) + (poke ? 30 : 0) + (id >= 0 ? 10 : 0)
                + (side == 1 ? 1 : 0) + 5 - d;
            if (best.score >= score) return;
            best = new Aim { panel = screen, hand = hand, id = id, score = score, point = hit, press = press, poke = poke };
        }

        void DrawPointer(Aim aim)
        {
            bool has = aim.panel != null;
            bool select = has && aim.id >= 0;
            SetActive(crosshair.root, has);
            SetActive(focus.root, select);
            bool laser = has && !g.rig.Desktop && !aim.poke;
            SetActive(beam, laser);
            if (has)
            {
                var target = aim.panel;
                if (laser)
                {
                    Vector3 start = aim.hand.palm.position;
                    beam.SetPositionAndRotation(.5f * (start + aim.point), aim.hand.palm.rotation);
                    beam.localScale = new Vector3(.003f, .003f, Vector3.Distance(start, aim.point));
                }
                crosshair.root.SetPositionAndRotation(aim.point, target.root.rotation);
                crosshair.root.localScale = Vector3.one * target.scale;
                if (select)
                {
                    if (hovering != target || pointed != aim.id)
                    {
                        var b = target.Bounds(aim.id);
                        focus.Begin();
                        float x = b.xMin, y = b.yMin, w = b.width, h = b.height;
                        focus.Box(x, y, w, h, new Color(1, 1, 1, .1f), 10);
                        focus.Box(x, y + 6, 5, h - 12, Gold);
                        focus.Box(x + w - 5, y + 6, 5, h - 12, Gold);
                        focus.Box(x + 6, y, w - 12, 4, Gold);
                        focus.Box(x + 6, y + h - 4, w - 12, 4, Gold);
                        focus.End();
                    }
                    focus.root.SetPositionAndRotation(target.World(500, 350), target.root.rotation);
                    focus.root.localScale = Vector3.one * target.scale;
                }
            }
            hovering = aim.panel;
            pointed = aim.id;
        }

        static string Dollars(int amount) => "$" + amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        static string On(bool enabled) => enabled ? "ON" : "OFF";
        void Reject(string reason)
        {
            g.Ping(Cue.Denied);
            g.Say(reason);
        }

        static void Stamp(DispatchPanel p, int x, int y)
        {
            p.Quad(Gold, x, y - 29, x + 29, y, x, y + 29, x - 29, y);
            p.Line(x - 13, y + 10, x, y - 13, 5, Night);
            p.Line(x - 2, y - 13, x + 10, y + 10, 5, Night);
            p.Line(x - 13, y + 10, x + 12, y + 10, 5, Night);
            p.Box(x - 3, y + 4, 6, 9, Gold);
        }

        static void Button(DispatchPanel p, int x, int y, int w, int h, string label, Action act, bool lit = false)
        {
            p.Box(x, y, w, h, lit ? Gold : Edge, 11);
            p.Box(x + 3, y + 3, w - 6, h - 6, lit ? Gold : Steel, 9);
            p.Label(x + 14, y + h * .49f, w - 28, 26, label, lit ? Night : White, .5f);
            p.Target(x, y, w, h, act);
        }

        void Header(DispatchPanel p, string title, bool home = false)
        {
            p.Begin();
            p.Box(0, 0, 1000, 700, Bronze, 32);
            p.Box(6, 6, 988, 688, Night, 27);
            p.Box(25, 104, 950, 3, Edge);
            p.Box(42, 104, 116, 3, Gold);
            Stamp(p, 67, 58);
            p.Label(114, 58, 387, 35, title, White);
            p.Label(505, 58, 126, 23, "LV " + P.level, Ice, 1);
            p.Label(637, 58, p == menu ? 163 : 311, 25, Dollars(P.money), Gold, 1);
            if (p == menu)
                Button(p, 823, 24, 140, 68, home ? "CLOSE" : "BACK", GoBack);
            for (int i = 0; i < 8; i++)
                p.Line(798 + i * 19, 689, 804 + i * 19, 677, 8, Bronze);
        }

        void GoBack()
        {
            if (page == Page.Log || page == Page.Guide) Close();
            else if (g.admin && (page == Page.Ore || page == Page.Number || page == Page.Lift))
                Show(Page.Owner);
            else Show(Page.Log);
        }

        void PaintMenu()
        {
            switch (page)
            {
                case Page.Log: Log(); break;
                case Page.Guide: Guide(); break;
                case Page.Kit: Kit(menu, locker); break;
                case Page.Cargo: Cargo(menu); break;
                case Page.Lift: Lift(); break;
                case Page.Modes: Modes(); break;
                case Page.Hunt: Hunt(); break;
                case Page.Options: Options(); break;
                case Page.Owner: Owner(); break;
                case Page.Number: NumberPad(); break;
                case Page.Ore: Cargo(menu); break;
            }
        }
    }
}
