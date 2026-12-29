using System;

namespace FullPower
{
    public sealed partial class Factory
    {
        private bool StartContinuous(Machine m, Recipe r)
        {
            if (r == null || r.machine != m.id || !Unlocked(r.id)) return false;
            if (m.target > 0 && Count(r.id) >= m.target) return false;
            foreach (var s in r.cost) if (Count(s.id) < s.count) return false;
            foreach (var s in r.cost) Add(s.id, -s.count);
            m.product = r.id; m.progress = 0; m.job = 0;
            return true;
        }
        private bool StartContinuous(Machine m)
        {
            if (m.selected == "") return false;
            if (m.selected != "*") return StartContinuous(m, Catalog.Recipe(m.selected));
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
            if (r == null && m.deepSeam) {
                var row=statistics[m.product];
                row.deep=Clamp((long)row.deep+units);
            }
            OnFactoryOutput(m.product, units, 0);
            ResetBatch(m);
        }
        public void Tick()
        {
            ticks++;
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
            bool extraOre = HasTech("extraction");
            float furnace = HasTech("metallurgy") ? 1.5f : 1;
            float assembler = HasTech("turbo") ? 1.5f : 1;
            foreach (var m in machines)
            {
                if (m.id != "miner" && m.id != "furnace" && m.id != "assembler") continue;
                m.elapsedTicks++;
                if (!m.online) { m.active = false; continue; }
                bool miner = m.id == "miner";
                if (miner)
                {
                    if (!Catalog.IsOre(m.ore)) { m.status = "缺少矿脉"; m.active = false; continue; }
                    if (m.product == "" && m.target > 0 && Count(m.ore) >= m.target)
                    {
                        m.active = false; m.status = "库存已达标"; continue;
                    }
                    m.product = m.ore;
                }
                else if (m.product == "" && !Assign(m) && !StartContinuous(m))
                {
                    m.active = false;
                    if (m.patterns.Count > 0 && !m.connected) m.status = Issue(m);
                    else if (m.target > 0 && m.selected != "" && Count(m.selected) >= m.target) m.status = "库存已达标";
                    else if (m.target > 0 && m.selected == "*") m.status = "等待原料或补货";
                    else m.status = m.selected != "" ? "等待原料" : m.patterns.Count == 0 ? "待设置配方" : "等待工单";
                    continue;
                }
                if (m.job > 0)
                {
                    if (!m.connected) { m.active = false; m.status = Issue(m); continue; }
                    bool assigned = false;
                    for (int i = 0; i < Math.Min(cpus, orders.Count); ++i)
                        if (orders[i].number == m.job) { assigned = true; break; }
                    if (!assigned) { m.active = false; m.status = "等待工单位"; continue; }
                }
                m.active = true; m.busyTicks++;
                m.status = m.rate < 1 ? "供电不足 · 降速" : miner ? "采矿中" : m.job != 0 ? "执行工单" : "连续生产";
                Recipe recipe = miner ? null : Catalog.Recipe(m.product);
                float speed = miner ? 1f : m.id == "furnace" ? furnace : assembler;
                float duration = miner ? 2.5f : recipe.seconds;
                m.progress += .1f * m.rate * speed / duration;
                if (m.progress >= .99999f) Produce(m, recipe, extraOre);
            }
            UpdateOrders();
            AdvanceCommissionClock();
        }
    }
}
