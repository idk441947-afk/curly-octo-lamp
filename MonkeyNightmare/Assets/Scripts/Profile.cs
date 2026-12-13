using System;

namespace Mines
{
    public enum Mode { Mining, Horror, Monster, Sandbox, Survival }

    // Keep the complete economy in one place. Indexes are stable IDs in the save file.
    public static class Catalog
    {
        public static readonly string[] Ore = { "Stone", "Coal", "Copper", "Iron", "Silver", "Gold",
            "Emerald", "Diamond", "Ruby", "Void Crystal", "Nightmare Ore" };
        public static readonly int[] Price = { 2, 5, 15, 30, 60, 120, 250, 500, 1000, 5000, 15000 };
        public static readonly int[] Hardness = { 2, 3, 4, 6, 9, 12, 18, 26, 36, 54, 88 };
        public static readonly int[] RequiredPick = { 0, 0, 0, 1, 2, 2, 3, 4, 4, 5, 6 };
        public static readonly int[] OreXP = { 9, 13, 20, 29, 38, 52, 70, 96, 130, 240, 410 };
        public static readonly string[] Pick = { "Wooden", "Stone", "Iron", "Gold", "Diamond", "Ruby", "Void", "Nightmare" };
        public static readonly int[] Cost = { 0, 100, 500, 2000, 7500, 20000, 50000, 150000 };
        public static readonly int[] Level = { 1, 3, 5, 10, 20, 30, 40, 50 };
        public static readonly int[] Damage = { 1, 2, 4, 6, 10, 16, 24, 44 };
        public static readonly string[] Hat = { "None", "Hard Hat", "Top Hat", "Crown", "Antlers" };
        public static readonly int[] HatCost = { 0, 75, 450, 5800, 23000 };
        public static readonly string[] Fur = { "Rust", "Lagoon", "Grape", "Moss", "Ash", "Honey" };
        public const int LampCost = 300, MaxBag = 5, MaxLevel = 100;
        public static readonly int[] Packs = { 80, 450, 1800, 9000, 45000 };
        public static int Need(int level) => 34 + level * 6 + level * level / 12;
    }

    [Serializable]
    public sealed class Profile
    {
        public int money, xp, level = 1, pick, bag, hat, fur, unlocked = 1;
        public int[] ores = new int[Catalog.Ore.Length], pending = new int[Catalog.Ore.Length];
        public bool[] picks = { true, false, false, false, false, false, false, false };
        public bool[] hats = { true, false, false, false, false };
        public bool flashlight, lightOn, scares = true, sound = true, tutorialDone;
        public int discovered, contracts, progress, bestWave, caught;
        public Mode lastMode;
        [NonSerialized] public bool unlimited;

        public int Count
        {
            get { int total = 0; foreach (int n in ores) total += n; return total; }
        }
        public int Capacity => unlimited ? 99999 : 10 << bag;
        public int Value
        {
            get
            {
                long value = 0;
                for (int i = 0; i < ores.Length; i++) value += (long)ores[i] * Catalog.Price[i];
                return (int)Math.Min(value, int.MaxValue);
            }
        }
        public int BagCost => bag >= Catalog.MaxBag ? 0 : Catalog.Packs[bag];
        public bool CanEnter(int minLevel) => unlimited || unlocked >= minLevel;
        public bool Discovered(int id) => id >= 0 && id < 31 && (discovered & (1 << id)) != 0;

        public bool MarkSecret(int id)
        {
            if (id < 0 || id >= 31 || Discovered(id)) return false;
            discovered |= 1 << id;
            return true;
        }

        public bool Add(int ore)
        {
            if ((uint)ore >= ores.Length || Count >= Capacity) return false;
            ores[ore]++;
            return true;
        }
        public void Credit(int cash)
        {
            if (cash > 0) money = (int)Math.Min(int.MaxValue, money + (long)cash);
        }
        public int SellAll()
        {
            int earned = Value;
            Credit(earned);
            Array.Clear(ores, 0, ores.Length);
            return earned;
        }
        bool Spend(int price)
        {
            if (unlimited) return true;
            if (price < 0 || money < price) return false;
            money -= price;
            return true;
        }
        public bool BuyPick(int index)
        {
            if ((uint)index >= picks.Length) return false;
            if (!picks[index] && (level < Catalog.Level[index] || !Spend(Catalog.Cost[index]))) return false;
            picks[index] = true;
            pick = index;
            return true;
        }
        public bool BuyHat(int index)
        {
            if ((uint)index >= hats.Length || (!hats[index] && !Spend(Catalog.HatCost[index]))) return false;
            hats[index] = true;
            hat = index;
            return true;
        }
        public bool BuyBag()
        {
            if (bag >= Catalog.MaxBag || !Spend(BagCost)) return false;
            bag++;
            return true;
        }
        public bool BuyLamp()
        {
            if (!flashlight && !Spend(Catalog.LampCost)) return false;
            flashlight = true;
            lightOn = !lightOn;
            return true;
        }
        public void SetLevel(int value)
        {
            level = Math.Max(1, Math.Min(Catalog.MaxLevel, value));
            unlocked = Math.Max(unlocked, level);
            xp = 0;
        }
        public void Gain(int amount)
        {
            if (amount <= 0 || level >= Catalog.MaxLevel) return;
            long total = (long)xp + amount;
            while (level < Catalog.MaxLevel && total >= Catalog.Need(level))
            {
                total -= Catalog.Need(level);
                SetLevel(level + 1);
            }
            xp = level == Catalog.MaxLevel ? 0 : (int)total;
        }

        // Repeatable camp commissions can be completed in any mode. Secrets and
        // surviving a pursuit each count as a field survey, as does breaking ore.
        public int Goal => contracts % 3 == 0 ? 3 + Math.Min(9, contracts / 3)
            : contracts % 3 == 1 ? Math.Min(50000, 20 + 5 * contracts * contracts) : 6;
        public int Reward => 30 + 10 * Math.Min(level, 65);
        public string Quest
        {
            get
            {
                string name = contracts % 3 == 0 ? "Mine" : contracts % 3 == 1 ? "Sell $" : "Survey";
                return name + " " + progress + "/" + Goal + "  +" + Reward + " XP";
            }
        }
        public int Work(int mined = 0, int sold = 0, int survey = 0)
        {
            long inc = contracts % 3 == 0 ? mined : contracts % 3 == 1 ? sold : mined + survey;
            if (inc <= 0) return 0;
            progress = (int)Math.Min(Goal, progress + inc);
            if (progress < Goal) return 0;
            int reward = Reward;
            progress = 0;
            contracts++;
            return reward;
        }

        public static Profile Sandbox(Profile main)
        {
            var free = new Profile { unlimited = true, tutorialDone = true, sound = main.sound,
                scares = main.scares, money = 999999999, fur = main.fur, hat = main.hat,
                bag = Catalog.MaxBag, flashlight = true, lightOn = true, pick = Catalog.Pick.Length - 1 };
            free.SetLevel(Catalog.MaxLevel);
            for (int i = 0; i < free.picks.Length; i++) free.picks[i] = true;
            for (int i = 0; i < free.hats.Length; i++) free.hats[i] = true;
            for (int i = 0; i < free.ores.Length; i++) free.ores[i] = 100;
            return free;
        }

        // Check invariants before accepting a disk generation. Reject malformed
        // records as a whole so the other slot can be used without losing items.
        public bool Valid()
        {
            if (ores == null || pending == null || picks == null || hats == null ||
                ores.Length != Catalog.Ore.Length || pending.Length != ores.Length ||
                picks.Length != Catalog.Pick.Length || hats.Length != Catalog.Hat.Length ||
                money < 0 || (uint)bag > Catalog.MaxBag || (uint)fur >= Catalog.Fur.Length ||
                (uint)hat >= hats.Length || (uint)pick >= picks.Length ||
                level < 1 || level > unlocked || unlocked > Catalog.MaxLevel ||
                xp < 0 || xp >= Catalog.Need(level) || !picks[0] || !hats[0] || !picks[pick] ||
                !hats[hat] || contracts < 0 || progress < 0 || !Enum.IsDefined(typeof(Mode), lastMode)) return false;
            for (int i = 0; i < ores.Length; i++)
                if (ores[i] < 0 || ores[i] > Capacity || pending[i] < 0 || pending[i] > 100000) return false;
            return Count <= Capacity;
        }
    }
}
