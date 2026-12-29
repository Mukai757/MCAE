using System;
using System.Collections.Generic;

namespace FullPower
{
    [Serializable]
    public sealed class RestockRule
    {
        public string id = "";
        public int low, high, minBattery, cooldown;
        public bool enabled = true, filling;
        [NonSerialized] public string status;
    }

    public sealed partial class Factory
    {
        public List<RestockRule> restocks = new List<RestockRule>();
        private void RestoreRestocks()
        {
            restocks ??= new List<RestockRule>();
            restocks.RemoveAll(r => r == null || Catalog.Recipe(r.id) == null);
            foreach (var r in restocks) r.status = r.enabled ? "等待检查" : "已暂停";
        }
        public RestockRule Restock(string id)
        {
            foreach (var r in restocks) if (r.id == id) return r;
            return null;
        }
        public string SetRestock(string id, int low, int high, int minBattery = 0)
        {
            if (!HasTech("dispatch")) return "请先研究智能调度";
            if (Catalog.Recipe(id) == null) return "仅可设置已有合成配方的物品";
            if (!Unlocked(id)) return "请先研究" + Catalog.Name(Catalog.Item(id).tech);
            if (low < 1 || low > high || high > 999999) return "补货下限须为正数且不超过上限，最高 999999";
            if (minBattery < 0 || minBattery > 100) return "最低储能须在 0 到 100 之间";
            var rule = Restock(id);
            if (rule == null)
            {
                rule = new RestockRule { id = id };
                restocks.Add(rule);
            }
            rule.low = low; rule.high = high; rule.minBattery = minBattery;
            rule.enabled = true; rule.filling = false; rule.cooldown = 0; rule.status = "等待检查";
            return null;
        }
        public string RemoveRestock(string id)
        {
            var rule = Restock(id);
            if (rule == null) return "未设置此补货规则";
            restocks.Remove(rule);
            return null;
        }
        public string ToggleRestock(string id)
        {
            var rule = Restock(id);
            if (rule == null) return "未设置此补货规则";
            rule.enabled = !rule.enabled;
            rule.status = rule.enabled ? "等待检查" : "已暂停";
            rule.cooldown = 0; return null;
        }
        public int PendingOutput(string id)
        {
            var r = Catalog.Recipe(id);
            if (r == null) return 0;
            long n = 0;
            foreach (var o in orders) if (o.id == id) n += ((o.count + r.count - 1) / r.count) * r.count;
            foreach (var m in machines)
                for (int i = 0; i < m.Stations; ++i) if (m.BayJob(i) == 0 && m.BayProduct(i) == id) n += r.count;
            return Clamp(n);
        }
        private void AdvanceRestocks()
        {
            if (restocks.Count == 0 || ticks % 10 != 0 || !HasTech("dispatch")) return;
            int start = ticks / 10 % restocks.Count;
            for (int i = 0; i < restocks.Count; i++)
            {
                var rule = restocks[(start + i) % restocks.Count];
                if (!rule.enabled || rule.cooldown > ticks) continue;
                int have = Count(rule.id);
                if (have >= rule.high) rule.filling = false;
                else if (have < rule.low) rule.filling = true;
                if (!rule.filling) { rule.status = "库存充足"; continue; }
                int incoming = PendingOutput(rule.id);
                if ((long)have + incoming >= rule.high) { rule.status = "等待在制品"; continue; }
                if (rule.minBattery > BatteryPercent)
                {
                    rule.status = batteryCapacity == 0 ? "未接入蓄电站" : "等待储能达标";
                    continue;
                }
                bool pending = false;
                foreach (var o in orders) if (o.automatic && o.id == rule.id) { pending = true; break; }
                if (pending) { rule.status = "已派发"; continue; }
                // Keep space in the queue for manual orders. Find the largest batch
                // fitting this terminal and current materials without registering cards.
                if (orders.Count >= 56) { rule.status = "队列繁忙"; continue; }
                int max = Math.Min(999, rule.high - have - incoming);
                var p = Preview(rule.id, max);
                if (!p.ready)
                {
                    var one = Preview(rule.id, 1);
                    if (!one.ready) { rule.status = one.error; continue; }
                    int a = 1, b = max;
                    while (b - a > 1)
                    {
                        int mid = (a + b) / 2;
                        if (Preview(rule.id, mid).ready) a = mid;
                        else b = mid;
                    }
                    max = a;
                }
                int number = nextNumber;
                string error = Submit(rule.id, max);
                if (error != null) { rule.status = error; continue; }
                FindOrder(number).automatic = true;
                rule.status = "已派发";
            }
        }
    }
}
