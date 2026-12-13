using System;
using UnityEngine;

namespace Mines
{
    public sealed partial class Interface
    {
        // The cabinet collision surface sits just behind the printed panel.
        Transform Terminal(DispatchPanel board, Vector3 basePoint, float yaw, Color trim)
        {
            var shell = Art.Group(g.transform, board.root.name + " cabinet", basePoint);
            shell.rotation = Quaternion.Euler(0, yaw, 0);
            board.root.SetPositionAndRotation(shell.TransformPoint(new Vector3(0, 1.21f, -.15f)), shell.rotation);
            Color iron = Art.C(0x334359), rim = Art.C(0xce8048), brass = Art.C(0xffbb73);
            Art.Box(shell, new Vector3(0, .08f, .07f), new Vector3(1.87f, .16f, .72f), iron, true);
            Art.Box(shell, new Vector3(0, 1.21f, .072f), new Vector3(2.02f, 1.43f, .36f), iron, true);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = .755f * side;
                Art.Box(shell, new Vector3(x, .35f, .08f), new Vector3(.24f, .54f, .3f), Bronze, true);
                Art.Box(shell, new Vector3(x, .32f, -.085f), new Vector3(.07f, .24f, .07f), trim, false, .75f);
                Art.Box(shell, new Vector3(0, 1.21f + side * .691f, -.125f), new Vector3(1.98f, .06f, .048f), rim);
                Art.Box(shell, new Vector3(.974f * side, 1.21f, -.125f), new Vector3(.065f, 1.35f, .048f), rim);
                for (int j = 0; j < 3; j++)
                {
                    Vector3 bolt = new Vector3(.973f * side, .6f + .61f * j, -.154f);
                    Art.Rod(shell, bolt, bolt - Vector3.forward * .025f, .029f, brass);
                }
            }
            for (int i = -5; i <= 5; ++i)
                Art.Box(shell, new Vector3(i * .125f, 1.949f, .045f), new Vector3(.072f, .054f, .23f), trim, false, 1);
            Art.Batch(shell);
            return shell;
        }

        // Mobile and physical tills share one stock list. Only the till takes money.
        void Kit(DispatchPanel d, Stock section)
        {
            bool store = d == shop;
            Header(d, store ? "OUTFITTER" : "MY EQUIPMENT");
            void Tab(int i, string title, Stock kind)
            {
                Button(d, 40 + 310 * i, 126, 300, 69, title, () =>
                {
                    pending = -1;
                    if (store) stock = kind;
                    else locker = kind;
                }, section == kind);
            }
            Tab(0, "Pickaxes", Stock.Picks);
            Tab(1, "Gear", Stock.Gear);
            Tab(2, "Wardrobe", Stock.Clothes);
            if (section == Stock.Picks) PickList(d, store);
            if (section == Stock.Gear) Equipment(d, store);
            if (section == Stock.Clothes) Wardrobe(d, store);
            string hint = store ? "Select a price twice to buy. Select owned gear to equip."
                : "Buy new gear at the Lift House outfitter.";
            if (store && pending >= 0) hint = "Select the highlighted price again to confirm.";
            d.Label(46, 631, 900, 24, hint, store && pending >= 0 ? Gold : Muted, .5f);
            d.End();
        }

        void PickList(DispatchPanel d, bool store)
        {
            for (int i = 0; i < Catalog.Pick.Length; ++i)
            {
                int j = i;
                int x = 40 + 233 * (i % 4), y = 218 + 188 * (i / 4);
                bool owned = P.picks[i], chosen = P.pick == i, confirm = store && pending == i;
                string price = owned ? chosen ? "Equipped" : "Equip" : Dollars(Catalog.Cost[i]);
                Color bar = chosen ? Ice : confirm ? Gold : Steel;
                d.Box(x, y, 221, 173, Slate, 12);
                d.Box(x, y + 120, 221, 53, bar, 9);
                d.Label(x + 10, y + 146, 201, 25, price, chosen || confirm ? Night : White, .5f);
                d.Label(x + 8, y + 30, 205, 25, Catalog.Pick[i], White, .5f);
                d.Label(x + 98, y + 69, 118, 20, "Lv " + Catalog.Level[i], P.level < Catalog.Level[i] ? Coral : Muted);
                d.Label(x + 98, y + 97, 118, 19, Catalog.Damage[i] + " DMG", Muted);
                // Small stamped illustration. Material colors match the equipped tool.
                var tint = OreArt.ToolTint(i);
                d.Line(x + 20, y + 107, x + 69, y + 57, 10, Bronze);
                d.Line(x + 17, y + 110, x + 35, y + 92, 12, Gold);
                d.Quad(tint, x + 29, y + 49, x + 61, y + 55, x + 54, y + 68, x + 37, y + 55);
                d.Quad(tint, x + 61, y + 55, x + 78, y + 72, x + 82, y + 96, x + 51, y + 64);
                d.Line(x + 52, y + 69, x + 62, y + 59, 4, White);
                d.Target(x, y, 221, 173, () =>
                {
                    if (!P.picks[j] && P.level < Catalog.Level[j])
                    {
                        Reject("Requires level " + Catalog.Level[j]);
                        return;
                    }
                    if (Trade(store, j, P.picks[j], Catalog.Cost[j], () => P.BuyPick(j)))
                        g.Say(Catalog.Pick[j] + " pick selected");
                });
            }
        }

        void Equipment(DispatchPanel d, bool store)
        {
            d.Box(40, 218, 920, 173, Slate, 14);
            d.Label(70, 267, 465, 33, "Backpack  /  Tier " + (P.bag + 1), White);
            d.Label(70, 336, 475, 26, P.Count + " of " + P.Capacity + " slots filled", Ice);
            bool full = P.bag == Catalog.MaxBag;
            string pack = full ? "Max capacity" : "Double  " + Dollars(P.BagCost);
            Button(d, 563, 244, 373, 121, pack, () =>
            {
                if (P.bag == Catalog.MaxBag) { g.Say("Backpack fully upgraded"); return; }
                if (Trade(store, 20, false, P.BagCost, P.BuyBag)) g.Say("Capacity increased to " + P.Capacity);
            }, store && pending == 20);

            d.Box(40, 407, 920, 173, Slate, 14);
            d.Label(70, 457, 475, 33, "Flashlight", White);
            d.Label(70, 524, 470, 26, "Head-mounted beam", Ice);
            Button(d, 563, 433, 373, 121, P.flashlight ? "Power  " + On(P.lightOn) : Dollars(Catalog.LampCost),
                () => Trade(store, 21, P.flashlight, Catalog.LampCost, P.BuyLamp),
                store && pending == 21 || P.lightOn);
        }

        void Wardrobe(DispatchPanel d, bool store)
        {
            d.Label(42, 232, 900, 20, "COAT", Muted);
            for (int i = 0; i < Catalog.Fur.Length; ++i)
            {
                int j = i;
                int x = 40 + 155 * i;
                bool chosen = P.fur == i;
                d.Box(x, 259, 145, 103, chosen ? Ice : Slate, 10);
                d.Box(x + 9, 268, 127, 45, Art.Fur(i), 6);
                d.Label(x + 5, 337, 135, 21, Catalog.Fur[i], chosen ? Night : White, .5f);
                d.Target(x, 259, 145, 103, () => { P.fur = j; pending = -1; g.Dirty(); });
            }
            d.Label(42, 402, 900, 20, "HEADGEAR", Muted);
            for (int i = 0; i < Catalog.Hat.Length; ++i)
            {
                int j = i;
                int x = 40 + 186 * i;
                bool chosen = P.hat == i;
                d.Box(x, 431, 176, 146, Slate, 12);
                d.Label(x + 8, 471, 160, 24, Catalog.Hat[i], White, .5f);
                string cost = P.hats[i] ? chosen ? "Worn" : "Wear" : Dollars(Catalog.HatCost[i]);
                Button(d, x, 506, 176, 71, cost,
                    () => Trade(store, 10 + j, P.hats[j], Catalog.HatCost[j], () => P.BuyHat(j)),
                    chosen || store && pending == 10 + i);
            }
        }

        bool Trade(bool store, int id, bool owned, int cost, Func<bool> purchase)
        {
            if (!owned)
            {
                if (!store) { Reject("Buy this at the Lift House outfitter"); return false; }
                if (P.money < cost && !P.unlimited) { Reject("Need " + Dollars(cost - P.money) + " more"); return false; }
                if (pending != id) { pending = id; return false; }
            }
            pending = -1;
            if (!purchase()) { Reject("Purchase unavailable"); return false; }
            g.Dirty();
            if (!owned) g.Ping(Cue.Buy);
            return true;
        }

        void Cargo(DispatchPanel d)
        {
            bool sell = d == assay, spawn = !sell && page == Page.Ore && g.admin;
            Header(d, sell ? "ASSAY OFFICE" : spawn ? "SPAWN ORE" : "BACKPACK");
            string hint = spawn ? "Choose a deposit to place nearby." :
                sell ? "Take one to the bin on your right or sell the whole pack." :
                "Choose one piece to hold. Drop it to return it to your pack.";
            d.Label(40, 149, 920, 24, hint, Muted);
            for (int i = 0; i < Catalog.Ore.Length; ++i)
            {
                int j = i;
                int x = 40 + 310 * (i % 3), y = 189 + 93 * (i / 3);
                bool available = P.ores[i] > 0 || spawn;
                d.Box(x, y, 300, 82, available ? Steel : Slate, 10);
                Color tint = OreArt.Tint(i);
                d.Quad(tint, x + 30, y + 10, x + 51, y + 31, x + 32, y + 71, x + 13, y + 31);
                d.Quad(Color.Lerp(tint, White, .45f), x + 30, y + 10, x + 29, y + 32,
                    x + 32, y + 71, x + 13, y + 31);
                d.Label(x + 63, y + 24, 225, 23, Catalog.Ore[i], available ? White : Muted);
                d.Label(x + 63, y + 58, 132, 20, Dollars(Catalog.Price[i]), Gold);
                d.Label(x + 181, y + 58, 103, 21, spawn ? "Place" : "x " + P.ores[i], available ? Ice : Muted, 1);
                d.Target(x, y, 300, 82, () =>
                {
                    if (spawn && g.admin) { g.mining.Spawn(j); Close(); }
                    else if (P.ores[j] <= 0) Reject("No " + Catalog.Ore[j] + " in pack");
                    else if (g.mining.Withdraw(j)) Close();
                });
            }
            d.Label(663, 488, 288, 23, P.Count + " / " + P.Capacity, White, .5f);
            d.Box(675, 518, 263, 12, Edge);
            d.Box(675, 518, 263f * P.Count / P.Capacity, 12, Ice);
            if (sell)
                Button(d, 40, 573, 920, 85, "SELL ALL     " + Dollars(P.Value), g.mining.SellAll, true);
            else if (spawn)
                Button(d, 40, 573, 920, 85, "Owner controls", () => Show(Page.Owner));
            else
            {
                d.Label(45, 616, 523, 25, "Pack value   " + Dollars(P.Value), Gold);
                Button(d, 585, 573, 375, 85, "Equipment", () => Show(Page.Kit));
            }
            d.End();
        }
    }
}
