using System;
using System.Collections.Generic;

namespace FullPower
{
    // The first station continues to use Machine.product/job/progress for older saves.
    // Only extra stations allocate another state. No scene references or nested lists.
    [Serializable]
    public sealed class WorkBay
    {
        public string product = "", last = "", recipe = "";
        public int job, cursor, warmth;
        public float progress;
        [NonSerialized] public string status;
        [NonSerialized] public bool active;
    }

    public sealed partial class Machine
    {
        public int grade, controlParts, warmth, patternPriority;
        public string last = "", recipe = "", preferredPattern = "";
        public List<WorkBay> bays;
        public List<string> augments;
        [NonSerialized] public int runningBays, loadedBays;
        [NonSerialized] public bool primaryActive;
        [NonSerialized] public string primaryStatus;
        public int Stations => 1 + (bays?.Count ?? 0);
        public string BayProduct(int index) => index == 0 ? product : bays[index - 1].product;
        public int BayJob(int index) => index == 0 ? job : bays[index - 1].job;
        public float BayProgress(int index) => index == 0 ? progress : bays[index - 1].progress;
        public int BayWarmth(int index) => index == 0 ? warmth : bays[index - 1].warmth;
        public string BayRecipe(int index) => index == 0 ? recipe : bays[index - 1].recipe;
        public string BayStatus(int index) => index == 0 ? primaryStatus ?? status : bays[index - 1].status;
        public bool BayActive(int index) => index == 0 ? primaryActive : bays[index - 1].active;
        public int Installed(string id)
        {
            int n = 0;
            if (augments != null) foreach (string part in augments) if (part == id) n++;
            return n;
        }
        internal void NormalizeBays()
        {
            last ??= ""; recipe ??= "";
            preferredPattern ??= "";
            grade = Math.Max(0, Math.Min(4, grade));
            miningSpeed = 1;
            if (bays != null) foreach (var b in bays)
            {
                b.recipe ??= ""; b.product ??= ""; b.last ??= "";
            }
        }

        // During a single synchronous station operation, expose that station as the
        // primary one. The first station lives in the same list slot until Dispose.
        internal readonly struct StationScope : IDisposable
        {
            private readonly Machine host;
            private readonly int slot;
            internal StationScope(Machine m, int i) { host = m; slot = i; if (i > 0) m.Exchange(i); }
            public void Dispose() { if (slot > 0) host.Exchange(slot); }
        }
        internal StationScope Station(int i) => new StationScope(this, i);
        private void Exchange(int i)
        {
            var b = bays[i - 1];
            (product, b.product) = (b.product, product);
            (last, b.last) = (b.last, last);
            (recipe, b.recipe) = (b.recipe, recipe);
            (job, b.job) = (b.job, job);
            (progress, b.progress) = (b.progress, progress);
            (cursor, b.cursor) = (b.cursor, cursor);
            (warmth, b.warmth) = (b.warmth, warmth);
            (status, b.status) = (b.status, status);
            (active, b.active) = (b.active, active);
        }
    }

    public sealed class UpgradeQuote
    {
        // Positive = required, negative = returned. Includes reused parts as a net change.
        public readonly List<Stack> delta = new List<Stack>();
        public readonly List<Stack> returnedInputs = new List<Stack>();
        public string error;
        public int removedBatches, newControlParts;
        public bool ready => error == null;
    }

    public sealed partial class Factory
    {
        public static readonly string[] Grades = { "基础", "硬化", "强化", "信素", "谐振" };
        public static readonly string[] Kits = { "", "frame_hardened", "frame_reinforced", "frame_signal", "frame_resonant" };
        public static readonly string[] Parts = { "augment_speed", "augment_efficiency", "augment_turbo", "augment_buffer", "augment_parallel", Separator, Recovery };
        public static readonly int[] Sizes = { 1, 3, 5, 7, 9 };
        public static bool CanExpand(Machine m) => m != null && (m.id == "assembler" || m.id == "furnace");
        public static bool CanUpgrade(Machine m) => CanExpand(m) || m?.id == "miner";
        public static int PartCount(string part, int size) => part == "augment_parallel" ? 1 : size;
        public static bool AllowedPart(Machine m, string part) => CanUpgrade(m) &&
            Array.IndexOf(Parts, part) >= 0 && (m.id == "miner" ? part != "augment_buffer" && part != "augment_parallel" : !MinePart(part));
        public int ControlCost(int size) => size < 2 ? 0 : size * (HasTech("volume" + size) ? 4 : 15);
        private bool CheckQuote(UpgradeQuote q)
        {
            if (q.error != null) return false;
            if (!creative) foreach (var c in q.delta)
            {
                if (c.count > Count(c.id)) { q.error = "还缺 " + (c.count - Count(c.id)) + " × " + Catalog.Name(c.id); return false; }
                if ((long)Count(c.id) - c.count > int.MaxValue) { q.error = Catalog.Name(c.id) + "库存已满"; return false; }
            }
            q.error = OverflowOnReturn(q.returnedInputs, creative ? null : q.delta);
            if (q.error != null) return false;
            return true;
        }
        private void PayQuote(UpgradeQuote q)
        {
            if (!creative) foreach (var c in q.delta) Add(c.id, -c.count);
        }
        public UpgradeQuote QuoteUpgrade(Machine m, int size, int grade)
        {
            var q = new UpgradeQuote();
            if (!Valid(m)) q.error = "设备已拆除";
            else if (!CanUpgrade(m)) q.error = "该机型不支持升级";
            else if (Array.IndexOf(Sizes, size) < 0 || size != 1 && !CanExpand(m)) q.error = "该机型不支持此工位数";
            else if (grade < 0 || grade > 4) q.error = "机身等级超出范围";
            if (q.error != null) return q;
            if (size > 1 && size != m.Stations && !HasTech("industrial" + size)) q.error = "请先研究" + Catalog.Name("industrial" + size);
            else if (grade > 0 && !Unlocked(Kits[grade])) q.error = "请先研究" + Grades[grade] + "机身";
            else if ((m.augments?.Count ?? 0) > grade) q.error = "请先拆下多余扩展";
            else if (m.Installed(Recovery)>0&&grade<2) q.error = "降级前请先拆下深层回收器";
            int current = m.Stations;
            q.newControlParts = size == current ? m.controlParts : ControlCost(size);
            Change(q.delta, m.id, size - current);
            Change(q.delta, "rack_chip", q.newControlParts - m.controlParts);
            for (int i = 1; i <= 4; ++i)
                Change(q.delta, Kits[i], (grade >= i ? size : 0) - (m.grade >= i ? current : 0));
            if (m.augments != null) foreach (string part in m.augments)
                Change(q.delta, part, PartCount(part, size) - PartCount(part, current));
            for (int i = size; i < current; i++) if (m.BayProduct(i) != "")
            {
                q.removedBatches++;
                AddBayReturns(m, i, q.returnedInputs);
            }
            CheckQuote(q);
            return q;
        }
        public string Upgrade(Machine m, int size, int grade)
        {
            var q = QuoteUpgrade(m, size, grade);
            if (!q.ready) return q.error;
            PayQuote(q);
            while (m.Stations > size)
            {
                int i = m.Stations - 1;
                using (m.Station(i)) UndoBatch(m);
                m.bays.RemoveAt(i - 1);
            }
            if (size > 1)
            {
                m.bays ??= new List<WorkBay>();
                while (m.Stations < size) m.bays.Add(new WorkBay { cursor = m.cursor });
            }
            m.grade = grade;
            m.controlParts = q.newControlParts;
            Rewire();
            return null;
        }
        private static void AddBayReturns(Machine m, int bay, List<Stack> returns)
        {
            if (m.BayJob(bay) != 0) return;
            var r = Catalog.Recipe(m.BayProduct(bay));
            if (r != null) foreach (var c in r.cost) Change(returns, c.id, c.count);
        }
        private string OverflowOnReturn(List<Stack> returns, List<Stack> delta = null)
        {
            foreach (var s in returns)
            {
                long future = (long)Count(s.id) + s.count;
                if (delta != null) future -= Amount(delta, s.id);
                if (future > int.MaxValue) return Catalog.Name(s.id) + "库存已满，请先腾出空间";
            }
            return null;
        }
        private List<Stack> PhysicalParts(Machine m)
        {
            var list = new List<Stack>();
            if (creative) return list;
            Change(list, m.id, m.Stations);
            Change(list, "pattern", m.patterns.Count);
            Change(list, "rack_chip", m.controlParts);
            for (int i = 1; i <= m.grade; i++) Change(list, Kits[i], m.Stations);
            if (m.augments != null)
                foreach (string id in m.augments) Change(list, id, PartCount(id, m.Stations));
            return list;
        }
        public string InstallPart(Machine m, string part)
        {
            if (!Valid(m)) return "设备已拆除";
            if (!AllowedPart(m, part)) return "扩展与机型不匹配";
            if(MinePart(part)&&(!ModernGeology||m.seam==null))return "此扩展仅支持新版世界中的原生矿脉";
            if (!Unlocked(part)) return "请先研究" + Catalog.Name(Catalog.Item(part).tech);
            if(part==Recovery&&m.grade<2)return "请先升级至强化机身";
            if ((part == "augment_parallel" || part == "augment_turbo" || part == "augment_buffer" || MinePart(part)) && m.Installed(part) != 0) return "本扩展每台机身限装一组";
            m.augments ??= new List<string>();
            if (m.augments.Count >= m.grade) return "没有空槽，请先升级机身或拆下扩展";
            int n = PartCount(part, m.Stations);
            if (!creative && Count(part) < n) return "还缺 " + (n - Count(part)) + " × " + Catalog.Name(part);
            if (!creative) Add(part, -n);
            m.augments.Add(part);
            Rewire(); return null;
        }
        public string RemovePart(Machine m, int slot)
        {
            if (!Valid(m)) return "设备已拆除";
            if (slot < 0 || slot >= (m.augments?.Count ?? 0)) return "该槽位为空";
            string part = m.augments[slot];
            int n = PartCount(part, m.Stations);
            if (!creative && (long)Count(part) + n > int.MaxValue) return "仓库已满";
            if (!creative) Add(part, n);
            m.augments.RemoveAt(slot);
            Rewire(); return null;
        }

        // Empty inherits the device setting; '-' reserves an order-only station.
        public string SetBayRecipe(Machine m, int index, string id)
        {
            if (!Valid(m)) return "设备已拆除";
            if (!CanExpand(m) || index < 0 || index >= m.Stations) return "没有该工位";
            id ??= "";
            if (id != "" && id != "*" && id != "-")
            {
                if (!CanProcess(m, Catalog.Recipe(id))) return "该工位不支持此配方";
                if (!Unlocked(id)) return "请先研究" + Catalog.Name(Catalog.Item(id).tech);
            }
            using (m.Station(index))
            {
                if (m.recipe != id && m.job == 0)
                {
                    var returns = new List<Stack>();
                    AddBayReturns(m, 0, returns);
                    string problem = OverflowOnReturn(returns);
                    if (problem != null) return problem;
                    UndoBatch(m);
                    ResetWarmthIfChanged(m, id == "" ? m.selected : id);
                }
                m.recipe = id;
            }
            return null;
        }
        public string SetPatternPriority(Machine m, int value)
        {
            if (!Valid(m)) return "设备已拆除";
            if (value < -2 || value > 2) return "派工优先级须在 -2 至 +2 之间";
            m.patternPriority = value;
            orderHostsDirty = true;
            return null;
        }
        public string PreferPattern(Machine m, string id)
        {
            if (!Valid(m)) return "设备已拆除";
            if (!string.IsNullOrEmpty(id) && !m.patterns.Contains(id)) return "请先登记该样板";
            m.preferredPattern = id ?? "";
            return null;
        }
        public float ModuleSpeed(Machine m) =>
            (1f + .5f * m.Installed("augment_speed")) * (m.Installed("augment_turbo") == 0 ? 1 : 2);
        public int ModulePower(Machine m, int baseline, int warmth)
        {
            if (baseline == 0) return 0;
            double kw = baseline * (1 + .75 * m.Installed("augment_speed")) * (m.Installed("augment_turbo") == 0 ? 1 : 4);
            if(m.id=="miner"&&ModernGeology)
            {
                if(Separating(m))kw*=1.5;
                float recovery=RecoveryFactor(m);
                if(recovery>1)kw*=recovery>=2?2.5:2;
            }
            for (int i = m.Installed("augment_efficiency"); i > 0; --i) kw *= .75;
            return (int)Math.Ceiling(kw * (m.Installed("augment_buffer") > 0 ? 1 : 1 + .04 * warmth));
        }
        private void WarmCompleted(Machine m, string product)
        {
            if (!CanExpand(m) || !HasTech("preheat")) return;
            m.warmth = Math.Min(5, (product == m.last ? m.warmth : 0) + 1);
            m.last = product;
        }
        private void WarmStart(Machine m)
        {
            if (m.product != m.last) m.warmth = 0;
        }
        private static void ResetWarmthIfChanged(Machine m, string id)
        {
            if (id != "" && id != "*" && id != "-" && id != m.last)
            {
                m.warmth = 0;
                m.last = "";
            }
        }
    }
}
