using System;
using System.Collections.Generic;

namespace FullPower
{
    // A book entry is separate from Factory.Recipe. A starter machine may
    // have a cheaper hand-built variant that must never be used by the AE planner.
    public sealed class HandPattern
    {
        public string id;
        public int width, height, count, tool;
        public bool shaped, pocket, starter, kiln;
        public readonly List<Stack> cost = new List<Stack>();
        public readonly string[] cells = new string[9];

        public bool Uses(string item)
        {
            foreach (var c in cost) if (c.id == item) return true;
            return false;
        }

        public void Fill(string[] grid, int size)
        {
            Array.Clear(grid, 0, grid.Length);
            if (size < width || size < height || size * size > grid.Length) return;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++) grid[y * size + x] = cells[y * width + x];
        }

        // A 2x2 pattern may be shifted in a 3x3 board. Horizontal reflections
        // are legal, rotations and extra ingredients are not.
        internal bool Matches(string[] grid, int size)
        {
            if (width > size || height > size) return false;
            int loX = size, loY = size, hiX = 0, hiY = 0, total = 0;
            for (int i = 0; i < size * size; i++)
            {
                if (string.IsNullOrEmpty(grid[i])) continue;
                loX = Math.Min(loX, i % size); hiX = Math.Max(hiX, i % size);
                loY = Math.Min(loY, i / size); hiY = Math.Max(hiY, i / size);
                total++;
            }
            if (total == 0) return false;
            if (!shaped)
            {
                foreach (Stack c in cost)
                {
                    int n = 0;
                    for (int j = 0; j < size * size; j++) if (grid[j] == c.id) n++;
                    if (n != c.count) return false;
                    total -= n;
                }
                return total == 0;
            }
            if (hiX - loX + 1 != width || hiY - loY + 1 != height) return false;
            bool same = true, mirror = true;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    string actual = grid[(loY + y) * size + loX + x];
                    if (actual == "") actual = null;
                    if (actual != cells[y * width + x]) same = false;
                    if (actual != cells[y * width + width - x - 1]) mirror = false;
                }
            return same || mirror;
        }
    }

    public static partial class Catalog
    {
        public static readonly List<HandPattern> Patterns = new List<HandPattern>();
        public static readonly string[] PickIds = { "", "wood_pick", "stone_pick", "iron_pick", "diamond_pick" };

        static void RegisterSurvival()
        {
            I("workbench", "工作台", "设备", "放置后打开 3×3 合成格。可查看配方、填充材料或手动摆放，不需供电。");
            I("kiln", "石炉", "设备", "手动烧炼矿石。每份煤可烧 8 批，也可用木板生火，不需供电。");
            I("plank", "木板", "地形", "每根原木可锯出四块。可做工作台、木镐和木棍，也能铺地或生火。");
            I("stick", "木棍", "材料", "采集树叶可得木棍。两块木板竖放也能制出四根。");
            I("wood_pick", "木镐", "工具", "永久解锁石头和煤矿。自动使用，不消耗耐久。");
            I("stone_pick", "石镐", "工具", "永久解锁铁、铜、锡矿。优先将第一批铁锭用于发电机和矿机。");
            I("iron_pick", "铁镐", "工具", "永久解锁钻石矿等多数矿物，并可执行小型整地。");
            I("diamond_pick", "钻石镐", "工具", "永久解锁全部矿物，包括铀、钨与铱。基岩无法开采。");
            Item("leaves").desc = "可采集。经典开局采集树叶会得到木棍。";

            // Letters denote one unit each, '.' an empty cell. The first
            // eight entries are ordered in the same way as the field guide.
            HandPattern Shape(string id, int count, string layout, params string[] ids)
            {
                var rows = layout.Split('/');
                var p = new HandPattern { id = id, count = count, shaped = true, starter = true,
                    height = rows.Length, width = rows[0].Length };
                int at = 0;
                foreach (string row in rows)
                    foreach (char ch in row)
                    {
                        if (ch != '.') p.cells[at] = ids[ch - 'a'];
                        at++;
                    }
                foreach (string ingredient in ids)
                {
                    int n = 0;
                    foreach (string cell in p.cells) if (cell == ingredient) n++;
                    if (n > 0) p.cost.Add(S(ingredient, n));
                }
                Patterns.Add(p);
                return p;
            }
            var board = Shape("plank", 4, "a", "log");
            board.shaped = false; board.pocket = true;
            Shape("workbench", 1, "aa/aa", "plank").pocket = true;
            Shape("stick", 4, "a/a", "plank").pocket = true;
            Shape("wood_pick", 1, "aaa/.b./.b.", "plank", "stick").tool = 1;
            Shape("stone_pick", 1, "aaa/.b./.b.", "stone", "stick").tool = 2;
            Shape("kiln", 1, "aaa/a.a/aaa", "stone");
            Shape("generator", 1, "aba/.a./.b.", "iron_ingot", "stick");
            Shape("miner", 1, ".a./aba/.b.", "iron_ingot", "stick");
            Shape("iron_pick", 1, "aaa/.b./.b.", "iron_ingot", "stick").tool = 3;
            Shape("diamond_pick", 1, "aaa/.b./.b.", "diamond", "stick").tool = 4;
            foreach (var r in Recipes)
            {
                if (!r.hand) continue;
                bool kiln = r.machine == "furnace";
                int n = 0;
                foreach (Stack c in r.cost) n += c.count;
                if (n < 1 || n > 9 || kiln && (n != 1 || !IsOre(r.cost[0].id))) continue;
                int w = n < 3 ? n : 3;
                var p = new HandPattern { id = r.id, kiln = kiln, count = r.count,
                    width = w, height = (n + w - 1) / w };
                int pos = 0;
                foreach (Stack c in r.cost)
                {
                    p.cost.Add(S(c.id, c.count));
                    for (int i = 0; i < c.count; i++) p.cells[pos++] = c.id;
                }
                Patterns.Add(p);
            }
        }

        public static HandPattern Pattern(string id, bool preferStarter = true)
        {
            HandPattern alternative = null;
            foreach (var p in Patterns)
                if (p.id == id)
                {
                    if (p.starter == preferStarter) return p;
                    alternative = p;
                }
            return alternative;
        }

        public static int RequiredPick(string id)
        {
            switch (id)
            {
                case "stone": case "rock": case "coal_ore": return 1;
                case "iron_ore": case "copper_ore": case "tin_ore": return 2;
                case "uranium_ore": case "tungsten_ore": case "iridium_ore": return 4;
                default: return IsOre(id) ? 3 : 0;
            }
        }
    }

    public sealed partial class Factory
    {
        public bool classic, starterReward;
        public int pickLevel, kilnHeat, electricIron;
        public bool minedFirstBatch;
        [NonSerialized] bool rewardFullNotice;
        public int PickTier => classic && !creative ? pickLevel : 4;
        public string PickName => PickTier == 0 ? "空手" : Catalog.Name(Catalog.PickIds[PickTier]);
        public bool NeedsBench => classic && !HasTech("automation");

        partial void ResetStarter(bool classic)
        {
            this.classic = classic && !creative;
            starterReward = false;
            pickLevel = kilnHeat = electricIron = 0;
            minedFirstBatch = rewardFullNotice = false;
        }

        partial void StarterAfterLoad()
        {
            if (creative) classic = false;
            pickLevel = Math.Max(0, Math.Min(4, pickLevel));
            kilnHeat = Math.Max(0, Math.Min(7, kilnHeat));
        }

        partial void StarterHand(string id, int batches, ref string error)
        {
            if (NeedsBench) error = "先在工作台或石炉制作。完成自动派工后可直接制作。";
        }
        partial void StarterMax(string id, ref int max)
        {
            if (NeedsBench) max = 0;
        }

        public string CanDig(string id)
        {
            if (string.IsNullOrEmpty(id) || id == "air") return "这里没有方块";
            if (id == "bedrock") return "基岩不可拆除";
            if (id == "water") return "无法直接采集水";
            if (id == "rock") id = "stone";
            var def = Catalog.Item(id);
            if (def == null || def.category != "地形" && !Catalog.IsOre(id)) return "请选择可采集的方块";
            int need = Catalog.RequiredPick(id);
            if (PickTier < need) return "采集" + def.name + "需要" + Catalog.Name(Catalog.PickIds[need]) + "或更好的工具";
            return null;
        }
        public string DropId(string id) => id == "rock" ? "stone" : classic && id == "leaves" ? "stick" : id;
        public string Gather(string id, int count = 1)
        {
            string error = CanDig(id);
            if (error != null) return error;
            string item = DropId(id);
            if (count < 1 || (long)Count(item) + count > int.MaxValue) return "库存数量超出范围";
            Add(item, count);
            // Gathering is not machine output. In particular it cannot trigger
            // the introductory bundle, production quests or timed contracts.
            return null;
        }

        public int GridSize(Machine station) => station == null ? 2 : station.id == "workbench" ? 3 : station.id == "kiln" ? 1 : 0;
        public HandPattern MatchGrid(string[] grid, Machine station, HandPattern selected = null)
        {
            int size = GridSize(station);
            if (size == 0 || grid == null || grid.Length < size * size) return null;
            for (int i = size * size; i < grid.Length; i++)
                if (!string.IsNullOrEmpty(grid[i])) return null;
            bool Matches(HandPattern p) =>
                (size == 3 ? !p.kiln : size == 2 ? p.pocket : p.kiln) && p.Matches(grid, size);
            if (selected != null && Catalog.Patterns.Contains(selected) && Matches(selected)) return selected;
            foreach (var p in Catalog.Patterns) if (Matches(p)) return p;
            return null;
        }

        public int FuelCapacity => Clamp((long)kilnHeat + (long)Count("coal_ore") * 8 + (long)Count("coal") * 8 + Count("plank"));

        public string CheckPattern(HandPattern p, Machine station)
        {
            if (p == null || !Catalog.Patterns.Contains(p)) return "请选择有效的配方";
            if (station != null && At(station.x, station.y, station.z) != station) return "工作站已拆除";
            if (station != null && !station.enabled) return "工作站已关闭";
            if (!Unlocked(p.id)) return "请先研究" + Catalog.Name(Catalog.Item(p.id).tech);
            if (p.kiln && station?.id != "kiln") return "请进入已放置的石炉";
            if (!p.kiln && (!p.pocket || station != null) && station?.id != "workbench") return "请进入已放置的工作台";
            if (p.tool > 0 && !creative)
            {
                if (p.tool <= PickTier) return "已永久掌握这一等级的工具";
                if (p.tool > PickTier + 1) return "先制作" + Catalog.Name(Catalog.PickIds[p.tool - 1]);
            }
            return null;
        }

        int AvailableHeat(HandPattern p, int batches)
        {
            int fuel = FuelCapacity;
            // Smelting coal must not allow the same ore to be both input and fuel.
            if (p.Uses("coal_ore")) fuel -= 8 * batches;
            return fuel;
        }

        public int GridMax(HandPattern p, Machine station)
        {
            if (CheckPattern(p, station) != null) return 0;
            if (creative) return 999;
            int n = p.tool != 0 ? 1 : 999;
            foreach (var s in p.cost) n = Math.Min(n, Count(s.id) / s.count);
            n = Math.Min(n, (int.MaxValue - Count(p.id)) / p.count);
            if (p.kiln) n = Math.Min(n, FuelCapacity / (p.Uses("coal_ore") ? 9 : 1));
            return n;
        }

        // The grid contains no inventory of its own. All costs are checked at
        // commit time, so previewing, switching pages or saving cannot lose items.
        public string CraftGrid(string[] grid, Machine station, int batches = 1, HandPattern selected = null)
        {
            var p = MatchGrid(grid, station, selected);
            if (p == null) return "材料摆法不匹配";
            string error = CheckPattern(p, station);
            if (error != null) return error;
            if (batches < 1 || batches > 999 || !creative && p.tool != 0 && batches > 1) return "批量超出范围";
            if ((long)Count(p.id) + p.count * batches > int.MaxValue) return "该物品存量已达上限";
            if (!creative)
            {
                string missing = Deficit(p.cost, batches);
                if (missing != null) return missing;
                if (p.kiln && AvailableHeat(p, batches) < batches) return "燃料不足，可添加煤矿石、煤炭或木板";
                foreach (var c in p.cost)
                {
                    Add(c.id, -c.count * batches); Record(c.id, c.count * batches, true);
                }
                if (p.kiln)
                {
                    Burn("coal_ore", 8, batches);
                    Burn("coal", 8, batches);
                    Burn("plank", 1, batches);
                    kilnHeat -= batches;
                }
            }
            Add(p.id, p.count * batches);
            Record(p.id, p.count * batches);
            if (p.tool > 0) pickLevel = Math.Max(pickLevel, p.tool);
            return null;
        }

        void Burn(string id, int units, int target)
        {
            if (kilnHeat >= target) return;
            int n = Math.Min(Count(id), (target - kilnHeat + units - 1) / units);
            if (n <= 0) return;
            Add(id, -n); Record(id, n, true);
            kilnHeat += n * units;
        }

        public string UpdateSurvival()
        {
            if (!classic || starterReward) return null;
            if (!minedFirstBatch) minedFirstBatch = machines.Exists(m => m.id == "miner" && m.made > 0);
            if (!minedFirstBatch) return null;
            if (Count("miner") == int.MaxValue || Count("cable") > int.MaxValue - 32 ||
                Count("furnace") == int.MaxValue || Count("stick") > int.MaxValue - 4)
            {
                if (rewardFullNotice) return null;
                rewardFullNotice = true;
                return "首次采矿奖励待入库，请为矿机、电炉、线缆和木棍腾出空间";
            }
            starterReward = true;
            Add("miner", 1); Add("cable", 32); Add("furnace", 1);
            // Reserve two handles for each remaining tool. Following the
            // minimum opening never sends the player back to the forest.
            Add("stick", 4);
            return "首次自动采矿！获得采矿机 ×1、电炉 ×1、线缆 ×32、木棍 ×4";
        }

        public bool ShowIntro => classic && !starterReward;
        public int IntroCount => 11;
        public int IntroStep
        {
            get
            {
                if (starterReward) return IntroCount;
                if (Made("miner") > 0 && Made("generator") > 0) return 10;
                if (Made("iron_ingot") >= 6) return Made("generator") > 0 ? 9 : 8;
                if (Built("kiln") > 0) return 7;
                if (PickTier >= 2) return 6;
                if (PickTier >= 1) return 5;
                if (Built("workbench") > 0) return Count("stick") >= 8 || Made("stick") >= 8 ? 4 : 3;
                if (Made("plank") >= 12 || Count("workbench") > 0) return 2;
                return Count("log") * 4L + Made("plank") >= 12 ? 1 : 0;
            }
        }

        static readonly string[] IntroTitles = { "采集原木", "原木制板", "搭建工作台", "准备木棍", "制作木镐", "升级石镐",
            "搭建石炉", "烧炼六锭铁", "简易发电机", "第一台矿机", "接通电源", "进入工业时代" };
        public string IntroTitle => IntroTitles[IntroStep];
        public string IntroHint
        {
            get
            {
                switch (IntroStep)
                {
                    case 0: return "按 Z 采集 3 根原木";
                    case 1: return "打开制作，锯出 12 块木板";
                    case 2: return Count("workbench") > 0 ? "放置并打开工作台" : "四块木板拼成工作台";
                    case 3: return "两块木板竖放，共做 8 根";
                    case 4: return Count("plank") < 3 ? "木板不足，先将原木制成木板" : "在工作台制作木镐";
                    case 5: return Count("stone") < 3 ? "木镐采集 3 块石头" : "用 3 石头和 2 木棍升级";
                    case 6: return Count("kiln") > 0 ? "放置并打开石炉" :
                        Count("stone") < 8 ? "还需要 " + (8 - Count("stone")) + " 块石头" : "用 8 块石头围成一圈";
                    case 7: return (long)Count("iron_ore") + Made("iron_ingot") < 6 ? "采集 6 份铁矿石" :
                        FuelCapacity < 6 - Made("iron_ingot") ? "采集 1 块煤矿石作燃料" : "打开石炉烧炼铁矿石";
                    case 8:
                    case 9: return Count("iron_ingot") < 3 ? "铁锭不足，先到石炉补足 3 个" :
                        Count("stick") < 2 ? "采集树叶或制作木棍，补足 2 根" : "工作台消耗 3 铁锭和 2 木棍";
                    case 10: return "矿机放铁矿上，旁边放电源";
                    default: return "用奖励扩建铜铁生产线";
                }
            }
        }
    }
}
