using System;
using UnityEngine;

namespace Mines
{
    public sealed partial class Interface
    {
        static readonly float[] Speeds = { .65f, 1, 1.25f, 1.5f, 2 };

        void OwnerAccess()
        {
            if (g.admin) Show(Page.Owner);
            else InputNumber(Entry.Pin);
        }

        void InputNumber(Entry purpose)
        {
            entry = purpose;
            Show(Page.Number);
        }

        void Owner()
        {
            if (!g.admin) { InputNumber(Entry.Pin); NumberPad(); return; }
            var d = menu;
            Header(d, "OWNER CONTROLS");
            void Control(int col, int row, string name, Action perform, bool on = false)
            {
                Button(d, 40 + col * 310, 132 + row * 100, 300, 87, name,
                    () => { if (g.admin) perform(); else OwnerAccess(); }, on);
            }
            var w = g.wildlife;
            Control(0, 0, w.IsMonster ? "Become monkey" : "Become monster",
                () => { g.SetMonster(!w.IsMonster); if (w.IsMonster) Show(Page.Hunt); }, w.IsMonster);
            Control(1, 0, "Spawn monster", w.Spawn);
            Control(2, 0, "Clear monsters", w.Purge);
            Control(0, 1, "Give money", () => InputNumber(Entry.Money));
            Control(1, 1, "Give XP", () => InputNumber(Entry.Experience));
            Control(2, 1, "Set level", () => InputNumber(Entry.Level));
            Control(0, 2, "Spawn ore", () => Show(Page.Ore));
            Control(1, 2, "Unlock picks", () =>
            {
                for (int i = 0; i < P.picks.Length; i++) P.picks[i] = true;
                g.Dirty();
                g.Say("All pickaxes unlocked");
            });
            Control(2, 2, "Teleport", () => Show(Page.Lift));
            Control(0, 3, "Invincible  " + On(g.god), () => g.god = !g.god, g.god);
            Control(1, 3, "Speed  " + g.speed.ToString("0.##") + "x", () =>
                g.speed = Speeds[(Array.IndexOf(Speeds, g.speed) + 1) % Speeds.Length]);
            Control(2, 3, "Scares  " + On(P.scares), Scares, P.scares);
            d.Label(41, 561, 913, 21, "Owner grants change the active profile. Sandbox is temporary.", Muted, .5f);
            Button(d, 40, 598, 920, 64, "Sign out", () => { g.Logout(); Show(Page.Log); });
            d.End();
        }

        void NumberPad()
        {
            var d = menu;
            bool privateEntry = entry == Entry.Pin;
            int size = privateEntry ? 6 : entry == Entry.Level ? 3 : 8;
            string title = privateEntry ? "OWNER SIGN IN" : entry == Entry.Money ? "GIVE MONEY" :
                entry == Entry.Level ? "SET LEVEL" : "GIVE XP";
            Header(d, title);
            for (int i = 1; i <= 9; i++)
            {
                int j = i;
                Button(d, 40 + 187 * ((i - 1) % 3), 135 + 133 * ((i - 1) / 3), 174, 119, j.ToString(),
                    () => { if (digits.Length < size) digits += j; });
            }
            Button(d, 40, 534, 174, 119, "Clear", () => digits = "");
            Button(d, 227, 534, 174, 119, "0", () => { if (digits.Length < size) digits += '0'; });
            Button(d, 414, 534, 174, 119, "Erase", () =>
            {
                if (digits.Length > 0) digits = digits.Substring(0, digits.Length - 1);
            });
            d.Box(612, 135, 348, 384, Slate, 13);
            string prompt = privateEntry ? "Six-digit PIN" : entry == Entry.Level ? "Level 1 to 100" : "Amount";
            d.Label(632, 230, 307, 27, prompt, White, .5f);
            string value = privateEntry ? new string('*', digits.Length).PadRight(6, '-') : digits;
            d.Label(635, 334, 302, 46, value.Length == 0 ? "0" : value, Gold, .5f);
            if (privateEntry) d.Label(637, 442, 298, 18, "Local access only", Muted, .5f);
            Button(d, 612, 534, 348, 119, privateEntry ? "Sign in" : "Apply", Submit, true);
            d.End();
        }

        void Submit()
        {
            if (entry == Entry.Pin)
            {
                if (digits.Length != 6) { Reject("Enter all six digits"); return; }
                bool valid = g.Login(digits);
                digits = "";
                if (valid) Show(Page.Owner);
                return;
            }
            if (!g.admin) { OwnerAccess(); return; }
            if (!int.TryParse(digits, out int amount) || amount < 1) { Reject("Enter a positive value"); return; }
            if (entry == Entry.Money) { P.Credit(amount); g.Say("Money added"); }
            if (entry == Entry.Experience) g.XP(amount);
            if (entry == Entry.Level)
            {
                if (amount > Catalog.MaxLevel) { Reject("Choose a level from 1 to 100"); return; }
                P.SetLevel(amount);
                g.Say("Level set to " + P.level);
            }
            g.Dirty();
            Show(Page.Owner);
        }
    }
}
