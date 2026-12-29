using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using FullPower;

internal sealed partial class Campaign
{
    int Starting(string id) => classic ? 0 : id == "furnace" || id == "generator" ? 1 : id == "miner" ? 2 : id == "cable" ? 32 : 0;
    IEnumerable<string> Ledger()
    {
        yield return "ID,物品,初始,手挖,任务,手工,机器产出,航天,贸易购入,总流出,研究投入,安装净投入,发射投入,结余,开采储量扣减";
        foreach (var item in Catalog.Items)
        {
            string id = item.id;
            int extraction = f.mining.cards.Where(m => m.ore == id).Sum(m => m.capacity - m.left);
            int hands = Get(hand, id), digs = Get(mined, id), gifts = Get(rewards, id), start = Starting(id);
            int arrival = Get(cargo, id), purchased = Get(imported, id);
            int machine = f.Made(id) - hands - arrival;
            int outflow = start + digs + gifts + purchased + f.Made(id) - f.Count(id);
            if (Catalog.IsOre(id)) Check(extraction == machine + digs, $"储量账本不平 {id} 扣减 {extraction} 采出 {machine + digs}");
            Check(machine >= 0 && outflow >= Get(research, id) + Get(hardware, id) + Get(payload, id),
                $"来源不足以解释已知用途 {id} 机器产出 {machine} 总流出 {outflow}");
            yield return $"{id},{item.name},{start},{digs},{gifts},{hands},{machine},{arrival},{purchased},{outflow},{Get(research, id)},{Get(hardware, id)},{Get(payload, id)},{f.Count(id)},{extraction}";
        }
    }
    IEnumerable<string> OreSummary()
    {
        yield return "原矿,物品,开采总量,本土手挖,太空回货,总消耗,结余,单矿最大开采,单矿最大使用%,普通矿最大储量,富矿最大储量,已部署数";
        foreach (string id in Catalog.OreKinds)
        {
            var cards = f.mining.cards.Where(c => c.ore == id).ToArray();
            int bodyMax = cards.Select(c => c.capacity - c.left).DefaultIfEmpty().Max();
            int regular = cards.Where(c => !c.Rich).Select(c => c.capacity).DefaultIfEmpty().Max();
            int rich = cards.Where(c => c.Rich).Select(c => c.capacity).DefaultIfEmpty().Max();
            double percent = cards.Select(c => 100.0 * (c.capacity - c.left) / c.capacity).DefaultIfEmpty().Max();
            int consumption = f.Made(id) + Get(mined,id) + Get(rewards,id) - f.Count(id);
            yield return FormattableString.Invariant($"{id},{Catalog.Name(id)},{f.Made(id) - Get(cargo,id)},{Get(mined,id)},{Get(cargo,id)},{consumption},{f.Count(id)},{bodyMax},{percent:F2},{regular},{rich},{cards.Sum(c => c.drills)}");
        }
    }
    void Report(string folder)
    {
        Console.WriteLine($"总游戏时间 {f.ticks / 600.0:F2} 分钟，派工 {f.completed} 次，手工 {handActions} 次，采掘 {edits.Count} 格，{f.Built("miner")} 台矿机。");
        Console.WriteLine($"首笔矿机订单交付 {firstMiner / 10.0:F1} 秒。工单占用 {activeTicks / 10.0:F1} 秒，峰值存储 {peakStorage}，同时开工最多 {maxStations} 工位，电力缺口 {shortTicks / 10.0:F1} 秒，总消耗 {poweredTicks / 10000.0:F1} MJ，最大负荷 {peakKW} kW，峰值可用容量 {peakSupply} kW。");
        Console.WriteLine("供电缺口累计设备秒    " + string.Join("  ", deficits.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value / 10.0:F1}s ({Get(unmet, k.Key) / 10000.0:F1} MJ)")));
        Console.WriteLine("最长独立工单    " + string.Join("  ", longest.OrderByDescending(k => k.Value).Take(6).Select(k => $"{k.Key} {k.Value / 10.0:F1}s")));
        Console.WriteLine($"换站 {moves.Count} 次，已耗尽 {f.mining.cards.Count(c => c.left == 0)} 矿体，常驻补货 {autoRules} 条，自动工单 {f.completed - ordersByItem.Values.Sum()} 次，额外交易 {sold} 个驱动器。");
        foreach (var move in moves) Console.WriteLine("  " + move);
        if (!continuous)
        {
            Check(replayed.Count == 7, "缺少必要的读档检查");
            Console.WriteLine($"完整读档对照通过 {replayed.Count} 个节点。");
        }
        foreach (var g in time.GroupBy(p => p.Key.Split('/')[0]))
            Console.WriteLine($"{g.Key}合计 {g.Sum(v => v.Value) / 10.0:F1} 秒   " + string.Join("    ", g.OrderByDescending(v => v.Value).Take(5).Select(v => v.Key.Split('/')[1] + " " + v.Value / 10.0)));
        var ledger = Ledger().ToArray();
        int physical = f.mining.cards.Sum(body => body.capacity - body.left);
        int manual = Catalog.OreKinds.Sum(id => Get(mined, id));
        int shipped = Catalog.OreKinds.Sum(id => Get(cargo, id));
        int left = Catalog.OreKinds.Sum(id => f.Count(id));
        int other = Catalog.OreKinds.Sum(id => Get(rewards, id) + Get(imported, id));
        Console.WriteLine($"原矿总账    储量扣减 {physical}，其中手挖 {manual}，太空 {shipped}，其他 {other}，消耗 {physical + shipped + other - left}，余 {left}");
        Console.WriteLine("矿机供货，按原矿份数计");
        foreach (var ore in f.mining.cards.Where(s => s.drills > 0).OrderBy(s => s.ore))
            Console.WriteLine($"  {ore.ore,-16}  ({ore.x,3}, {ore.y,2}, {ore.z,3})    {ore.capacity - ore.left,5} / {ore.capacity,5}");
        Console.WriteLine("发射总投入    " + string.Join("  ", payload.Select(k => k.Key + "×" + k.Value)));
        Console.WriteLine("未建过    " + string.Join(" ", Catalog.Items.Where(t => t.machine && !built.Contains(t.id)).Select(t => t.id)));
        Check(f.mining.cards.All(b => b.left >= 0 && b.left <= b.capacity), "负储量");
        if (folder == null) return;
        Directory.CreateDirectory(folder);
        string prefix = Path.Combine(folder, "seed-" + seed + (classic ? "-classic" : "") + (ramp ? "-ramp" : continuous ? "-trade" : "") + (lean ? "-lean" : ""));
        File.WriteAllLines(prefix + "-items.csv", ledger, new UTF8Encoding(true));
        File.WriteAllLines(prefix + "-ores.csv", OreSummary(), new UTF8Encoding(true));
        File.WriteAllLines(prefix + "-stages.csv", milestones, new UTF8Encoding(true));
        File.WriteAllLines(prefix + "-stage-usage.csv", stageUse, new UTF8Encoding(true));
        File.WriteAllLines(prefix + "-stage-mining.csv", stageDig, new UTF8Encoding(true));
        var durations = new List<string> { "分类,操作,游戏秒,工单数,最长一单秒" };
        foreach (var t in time.OrderByDescending(x => x.Value))
        {
            string id = t.Key.StartsWith("加工/") ? t.Key.Substring(3) : "";
            durations.Add(t.Key.Replace('/', ',') + FormattableString.Invariant($",{t.Value / 10.0:0.0},{Get(ordersByItem, id)},{Get(longest, id) / 10.0:0.0}"));
        }
        File.WriteAllLines(prefix + "-time.csv", durations, new UTF8Encoding(true));
    }
    void Diagnostic()
    {
        Console.Error.WriteLine($"停滞 {f.ticks / 10.0:F1}s  {stage}，供电 {f.demand} / {f.supply}，频道 {f.channels}/{f.channelLimit}，工单槽 {f.cpus}");
        foreach (var o in f.orders) Console.Error.WriteLine($"工单 {o.id} {o.status}，{o.progress:P1}  位置 #{o.problem?.uid}  " + string.Join(" ", o.steps.Select(s => s.id + "×" + s.count)));
        foreach (var m in f.machines.Where(m => m.id == "assembler" || m.id == "furnace" || Factory.ProcessHost(m.id) ||
            m.id == "fusion_plant" || m.id == "reactor" || m.id == "miner" && !m.online || m.id == "pump" || m.id == "electrolyzer" || m.id == "steam_boiler"))
            Console.Error.WriteLine($"#{m.uid} {m.id} {m.status}，进度 {m.progress:P1}，功率 {m.power}+{m.startupKW} / {m.supply}，{m.rate:P1}，{m.product}  #{m.job}");
        Console.Error.WriteLine("库存    " + string.Join(" ", f.stock.Where(s => s.count > 0).Select(s => s.id + "×" + s.count)));
    }
    static int Main(string[] args)
    {
        var watch = Stopwatch.StartNew();
        string dir = null; bool continuous = false, lean = false, ramp = false, classic = false;
        var seeds = new List<int>();
        for (int i = 0; i < args.Length; i++)
            if (args[i] == "--out") dir = args[++i];
            else if (args[i] == "--trade") continuous = true;
            else if (args[i] == "--ramp") continuous = ramp = true;
            else if (args[i] == "--lean") lean = true;
            else if (args[i] == "--classic") classic = true;
            else seeds.Add(int.Parse(args[i], CultureInfo.InvariantCulture));
        if (seeds.Count == 0) seeds.Add(411);
        foreach (var seed in seeds)
        {
            var campaign = new Campaign(seed, continuous, lean, ramp, classic);
            try { campaign.Start(); campaign.Report(dir); }
            catch (Exception e) { campaign.Diagnostic(); Console.Error.WriteLine(e); return 1; }
        }
        Console.WriteLine($"PASS  {seeds.Count} worlds in {watch.Elapsed.TotalSeconds:F2}s");
        return 0;
    }
}
