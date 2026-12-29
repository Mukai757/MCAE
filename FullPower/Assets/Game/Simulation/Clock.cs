using System;
using System.Collections.Generic;

namespace FullPower
{
    public sealed partial class Factory
    {
        [NonSerialized] private Dictionary<string, int> continuousOutput;
        private int InProduction(string id) => continuousOutput.TryGetValue(id, out var n) ? n : 0;
        private bool StartContinuous(Machine m, Recipe r)
        {
            if (r == null || !CanProcess(m, r) || !Unlocked(r.id)) return false;
            if (m.target > 0 && (long)Count(r.id) + InProduction(r.id) >= m.target) return false;
            foreach (var s in r.cost) if (Count(s.id) < s.count) return false;
            foreach (var s in r.cost) Add(s.id, -s.count);
            m.product = r.id; m.progress = 0; m.job = 0;
            continuousOutput[r.id] = InProduction(r.id) + r.count;
            WarmStart(m);
            return true;
        }
        private bool StartContinuous(Machine m)
        {
            string selected = m.recipe == "" ? m.selected : m.recipe;
            if (selected == "" || selected == "-") return false;
            if (selected != "*") return StartContinuous(m, Catalog.Recipe(selected));
            // Resume the cursor on load. An unlimited iron supply must not starve copper.
            int n = Catalog.Recipes.Count;
            for (int offset = 0; offset < n; ++offset)
            {
                int i = (m.cursor + offset) % n;
                if (StartContinuous(m, Catalog.Recipes[i]))
                {
                    m.cursor = (i + 1) % n; return true;
                }
            }
            return false;
        }
        private void Produce(Machine m, Recipe r, bool extraction)
        {
            int units = r != null ? r.count : extraction ? 2 : 1;
            if (r == null && m.deepSeam) units++;
            var order = m.job != 0 ? FindOrder(m.job) : null;
            if (order == null)
            {
                if ((long)Count(m.product) + units > int.MaxValue)
                {
                    m.status = "仓库已满"; m.active = false; m.progress = 1;
                    return;
                }
                if (m.id == "miner")
                {
                    MiningYield(m, ref units);
                    if (units <= 0) { ResetBatch(m); return; }
                }
                Add(m.product, units);
            }
            else
            {
                Change(order.held, m.product, units);
                if (m.product == order.id) order.produced += units;
                if (r != null) order.doneSeconds += r.seconds;
            }
            if (r != null) foreach (var c in r.cost) Record(c.id, c.count, true);
            Record(m.product, units); m.made += units;
            if (classic && m.id == "furnace" && m.product == "iron_ingot")
                electricIron = Clamp((long)electricIron + units);
            if (classic && !starterReward && m.id == "miner") minedFirstBatch = true;
            if (r == null && m.deepSeam) {
                var row=statistics[m.product];
                row.deep=Clamp((long)row.deep+units);
            }
            OnFactoryOutput(m.product, units, 0);
            WarmCompleted(m, m.product);
            ResetBatch(m);
        }
        private void PrepareStation(Machine m)
        {
            m.active = false;
            if (!m.online) { m.status = m.enabled ? "未供电" : "已关闭"; return; }
            if (m.product != "") return;
            if (m.id == "miner")
            {
                if (!Catalog.IsOre(m.ore)) { m.status = "缺少矿脉"; return; }
                if (m.target > 0 && Count(m.ore) >= m.target) { m.status = "库存已达标"; return; }
                string reason = null;
                MiningCheck(m, ref reason);
                if (reason != null) { m.status = reason; return; }
                m.product = m.ore; return;
            }
            if (Assign(m) || StartContinuous(m)) return;
            string selected = m.recipe == "" ? m.selected : m.recipe;
            if (m.patterns.Count > 0 && !m.connected) m.status = Issue(m);
            else if (m.target > 0 && selected != "" && (long)Count(selected) + InProduction(selected) >= m.target) m.status = "库存已达标";
            else if (m.target > 0 && selected == "*") m.status = "等待原料或补货";
            else m.status = selected != "" && selected != "-" ? "等待原料" : m.patterns.Count == 0 ? "待设置配方" : "等待工单";
        }
        private bool RunStation(Machine m, int bay, float speed, bool extraOre)
        {
            m.active = false;
            if (!m.enabled) { m.status = "已关闭"; return false; }
            if (!m.online) { m.status = "未供电"; return false; }
            if (m.product == "") return false;
            if (m.job > 0)
            {
                if (!m.connected) { m.status = Issue(m); return false; }
                if (!HasSlot(m.job)) { m.status = "等待工单位"; return false; }
            }
            if (m.rate <= 0 || dynamicEnergy && CanExpand(m) && (m.poweredStations & (1 << bay)) == 0)
            {
                m.status = "负载让电"; return false;
            }
            bool miner = m.id == "miner";
            m.status = m.rate < 1 ? "供电不足 · 降速" : miner ? "采矿中" : m.job != 0 ? "执行工单" : "连续生产";
            m.active = true;
            Recipe recipe = miner ? null : Catalog.Recipe(m.product);
            float duration = miner ? 2.5f : recipe.seconds * (1 - .05f * m.warmth);
            m.progress += .1f * m.rate * speed / duration;
            if (m.progress >= .99999f) Produce(m, recipe, extraOre);
            return true;
        }
        private void PrepareStations()
        {
            continuousOutput ??= new Dictionary<string, int>();
            continuousOutput.Clear();
            RefreshHosts();
            ReserveIndustryDispatch();
            foreach (var m in orderHosts)
            {
                if (m.id == "miner") continue;
                for (int i = 0; i < m.Stations; i++)
                {
                    string product = m.BayProduct(i);
                    if (product == "" || m.BayJob(i) != 0) continue;
                    continuousOutput[product] = InProduction(product) + (Catalog.Recipe(product)?.count ?? 0);
                }
            }
            foreach (var m in orderHosts)
            {
                m.elapsedTicks++;
                for (int i = 0; i < m.Stations; ++i)
                    using (m.Station(i)) PrepareStation(m);
            }
        }
        private void AdvanceStations()
        {
            bool extraOre = HasTech("extraction");
            float furnace = HasTech("metallurgy") ? 1.5f : 1;
            float assembler = HasTech("turbo") ? 1.5f : 1;
            foreach (var m in orderHosts)
            {
                float speed = ModuleSpeed(m) * (m.id == "miner" ? m.miningSpeed : m.id == "furnace" ? furnace : assembler);
                int running = 0;
                for (int i = 0; i < m.Stations; ++i)
                    using (m.Station(i)) if (RunStation(m, i, speed, extraOre)) ++running;
                m.runningBays = running;
                m.primaryStatus = m.status;
                m.primaryActive = m.active;
                if (running > 0) m.busyTicks++;
                if (m.Stations > 1)
                {
                    m.active = running > 0;
                    if (m.active) m.status = m.rate < 1 ? "工厂降速" : "工厂生产中";
                }
            }
        }
        public void Tick()
        {
            ticks++;
            dispatchUsed = 0;
            MiningBeforeTick();
            IndustryBeforeTick();
            if (ticks % 50 == 0)
            {
                int i = ticks / 50 % 12;
                foreach (var f in flows) { f.input[i] = 0; f.output[i] = 0; }
            }
            if (research != "")
            {
                var tech = Catalog.Tech(research);
                researchProgress += 0.1f / tech.seconds;
                if (researchProgress >= .99999f)
                {
                    learned.Add(research); research = ""; researchProgress = 0; Rewire();
                }
            }
            AdvanceRestocks();
            PrepareStations();
            if (dynamicEnergy) SolvePower(true);
            AdvanceStations();
            IndustryTick();
            UpdateOrders();
            AdvanceCommissionClock();
            if (ticks % 10 == 0) NoteProjects();
        }
    }
}
