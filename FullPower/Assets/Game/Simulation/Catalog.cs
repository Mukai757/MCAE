using System;
using System.Collections.Generic;

namespace FullPower
{
    [Serializable] public sealed class Stack
    {
        public string id;
        public int count;
        public Stack(string id, int count) { this.id = id; this.count = count; }
    }

    public sealed class ItemDef
    {
        public string id, name, desc, category, tech;
        public bool machine;
    }

    public sealed class Recipe
    {
        public string id, name, desc, machine, tech;
        public List<Stack> cost;
        public bool hand;
        public int count;
        public float seconds;
    }

    public sealed class Tech
    {
        public string id, name, desc, icon;
        public int seconds;
        public List<string> requires;
        public List<Stack> cost;
    }

    public sealed class Quest
    {
        public string id, name, desc, icon, chapter;
        public int goal;
        public List<Stack> rewards;
    }

    /// <summary>Immutable during play. Save files contain IDs only; the order of these lists defines the catalogue UI.</summary>
    public static partial class Catalog
    {
        public static readonly List<ItemDef> Items = new List<ItemDef>();
        public static readonly List<Recipe> Recipes = new List<Recipe>();
        public static readonly List<Quest> Quests = new List<Quest>();
        public static readonly List<Tech> Techs = new List<Tech>();
        private static readonly Dictionary<string, ItemDef> items = new Dictionary<string, ItemDef>();
        private static readonly Dictionary<string, Recipe> recipes = new Dictionary<string, Recipe>();
        private static readonly Dictionary<string, Tech> techs = new Dictionary<string, Tech>();
        private static readonly Dictionary<string, Quest> quests = new Dictionary<string, Quest>();

        public static ItemDef Item(string id) => id != null && items.TryGetValue(id, out var v) ? v : null;
        public static Recipe Recipe(string id) => id != null && recipes.TryGetValue(id, out var v) ? v : null;
        public static Tech Tech(string id) => id != null && techs.TryGetValue(id, out var v) ? v : null;
        public static Quest Quest(string id) => id != null && quests.TryGetValue(id, out var v) ? v : null;
        public static bool IsMachine(string id) => Item(id)?.machine == true;
        public static bool IsOre(string id) => Item(id)?.category == "矿物";
        public static string Name(string id)
        {
            switch (id)
            {
                case null: case "": return "空";
                case "*": return "自动轮换";
                case "air": return "空气";
                case "water": return "水";
                case "bedrock": return "基岩";
                case "rock": return "石头";
                default: return Item(id)?.name ?? Tech(id)?.name ?? Quest(id)?.name ?? id;
            }
        }

        private static Stack S(string id, int count = 1) => new Stack(id, count);
        private static void I(string id, string name, string category, string desc, string tech = "")
        {
            var def = new ItemDef { id = id, name = name, category = category, desc = desc, tech = tech, machine = category == "设备" };
            Items.Add(def); items.Add(id, def);
        }
        private static void R(string id, int count, float seconds, bool hand, params Stack[] cost)
        {
            var d = items[id];
            var r = new Recipe { id = id, name = d.name, desc = d.desc, count = count, machine = IsOre(cost[0].id) ? "furnace" : "assembler",
                tech = d.tech, seconds = seconds, hand = hand, cost = new List<Stack>(cost) };
            Recipes.Add(r); recipes.Add(id, r);
        }
        private static void T(string id, string name, string icon, string desc, int seconds, string requires, params Stack[] cost)
        {
            var t = new Tech { id = id, name = name, desc = desc, seconds = seconds, icon = icon, cost = new List<Stack>(cost),
                requires = new List<string>(requires.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) };
            Techs.Add(t); techs.Add(id, t);
        }
        private static void Q(string chapter, string id, string name, string icon, int goal, string desc, params Stack[] rewards)
        {
            var q = new Quest { id = id, chapter = chapter, name = name, icon = icon, desc = desc, goal = goal, rewards = new List<Stack>(rewards) };
            Quests.Add(q); quests.Add(id, q);
        }

        static Catalog()
        {
            I("generator", "发电机", "设备", "提供 80 kW。直接相邻或用线缆接通，不消耗燃料。");
            I("miner", "采矿机", "设备", "放在矿石正上方，通电后持续向本世界仓库供应原矿。");
            I("furnace", "电炉", "设备", "默认从共享仓库轮换冶炼原矿。可指定配方或只执行工单。");
            I("cable", "线缆", "设备", "连接电力与自动化网络。横竖六面均可连通，设备本身也可传导。");
            I("assembler", "装配机", "设备", "登记样板后接受多层工单。还可设置一种配方持续生产。", "automation");
            I("terminal", "合成终端", "设备", "每个接入终端的电网获得 1 个基础工单位和 4 个频道。多放终端不叠加。", "automation");
            I("cpu", "合成 CPU", "设备", "在终端所在网络占用 1 个频道，增加 1 个并行工单位。", "parallel");
            I("controller", "频道控制器", "设备", "每台为终端所在网络增加 8 个频道。每台已登记样板的设备和 CPU 各占 1 个频道。", "channels");

            string[] ores = { "iron", "copper", "tin", "coal", "nickel", "silver", "platinum", "gold", "quartz", "redstone" };
            string[] names = { "铁", "铜", "锡", "煤", "镍", "银", "铂", "金", "石英", "红石" };
            for (int i = 0; i < ores.Length; i++)
                I(ores[i] + "_ore", names[i] + "矿石", "矿物", "采矿机可持续采集。用电炉提炼，或通过手工制作少量处理。");
            for (int i = 0; i < ores.Length; i++)
            {
                bool metal = i != 3 && i < 8;
                string id = ores[i] + (metal ? "_ingot" : "");
                I(id, metal ? names[i] + "锭" : i == 3 ? "煤炭" : i == 8 ? "石英晶体" : "红石粉", "材料",
                    "由" + names[i] + "矿石提炼。可在任意地点从本世界共享仓库取用。");
                R(id, i == 9 ? 3 : i == 3 ? 2 : 1, i == 6 ? 3.5f : 1.6f, true, S(ores[i] + "_ore"));
            }
            I("plate", "铁板", "零件", "用铁锭压制，驱动器和各类设备的基材。");
            I("wire", "铜线", "零件", "一锭铜可拉制两份铜线。用于供电和信号传输。");
            I("motor", "驱动器", "零件", "用铁板和铜线绕制。第一件可投入自动派工研究。");
            I("pattern", "空白样板", "零件", "在设备上登记配方时消耗。取消登记或拆除设备可收回。", "automation");
            I("circuit", "集成电路", "零件", "由导线、晶体和红石装配，用于计算模块。", "automation");
            I("processor", "运算处理器", "零件", "金质触点与精密电路。只能用装配机生产。", "parallel");
            I("alloy", "镍锡合金", "材料", "利用装配机压合的耐热合金。用于电力升级与储能。", "metallurgy");
            I("battery", "储能单元", "零件", "高密度储能部件。用于电网改进和最终的聚能核心。", "storage");
            I("core", "聚能核心", "零件", "自动化工厂的终极产品。用订单完成装配，让整座工厂能量全满。", "fusion");
            I("grass", "草方块", "地形", "用于铺设地表。");
            I("dirt", "泥土", "地形", "可用于地形填充。");
            I("stone", "石头", "地形", "矿层的围岩，也适合搭建平台。");
            I("sand", "沙子", "地形", "常见于浅滩。");
            I("log", "原木", "地形", "采自地表树木。");
            I("leaves", "树叶", "地形", "用于工厂绿化。");

            R("plate", 1, 0.9f, true, S("iron_ingot"));
            R("wire", 2, 0.8f, true, S("copper_ingot"));
            R("motor", 1, 1.5f, true, S("plate"), S("wire", 2));
            R("cable", 12, 0.8f, true, S("wire"));
            R("miner", 1, 3, true, S("plate", 4), S("motor"));
            R("generator", 1, 3, true, S("plate", 3), S("wire", 2));
            R("furnace", 1, 2.5f, true, S("plate", 2), S("wire", 2));
            R("assembler", 1, 3, true, S("iron_ingot", 4), S("copper_ingot"));
            R("terminal", 1, 2, true, S("iron_ingot", 2), S("copper_ingot", 2));
            R("pattern", 4, 1, true, S("plate"), S("wire", 2));
            R("circuit", 2, 1.8f, true, S("wire", 2), S("quartz"), S("redstone"));
            R("processor", 1, 2.6f, false, S("circuit", 2), S("gold_ingot"), S("redstone", 2));
            R("cpu", 1, 4, true, S("processor"), S("plate", 2), S("quartz", 2));
            R("controller", 1, 4, true, S("processor"), S("silver_ingot", 2), S("tin_ingot", 2));
            R("alloy", 2, 2.8f, false, S("nickel_ingot"), S("tin_ingot", 2), S("coal"));
            R("battery", 1, 4, false, S("alloy", 2), S("silver_ingot"), S("redstone", 3));
            R("core", 1, 8, false, S("platinum_ingot", 4), S("battery", 4), S("processor", 4), S("motor", 2));

            T("automation", "自动派工", "assembler", "解锁装配机、合成终端、集成电路和样板。接入终端后可提交递归工单。", 8, "", S("motor"));
            T("parallel", "并行计算", "cpu", "解锁运算处理器与合成 CPU。每台 CPU 增加一个并行工单位。", 18, "automation", S("circuit", 2), S("quartz", 2));
            T("channels", "频道扩展", "controller", "解锁频道控制器。供电正常的控制器将为同网设备扩充频道容量。", 25, "parallel", S("processor"), S("silver_ingot"));
            T("metallurgy", "合金压制", "alloy", "解锁镍锡合金。电炉的加工速度提高 50%。", 15, "automation", S("nickel_ingot", 2), S("tin_ingot", 3), S("coal", 2));
            T("extraction", "深层采掘", "miner", "钻头增压，每次作业额外获得 1 份原矿。普通矿每批 2 份，深层原生矿每批 3 份。", 24, "metallurgy", S("alloy", 4), S("motor", 3));
            T("storage", "高密度储能", "battery", "解锁储能单元。每台发电机的额定功率提升至 140 kW。", 28, "metallurgy", S("alloy", 4), S("redstone", 6), S("circuit", 3));
            T("turbo", "流水线加速", "processor", "装配机的加工速度提高 50%，同时适用于常驻配方和工单。", 35, "parallel metallurgy", S("processor", 2), S("alloy", 4));
            T("fusion", "聚能工程", "core", "解锁聚能核心。交付第一笔核心工单可开启工业委托，继续推进轨道工程。", 45, "channels storage", S("battery", 2), S("processor", 2), S("platinum_ingot", 2));

            RegisterMining();
            RegisterUpgrades();
            RegisterIndustry();
            RegisterSurvival();
            const string first = "01 · 第一束电", craft = "02 · 自动派工", expand = "03 · 扩建网络", final = "04 · 能量全满";
            Q(first, "power", "接通电源", "generator", 1, "把发电机放在铜铁矿之间。设备相邻或经线缆连接即可通电。", S("cable", 12));
            Q(first, "dig", "双矿开采", "miner", 2, "在铁矿和铜矿上各放一台采矿机并接通电源。每种原矿各产出一次即可。", S("iron_ingot", 2), S("copper_ingot", 1));
            Q(first, "smelt", "第一炉铁", "furnace", 3, "把电炉接入电网，加工 3 个铁锭。电炉默认轮换矿种，启蒙阶段石炉手烧的铁锭不计入本项。", S("copper_ingot", 2));
            Q(first, "drive", "绕制驱动器", "motor", 1, "在手工制作中将铁锭压成铁板，铜锭拉成铜线。用 1 铁板和 2 铜线制作首个驱动器。", S("plate", 2));
            Q(craft, "study", "自动化的起点", "motor", 1, "在研究页投入一个驱动器，完成自动派工研究。研究期间可继续建造。", S("pattern", 4));
            Q(craft, "network", "一张小网络", "terminal", 1, "手工制作合成终端与装配机，再将两者接入同一电网。每个终端网络自带一个基础工单位。", S("cable", 24));
            Q(craft, "teach", "教机器做零件", "pattern", 4, "在装配机登记铁板、铜线、驱动器和采矿机样板。也可在终端补齐所需样板后直接完成采矿机工单。", S("pattern", 4));
            Q(craft, "expand", "工厂制造工厂", "miner", 1, "在终端订制一台采矿机。用足量铜铁锭下单，或给电炉登记两张冶炼样板，让它从原矿开始加工。", S("generator"), S("quartz", 2));
            Q(expand, "silicon", "晶体线路", "circuit", 4, "开采并提炼石英、红石。用铜线、晶体和红石粉累计制作 4 个集成电路。", S("gold_ingot", 2));
            Q(expand, "multitask", "并行计算", "cpu", 1, "研究并行计算。用装配机制作运算处理器，组装合成 CPU 并接入终端电网。", S("pattern", 8));
            Q(expand, "bandwidth", "更多频道", "controller", 1, "研究频道扩展，用银锭与锡锭组装频道控制器，接入终端所在电网。", S("assembler"), S("cable", 36));
            Q(expand, "steel", "合金时代", "alloy", 8, "研究合金压制。为装配机指定镍锡合金配方，或登记样板并下单，累计生产 8 份合金。", S("silver_ingot", 2));
            Q(final, "cells", "高密度储能", "battery", 2, "完成高密度储能研究并生产 2 个储能单元，准备开启聚能工程。", S("pattern", 8));
            Q(final, "expedition", "铂金勘探", "platinum_ingot", 6, "找到铂矿并累计提炼 6 个铂锭。2 个用于聚能工程研究，4 个留给首枚核心。", S("processor", 2));
            Q(final, "finish", "能量全满！", "core", 1, "研究聚能工程，在合成终端下单并完成 1 个聚能核心。随后在工程路线中继续建设恒星环。", S("generator", 2), S("cpu"), S("controller"));
        }
    }
}
