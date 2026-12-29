using System;

namespace FullPower
{
    public sealed partial class Factory
    {
        private void SetupNetwork(Island island, ref int mask, bool settle)
        {
            bool terminal = false;
            int controllers = 0;
            // An idle bay's rate is normally 1 even when protected loads already
            // exhaust its circuit. Do not claim a batch that a powered peer could run.
            bool remoteHeadroom = false;
            foreach (var receiver in island.receivers)
            {
                if (!senders.TryGetValue(Channel(receiver), out var list)) continue;
                foreach (var s in list) if (s.island != island && s.island.potential > s.island.load)
                {
                    remoteHeadroom = true; break;
                }
                if (remoteHeadroom) break;
            }
            int headroom = island.potential + island.imported;
            for (int level = 3; level >= 0; level--)
            {
                island.canDispatch[level] = remoteHeadroom || headroom > 0;
                headroom -= island.served[level];
                foreach (var starter in island.starters)
                    if (starter.priority + 1 == level && starter.startupOK) headroom -= starter.power + starter.startupKW;
            }
            foreach (var m in island.members)
            {
                int level = m.priority + 1;
                m.online = island.energized;
                m.dispatchEligible = m.online && island.canDispatch[level];
                m.gridIn = island.imported; m.gridOut = island.exported;
                m.demand = island.load;
                m.supply = Math.Max(0, island.potential - island.exported + island.imported);
                m.rate = !m.online || !m.startupOK ? 0 : m.startupKW > 0 || m.power == 0 ? 1 :
                    (float)island.served[level] / island.request[level];
                if (m.id == "terminal" && m.rate >= .9999f) terminal = true;
                if (m.id == "controller" && m.rate >= .9999f) controllers++;
            }
            int cap = terminal ? 4 + 8 * controllers : 0;
            int slots = terminal ? 1 : 0, taken = 0, memory = 0, launch = 0;
            foreach (var m in island.members)
            {
                m.terminal = terminal;
                m.connected = terminal && (!Client(m) || taken < cap);
                if (m.connected && Client(m)) taken++;
                if (!m.connected) continue;
                if (m.rate >= .9999f)
                {
                    if (m.id == "cpu") slots++;
                    if (m.id == "job_memory") memory += 1024;
                    if (m.id == "coprocessor") launch += 4;
                }
                if (m.patterns.Count > 0 && m.Installed("augment_parallel") != 0) launch += 2;
                if (m.id == "assembler")
                {
                    hadNetwork = true;
                    if (m.patterns.Contains("plate")) mask |= 1;
                    if (m.patterns.Contains("wire")) mask |= 2;
                    if (m.patterns.Contains("motor")) mask |= 4;
                    if (m.patterns.Contains("miner")) mask |= 8;
                }
            }
            launch += slots * BaseDispatch;
            memory += slots * BaseStorage;
            foreach (var m in island.members)
            {
                m.cpus = slots; m.channels = taken; m.channelLimit = cap;
                m.gridStorage = memory; m.gridDispatch = launch;
                // An idle bay may be reporting a recipe-specific shortage established
                // in the preparation phase. Leave its more precise reason intact.
                if (!settle || !CanUpgrade(m) || !m.online) EnergyStatus(m);
            }
            cpus += slots; channels += taken; channelLimit += cap;
            dispatchLimit += launch; storageLimit += memory;
            hadPower |= island.energized; hadController |= terminal && controllers > 0; hadCpu |= slots > 1;
            component = island.members;
            InspectComponent();
        }
        private void EnergyStatus(Machine m)
        {
            BasicStatus(m);
            if (!m.enabled) return;
            switch (m.id)
            {
                case "solar_panel":
                    m.active = m.capacity > 0; m.status = m.active ? "光伏发电" : "夜间待机"; return;
                case "coal_generator":
                    m.active = m.fuelFlow > 0; m.status = m.active ? "燃煤供电" : m.capacity > 0 ? "按需待机" : "缺少煤炭"; return;
                case "energy_cell":
                    m.active = m.cellFlow != 0;
                    m.status = m.cellFlow > 0 ? "放电中" : m.cellFlow < 0 ? "充电中" : m.stored == CellEnergy ? "电量充足" : "储能待机"; return;
                case "flux_sender": case "flux_receiver": case "energy_hatch":
                    m.active = m.fluxFlow > 0;
                    m.status = !HasTech("wireless") ? "无线未解锁" : m.fluxMode == 0 ? "无线已关闭" :
                        m.active ? m.fluxMode == 1 ? "无线送电" : "无线受电" : m.online ? "通量待机" : "等待同频供电"; return;
            }
            if (!m.online) return;
            if (m.startupKW != 0 && !m.startupOK) { m.active = false; m.status = "等待启动功率"; return; }
            if (m.rate <= 0) { m.active = false; m.status = "负载让电"; return; }
            if (m.id == "generator") { m.status = "基础供电"; return; }
            if (m.id == "job_memory" || m.id == "cpu" || m.id == "coprocessor" || m.id == "controller" || m.id == "terminal")
            {
                if (m.rate < .9999f) { m.active = false; m.status = "供电不足"; return; }
                if (m.connected) { m.active = true; m.status = "在线"; }
            }
        }
    }
}
