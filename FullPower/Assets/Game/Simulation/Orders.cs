using System;
using System.Collections.Generic;

namespace FullPower
{
    public sealed class Plan
    {
        public string id, error = "";
        public bool ready;
        public int count, output;
        public float seconds;
        public List<Stack> reserve = new List<Stack>(), missing = new List<Stack>(),
            steps = new List<Stack>(), unregistered = new List<Stack>();
        public Machine problem;
        internal List<Stack> extra = new List<Stack>();
        internal HashSet<string> path = new HashSet<string>();
    }

    [Serializable]
    public sealed class SuspendedBatch
    {
        public string id;
        public float progress;
    }

    [Serializable]
    public sealed class Order
    {
        public int number, count, produced;
        public string id, status;
        public float progress, seconds, doneSeconds;
        public List<Stack> held = new List<Stack>(), steps = new List<Stack>();
        public List<SuspendedBatch> suspended = new List<SuspendedBatch>();
        [NonSerialized] public Machine problem;
    }

    public sealed partial class Factory
    {
        private static int Amount(List<Stack> list, string id)
        {
            foreach (var entry in list) if (entry.id == id) return entry.count;
            return 0;
        }
        private static void Change(List<Stack> list, string id, int change)
        {
            if (change == 0) return;
            for (int i = 0; i < list.Count; ++i)
            {
                var entry = list[i];
                if (entry.id != id) continue;
                entry.count += change;
                if (entry.count == 0) list.RemoveAt(i);
                return;
            }
            list.Add(new Stack(id, change));
        }
        private static void Block(Plan p, string reason, Machine m = null)
        {
            if (p.error == "") p.error = reason;
            if (p.problem == null && m != null) p.problem = m;
        }
        // Every branch shares the same physical reservation and surplus ledger. The requested
        // top-level item is always new; children consume batch surplus before touching storage.
        private void Expand(Plan p, string id, int units, bool root)
        {
            if (!root)
            {
                int extra = Math.Min(Amount(p.extra, id), units);
                Change(p.extra, id, -extra); units -= extra;
                int remaining = Math.Max(0, Count(id) - Amount(p.reserve, id));
                int fromStock = Math.Min(remaining, units);
                Change(p.reserve, id, fromStock); units -= fromStock;
                if (units == 0) return;
            }
            Recipe r = Catalog.Recipe(id);
            if (r == null)
            {
                if (creative && !root) Change(p.reserve, id, units);
                else Change(p.missing, id, units);
                return;
            }
            if (!p.path.Add(id))
            {
                Block(p, "配方循环，重复依赖" + r.name); return;
            }
            if (!Unlocked(id)) Block(p, "请先研究" + Catalog.Name(r.tech));
            int batches = (units + r.count - 1) / r.count;
            foreach (var c in r.cost) Expand(p, c.id, batches * c.count, false);
            int output = batches * r.count;
            Change(p.steps, id, output); Change(p.extra, id, output - units);
            p.seconds += batches * r.seconds;
            if (root) p.output = output;
            p.path.Remove(id);
        }
        private Machine Locate(string machine)
        {
            foreach (var m in machines) if (machine == m.id) return m;
            return null;
        }
        private Machine FindProvider(Recipe recipe, out Machine candidate)
        {
            candidate = null;
            Machine existing = null;
            foreach (var m in machines)
            {
                if (m.id != recipe.machine) continue;
                if (candidate == null || ProviderRank(m) > ProviderRank(candidate)) candidate = m;
                if (!m.patterns.Contains(recipe.id)) continue;
                if (m.connected) return m;
                if (existing == null || m.online && !existing.online) existing = m;
            }
            return existing;
        }
        // Prefer an already connected host. Adding a second card then consumes no extra channel.
        private static int ProviderRank(Machine m) => !m.online ? 0 : !m.connected ? 1 :
            m.patterns.Count > 0 ? 4 : m.channels < m.channelLimit ? 3 : 2;
        private static string Issue(Machine m)
        {
            if (m == null) return "设备已拆除";
            if (!m.enabled) return "设备已关闭";
            if (!m.online) return "设备未通电";
            if (!m.terminal) return "未接入终端";
            if (!m.connected) return "频道不足";
            return "等待设备";
        }
        public Plan Preview(string id, int count)
        {
            var p = new Plan { id = id, count = count };
            if (Catalog.Recipe(id) == null) { p.error = "该物品没有合成配方"; return p; }
            if (count < 1 || count > 999) { p.error = "每单可订制 1 到 999 件"; return p; }
            Expand(p, id, count, true);
            if (!HasTech("automation")) Block(p, "请先研究自动派工");
            else if (!HasTerminal)
            {
                var t = Locate("terminal");
                Block(p, t == null ? "请建造合成终端" : "合成终端未通电或已关闭", t);
            }
            foreach (var s in p.steps)
            {
                var r = Catalog.Recipe(s.id);
                var machine = FindProvider(r, out var candidate);
                if (machine == null)
                {
                    p.unregistered.Add(new Stack(s.id, 1));
                    Block(p, candidate == null ? "缺少" + Catalog.Name(r.machine) : "未登记样板 · " + r.name, candidate);
                }
                else if (!machine.connected) Block(p, r.name + " · " + Issue(machine), machine);
            }
            if (p.missing.Count > 0)
            {
                var s = p.missing[0];
                string why = "还缺 " + s.count + " × " + Catalog.Name(s.id);
                if (Reserved(s.id) > 0) why += "（部分被其他订单预留）";
                Block(p, why);
            }
            p.ready = p.error == "";
            return p;
        }
        public string Register(Plan plan)
        {
            if (plan == null) return "请先选择要订制的物品";
            if (!HasTech("automation")) return "请先研究自动派工";
            var p = Preview(plan.id, plan.count);
            if (p.unregistered.Count == 0) return p.ready ? "样板均已登记" : p.error;
            if (!creative && p.unregistered.Count > Count("pattern"))
                return "还缺 " + (p.unregistered.Count - Count("pattern")) + " 个空白样板";
            var targets = new List<Machine>();
            var added = new Dictionary<int, int>();
            foreach (var s in p.unregistered)
            {
                var r = Catalog.Recipe(s.id);
                if (!Unlocked(s.id)) return "请先研究" + Catalog.Name(r.tech);
                FindProvider(r, out var m);
                if (m == null) return "请先建造" + Catalog.Name(r.machine);
                if (!m.connected) return Catalog.Name(m.id) + " · " + Issue(m);
                if (m.patterns.Count == 0 && !targets.Contains(m))
                {
                    added.TryGetValue(m.grid, out int n);
                    if (m.channels + n >= m.channelLimit) return "频道不足，请接入频道控制器";
                    added[m.grid] = n + 1;
                }
                targets.Add(m);
            }
            for (int i = 0; i < targets.Count; ++i) targets[i].patterns.Add(p.unregistered[i].id);
            if (!creative) Add("pattern", -targets.Count);
            Rewire();
            return null;
        }
        public string Submit(string id, int count)
        {
            if (orders.Count >= 64) return "工单队列已满";
            var p = Preview(id, count);
            if (!p.ready) return p.error;
            // Stock leaves the public pool once at submission and never passes through it
            // again until completion or cancellation. Sibling orders cannot steal materials.
            if (!creative) foreach (var s in p.reserve) Add(s.id, -s.count);
            var o = new Order
            {
                number = nextNumber++, id = id, count = count, held = p.reserve, steps = p.steps,
                status = "排队中", seconds = p.seconds
            };
            orders.Add(o); UpdateOrders();
            return null;
        }
        private Order FindOrder(int number)
        {
            foreach (var o in orders) if (o.number == number) return o;
            return null;
        }
        public string Cancel(int number)
        {
            var o = FindOrder(number);
            if (o == null) return "该工单已结束";
            foreach (var m in machines) if (m.job == number) UndoBatch(m);
            if (!CanDeliver(o)) return "仓库已满，请先腾出空间";
            Close(o, true); UpdateOrders(); return null;
        }
        private bool CanDeliver(Order o)
        {
            if (creative) return (long)Count(o.id) + o.produced <= int.MaxValue;
            foreach (var s in o.held) if ((long)Count(s.id) + s.count > int.MaxValue) return false;
            return true;
        }
        private void Close(Order o, bool canceled)
        {
            // Creative order ingredients were never removed from public stock. Return only
            // finished requested outputs, avoiding duplication of free escrow stock.
            if (creative) Add(o.id, o.produced);
            else foreach (var s in o.held) Add(s.id, s.count);
            if (!canceled)
            {
                o.progress = 1; completed++;
                if (o.id == "miner") orderedMiners += o.produced;
                if (o.id == "core") orderedCores += o.produced;
                OnFactoryOutput(o.id, o.produced, o.number);
            }
            o.held.Clear(); o.steps.Clear(); o.suspended.Clear(); o.problem = null;
            o.status = canceled ? "已取消" : "已完成";
            orders.Remove(o);
            history.Insert(0, o);
            if (history.Count > 20) history.RemoveAt(history.Count - 1);
        }
        private void ResetBatch(Machine m)
        {
            m.job = 0; m.product = ""; m.progress = 0; m.active = false;
            BasicStatus(m);
        }
        private void UndoBatch(Machine m)
        {
            var r = Catalog.Recipe(m.product);
            if (r != null)
            {
                var job = m.job == 0 ? null : FindOrder(m.job);
                if (job != null)
                {
                    Change(job.steps, r.id, r.count);
                    foreach (var c in r.cost) Change(job.held, c.id, c.count);
                }
                else foreach (var c in r.cost) Add(c.id, c.count);
            }
            ResetBatch(m);
        }
        // If CPU capacity falls, a queued job must not indefinitely block a machine that
        // the head of the queue needs. Return its inputs to escrow and retain elapsed work.
        private void RebalanceSlots()
        {
            if (cpus == 0 || orders.Count <= cpus) return;
            foreach (var m in machines)
            {
                if (m.job == 0) continue;
                for (int i = cpus; i < orders.Count; i++)
                {
                    if (orders[i].number != m.job) continue;
                    orders[i].suspended.Add(new SuspendedBatch { id = m.product, progress = m.progress });
                    UndoBatch(m); break;
                }
            }
        }
        private bool Assign(Machine m)
        {
            if (!m.connected || m.patterns.Count == 0) return false;
            for (int i = 0; i < Math.Min(cpus, orders.Count); ++i)
            {
                var o = orders[i];
                for (int j = 0; j < o.steps.Count; ++j)
                {
                    var step = o.steps[j];
                    if (!m.patterns.Contains(step.id)) continue;
                    var r = Catalog.Recipe(step.id);
                    bool ready = true;
                    foreach (var c in r.cost) if (Amount(o.held, c.id) < c.count) { ready = false; break; }
                    if (!ready) continue;
                    foreach (var c in r.cost) Change(o.held, c.id, -c.count);
                    Change(o.steps, r.id, -r.count);
                    m.job = o.number; m.product = r.id; m.progress = 0;
                    for (int k = 0; k < o.suspended.Count; ++k)
                    {
                        if (o.suspended[k].id != r.id) continue;
                        m.progress = o.suspended[k].progress;
                        o.suspended.RemoveAt(k); break;
                    }
                    return true;
                }
            }
            return false;
        }
        private void UpdateOrders()
        {
            for (int i = 0; i < orders.Count; ++i)
            {
                var o = orders[i];
                if (o.produced >= o.count)
                {
                    if (!CanDeliver(o)) { o.progress = 1; o.status = "等待仓库空间"; o.problem = null; continue; }
                    Close(o, false); --i; continue;
                }
                o.problem = null;
                if (i >= cpus)
                {
                    o.status = cpus == 0 ? "等待终端供电" : "等待空闲工单位";
                    if (cpus == 0) o.problem = Locate("terminal");
                    continue;
                }
                bool running = false;
                float progress = o.doneSeconds;
                foreach (var s in o.suspended) progress += s.progress * Catalog.Recipe(s.id).seconds;
                foreach (var m in machines)
                {
                    if (m.job != o.number) continue;
                    progress += (Catalog.Recipe(m.product)?.seconds ?? 0f) * m.progress;
                    if (!m.connected) { o.problem = m; o.status = Issue(m); }
                    else running = true;
                }
                o.progress = Math.Min(0.999f, progress / Math.Max(0.01f, o.seconds));
                if (o.problem != null) continue;
                o.status = running ? "生产中" : "等待设备";
                if (running) continue;
                foreach (var s in o.steps)
                {
                    var m = FindProvider(Catalog.Recipe(s.id), out var candidate);
                    if (m == null)
                    {
                        o.problem = candidate; o.status = "缺样板 · " + Catalog.Name(s.id);
                        break;
                    }
                    if (!m.connected) { o.problem = m; o.status = Issue(m); break; }
                }
            }
        }
    }
}
