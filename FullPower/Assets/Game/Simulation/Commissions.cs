using System;
using System.Collections.Generic;

namespace FullPower
{
    public enum CommissionKind { Shipment, Throughput, Fabrication, Grid }

    public sealed class Commission
    {
        public string id, name, client, desc, icon;
        public CommissionKind kind;
        public int seconds, points;
        public Stack[] goals, returns;

        public string TypeName => kind == CommissionKind.Shipment ? "分批供货" :
            kind == CommissionKind.Throughput ? "限时达产" : kind == CommissionKind.Fabrication ? "样板专单" : "电网验收";
        public string MetricName(string key)
        {
            switch (key)
            {
                case "slots": return "并行工单位";
                case "load": return "已占用频道";
                case "reserve": return "富余功率 (kW)";
                case "patterns": return "已联网样板种类";
                case "drills": return "联网采矿机";
                case "smelters": return "联网电炉";
                case "lines": return "已登记样板的装配机";
                default: return Catalog.Name(key);
            }
        }
        public string MetricIcon(string key)
        {
            switch (key)
            {
                case "slots": return "cpu";
                case "load": return "cable";
                case "reserve": return "generator";
                case "patterns": return "pattern";
                case "drills": return "miner";
                case "smelters": return "furnace";
                case "lines": return "assembler";
                default: return key;
            }
        }
    }

    public sealed class Exchange
    {
        public string name;
        public int cost;
        public Stack[] items;
        public Exchange(string name, int cost, params Stack[] items)
        {
            this.name = name; this.cost = cost; this.items = items;
        }
    }

    public static class DispatchBoard
    {
        private static Stack S(string id, int count) => new Stack(id, count);
        public static readonly Exchange[] Offers =
        {
            new Exchange("工程图纸", 35, S("pattern", 12), S("circuit", 4)),
            new Exchange("高纯金属", 60, S("platinum_ingot", 6), S("gold_ingot", 8)),
            new Exchange("竖井布线", 75, S("cable", 128), S("generator", 2)),
            new Exchange("精密元件", 90, S("processor", 4), S("battery", 2)),
            new Exchange("并行扩容", 110, S("cpu", 1), S("controller", 1)),
            new Exchange("新厂套件", 140, S("miner", 4), S("furnace", 2), S("assembler", 2))
        };
        // Four independent rotations. A player can progress by any three, or clear all four
        // before moving on. The layout and requirements are deterministic across save/load.
        public static Commission Create(int round, int slot)
        {
            if (slot < 0 || slot >= 4) throw new ArgumentOutOfRangeException(nameof(slot));
            int cycle = Math.Max(0, round - 1);
            int variant = (cycle % 4 + (cycle / 4 * slot) % 4) % 4;
            int rank = Math.Min(12, cycle);
            int level = rank / 3;
            var c = new Commission { kind = (CommissionKind)slot, id = "c" + slot + "-" + variant };
            c.points = 60 + slot * 10 + rank * 8;
            int Scale(int n) => (n * (100 + rank * (slot == 1 ? 12 : 22)) + 99) / 100;
            Stack G(string id, int count) => S(id, Scale(count));
            switch (slot * 4 + variant)
            {
                case 0:
                    c.name = "北坡新矿站"; c.client = "山地工程队"; c.icon = "miner";
                    c.desc = "北坡的露天矿需要一套自带供电的开采设备。原矿场的旧电路板会随返程货箱送回。";
                    c.goals = new[] { G("miner", 6), G("generator", 3), G("cable", 96) };
                    c.returns = new[] { S("circuit", 8 + rank), S("alloy", 6) }; break;
                case 1:
                    c.name = "岸线储能站"; c.client = "潮汐电站"; c.icon = "battery";
                    c.desc = "沿岸设备迁移到防潮机房。补上储能模组和金属外壳，可回收旧线路中的金银触点。";
                    c.goals = new[] { G("battery", 8), G("controller", 2), G("plate", 20) };
                    c.returns = new[] { S("gold_ingot", 8 + rank), S("silver_ingot", 8) }; break;
                case 2:
                    c.name = "深井换装"; c.client = "地质调查所"; c.icon = "alloy";
                    c.desc = "高温井道磨损了钻机传动组。交付耐热合金和新驱动器，回收钻头中的贵金属。";
                    c.goals = new[] { G("alloy", 32), G("motor", 12), G("miner", 4) };
                    c.returns = new[] { S("platinum_ingot", 5 + level), S("quartz", 12) }; break;
                case 3:
                    c.name = "中继站重建"; c.client = "信号检修站"; c.icon = "terminal";
                    c.desc = "暴雨损坏了山口的中继站。请调拨一批终端、运算模块和备用电路，回收旧机箱部件。";
                    c.goals = new[] { G("terminal", 5), G("cpu", 3), G("circuit", 18) };
                    c.returns = new[] { S("processor", 3 + level), S("wire", 32) }; break;
                case 4:
                    c.name = "铜铁双线"; c.client = "交通机务段"; c.icon = "wire"; c.seconds = 90;
                    c.desc = "车间将同步冲压铁板、拉制导线。给两台装配机各指定一种常驻配方，保障铜铁锭供应。";
                    c.goals = new[] { G("plate", 40), G("wire", 80) };
                    c.returns = new[] { S("pattern", 8 + rank), S("motor", 4) }; break;
                case 5:
                    c.name = "三炉并烧"; c.client = "材料试验厂"; c.icon = "furnace"; c.seconds = 120;
                    c.desc = "同时测量三条冶炼线的出料量。让电炉专烧指定矿石，提前准备矿料，检查补货目标。";
                    c.goals = new[] { G("nickel_ingot", 24), G("tin_ingot", 40), G("silver_ingot", 24) };
                    c.returns = new[] { S("alloy", 10 + rank), S("processor", 2) }; break;
                case 6:
                    c.name = "夜班机房"; c.client = "数据中心"; c.icon = "processor"; c.seconds = 100;
                    c.desc = "夜间维护窗口很短。安排电路与处理器同步生产，预先腾出装配机并备好金锭。";
                    c.goals = new[] { G("circuit", 36), G("processor", 14) };
                    c.returns = new[] { S("cpu", 1 + level), S("redstone", 20) }; break;
                case 7:
                    c.name = "高峰储能"; c.client = "北区电力调度"; c.icon = "battery"; c.seconds = 120;
                    c.desc = "测试电池线面对用电高峰时的表现。开动合金、储能单元和驱动器三条装配线。";
                    c.goals = new[] { G("alloy", 32), G("battery", 12), G("motor", 16) };
                    c.returns = new[] { S("generator", 2 + level), S("silver_ingot", 10) }; break;
                case 8:
                    c.name = "并行机柜"; c.client = "运算中心"; c.icon = "cpu";
                    c.desc = "用新工单生产一组运算机柜。给多台装配机登记相同样板，分担处理器与机箱的组装。";
                    c.goals = new[] { G("cpu", 3), G("controller", 2), G("processor", 6) };
                    c.returns = new[] { S("platinum_ingot", 4 + level), S("pattern", 10) }; break;
                case 9:
                    c.name = "第二座工厂"; c.client = "远方拓建队"; c.icon = "assembler";
                    c.desc = "用现有工厂制造下一座工厂。请分别下单三类设备，校验自动拆单链路。";
                    c.goals = new[] { G("assembler", 6), G("furnace", 8), G("miner", 8) };
                    c.returns = new[] { S("battery", 4 + level), S("alloy", 12) }; break;
                case 10:
                    c.name = "核心联调"; c.client = "聚能实验室"; c.icon = "core";
                    c.desc = "实验室需要两套独立的核心组件。按成品分开下单，系统只统计完成入库的工单。";
                    c.goals = new[] { G("core", 2), G("battery", 6) };
                    c.returns = new[] { S("processor", 4 + level), S("controller", 1) }; break;
                case 11:
                    c.name = "备件周转"; c.client = "维修仓"; c.icon = "motor";
                    c.desc = "备件仓要求整批到货。可一次性下大单，或拆成小单让不同设备并行处理。";
                    c.goals = new[] { G("motor", 20), G("pattern", 36), G("cable", 120) };
                    c.returns = new[] { S("assembler", 2 + level), S("quartz", 10) }; break;
                case 12:
                    c.name = "频道压力测试"; c.client = "网络工程处"; c.icon = "controller";
                    c.desc = "把运算单元和样板设备接到同一终端网络。达到频道占用目标并保留足够发电余量。";
                    c.goals = new[] { S("slots", 3 + level), S("load", 6 + level * 2), S("reserve", 20 + rank * 5) }; break;
                case 13:
                    c.name = "样板资料库"; c.client = "档案与标准局"; c.icon = "pattern";
                    c.desc = "接入不同类别的生产样板。相同配方只算一种，电炉和装配机上的登记都有效。";
                    c.goals = new[] { S("patterns", 10 + level * 2), S("lines", 3 + level), S("slots", 2 + level) }; break;
                case 14:
                    c.name = "联合冶炼厂"; c.client = "冶金联合会"; c.icon = "miner";
                    c.desc = "把多处采矿与冶炼设备沿地表或竖井连成一张网。满电运行，并为新增负载预留功率。";
                    c.goals = new[] { S("drills", 8 + level * 2), S("smelters", 4 + level), S("reserve", 60 + rank * 5) }; break;
                default:
                    c.name = "智能车间"; c.client = "自动化协会"; c.icon = "assembler";
                    c.desc = "在同一车间接入专用装配机与电炉。每台装配机至少登记一种样板，留足频道和电力。";
                    c.goals = new[] { S("lines", 4 + level), S("smelters", 4 + level), S("load", 8 + level * 2) }; break;
            }
            if (c.kind == CommissionKind.Grid)
            {
                c.seconds = 20 + 5 * level;
                c.returns = new[] { S("cpu", 1 + level), S("cable", 64) };
            }
            return c;
        }
    }

    [Serializable]
    public sealed class CommissionState
    {
        public int round = 1, wins, points, earned;
        public List<string> done = new List<string>();
        public string active = "";
        public bool ready, failed;
        public int elapsed, startNumber, hold, anchorUid;
        public List<Stack> progress = new List<Stack>();
        [NonSerialized] public int grid;
        [NonSerialized] public bool underpowered;
    }

    public sealed partial class Factory
    {
        public CommissionState commissions = new CommissionState();
        public bool CommissionsOpen => orderedCores > 0;
        [NonSerialized] private Commission[] offers;
        [NonSerialized] private int boardNumber;
        [NonSerialized] private List<Inspection> inspections;
        [NonSerialized] private HashSet<string> installed;

        private struct Inspection
        {
            public int grid, slots, load, reserve, patterns, drills, smelters, lines, anchorUid;
            public int Metric(string id)
            {
                switch (id)
                {
                    case "slots": return slots;
                    case "load": return load;
                    case "reserve": return Math.Max(0, reserve);
                    case "patterns": return patterns;
                    case "drills": return drills;
                    case "smelters": return smelters;
                    case "lines": return lines;
                    default: return 0;
                }
            }
        }

        private void InspectComponent()
        {
            if (component.Count == 0 || !component[0].terminal) return;
            var first = component[0];
            var row = new Inspection { grid = first.grid, slots = first.cpus, load = first.channels, reserve = first.supply - first.demand };
            installed ??= new HashSet<string>(); installed.Clear();
            foreach (var m in component)
            {
                if (!m.connected) continue;
                if (m.id == "terminal" && row.anchorUid == 0) row.anchorUid = m.uid;
                if (m.id == "miner") row.drills++;
                if (m.id == "furnace") row.smelters++;
                if (m.id == "assembler" && m.patterns.Count > 0) row.lines++;
                foreach (var id in m.patterns) installed.Add(id);
            }
            row.patterns = installed.Count; inspections.Add(row);
        }
        private void InspectBest(Commission c)
        {
            var a = commissions;
            double best = -1;
            Inspection winner = default;
            foreach (var network in inspections)
            {
                double score = network.reserve < 0 ? -0.01 : 0;
                foreach (var g in c.goals) score += Math.Min(1, (double)network.Metric(g.id) / g.count);
                if (score < best || score == best && network.anchorUid != a.anchorUid) continue;
                best = score; winner = network;
            }
            a.grid = winner.grid;
            if (a.anchorUid != 0 && a.anchorUid != winner.anchorUid) a.hold = 0;
            a.anchorUid = winner.anchorUid;
            a.underpowered = winner.reserve < 0;
            for (int i = 0; i < a.progress.Count; i++)
                a.progress[i].count = winner.Metric(a.progress[i].id);
            if (best < c.goals.Length) a.hold = 0;
        }
        public Commission Offer(int slot)
        {
            if (offers == null || boardNumber != commissions.round)
            {
                boardNumber = commissions.round;
                offers = new Commission[4];
                for (int i = 0; i < 4; ++i) offers[i] = DispatchBoard.Create(boardNumber, i);
            }
            return slot >= 0 && slot < 4 ? offers[slot] : null;
        }
        public Commission CurrentCommission
        {
            get
            {
                if (string.IsNullOrEmpty(commissions.active)) return null;
                for (int i = 0; i < 4; ++i) if (Offer(i).id == commissions.active) return Offer(i);
                return null;
            }
        }
        private void RestoreCommissions()
        {
            commissions ??= new CommissionState();
            commissions.done ??= new List<string>();
            commissions.progress ??= new List<Stack>();
            commissions.active ??= "";
            commissions.round = Math.Max(1, commissions.round);
            if (commissions.active != "" && CurrentCommission == null) EndCommission();
        }
        public string AcceptCommission(int slot)
        {
            if (!CommissionsOpen) return "请先用工单生产聚能核心";
            var c = Offer(slot); var a = commissions;
            if (c == null) return "未找到委托";
            if (a.done.Contains(c.id)) return "这项委托已完成";
            if (a.active != "") return "请先结束当前委托";
            a.active = c.id; a.startNumber = nextNumber; a.elapsed = a.hold = 0;
            a.ready = a.failed = false; a.progress.Clear();
            foreach (var g in c.goals) a.progress.Add(new Stack(g.id, 0));
            if (c.kind == CommissionKind.Grid) InspectBest(c);
            return null;
        }
        public int CommissionProgress(string id) => Amount(commissions.progress, id);
        private bool Met(Commission c)
        {
            foreach (var g in c.goals) if (CommissionProgress(g.id) < g.count) return false;
            return true;
        }
        private void OnFactoryOutput(string id, int units, int orderNumber)
        {
            var a = commissions;
            if (a.active == "" || a.ready || a.failed) return;
            var c = CurrentCommission;
            if (orderNumber == 0 ? c.kind != CommissionKind.Throughput :
                c.kind != CommissionKind.Fabrication || orderNumber < a.startNumber) return;
            for (int i = 0; i < c.goals.Length; ++i)
            {
                var g = c.goals[i];
                if (g.id != id) continue;
                a.progress[i].count = Math.Min(g.count, a.progress[i].count + units);
                a.ready = Met(c);
                return;
            }
        }
        private void AdvanceCommissionClock()
        {
            var a = commissions;
            if (a.active == "" || a.ready || a.failed) return;
            var c = CurrentCommission;
            a.elapsed++;
            if (c.kind == CommissionKind.Throughput && a.elapsed >= c.seconds * 10) a.failed = true;
            if (c.kind == CommissionKind.Grid && !a.underpowered && Met(c))
            {
                a.hold++;
                if (a.hold >= c.seconds * 10) a.ready = true;
            }
        }
        public string ShipCommission()
        {
            var c = CurrentCommission; var a = commissions;
            if (c == null || c.kind != CommissionKind.Shipment || a.ready) return "当前没有待装箱的货物";
            bool sent = false;
            for (int i = 0; i < c.goals.Length; ++i)
            {
                var g = c.goals[i]; int n = Math.Min(g.count - a.progress[i].count, Count(g.id));
                if (n <= 0) continue;
                Add(g.id, -n); a.progress[i].count += n; sent = true;
            }
            a.ready = Met(c);
            return sent ? null : "仓库没有可装箱的物资";
        }
        private void EndCommission()
        {
            var a = commissions;
            a.progress.Clear(); a.active = ""; a.ready = a.failed = a.underpowered = false;
            a.elapsed = a.hold = a.grid = a.anchorUid = 0;
        }
        public string DropCommission()
        {
            var c = CurrentCommission; var a = commissions;
            if (c == null) return "没有已接取的委托";
            if (c.kind == CommissionKind.Shipment)
            {
                foreach (var s in a.progress)
                    if ((long)Count(s.id) + s.count > int.MaxValue) return "仓库空间不足，无法退回货物";
                foreach (var s in a.progress) Add(s.id, s.count);
            }
            EndCommission(); return null;
        }
        public string ClaimCommission()
        {
            var c = CurrentCommission; var a = commissions;
            if (c == null || !a.ready || a.failed || a.done.Contains(c.id)) return "未达到验收条件";
            foreach (var s in c.returns)
                if ((long)Count(s.id) + s.count > int.MaxValue) return "仓库空间不足，无法回收物资";
            a.done.Add(c.id); a.wins++;
            int award = c.points + (a.done.Count == 4 ? 60 : 0);
            a.points += award; a.earned += award;
            foreach (var s in c.returns) Add(s.id, s.count);
            EndCommission(); return null;
        }
        public string AdvanceCommissionRound()
        {
            var a = commissions;
            if (a.active != "") return "请先结束当前委托";
            if (a.done.Count < 3) return "每轮至少需要完成三项委托";
            a.done.Clear(); a.round++; return null;
        }
        public string ExchangeCredits(int index)
        {
            if (!CommissionsOpen || index < 0 || index >= DispatchBoard.Offers.Length) return "当前无法兑换";
            var e = DispatchBoard.Offers[index]; var a = commissions;
            if (a.points < e.cost) return "积分不足";
            foreach (var s in e.items)
                if ((long)Count(s.id) + s.count > int.MaxValue) return "仓库空间不足";
            foreach (var s in e.items) Add(s.id, s.count);
            a.points -= e.cost; return null;
        }
    }
}
