using System;
using System.Collections.Generic;

namespace FullPower
{
    // All in-flight ingredients, task and device identifiers are values. No scene references
    // or object identity is needed to restore a world via JsonUtility.
    [Serializable]
    public sealed partial class Machine
    {
        public int x, y, z, rot, uid;
        public string id = "", ore = "", selected = "", product = "";
        public int job, made, cursor, elapsedTicks, busyTicks, target;
        public float progress;
        public bool enabled = true, deepSeam;
        [NonSerialized] public float miningSpeed = 1f;
        public List<string> patterns = new List<string>();

        [NonSerialized] public int grid, supply, demand, channels, channelLimit, power, cpus, capacity;
        [NonSerialized] public bool online, active, connected, terminal;
        [NonSerialized] public float rate;
        [NonSerialized] public string status = "";
        public float utilization => elapsedTicks == 0 ? 0 : (float)busyTicks / elapsedTicks;
    }

    [Serializable]
    public sealed class Flow
    {
        public string id;
        public int made, used, deep;
        public int[] output = new int[12], input = new int[12];
    }

    /// <summary>One independent world. Time advances by Tick(), never by renderer visibility.</summary>
    [Serializable]
    public sealed partial class Factory
    {
        public bool creative, modern, upgradedGrid;
        public List<Machine> machines = new List<Machine>();
        public List<Stack> stock = new List<Stack>();
        public List<Flow> flows = new List<Flow>();
        public List<string> learned = new List<string>(), claimed = new List<string>();
        public List<Order> orders = new List<Order>(), history = new List<Order>();
        public string research = "";
        public float researchProgress;
        public int ticks, completed, nextUid = 1, nextNumber = 1;
        public int orderedMiners, orderedCores, surveyTier;
        public bool hadPower, hadNetwork, hadCpu, hadController;
        public int bestPatterns;
        [NonSerialized] public int supply, demand, channels, channelLimit, cpus;
        public bool HasTerminal => cpus > 0;

        [NonSerialized] private Dictionary<(int, int, int), Machine> positions;
        [NonSerialized] private Dictionary<string, Stack> inventory;
        [NonSerialized] private Dictionary<string, Flow> statistics;

        public void Initialize(bool creative, bool classic = false)
        {
            this.creative = creative;
            upgradedGrid = false;
            projectTicks = null; fissionOnline = fusionOnline = false;
            mining = null; ground = null; pendingRecovery = null;
            space = new SpaceState(); trade = new ExchangeState();
            subnets = new List<StorageNetwork>(); plantUnits = new List<IndustrialUnit>();
            sampleBook = new List<string>(); industryNotice = "";
            ResetStarter(classic);
            commissions = new CommissionState();
            restocks = new List<RestockRule>();
            dispatchSequence = lastDispatchTick = dispatchUsed = 0;
            machines.Clear(); stock.Clear(); flows.Clear(); learned.Clear(); claimed.Clear();
            orders.Clear(); history.Clear();
            research = ""; researchProgress = 0; ticks = completed = 0;
            nextUid = nextNumber = 1; orderedMiners = orderedCores = 0;
            hadPower = hadNetwork = hadCpu = hadController = false;
            bestPatterns = surveyTier = 0;
            AfterLoad();
            if (!creative && !classic)
            {
                Add("generator", 1); Add("miner", 2); Add("furnace", 1); Add("cable", 32);
            }
            else if (creative) foreach (var item in Catalog.Items) Add(item.id, 999);
        }

        public void AfterLoad()
        {
            positions = new Dictionary<(int, int, int), Machine>();
            inventory = new Dictionary<string, Stack>();
            statistics = new Dictionary<string, Flow>();
            stock ??= new List<Stack>(); flows ??= new List<Flow>();
            learned ??= new List<string>(); claimed ??= new List<string>();
            orders ??= new List<Order>(); history ??= new List<Order>();
            machines ??= new List<Machine>();
            foreach (var s in stock) if (s.id != null) inventory[s.id] = s;
            foreach (var s in flows)
            {
                if (s.output == null || s.output.Length != 12) s.output = new int[12];
                if (s.input == null || s.input.Length != 12) s.input = new int[12];
                statistics[s.id] = s;
            }
            foreach (var m in machines)
            {
                positions.Add((m.x, m.y, m.z), m);
                nextUid = Math.Max(nextUid, m.uid + 1);
                m.patterns ??= new List<string>();
                m.selected ??= ""; m.product ??= ""; m.ore ??= "";
                m.NormalizeBays();
                NormalizePower(m);
            }
            foreach (var order in orders)
            {
                nextNumber = Math.Max(nextNumber, order.number + 1);
                order.suspended ??= new List<SuspendedBatch>();
            }
            if (Catalog.Tech(research) == null) { research = ""; researchProgress = 0; }
            RestoreCommissions();
            RestoreRestocks();
            lastDispatchTick = ticks;
            StarterAfterLoad();
            MiningAfterLoad();
            IndustryAfterLoad();
            Rewire();
            UpdateOrders();
        }

        public Machine At(int x, int y, int z) =>
            positions != null && positions.TryGetValue((x, y, z), out var m) ? m : null;
        public int Count(string id) =>
            id != null && inventory != null && inventory.TryGetValue(id, out var s) ? s.count : 0;
        public int Reserved(string id)
        {
            int n = 0;
            foreach (var o in orders) n += Amount(o.held, id);
            return n;
        }
        public void Add(string id, int amount)
        {
            if (amount == 0 || string.IsNullOrEmpty(id) || Catalog.Item(id) == null) return;
            if (inventory == null) AfterLoad();
            if (!inventory.TryGetValue(id, out var s))
            {
                if (amount < 0) return;
                s = new Stack(id, 0); inventory.Add(id, s); stock.Add(s);
            }
            s.count = Clamp((long)s.count + amount);
        }
        private static int Clamp(long n) => (int)Math.Max(0L, Math.Min(int.MaxValue, n));
        public int Built(string id)
        {
            int n = 0;
            foreach (var m in machines) if (m.id == id) n++;
            return n;
        }
        public bool HasTech(string id) => creative || string.IsNullOrEmpty(id) || learned.Contains(id);
        public bool Unlocked(string itemId) => Catalog.Item(itemId) is ItemDef def && HasTech(def.tech);
        public int Made(string id) => id != null && statistics != null && statistics.TryGetValue(id, out var s) ? s.made : 0;
        public int Used(string id) => id != null && statistics != null && statistics.TryGetValue(id, out var s) ? s.used : 0;
        public int Bucket(string id, int age, bool consumption = false)
        {
            if (age < 0 || age >= 12 || statistics == null || id == null || !statistics.TryGetValue(id, out var s)) return 0;
            return (consumption ? s.input : s.output)[(ticks / 50 + 12 - age) % 12];
        }
        public int Recent(string id, bool consumption = false)
        {
            if (statistics == null || id == null || !statistics.TryGetValue(id, out var s)) return 0;
            long sum = 0;
            foreach (int v in consumption ? s.input : s.output) sum += v;
            return Clamp(sum);
        }
        private void Record(string id, int units, bool consumption = false)
        {
            if (!statistics.TryGetValue(id, out var f))
            {
                f = new Flow { id = id }; flows.Add(f); statistics.Add(id, f);
            }
            int index = ticks / 50 % 12;
            if (consumption) { f.used = Clamp((long)f.used + units); f.input[index] = Clamp((long)f.input[index] + units); }
            else { f.made = Clamp((long)f.made + units); f.output[index] = Clamp((long)f.output[index] + units); }
        }
        public int HandMax(string id)
        {
            var r = Catalog.Recipe(id);
            if (r == null || !Unlocked(id)) return 0;
            if (creative) return 999;
            if (!r.hand) return 0;
            int n = 999;
            foreach (var c in r.cost) n = Math.Min(n, Count(c.id) / c.count);
            StarterMax(id, ref n);
            return n;
        }
        public string Hand(string id, int batches = 1)
        {
            string error = null;
            StarterHand(id, batches, ref error);
            if (error != null) return error;
            var r = Catalog.Recipe(id);
            if (r == null) return "没有可用配方";
            if (!Unlocked(id)) return "请先研究" + Catalog.Name(r.tech);
            if (!r.hand && !creative) return "请在" + Catalog.Name(r.machine) + "中生产";
            if (batches < 1 || batches > 999) return "每次可制作 1 到 999 批";
            if (HandMax(id) < batches) return Deficit(r.cost, batches);
            if ((long)Count(id) + r.count * batches > int.MaxValue) return "该物品存量已达上限";
            if (!creative) foreach (var c in r.cost) { Add(c.id, -c.count * batches); Record(c.id, c.count * batches, true); }
            Add(id, r.count * batches); Record(id, r.count * batches);
            return null;
        }
        private string Deficit(List<Stack> costs, int batches = 1)
        {
            foreach (var c in costs)
            {
                int d = c.count * batches - Count(c.id);
                if (d > 0) return "还缺 " + d + " × " + Catalog.Name(c.id);
            }
            return null;
        }
        public string CanResearch(string id)
        {
            var t = Catalog.Tech(id);
            if (t == null) return "无此研究项目";
            if (HasTech(id)) return "研究已完成";
            if (id == "automation" && ShowIntro) return "请先接通发电机，等矿机产出第一份矿石";
            if (id == "satellite_survey" && !creative && (space == null || space.satellites < 1)) return "请先发射一颗测绘卫星";
            if (research != "") return "正在研究" + Catalog.Name(research);
            foreach (var req in t.requires) if (!HasTech(req)) return "请先研究" + Catalog.Name(req);
            return Deficit(t.cost);
        }
        public string StartResearch(string id)
        {
            string why = CanResearch(id);
            if (why != null) return why;
            foreach (var s in Catalog.Tech(id).cost) Add(s.id, -s.count);
            research = id; researchProgress = 0;
            return null;
        }
        public string CancelResearch()
        {
            var t = Catalog.Tech(research);
            if (t == null) return "没有正在进行的研究";
            foreach (var s in t.cost)
                if (Count(s.id) > int.MaxValue - s.count) return "请先为" + Catalog.Name(s.id) + "腾出库存空间";
            foreach (var s in t.cost) Add(s.id, s.count);
            research = ""; researchProgress = 0;
            return null;
        }
        public int Progress(Quest q)
        {
            if (q == null) return 0;
            if (Claimed(q.id)) return q.goal;
            int n = 0;
            switch (q.id)
            {
                case "power": n = hadPower ? 1 : 0; break;
                case "dig": n = Math.Min(1, Made("iron_ore")) + Math.Min(1, Made("copper_ore")); break;
                case "smelt": n = classic ? electricIron : Made("iron_ingot"); break;
                case "drive": n = Made("motor"); break;
                case "study": n = HasTech("automation") ? 1 : 0; break;
                case "network": n = hadNetwork ? 1 : 0; break;
                case "teach": n = orderedMiners > 0 ? q.goal : bestPatterns; break;
                case "expand": n = orderedMiners; break;
                case "silicon": n = Made("circuit"); break;
                case "multitask": n = hadCpu ? 1 : 0; break;
                case "bandwidth": n = hadController ? 1 : 0; break;
                case "steel": n = Made("alloy"); break;
                case "cells": n = Made("battery"); break;
                case "expedition": n = Made("platinum_ingot"); break;
                case "finish": n = orderedCores; break;
            }
            return Math.Min(q.goal, n);
        }
        public bool Claimed(string id) => claimed.Contains(id);
        public string Claim(string id)
        {
            var q = Catalog.Quest(id);
            if (q == null) return "无此任务";
            if (Claimed(id)) return "已领取过本项奖励";
            if (Progress(q) < q.goal) return "目标尚未达成";
            foreach (var s in q.rewards)
                if (Count(s.id) > int.MaxValue - s.count) return "请先为" + Catalog.Name(s.id) + "腾出库存空间";
            claimed.Add(id);
            foreach (var s in q.rewards) Add(s.id, s.count);
            return null;
        }
        public Quest NextQuest()
        {
            foreach (var q in Catalog.Quests) if (!Claimed(q.id)) return q;
            return null;
        }
    }
}
