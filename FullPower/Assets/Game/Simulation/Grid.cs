using System;
using System.Collections.Generic;

namespace FullPower
{
    public sealed partial class Factory
    {
        [NonSerialized] private int batchDepth;
        [NonSerialized] private bool gridDirty;
        /// <summary>Group topology edits. Inventory and cell occupancy still change synchronously.</summary>
        public IDisposable Batch() => new PlacementBatch(this);
        private sealed class PlacementBatch : IDisposable
        {
            private Factory owner;
            public PlacementBatch(Factory f) { owner = f; owner.batchDepth++; }
            public void Dispose()
            {
                Factory f = owner;
                if (f == null) return;
                owner = null;
                if (--f.batchDepth == 0 && f.gridDirty) f.Rewire();
            }
        }
        public string Place(string id, int x, int y, int z, int rot, string ore)
        {
            if (!Catalog.IsMachine(id)) return "请选择设备";
            if (y < 0 || y > 255) return "超出 0 到 255 层的可建范围";
            if (At(x, y, z) != null) return "这里已有设备";
            if (ReservedCell(x, y, z)) return "请为大型设备预留内部空间";
            if (!Unlocked(id)) return "请先研究" + Catalog.Name(Catalog.Item(id).tech);
            if (id == "miner")
            {
                string error = null;
                MiningValidate(x, y, z, ref ore, ref error);
                if (error != null) return error;
                if (!Catalog.IsOre(ore)) return "采矿机必须放在矿石正上方";
            }
            if (!creative && Count(id) < 1) return Catalog.Name(id) + "库存不足";
            if (positions == null) AfterLoad();
            if (!creative) Add(id, -1);
            var m = new Machine
            {
                x = x, y = y, z = z, id = id, uid = nextUid++, rot = rot & 3, ore = id == "miner" ? ore : "",
                selected = id == "furnace" ? "*" : ""
            };
            NormalizePower(m, true);
            machines.Add(m);
            positions.Add((x, y, z), m);
            if (id == "miner") MiningPlaced(m);
            IndustryPlaced(m);
            Rewire();
            return null;
        }
        public string Remove(int x, int y, int z)
        {
            var m = At(x, y, z);
            if (m == null) return "未选择设备";
            var parts = PhysicalParts(m);
            AddPlantReturns(m, parts);
            var returns = new List<Stack>();
            foreach (var s in parts) Change(returns, s.id, s.count);
            for (int i = 0; i < m.Stations; ++i) AddBayReturns(m, i, returns);
            string error = OverflowOnReturn(returns);
            if (error != null) return error;
            IndustryRemove(m, ref error);
            if (error != null) return error;
            if (m.id == "miner") MiningRemove(m);
            for (int i = 0; i < m.Stations; ++i) using (m.Station(i)) UndoBatch(m);
            foreach (var s in parts) Add(s.id, s.count);
            positions.Remove((x, y, z)); machines.Remove(m);
            Rewire();
            return null;
        }
        private bool Valid(Machine m) => m != null && At(m.x, m.y, m.z) == m;
        public string Toggle(Machine m)
        {
            if (!Valid(m)) return "设备已拆除";
            m.enabled = !m.enabled;
            if (m.unit != null)
            {
                pipesDirty = true;
                if (!m.enabled)
                {
                    m.unit.powerOut = 0; m.unit.ignited = false;
                    Machine controller = OwnerOf(m);
                    if (controller != null) { controller.unit.powerOut = 0; controller.unit.ignited = false; }
                }
            }
            Rewire(); return null;
        }
        public string Rotate(Machine m)
        {
            if (!Valid(m)) return "设备已拆除";
            if (OwnerOf(m) != null || Multi(m.id) && (m.unit.formed || facilities.Exists(a => a.unit.parent == m.uid)))
                return "已组装的设备不能旋转，请先回收结构";
            m.rot = (m.rot + 1) & 3; return null;
        }
        public string SetTarget(Machine m, int target)
        {
            if (!Valid(m)) return "设备已拆除";
            if (m.id != "miner" && m.id != "furnace" && m.id != "assembler") return "此设备没有常驻生产任务";
            if (target < 0 || target > 999999) return "补货目标必须在 0 到 999999 之间";
            m.target = target;
            return null;
        }
        public string SetRecipe(Machine m, string id)
        {
            if (!Valid(m)) return "设备已拆除";
            if (m.id != "furnace" && m.id != "assembler") return "此设备没有生产配方";
            id ??= "";
            if (id != "" && id != "*")
            {
                if (Catalog.Recipe(id)?.machine != m.id) return "设备与配方不匹配";
                if (!Unlocked(id)) return "请先研究" + Catalog.Name(Catalog.Item(id).tech);
            }
            if (m.selected != id)
            {
                var returns = new List<Stack>();
                for (int i = 0; i < m.Stations; ++i)
                    if (m.BayRecipe(i) == "") AddBayReturns(m, i, returns);
                string error = OverflowOnReturn(returns);
                if (error != null) return error;
                for (int i = 0; i < m.Stations; ++i)
                    using (m.Station(i)) if (m.recipe == "" && m.job == 0)
                    {
                        UndoBatch(m);
                        ResetWarmthIfChanged(m, id);
                    }
            }
            m.selected = id;
            return null;
        }
        public bool CanPattern(Machine m)
        {
            if (!Valid(m) || !HasTech("automation")) return false;
            if (m.patterns.Count > 0 || m.id == "assembler" || m.id == "furnace") return true;
            foreach (var r in Catalog.Recipes) if (CanProcess(m, r)) return true;
            return false;
        }
        public string TogglePattern(Machine m, string id)
        {
            if (!CanPattern(m)) return HasTech("automation") ? "该设备不支持样板" : "请先研究自动派工";
            var r = Catalog.Recipe(id);
            if (r?.machine != m.id) return "设备与样板不匹配";
            if (m.patterns.Contains(id))
            {
                if (!creative && Count("pattern") == int.MaxValue) return "空白样板库存已满";
                for (int i = 0; i < m.Stations; ++i)
                    using (m.Station(i)) if (m.product == id && m.job != 0) UndoBatch(m);
                m.patterns.Remove(id);
                if (m.preferredPattern == id) m.preferredPattern = "";
                if (!creative) Add("pattern", 1);
            }
            else
            {
                if (!CanProcess(m, r)) return "请检查设备结构和主网连接";
                if (!Unlocked(id)) return "请先研究" + Catalog.Name(r.tech);
                if (!creative && Count("pattern") < 1) return "请先手工制作空白样板";
                if (!creative) Add("pattern", -1);
                m.patterns.Add(id);
            }
            Rewire();
            return null;
        }
        private static int Demand(string id)
        {
            switch (id)
            {
                case "miner": return 12;
                case "furnace": return 16;
                case "assembler": return 18;
                case "terminal": return 6;
                case "cpu": return 10;
                case "controller": return 8;
                case "job_memory": return 5;
                case "coprocessor": return 8;
                default: return 0;
            }
        }

        // Rebuild only on topology, power, pattern or research changes. Traversal is iterative:
        // a vertical shaft and long cable routes do not consume the call stack.
        [NonSerialized] private List<Machine> component;
        private void Visit(int x, int y, int z, int grid)
        {
            var other = At(x, y, z);
            if (other == null || !other.enabled || other.grid != 0 || IsManual(other)) return;
            other.grid = grid; component.Add(other);
        }
        private static int ByUid(Machine a, Machine b) => a.uid.CompareTo(b.uid);
        private static readonly Comparison<Machine> CompareUid = ByUid;
        private static bool Client(Machine m) => m.id == "cpu" || m.id == "job_memory" || m.id == "coprocessor" || m.patterns.Count != 0;
        private void Rewire()
        {
            if (batchDepth > 0) { gridDirty = true; return; }
            gridDirty = false;
            orderHostsDirty = true;
            component ??= new List<Machine>();
            inspections ??= new List<Inspection>(); inspections.Clear();
            demand = supply = cpus = channels = channelLimit = 0;
            dynamicEnergy = modern || upgradedGrid;
            if (!dynamicEnergy) foreach (var device in machines)
                if (NeedsDynamicEnergy(device)) { dynamicEnergy = upgradedGrid = true; break; }
            if (dynamicEnergy) { BuildPowerIslands(); SolvePower(false); return; }
            storageLimit = dispatchLimit = 0;
            int grid = 0, generatorPower = HasTech("storage") ? 140 : 80;
            foreach (var m in machines)
            {
                m.grid = m.supply = m.demand = m.cpus = m.channels = m.channelLimit = 0;
                m.power = Demand(m.id); m.capacity = m.id == "generator" ? generatorPower : 0;
                m.online = m.active = m.connected = m.terminal = m.dispatchEligible = false; m.rate = 0;
                m.startupOK = true;
                m.status = !m.enabled ? "已关闭" : IsManual(m) ? "手工作业" : "等待供电";
            }
            int mask = 0;
            foreach (var first in machines)
            {
                if (!first.enabled || first.grid != 0 || IsManual(first)) continue;
                component.Clear();
                int generated = 0, required = 0, controllers = 0;
                bool terminal = false;
                Visit(first.x, first.y, first.z, ++grid);
                for (int i = 0; i < component.Count; ++i)
                {
                    var m = component[i];
                    generated += m.capacity; required += m.power;
                    if (m.id == "terminal") terminal = true;
                    if (m.id == "controller") controllers++;
                    Visit(m.x - 1, m.y, m.z, grid); Visit(m.x + 1, m.y, m.z, grid);
                    Visit(m.x, m.y - 1, m.z, grid); Visit(m.x, m.y + 1, m.z, grid);
                    Visit(m.x, m.y, m.z - 1, grid); Visit(m.x, m.y, m.z + 1, grid);
                }
                bool powered = generated > 0;
                terminal &= powered;
                int cap = terminal ? 4 + 8 * controllers : 0;
                int taken = 0, slots = terminal ? 1 : 0;
                float rate = !powered ? 0 : required <= generated ? 1 : (float)generated / required;
                // Earliest-installed devices retain their channels after a split or merge.
                if (terminal) component.Sort(CompareUid);
                foreach (var m in component)
                {
                    m.supply = generated; m.demand = required; m.rate = rate;
                    m.online = m.dispatchEligible = powered; m.terminal = terminal;
                    m.connected = terminal && (!Client(m) || taken < cap);
                    if (m.connected && Client(m)) taken++;
                    if (m.connected && m.id == "cpu") slots++;
                    if (m.connected && m.id == "assembler")
                    {
                        hadNetwork = true;
                        if (m.patterns.Contains("plate")) mask |= 1;
                        if (m.patterns.Contains("wire")) mask |= 2;
                        if (m.patterns.Contains("motor")) mask |= 4;
                        if (m.patterns.Contains("miner")) mask |= 8;
                    }
                }
                foreach (var m in component)
                {
                    m.channels = taken; m.channelLimit = cap; m.cpus = slots;
                    m.gridStorage = slots * BaseStorage;
                    m.gridDispatch = slots * BaseDispatch;
                    BasicStatus(m);
                }
                demand += required; supply += generated; channelLimit += cap; channels += taken; cpus += slots;
                storageLimit += slots * BaseStorage;
                dispatchLimit += slots * BaseDispatch;
                InspectComponent();
                hadPower |= powered; hadController |= terminal && controllers > 0; hadCpu |= slots > 1;
            }
            int taught = 0;
            while (mask != 0) { taught += mask & 1; mask >>= 1; }
            bestPatterns = Math.Max(bestPatterns, taught);
            component.Clear();
            if (!commissions.ready && CurrentCommission?.kind == CommissionKind.Grid) InspectBest(CurrentCommission);
            RebalanceSlots();
        }
        private static void BasicStatus(Machine m)
        {
            m.active = false;
            if (!m.enabled) { m.status = "已关闭"; return; }
            if (!m.online) { m.status = "未供电"; return; }
            if (m.id == "generator") { m.status = m.rate < 1 ? "超载 · 全网降速" : "供电中"; m.active = true; return; }
            if (m.id == "cable") { m.status = m.terminal ? "电力与信号接通" : "供电中"; return; }
            if (m.id == "controller" || Client(m))
            {
                if (!m.terminal) { m.status = "缺少终端"; return; }
                if (!m.connected) { m.status = "频道不足"; return; }
            }
            if (m.id == "terminal" || m.id == "cpu" || m.id == "controller")
            {
                m.status = "在线"; m.active = true; return;
            }
            m.status = m.product != "" ? "加工中" : "待机";
        }
    }
}
