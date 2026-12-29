using System;
using System.Collections.Generic;
using System.Linq;
using FullPower;

internal sealed partial class Campaign
{
    Factory f = new Factory { modern = true };
    VoxelTerrain world;
    List<BlockEdit> edits = new List<BlockEdit>();
    readonly int seed;
    readonly Dictionary<string, int> hand = new Dictionary<string, int>();
    readonly Dictionary<string, int> mined = new Dictionary<string, int>();
    readonly Dictionary<string, int> rewards = new Dictionary<string, int>();
    readonly Dictionary<string, int> cargo = new Dictionary<string, int>();
    readonly Dictionary<string, int> imported = new Dictionary<string, int>();
    readonly Dictionary<string, int> time = new Dictionary<string, int>();
    readonly Dictionary<string, int> research = new Dictionary<string, int>();
    readonly Dictionary<string, int> hardware = new Dictionary<string, int>();
    readonly Dictionary<string, int> payload = new Dictionary<string, int>();
    readonly Dictionary<string, int> deficits = new Dictionary<string, int>();
    readonly Dictionary<string, int> unmet = new Dictionary<string, int>();
    readonly Dictionary<string, int> ordersByItem = new Dictionary<string, int>();
    readonly Dictionary<string, int> longest = new Dictionary<string, int>();
    readonly List<string> milestones = new List<string> { "阶段,累计秒,新增秒,研究完成数,新增工单数,缺电秒" };
    readonly List<string> stageUse = new List<string>();
    readonly List<string> stageDig = new List<string>();
    readonly HashSet<string> built = new HashSet<string>();
    readonly HashSet<string> digging = new HashSet<string>();
    readonly List<string> moves = new List<string>();
    readonly bool continuous, lean, ramp, classic;
    int nextSale, sold, autoRules;
    bool trading;
    OreBody ironStandby, autoCopper;
    MineDispatch copperDispatch;
    int ironSwitch, copperSwitch;
    int lastMark, peakKW, peakStorage, maxStations, handActions, activeTicks, previousProduction, firstMiner;
    long previousShort;
    long poweredTicks, shortTicks, peakSupply;
    bool ae;
    string stage = "开局";

    Campaign(int seed, bool continuous, bool lean, bool ramp, bool classic)
    {
        this.seed = seed;
        this.continuous = continuous; this.lean = lean; this.ramp = ramp; this.classic = classic;
        f.Initialize(false, classic);
        f.InitMining(seed);
        world = new VoxelTerrain(seed, edits, f);
        string header = "阶段,累计秒," + string.Join(",", Catalog.OreKinds.Select(Catalog.Name));
        stageUse.Add(header); stageDig.Add(header);
        Check(f.ModernGeology && f.modern && !f.creative && f.classic == classic, "生存开局模式");
        if (classic) Check(f.stock.Count == 0 && f.learned.Count == 0 && f.machines.Count == 0 && f.claimed.Count == 0, "经典开局必须空包");
        else Check(f.Count("miner") == 2 && f.Count("generator") == 1 && f.Count("cable") == 32 && f.Count("furnace") == 1, "初始设备");
    }
    static void Acc(Dictionary<string, int> table, string id, int n)
    {
        table.TryGetValue(id, out int old); table[id] = old + n;
    }
    static int Get(Dictionary<string, int> table, string id) => table.TryGetValue(id, out int n) ? n : 0;
    static void Check(bool ok, string reason) { if (!ok) throw new InvalidOperationException(reason); }
    static void Ok(string error, string action = "")
    {
        if (error != null) throw new InvalidOperationException(action + "  " + error);
    }
    void Mark(string next)
    {
        Console.WriteLine($"{f.ticks / 10.0,8:0.0}s  +{(f.ticks - lastMark) / 10.0,7:0.0}s   {stage}   技术 {f.learned.Count}   工单 +{f.completed - previousProduction}   功率需求 {f.demand}/{f.supply} kW");
        milestones.Add(FormattableString.Invariant($"{stage},{f.ticks / 10.0:0.0},{(f.ticks - lastMark) / 10.0:0.0},{f.learned.Count},{f.completed - previousProduction},{(shortTicks-previousShort)/10.0:0.0}"));
        string phase = FormattableString.Invariant($"{stage},{f.ticks / 10.0:0.0},");
        stageUse.Add(phase + string.Join(",", Catalog.OreKinds.Select(id => f.Made(id) + Get(mined,id) + Get(rewards,id) - f.Count(id))));
        stageDig.Add(phase + string.Join(",", Catalog.OreKinds.Select(id => f.Made(id) - Get(cargo,id))));
        previousShort = shortTicks;
        previousProduction = f.completed; lastMark = f.ticks; stage = next;
    }
    void Tick()
    {
        f.Tick();
        if (classic) ClassicTick();
        if (ironStandby != null && ironSwitch == 0 && !ironStandby.standby)
        {
            ironSwitch = f.ticks;
            moves.Add($"铁矿备用站投入生产 {ironSwitch / 10.0:F1}s  {stage}  主矿余 {f.OreAt(-4,64,0)?.left}");
        }
        if (copperDispatch != null && copperSwitch == 0 && copperDispatch.kits == 0)
        {
            autoCopper = f.mining.cards.FirstOrDefault(b => b.ore == "copper_ore" && b.drills > 0 && b != f.OreAt(4,64,0));
            Check(autoCopper != null, "矿站套件扣除后无新增钻位");
            copperSwitch = f.ticks;
            moves.Add($"铜矿自动建站 {copperSwitch / 10.0:F1}s  {stage}  主矿余 {f.OreAt(4,64,0)?.left}");
        }
        if (trading && f.ticks >= nextSale && f.Count("motor") >= 16 && f.TradeActive)
        {
            Ok(f.SellProduct(0), "持续供货");
            nextSale = f.ticks + 400;
            sold += 4;
        }
        peakKW = Math.Max(peakKW, f.demand);
        peakSupply = Math.Max(peakSupply, f.supply);
        peakStorage = Math.Max(peakStorage, f.storageUsed);
        poweredTicks += f.consumedKW;
        if (f.demand > f.consumedKW)
        {
            shortTicks++;
            foreach (var m in f.machines)
                if (m.enabled && m.power + m.startupKW > 0 && m.rate < .99999f)
                {
                    string kind = !m.online ? "离线/" : !m.startupOK ? "峰值/" : "限电/";
                    Acc(deficits, kind + m.id, 1);
                    Acc(unmet, kind + m.id, m.startupKW + (int)Math.Round(m.power * (1 - m.rate)));
                }
        }
        if (f.orders.Count > 0) activeTicks++;
        if (f.ticks % 10 == 0)
        {
            int running = 0;
            foreach (var m in f.machines) if (Factory.CanExpand(m)) running += m.runningBays;
            maxStations = Math.Max(maxStations, running);
        }
    }
    void Until(Func<bool> done, string activity, int timeout = 3000)
    {
        int before = f.ticks;
        Checkpoint replay = null;
        while (!done() && f.ticks - before < timeout * 10)
        {
            if (f.ticks == before + 5) replay = Shadow(activity);
            Tick();
            replay?.factory.Tick();
        }
        Compare(replay, activity);
        Acc(time, activity, f.ticks - before);
        Check(done(), $"等待 {activity} 超过 {timeout} 秒");
    }
    void Claim(string id)
    {
        Ok(f.Claim(id), "任务 " + id);
        foreach (var s in Catalog.Quest(id).rewards) Acc(rewards, s.id, s.count);
    }
    void Dig(int x, int y, int z)
    {
        string id = world.Get(x, y, z);
        if (id == "air") return;
        Check(id != "water", "场地不可采水");
        Ok(world.CanExcavate(x, y, z, true), $"清理 {id} {x} {y} {z}");
        Ok(f.Gather(id), "采集 " + id);
        world.Set(x, y, z, "air");
        Acc(mined, f.DropId(id), 1);
    }
    void Terrain(string id, int count)
    {
        for (int r = 1; r <= 220 && f.Count(id) < count; r++)
            for (int x = -r; x <= r && f.Count(id) < count; x++)
                for (int z = -r; z <= r && f.Count(id) < count; z += x == -r || x == r ? 1 : 2 * r)
                {
                    int top = world.Land(x, z);
                    for (int h = top; h >= top - 2 && f.Count(id) < count; --h)
                    {
                        if (world.Get(x, h, z) != id || world.CanExcavate(x, h, z, false) != null) continue;
                        if (top > 62) Dig(x, h, z);
                    }
                }
        Check(f.Count(id) >= count, "地形原料不足 " + id + " 期望 " + count + " 当前 " + f.Count(id));
    }
    Machine Place(string id, int x, int y, int z, int rot = 0)
    {
        Have(id, 1);
        Check(f.At(x, y, z) == null && !f.ReservedCell(x, y, z), $"建造冲突 {id} 被 {f.At(x, y, z)?.id} 占用 {x} {y} {z}");
        Dig(x, y, z);
        var support = world.Get(x, y - 1, z);
        Check(id == "cable" || id == "pipe" || f.At(x, y-1, z) != null || support != "air" && support != "water",
            $"缺少支撑 {id} {x} {y} {z}");
        Ok(f.Place(id, x, y, z, rot, support), $"建造 {id} {x} {y} {z}");
        Acc(hardware, id, 1); built.Add(id);
        return f.At(x, y, z);
    }
    int Limit(string ore) => lean ? (ore == "iron_ore" || ore == "copper_ore" ? 128 : 48) : 0;
    void PlanStandby()
    {
        Check(f.ScanLevel >= 3, "精密勘探尚未开放备用套件");
        var second = f.mining.cards.Single(b => b.ore == "iron_ore" && b.starter && b.x != -4);
        Have("miner", 1); Have("generator", 1);
        var backup = Place("miner", second.x, second.y+1, second.z);
        Place("generator", second.x, second.y+1, second.z+1);
        Check(backup.online && backup.seam == second, "备用铁矿站未通电或地质锁定失败");
        Ok(f.ToggleStandby(second));
        ironStandby = second;
        Check(ironStandby.standby, "备用铁矿站未进入待命");
        f.Dispatch("iron_ore").autoSwitch = true;
        Have("miner", 1); Have("generator", 1);
        copperDispatch = f.Dispatch("copper_ore");
        Ok(f.HoldKit(copperDispatch, false));
        Acc(hardware, "miner", 1); Acc(hardware, "generator", 1);
        copperDispatch.autoSwitch = copperDispatch.autoBuild = true;
        // Iron may already have switched over while the copper kit was built.
        Check(copperDispatch.kits == 1 && (ironStandby.standby || ironSwitch > 0), "备用站设置失败");
    }
    Machine Base(string id, int x, int z) => Place(id, x, 65, z);
    Machine Shell(string id, int x, int z = 13, int rot = 0)
    {
        var host = Place(id, x, 37, z, rot);
        var plan = f.PlanStructure(host);
        Check(plan.conflicts == 0, plan.problem);
        foreach (var c in plan.missing)
        {
            Dig(c.x, c.y, c.z);
            if (c.layer == 0) Check(world.Get(c.x, c.y - 1, c.z) != "air", "结构基底悬空");
        }
        foreach (var c in plan.clearance) Dig(c.x, c.y, c.z);
        EnsureAll(plan.cost);
        string Obstruction(int i, int j, int k) => world.Get(i, j, k) == "air" ? null : "地形冲突";
        bool Support(int i, int j, int k) => world.Get(i, j, k) != "air" && world.Get(i, j, k) != "water";
        Ok(f.AssembleStructure(host, Obstruction, Support), "组装 " + id);
        Check(f.Formed(host), "未形成结构 " + id);
        foreach (var s in plan.cost) { Acc(hardware, s.id, s.count); built.Add(s.id); }
        return host;
    }
    void Activate(string id, bool extra = false)
    {
        if (!extra && f.machines.Any(m => m.ore == id && m.seam?.left > 0 && !m.seam.standby && m.enabled && m.online)) return;
        Check(digging.Add(id), "矿机建造循环 " + id);
        var retired = f.machines.FirstOrDefault(m => m.ore == id && m.seam?.left == 0 && m.enabled);
        if (retired != null)
        {
            var power = f.At(retired.x, retired.y + 1, retired.z);
            if (power?.id == "generator")
            {
                Ok(f.Remove(power.x, power.y, power.z), "回收旧矿站电源");
                Acc(hardware, power.id, -1);
            }
            Ok(f.Remove(retired.x, retired.y, retired.z), "回收旧钻机");
            Acc(hardware, "miner", -1);
        }
        var available = f.mining.cards.Where(b => b.ore == id && b.left > 0 && b.drills < b.slots)
            .OrderByDescending(b => b.Rich).ThenBy(b => b.drills).ThenBy(b => Math.Abs(b.x) + Math.Abs(b.z));
        foreach (var seam in available)
        {
            int y = seam.y + 1, z = seam.z;
            foreach (int x in new[] { seam.x, seam.x - 1, seam.x + 1 })
            {
                if (f.At(x, y, z) != null || f.At(x, y + 1, z) != null || world.Get(x, y, z) == "water") continue;
                if (world.CanExcavate(x, y, z, true) != null) continue;
                Dig(x, y, z);
                if (f.CheckMine(x, y, z, out string ore) != null || ore != id) continue;
                var miner = Place("miner", x, y, z);
                if (!miner.online) Place("generator", x, y + 1, z);
                Check(miner.seam != null && miner.ore == id && miner.online, "矿机接线错误 " + id);
                Ok(f.SetTarget(miner, Limit(id)));
                if (retired != null) moves.Add($"{id}  {f.ticks / 10.0:F1}s  {stage}  ({retired.x},{retired.y},{retired.z}) -> ({x},{y},{z})");
                digging.Remove(id);
                return;
            }
        }
        throw new InvalidOperationException($"无可用矿源 {id}  勘探等级 {f.ScanLevel}");
    }
    void NeedOre(string id, int count)
    {
        for (int attempts = 0; f.Count(id) < count && attempts < 12; ++attempts)
        {
            Activate(id);
            var hosts = f.machines.Where(m => m.id == "miner" && m.ore == id && m.enabled).ToArray();
            foreach (var m in hosts) if (m.target != 0 && m.target < count) Ok(f.SetTarget(m, count));
            var r = f.Dispatch(id);
            if (r.demand && (count > r.high || r.paused && f.MiningLevel(r) > r.low))
                throw new InvalidOperationException($"单笔待料超过按需区间 {id} 要求 {count}，现有 {f.Count(id)}，计算余量 {f.MiningLevel(r)}，区间 {r.low}/{r.high}");
            Until(() => f.Count(id) >= count || hosts.All(m => m.seam.left == 0), "矿源/" + id, Math.Max(150, count * 3));
        }
        Check(f.Count(id) >= count, "多次换站后仍缺 " + id);
    }
    void EnsureAll(IEnumerable<Stack> list)
    {
        for (int i = 0; i < 12; i++)
        {
            foreach (var need in list) Have(need.id, need.count);
            if (list.All(s => f.Count(s.id) >= s.count)) return;
        }
        throw new InvalidOperationException("重复准备失败 " + string.Join(", ", list.Select(s => s.id)));
    }
    void Manual(string id, int target)
    {
        int missing = target - f.Count(id);
        if (missing <= 0) return;
        if (Catalog.IsOre(id)) { NeedOre(id, target); return; }
        Recipe r = Catalog.Recipe(id);
        Check(r != null && r.hand, "缺手工配方 " + id);
        int batches = (missing + r.count - 1) / r.count;
        foreach (var c in r.cost) Manual(c.id, batches * c.count);
        if (f.NeedsBench)
        {
            var p = Catalog.Pattern(id, false);
            Check(p != null && !p.starter && p.count == r.count, "缺少工作台或石炉配方 " + id);
            if (id == "motor") Reject("手工绕过工作台", () => f.Hand(id, batches));
            Craft(id, p.kiln ? Kiln : Bench, batches, false);
            return;
        }
        Ok(f.Hand(id, batches), "手工 " + id);
        Acc(hand, id, r.count * batches); handActions++;
    }
    void Have(string id, int target)
    {
        if (f.Count(id) >= target) return;
        if (Catalog.IsOre(id)) { NeedOre(id, target); return; }
        if (Catalog.Recipe(id) == null) { Terrain(id, target); return; }
        if (!ae) { Manual(id, target); return; }
        if (id == "coal" && f.machines.Any(m => m.selected == "coal" && m.enabled))
        {
            Until(() => f.Count(id) >= target, "矿源/煤炭", 300); return;
        }
        Produce(id, target - f.Count(id));
    }
    void Produce(string id, int total)
    {
        for (int attempt = 0; total > 0 && attempt < 100; ++attempt)
        {
            int n = Math.Min(999, total);
            var p = f.Preview(id, n);
            while (n > 1 && p.memory > f.storageLimit) { n /= 2; p = f.Preview(id, n); }
            if (p.unregistered.Count > 0)
            {
                if (f.Count("pattern") < p.unregistered.Count)
                {
                    if (f.machines.Any(m => m.patterns.Contains("pattern")))
                        Produce("pattern", Math.Max(16, p.unregistered.Count));
                    else Manual("pattern", p.unregistered.Count);
                    continue;
                }
                var why = f.Register(p);
                if (why != null) throw new InvalidOperationException($"登记 {id} {why}  阻塞 {p.error}");
                Acc(hardware, "pattern", p.unregistered.Count);
                continue;
            }
            if (p.missing.Count != 0)
            {
                foreach (var s in p.missing) Have(s.id, f.Count(s.id) + s.count);
                continue;
            }
            if (!p.ready) throw new InvalidOperationException($"预览 {id} {p.error}  存储 {p.memory}/{f.storageLimit}");
            int number = f.nextNumber;
            Ok(f.Submit(id, n), "提交 " + id);
            Acc(ordersByItem, id, 1);
            int start = f.ticks;
            Until(() => !f.orders.Any(o => o.number == number), "加工/" + id, 600);
            longest[id] = Math.Max(Get(longest, id), f.ticks - start);
            total -= p.output;
        }
        Check(total <= 0, "无法凑齐订单材料 " + id);
    }
    void Study(string id)
    {
        var t = Catalog.Tech(id);
        if (f.HasTech(id)) return;
        EnsureAll(t.cost);
        Ok(f.StartResearch(id), "研究 " + id);
        foreach (var c in t.cost) Acc(research, c.id, c.count);
        Until(() => f.HasTech(id), "研究/" + id, t.seconds + 2);
        if (id == "prospecting" || id.EndsWith("_survey")) f.ScanArea(0, 0);
    }
    void Upgrade(Machine m, int n, int grade)
    {
        var q = f.QuoteUpgrade(m, n, grade);
        EnsureAll(q.delta.Where(s => s.count > 0));
        Ok(f.Upgrade(m, n, grade), "改装 " + m.id);
        foreach (var s in q.delta) Acc(hardware, s.id, s.count);
    }
    void Module(Machine m, string id)
    {
        int n = Factory.PartCount(id, m.Stations);
        Have(id, n); Ok(f.InstallPart(m, id)); Acc(hardware, id, n);
    }
}
