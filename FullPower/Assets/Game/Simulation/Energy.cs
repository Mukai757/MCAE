using System;
using System.Collections.Generic;

namespace FullPower
{
    public sealed partial class Machine
    {
        // One unit of stored or fuel energy = 1 kW for one simulation step = 0.1 kJ.
        public int priority, fluxMode, stored, fuel;
        public string fluxName = "";
        public bool chargeFuel;
        [NonSerialized] public int gridStorage, gridDispatch, fluxFlow, gridIn, gridOut, cellFlow, fuelFlow, startupKW;
        [NonSerialized] public bool startupOK, dispatchEligible;
        [NonSerialized] internal int poweredStations;
    }

    public sealed partial class Factory
    {
        public const int CellEnergy = 360000, CellRate = 720, CoalEnergy = 76800, CoalRate = 320;
        public const int DayTicks = 2400, BaseStorage = 256, BaseDispatch = 2;
        public const string MainFlux = "主网";
        [NonSerialized] private bool dynamicEnergy;
        [NonSerialized] public int storageLimit, dispatchLimit, wirelessKW, consumedKW, chargingKW, dischargedKW;
        [NonSerialized] public long batteryStored, batteryCapacity;
        public bool DynamicEnergy => dynamicEnergy;
        public int BatteryPercent => batteryCapacity == 0 ? 0 : (int)(100 * batteryStored / batteryCapacity);
        public int DayPower => Math.Max(0, (int)Math.Round(240 * Math.Cos(Math.PI * 2 * (ticks % DayTicks) / DayTicks)));
        public static bool HasFluxPort(Machine m) => m != null && (m.id == "flux_sender" || m.id == "flux_receiver" || m.id == "energy_hatch");
        public static string Channel(Machine m) => string.IsNullOrWhiteSpace(m.fluxName) ? MainFlux : m.fluxName;
        private static bool IsManual(Machine m) => m.id == "workbench" || m.id == "kiln" || m.id == "pipe";
        private static void NormalizePower(Machine m, bool placed = false)
        {
            if (placed)
            {
                if (m.id == "terminal") m.priority = 2;
                else if (m.id == "controller" || m.id == "cpu" || m.id == "job_memory" || m.id == "coprocessor") m.priority = 1;
                else if (m.id == "replicator" || m.id == "uu_maker") m.priority = -1;
                if (HasFluxPort(m)) m.fluxMode = m.id == "flux_sender" ? 1 : 2;
            }
            m.fluxName = HasFluxPort(m) ? Channel(m).Trim() : "";
            m.priority = Math.Max(-1, Math.Min(2, m.priority));
            m.stored = Math.Max(0, Math.Min(CellEnergy, m.stored));
            m.fuel = Math.Max(0, Math.Min(CoalEnergy, m.fuel));
        }
        private static bool NeedsDynamicEnergy(Machine m)
        {
            if (m.grade > 0 || m.Stations > 1 || m.priority != 0 && m.id != "terminal" && m.id != "cpu" && m.id != "controller") return true;
            switch (m.id)
            {
                case "generator": case "miner": case "terminal": case "cpu": case "controller":
                case "cable": case "assembler": case "furnace": case "workbench": case "kiln": case "pipe":
                    return false;
                default: return true;
            }
        }
        public string ConfigureFlux(Machine m, string name, bool enabled = true)
        {
            if (!Valid(m)) return "设备已拆除";
            if (!HasFluxPort(m)) return "设备不支持无线通量";
            if (enabled && !HasTech("wireless")) return "请先研究无线通量";
            name = (name ?? "").Trim();
            if (name.Length > 16) return "频道名限 16 个字";
            foreach (char c in name) if (char.IsControl(c) || c == '<' || c == '>') return "此频道名包含无效字符";
            m.fluxName = name == "" ? MainFlux : name;
            m.fluxMode = enabled ? m.id == "flux_sender" ? 1 : 2 : 0;
            Rewire(); return null;
        }
        public string SetPowerPriority(Machine m, int level)
        {
            if (!Valid(m)) return "设备已拆除";
            if (level < -1 || level > 2) return "负载优先级超出范围";
            m.priority = level;
            upgradedGrid = true;
            Rewire(); return null;
        }
        public string FuelCharging(Machine m, bool enabled)
        {
            if (!Valid(m)) return "设备已拆除";
            if (m.id != "energy_cell") return "请选择蓄电站";
            m.chargeFuel = enabled; Rewire(); return null;
        }

        // Physical connections are rebuilt only on topology changes. Radio links move
        // energy from local sources once, never network channels or re-exported power.
        private sealed class Island
        {
            internal readonly List<Machine> members = new List<Machine>(), cells = new List<Machine>(),
                coal = new List<Machine>(), receivers = new List<Machine>(), starters = new List<Machine>();
            internal readonly int[] request = new int[4], served = new int[4];
            internal readonly bool[] canDispatch = new bool[4];
            internal int free, remaining, load, potential, imported, exported;
            internal bool energized;
        }
        private sealed class Emitter
        {
            internal Island island;
            internal Machine device;
        }
        [NonSerialized] private List<Island> islands, radioLoads;
        [NonSerialized] private Dictionary<string, List<Emitter>> senders;
        private void BuildPowerIslands()
        {
            islands ??= new List<Island>(); islands.Clear();
            radioLoads ??= new List<Island>(); radioLoads.Clear();
            senders ??= new Dictionary<string, List<Emitter>>(StringComparer.Ordinal); senders.Clear();
            foreach (var m in machines)
            {
                m.grid = m.supply = m.demand = m.cpus = m.channels = m.channelLimit = m.capacity = 0;
                m.gridStorage = m.gridDispatch = m.gridIn = m.gridOut = m.power = m.startupKW = 0;
                m.fluxFlow = m.fuelFlow = m.cellFlow = 0;
                m.online = m.active = m.connected = m.terminal = m.startupOK = m.dispatchEligible = false; m.rate = 0;
                m.status = !m.enabled ? "已关闭" : m.id == "pipe" ? "流体管道" : IsManual(m) ? "手工作业" : "等待供电";
            }
            bool wireless = HasTech("wireless");
            foreach (var m in machines)
            {
                if (m.grid != 0 || !m.enabled || IsManual(m)) continue;
                var island = new Island();
                islands.Add(island);
                int grid = islands.Count;
                component = island.members;
                Visit(m.x, m.y, m.z, grid);
                for (int index = 0; index < component.Count; ++index)
                {
                    var b = component[index];
                    Visit(b.x - 1, b.y, b.z, grid); Visit(b.x + 1, b.y, b.z, grid);
                    Visit(b.x, b.y - 1, b.z, grid); Visit(b.x, b.y + 1, b.z, grid);
                    Visit(b.x, b.y, b.z - 1, grid); Visit(b.x, b.y, b.z + 1, grid);
                }
                component.Sort(CompareUid);
                foreach (var b in component)
                {
                    if (b.id == "energy_cell") island.cells.Add(b);
                    if (b.id == "coal_generator") island.coal.Add(b);
                    if (!wireless || !HasFluxPort(b)) continue;
                    if (b.fluxMode == 2) island.receivers.Add(b);
                    if (b.fluxMode != 1) continue;
                    var key = Channel(b);
                    if (!senders.TryGetValue(key, out var list)) senders.Add(key, list = new List<Emitter>());
                    // Several emitters on the same circuit are redundant, not extra power.
                    if (list.Count == 0 || list[list.Count - 1].island != island)
                        list.Add(new Emitter { island = island, device = b });
                }
                if (island.receivers.Count > 0) radioLoads.Add(island);
            }
        }
        private void Measure(Island island, int generator, int solar, bool preview)
        {
            island.free = island.load = island.potential = island.imported = island.exported = 0;
            island.starters.Clear();
            Array.Clear(island.request, 0, 4); Array.Clear(island.served, 0, 4);
            foreach (var m in island.members)
            {
                m.fluxFlow = m.cellFlow = m.fuelFlow = 0;
                int demandKW = Demand(m.id), generationKW = 0, startupKW = 0;
                if (CanExpand(m))
                {
                    int watts = 0, busy = 0;
                    m.poweredStations = 0;
                    for (int i = 0; i < m.Stations; ++i)
                    {
                        if (m.BayProduct(i) == "" || !preview && m.BayJob(i) != 0 && (!m.connected || !HasSlot(m.BayJob(i)))) continue;
                        watts += ModulePower(m, demandKW, m.BayWarmth(i));
                        m.poweredStations |= 1 << i;
                        busy++;
                    }
                    demandKW = watts;
                    m.loadedBays = busy;
                }
                else if (m.id == "miner")
                {
                    demandKW = m.target > 0 && m.product == "" && Count(m.ore) >= m.target ? 0 : ModulePower(m, demandKW, 0);
                    MiningPower(m, ref demandKW);
                }
                else if (m.id == "generator") generationKW = generator;
                else if (m.id == "solar_panel") generationKW = solar;
                IndustryPower(m, ref demandKW, ref generationKW, ref startupKW);
                m.power = Math.Max(0, demandKW);
                m.startupKW = Math.Max(0, startupKW);
                m.startupOK = m.startupKW == 0;
                m.capacity = Math.Max(0, generationKW);
                island.free += m.capacity;
                if (m.id == "coal_generator") m.capacity = creative || Count("coal") > 0 ? CoalRate : Math.Min(m.fuel, CoalRate);
                if (m.id == "energy_cell") m.capacity = Math.Min(m.stored, CellRate);
                island.potential += m.capacity;
                island.load += m.power + m.startupKW;
                if (m.startupKW > 0) island.starters.Add(m);
                else island.request[m.priority + 1] += m.power;
            }
            island.remaining = island.free;
            island.energized = island.potential > 0;
        }

        // Preview and settlement run the same resource allocator. Failed startup tests
        // are read-only, so a stalled machine spends no coal and drains no battery.
        private static int PullLocal(Island source, int want, bool allowCells, bool allowCoal, ref int fuel, bool commit)
        {
            int total = Math.Min(want, source.remaining);
            if (commit) source.remaining -= total;
            if (total != want && allowCoal)
                foreach (var m in source.coal)
                {
                    int n = Math.Min(want - total, CoalRate - m.fuelFlow);
                    if (n == 0) continue;
                    if (m.fuelFlow + n > m.fuel && m.fuelFlow <= m.fuel)
                    {
                        if (fuel > 0) fuel--;
                        else n = m.fuel - m.fuelFlow;
                    }
                    if (commit) m.fuelFlow += n;
                    total += n;
                    if (total == want) break;
                }
            if (total != want && allowCells)
                foreach (var m in source.cells)
                {
                    int n = Math.Min(want - total, Math.Min(m.stored, CellRate) - m.cellFlow);
                    if (commit) m.cellFlow += n;
                    total += n;
                    if (total == want) break;
                }
            return total;
        }
        [NonSerialized] private HashSet<Island> sampledSources;
        private int PullRemote(Island dest, int want, bool allowCells, bool allowCoal, ref int fuel, bool commit)
        {
            if (want == 0 || dest.receivers.Count == 0) return 0;
            int total = 0;
            // A circuit may have multiple receivers and sources via several radio names.
            sampledSources ??= new HashSet<Island>(); sampledSources.Clear();
            foreach (var receiver in dest.receivers)
            {
                if (!senders.TryGetValue(Channel(receiver), out var list)) continue;
                foreach (var sender in list)
                {
                    var src = sender.island;
                    if (src == dest || !sampledSources.Add(src)) continue;
                    int n = PullLocal(src, want - total, allowCells, allowCoal, ref fuel, commit);
                    if (commit)
                    {
                        src.exported += n; dest.imported += n;
                        sender.device.fluxFlow += n; receiver.fluxFlow += n;
                    }
                    total += n;
                    if (total == want) return total;
                }
            }
            return total;
        }
        private bool StartEnergy(Island island, int total, bool wireless, ref int coal, bool commit)
        {
            int fuel = coal;
            int n = PullLocal(island, total, true, true, ref fuel, commit);
            if (wireless && n != total) n += PullRemote(island, total - n, true, true, ref fuel, commit);
            if (commit) coal = fuel;
            return n == total;
        }
        private void Allocate(Island island, int index, bool wireless, ref int coal)
        {
            int needed = island.request[index] - island.served[index];
            int n = wireless ? PullRemote(island, needed, true, true, ref coal, true)
                             : PullLocal(island, needed, true, true, ref coal, true);
            island.served[index] += n;
            consumedKW += n;
            foreach (var m in island.starters)
            {
                if (m.priority + 1 != index || m.startupOK) continue;
                int total = m.power + m.startupKW;
                if (!StartEnergy(island, total, wireless, ref coal, false)) continue;
                StartEnergy(island, total, wireless, ref coal, true);
                consumedKW += total;
                m.startupOK = true;
            }
        }
        private void Charge(Island island, ref int coal, bool wireless)
        {
            foreach (var m in island.cells)
            {
                if (m.stored >= CellEnergy || m.cellFlow > 0) continue;
                int want = Math.Min(CellRate, CellEnergy - m.stored) + m.cellFlow;
                if (want <= 0) continue;
                int n = wireless ? PullRemote(island, want, false, m.chargeFuel, ref coal, true)
                                 : PullLocal(island, want, false, m.chargeFuel, ref coal, true);
                m.cellFlow -= n;
                chargingKW += n;
            }
        }

        private void SolvePower(bool settle)
        {
            int previous = cpus;
            int oldMemory = storageLimit;
            supply = demand = channelLimit = channels = storageLimit = dispatchLimit = 0;
            batteryStored = batteryCapacity = 0;
            wirelessKW = consumedKW = chargingKW = dischargedKW = 0;
            inspections.Clear();
            int generator = HasTech("storage") ? 140 : 80, solar = DayPower;
            int coal = creative ? int.MaxValue : Count("coal");
            foreach (var island in islands) Measure(island, generator, solar, !settle);
            cpus = 0;
            // Finish both local and radio settlement at the protected level before
            // lower-priority loads may spend power reserved for a remote startup.
            // Equal-tier local loads go first. Rotate receiving islands under scarcity.
            for (int level = 3; level >= 0; --level)
            {
                foreach (var island in islands) Allocate(island, level, false, ref coal);
                for (int i = 0; i < radioLoads.Count; i++)
                    Allocate(radioLoads[(ticks + i) % radioLoads.Count], level, true, ref coal);
            }
            // Use spare remote generation before committing a local battery discharge.
            // In particular a receiving island with a steady load must still be able
            // to refill while its remote solar panels are illuminated.
            foreach (var island in radioLoads)
                if (island.exported == 0)
                    foreach (var cell in island.cells)
                        if (cell.cellFlow > 0) cell.cellFlow -= PullRemote(island, cell.cellFlow, false, false, ref coal, true);
            foreach (var island in islands) Charge(island, ref coal, false);
            for (int i = 0; i < radioLoads.Count; i++)
                Charge(radioLoads[(ticks + i) % radioLoads.Count], ref coal, true);
            int mask = 0;
            foreach (var island in islands)
            {
                foreach (var m in island.cells)
                {
                    if (m.cellFlow > 0) dischargedKW += m.cellFlow;
                    if (settle) m.stored -= m.cellFlow;
                    batteryStored += m.stored; batteryCapacity += CellEnergy;
                }
                if (settle)
                    foreach (var m in island.coal)
                    {
                        if (m.fuelFlow > m.fuel)
                        {
                            if (!creative) { Add("coal", -1); Record("coal", 1, true); }
                            m.fuel += CoalEnergy;
                        }
                        m.fuel -= m.fuelFlow;
                    }
                if (!island.energized)
                    foreach (var receiver in island.receivers)
                    {
                        if (!senders.TryGetValue(Channel(receiver), out var list)) continue;
                        foreach (var port in list)
                            if (port.island != island && port.island.potential > 0) { island.energized = true; break; }
                        if (island.energized) break;
                    }
                wirelessKW += island.imported;
                supply += island.potential; demand += island.load;
                SetupNetwork(island, ref mask, settle);
            }
            int taught = 0;
            while (mask != 0) { taught += mask & 1; mask >>= 1; }
            bestPatterns = Math.Max(bestPatterns, taught);
            if (!commissions.ready && CurrentCommission?.kind == CommissionKind.Grid) InspectBest(CurrentCommission);
            if (!settle || cpus != previous || oldMemory != storageLimit) RebalanceSlots();
        }
    }
}
