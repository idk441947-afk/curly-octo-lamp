using System;
using UnityEngine;

namespace Mines
{
    public sealed partial class Interface
    {
        float Progress => P.level >= Catalog.MaxLevel ? 1 : (float)P.xp / Catalog.Need(P.level);
        string ProgressLabel => P.level >= Catalog.MaxLevel ? "MAX LEVEL" : P.xp + " / " + Catalog.Need(P.level) + " XP";

        void Watch()
        {
            var d = wrist;
            d.Begin();
            d.Box(0, 0, 400, 228, Bronze, 22);
            d.Box(4, 4, 392, 220, Night, 19);
            d.Label(18, 36, 202, 29, Dollars(P.money), Gold);
            d.Label(228, 36, 153, 23, "LV " + P.level, White, 1);
            d.Box(18, 66, 364, 9, Steel);
            d.Box(18, 66, 364 * Progress, 9, Ice);
            d.Label(18, 103, 178, 20, "Pack " + P.Count + "/" + P.Capacity, White);
            d.Label(201, 103, 180, 20, ProgressLabel, Muted, 1);
            d.Label(18, 143, 364, 19, g.wildlife.Status, Ice, .5f);
            d.Box(15, 166, 370, 47, Steel, 10);
            d.Label(21, 189, 358, 19, "OPEN FIELD LOG", White, .5f);
            d.Target(0, 0, 400, 228, () => Show(Page.Log));
            d.End();
        }

        void Log()
        {
            var d = menu;
            Header(d, "FIELD LOG", true);
            d.Label(42, 152, 558, 31, here.name + "  /  " + g.mode, White);
            d.Label(612, 152, 345, 24, ProgressLabel, Ice, 1);
            d.Box(42, 186, 916, 11, Steel);
            d.Box(42, 186, 916 * Progress, 11, Ice);
            d.Label(42, 240, 157, 22, "ORDER", Gold);
            d.Label(207, 240, 751, 25, P.Quest, White);
            Button(d, 40, 286, 300, 87, "Pack  " + P.Count + "/" + P.Capacity, () => Show(Page.Cargo));
            Button(d, 350, 286, 300, 87, "Equipment", () => Show(Page.Kit));
            Button(d, 660, 286, 300, 87, "Travel", () => Show(Page.Lift), true);
            Button(d, 40, 385, 300, 87, "Modes", () => Show(Page.Modes));
            Button(d, 350, 385, 300, 87, "Options", () => Show(Page.Options));
            Button(d, 660, 385, 300, 87, "Return home", Home);
            Button(d, 40, 484, 300, 87, "Draw / stow pick", () => { Close(); g.mining.Equip(); });
            if (P.flashlight)
                Button(d, 350, 484, 300, 87, "Lamp  " + On(P.lightOn), () => { P.BuyLamp(); g.Dirty(); }, P.lightOn);
            else
                Button(d, 350, 484, 300, 87, "Field guide", () => Show(Page.Guide));
            if (g.wildlife.IsMonster || g.mode == Mode.Monster || g.Free)
                Button(d, 660, 484, 300, 87, "Monster", () => Show(Page.Hunt), g.wildlife.IsMonster);
            else
                Button(d, 660, 484, 300, 87, "Owner", OwnerAccess);
            d.Label(42, 627, 916, 23, g.wildlife.Status, Ice, .5f);
            d.End();
        }

        void Guide()
        {
            var d = menu;
            Header(d, "FIELD GUIDE", true);
            bool pc = g.rig.Desktop;
            bool hand = g.rig.UsesHands;
            string controls = pc ? "Aim at a button and click. Tab opens your field log."
                : hand ? "Point and pinch your index finger. Left palm up + pinch opens the log."
                : "Aim and press the trigger, or touch a button. X opens your log.";
            string movement = pc ? "Use WASD, Space to jump and Shift to run."
                : hand ? "Push off floors and walls. Pinch middle finger to climb."
                : "Push off floors and walls. Hold grip to climb or swing.";
            string picking = pc ? "E draws your pick. Aim at a deposit and click to swing."
                : hand ? "Right palm up + index pinch draws your pick. Swing into ore."
                : "A draws your pick. Swing into a deposit, then draw back.";
            string bag = pc ? "Hold right click to grab ore. Left click to pack it."
                : hand ? "Middle pinch to grab ore. Bring it to your shoulder."
                : "Grip loose ore. Use the trigger or lift to your shoulder.";
            string sell = pc ? "Home returns to camp. Sell at the Assay Office."
                : hand ? "Use Return home in your log. Sell at the Assay Office."
                : "Press Y for camp. Use Sell All at the Assay Office.";
            void Line(int y, string title, string message)
            {
                d.Label(45, y, 142, 21, title, Gold);
                d.Label(195, y, 756, 24, message, White);
            }
            Line(154, "SELECT", controls);
            Line(222, "MOVE", movement);
            Line(290, "MINE", picking);
            Line(358, "PACK", bag);
            Line(426, "SELL", sell);
            d.Label(46, 510, 908, 24, "Take the north passage through Rustworks or use Travel.", Ice, .5f);
            Button(d, 40, 567, 440, 89, "Open field log", () => Show(Page.Log));
            Button(d, 496, 567, 464, 89, "Start exploring", Close, true);
            d.End();
        }

        void Lift()
        {
            var d = menu;
            Header(d, g.admin ? "TELEPORT" : "LIFT DIRECTORY");
            bool ready = g.Free || here.safe;
            d.Label(40, 142, 920, 23, ready ? "Select a destination. Explore to chart hidden routes."
                : "Return to the Lift House first to change destinations.", Muted);
            int begin = destinationPage * 10;
            for (int i = begin; i < Mathf.Min(begin + 10, g.world.rooms.Count); i++)
            {
                var room = g.world.rooms[i];
                bool hidden = room.secret && !g.Free && !P.Discovered(room.id);
                bool access = (ready || room.id == 0) && (g.Free || P.CanEnter(room.level)) && !hidden;
                int x = 40 + 465 * ((i - begin) % 2), y = 184 + 76 * ((i - begin) / 2);
                d.Box(x, y, 455, 66, access ? Steel : Slate, 9);
                d.Label(x + 17, y + 33, 295, 23, hidden ? "Uncharted" : room.name, access ? White : Muted);
                string mark = room.id == 0 ? "HOME" : hidden ? "?" : "LV " + room.level;
                d.Label(x + 314, y + 33, 125, 20, mark, access ? Ice : Coral, 1);
                d.Target(x, y, 455, 66, () =>
                {
                    if (hidden) { Reject("Find the secret entrance first"); return; }
                    if (!ready && room.id != 0) { Reject("Return home to use the lift"); return; }
                    if (!access) { Reject("Unlock at level " + room.level); return; }
                    Close();
                    g.Travel(room.id);
                });
            }
            int pages = (g.world.rooms.Count + 9) / 10;
            Button(d, 40, 577, 390, 80, "Return home", Home);
            Button(d, 446, 577, 514, 80, "More routes   " + (destinationPage + 1) + " / " + pages,
                () => destinationPage = (destinationPage + 1) % pages, true);
            d.End();
        }

        void Modes()
        {
            var d = menu;
            Header(d, "CHOOSE A MODE");
            void Row(Mode mode, string detail)
            {
                int y = 131 + 90 * (int)mode;
                bool current = mode == g.mode;
                d.Box(40, y, 920, 78, current ? Gold : Steel, 10);
                d.Label(65, y + 39, 239, 26, mode.ToString(), current ? Night : White);
                d.Label(308, y + 39, 630, 22, detail, current ? Night : Muted);
                d.Target(40, y, 920, 78, () =>
                {
                    Close();
                    g.SetMode(mode);
                    if (mode == Mode.Monster) Show(Page.Hunt);
                });
            }
            Row(Mode.Mining, "Collect ore and upgrade your gear.");
            Row(Mode.Horror, "Escape hunters in the dark.");
            Row(Mode.Monster, "Track and catch the mining crew.");
            Row(Mode.Sandbox, "Unlimited kit. Progress stays separate.");
            Row(Mode.Survival, "Survive waves outside the Lift House.");
            d.Label(44, 626, 913, 21, "Changing modes takes you home. Sandbox changes are temporary.", Ice, .5f);
            d.End();
        }

        void Hunt()
        {
            var d = menu;
            var w = g.wildlife;
            Header(d, "MONSTER");
            d.Label(42, 155, 913, 25, "Leave camp and tag a miner with either hand.", White);
            d.Label(42, 212, 913, 24, w.Status, Ice);
            if (w.IsMonster)
            {
                Button(d, 40, 266, 450, 93, "Roar", () => { Close(); w.Roar(); });
                Button(d, 507, 266, 453, 93, "Vanish for 5s", () => { Close(); w.Vanish(); });
                Button(d, 40, 375, 450, 93, "Warp to " + w.NextDen, () => { Close(); w.Warp(); });
                Button(d, 507, 375, 453, 93, "Night vision  " + On(w.NightVision), w.ToggleVision);
            }
            else
            {
                d.Label(45, 308, 909, 27, "Monster form boosts speed, jumping and climbing.", Muted, .5f);
                d.Label(45, 389, 909, 24, "Use roar, night vision, invisibility and warp.", Ice, .5f);
            }
            Button(d, 40, 497, 920, 83, w.IsMonster ? "Return to monkey form" : "Become monster",
                () => g.SetMonster(!w.IsMonster), !w.IsMonster);
            Button(d, 40, 593, 920, 65, "Resume", Close, true);
            d.End();
        }

        void Options()
        {
            var d = menu;
            Header(d, "OPTIONS");
            Button(d, 40, 134, 452, 98, "Sound  " + On(P.sound), () => { P.sound = !P.sound; g.Dirty(); }, P.sound);
            Button(d, 508, 134, 452, 98, "Jumpscares  " + On(P.scares), Scares, P.scares);
            Button(d, 40, 249, 452, 98, "Field guide", () => Show(Page.Guide));
            Button(d, 508, 249, 452, 98, g.admin ? "Owner controls" : "Owner sign in", OwnerAccess);
            d.Label(41, 405, 915, 24, "FIELD ORDERS   /   " + P.contracts + " completed", Gold);
            d.Label(41, 457, 915, 25, P.Quest, White);
            d.Label(41, 511, 915, 21, "Surveys count deposits, secret discoveries and escapes.", Muted);
            d.Label(41, 579, 915, 21, "Check the camp locker to recover uncollected ore.", Muted);
            d.Label(41, 632, 915, 21, "Best wave   " + P.bestWave + "      /      Miners caught   " + P.caught, Ice);
            d.End();
        }

        void Scares() { P.scares = !P.scares; g.Dirty(); }
    }
}
