using System;
using System.Linq;
using System.Collections.Generic;
using FullPower;

internal static partial class Program
{
    static Factory Modern(params string[] techs)
    {
        var f = new Factory { modern = true };
        f.Initialize(false);
        foreach (var t in techs) if (!f.HasTech(t)) f.learned.Add(t);
        return f;
    }
    static Machine Install(Factory f, string id, int x, int z = 0, string ore = "")
    {
        if (f.Count(id) == 0) f.Add(id, 1);
        Ok(f.Place(id, x, 70, z, 0, ore));
        return f.At(x, 70, z);
    }
    static void Retrofit()
    {
        var f = Modern("automation", "industrial3", "packs", "frame2", "frame3", "frame4");
        var machine = Install(f, "assembler", 1);
        var worn = new[] { "assembler", "rack_chip", "frame_hardened", "frame_reinforced", "frame_signal", "frame_resonant",
            "augment_speed", "augment_turbo", "augment_efficiency", "augment_parallel" };
        foreach (var key in worn) f.Add(key, 25);
        f.Add("rack_chip", 15);
        f.Add("pattern", 1); Ok(f.TogglePattern(machine, "plate"));
        var q = f.QuoteUpgrade(machine, 3, 1);
        Check(!q.ready && q.newControlParts == 45 && Amount(q.delta, "assembler") == 2 && Amount(q.delta, "frame_hardened") == 3, "retrofit material preview");
        Bad(f.Upgrade(machine, 3, 1));
        Check(machine.grade == 0 && machine.Stations == 1 && f.Count("assembler") == 25, "failed quote atomic");
        f.Add("rack_chip", 100);
        var original = worn.ToDictionary(k => k, f.Count);
        Ok(f.Upgrade(machine, 3, 1)); Ok(f.InstallPart(machine, "augment_speed"));
        Check(f.Count("augment_speed") == 22 && machine.controlParts == 45, "charge every affected bay");
        Bad(f.InstallPart(machine, "augment_speed")); Bad(f.Upgrade(machine, 3, 0)); Bad(f.Upgrade(machine, 5, 2));
        f.learned.AddRange(new [] { "industrial5", "industrial7", "industrial9", "volume3", "dispatch" });
        Check(5 * (300 + 2 * f.ControlCost(3)) == 1620 && 3 * (500 + 2 * f.ControlCost(5)) == 1950, "15-bay pricing before volume5");
        Check(f.ControlCost(7) == 105 && f.ControlCost(9) == 135 && machine.controlParts == 45, "no retroactive subsidy");
        q = f.QuoteUpgrade(machine, 5, 2);
        Check(q.ready && Amount(q.delta, "rack_chip") == 30 && Amount(q.delta, "augment_speed") == 2, "use existing equipment");
        Ok(f.Upgrade(machine, 5, 2)); Ok(f.InstallPart(machine, "augment_parallel"));
        Bad(f.InstallPart(machine, "augment_parallel")); Ok(f.Upgrade(machine, 9, 4));
        Ok(f.InstallPart(machine, "augment_turbo")); Bad(f.InstallPart(machine, "augment_turbo"));
        Ok(f.InstallPart(machine, "augment_efficiency"));
        Check(f.ModuleSpeed(machine) == 3 && f.ModulePower(machine, 18, 0) == 95 && f.Count("augment_parallel") == 24, "speed, efficiency and shared interface");
        f.learned.AddRange(new[] { "volume5", "volume7", "volume9" });
        Check(f.ControlCost(5) == 20 && f.ControlCost(7) == 28 && f.ControlCost(9) == 36, "independent discounts");
        f = Load(Save(f)); machine = f.At(1, 70, 0);
        Ok(f.RemovePart(machine, 3)); Ok(f.Upgrade(machine, 3, 3));
        Check(machine.Stations == 3 && machine.controlParts == 12 && machine.patterns.Single() == "plate", "downgrade keeps patterns");
        Ok(f.Remove(1, 70, 0));
        foreach (var key in worn) Check(f.Count(key) == original[key] + (key == "assembler" ? 1 : 0), "retrofit refund " + key);
        Check(f.Count("pattern") == 1, "pattern refund once");
    }
    static void IndependentStations()
    {
        var f = Modern("automation", "industrial3", "industrial5", "industrial7", "industrial9");
        var g = Install(f, "generator", 0);
        var a = Install(f, "assembler", 1);
        Install(f, "generator", 2); Install(f, "generator", 3); Install(f, "terminal", 4);
        f.Add("assembler", 8); f.Add("rack_chip", 135); f.Add("pattern", 2);
        Ok(f.Upgrade(a, 9, 0)); Ok(f.TogglePattern(a, "wire")); Ok(f.TogglePattern(a, "plate"));
        Check(f.channels == 1 && f.cpus == 1 && a.power == 0, "idle rack no draw and one channel");
        f.Add("iron_ingot", 100); f.Add("copper_ingot", 100);
        Ok(f.SetRecipe(a, "plate")); Ok(f.SetBayRecipe(a, 4, "wire")); Ok(f.SetBayRecipe(a, 7, "-"));
        f.Tick();
        Check(a.runningBays == 8 && a.power == 8 * 18 && a.BayProduct(4) == "wire" && a.BayProduct(7) == "", "different work on independent bays");
        Check(a.BayProgress(4) > a.BayProgress(0) && f.Count("iron_ingot") == 93 && f.Count("copper_ingot") == 99, "independent ingredient ownership");
        Ok(f.SetBayRecipe(a, 7, "")); Run(f, 2);
        Check(a.runningBays == 9 && a.power == 9 * 18 && a.BayProgress(7) < a.progress, "full same-grade power");
        var copy = Load(Save(f)); Run(f, 31); Run(copy, 31);
        Check(Save(f) == Save(copy), "independent bays resume deterministically");
        int made = f.Count("plate");
        Ok(f.SetRecipe(a, "")); Ok(f.SetBayRecipe(a, 4, "")); Run(f, 1);
        Check(f.Count("plate") == made && f.Count("iron_ingot") + made == 100 && 2 * f.Count("copper_ingot") + f.Count("wire") == 200, "return only unfinished inputs");
        Ok(f.SetTarget(a, made + 3)); Ok(f.SetRecipe(a, "plate")); Run(f, 9);
        Check(f.Count("plate") == made + 3 && a.power == 54, "restock considers all active lanes");
        f.Tick(); Check(a.power == 0, "station load removed on idle");
        Ok(f.SetRecipe(a, "")); Ok(f.Submit("plate", 25)); Run(f, 3);
        Check(a.runningBays == 6 && f.dispatchUsed == 2, "terminal bandwidth applies to a multi-bay job");
        Check(f.QuoteUpgrade(a, 3, 0).removedBatches == 3, "interrupted bays in preview");
        Ok(f.Upgrade(a, 3, 0)); Ok(f.Cancel(f.orders[0].number));
        Check(f.Count("plate") + f.Count("iron_ingot") == 100 && f.Reserved("iron_ingot") == 0, "cancel after downsize");
        Ok(f.Upgrade(a, 9, 0)); Ok(f.Submit("plate", 45)); Run(f, 14);
        Ok(f.TogglePattern(a, "plate"));
        Check(Enumerable.Range(0, 9).All(i => a.BayJob(i) == 0), "retract pattern from every bay");
        Ok(f.TogglePattern(a, "plate")); Run(f, 6); Ok(f.Remove(1, 70, 0)); Ok(f.Cancel(f.orders[0].number));
        Check(f.Count("plate") + f.Count("iron_ingot") == 100 && f.Count("assembler") == 9 && f.Count("rack_chip") == 135, "dismantle all occupied bays");
    }
    static void WarmLine()
    {
        var f = Modern("automation", "packs", "preheat");
        var g = Install(f, "generator", 0);
        var a = Install(f, "assembler", 1);
        f.Add("iron_ingot", 5); Ok(f.SetRecipe(a, "plate"));
        Run(f, 50); Check(a.warmth == 5 && f.Made("plate") == 5, "preheat after five batches");
        Run(f, 1800); Check(a.warmth == 5 && a.power == 0, "no heat decay on missing stock");
        f.Add("iron_ingot", 1); f.Tick();
        Check(a.power == 22 && Math.Abs(a.progress - .1f / (.9f * .75f)) < .001f, "25% less time and 20% additional power");
        var p = a.progress; Ok(f.Toggle(g)); Run(f, 160);
        Check(a.warmth == 5 && a.progress == p && !a.active, "warmth and work preserved in blackout");
        Ok(f.Toggle(g)); f.Add("frame_hardened", 1); f.Add("augment_buffer", 1);
        Ok(f.Upgrade(a, 1, 1)); Ok(f.InstallPart(a, "augment_buffer")); f.Tick();
        Check(a.power == 18 && a.progress > p, "heat recovery cancels power overhead");
        f.Add("copper_ingot", 1); Ok(f.SetRecipe(a, "wire")); f.Tick();
        Check(a.warmth == 0 && a.product == "wire" && f.Count("iron_ingot") == 1, "different recipe resets warmup");
    }
    static void Scheduling()
    {
        var f = Modern("automation", "parallel", "dispatch", "industrial9", "channels");
        Install(f, "generator", 0); Install(f, "terminal", 1);
        var a = Install(f, "assembler", 2);
        var b = Install(f, "assembler", 2, 1);
        Install(f, "cable", 3);
        f.Add("pattern", 6);
        foreach (var m in new[] { a, b }) { Ok(f.TogglePattern(m, "plate")); Ok(f.TogglePattern(m, "wire")); }
        f.Add("iron_ingot", 900); f.Add("copper_ingot", 500);
        Ok(f.SetPatternPriority(b, 2)); Bad(f.SetPatternPriority(a, -3));
        Ok(f.Submit("plate", 1)); f.Tick(); Check(b.job == 1 && a.job == 0, "preferred host receives first batch");
        Finish(f); Ok(f.Toggle(b)); Ok(f.Submit("plate", 1)); f.Tick();
        Check(a.job == 2, "offline priority host does not block fallback"); Finish(f);
        var cpu = Install(f, "cpu", 3, 1); Install(f, "cable", 4); Install(f, "controller", 5);
        Ok(f.Submit("plate", 90)); Ok(f.Submit("wire", 2)); Run(f, 20);
        Check(f.Count("wire") == 2 && f.orders.Count == 1, "small concurrent order not starved by large order");
        Ok(f.Cancel(f.orders[0].number)); Ok(f.Toggle(cpu));
        Ok(f.Submit("plate", 2)); Ok(f.Submit("wire", 2));
        Ok(f.TogglePattern(a, "plate")); Run(f, 45);
        Check(f.Count("wire") == 4 && f.orders.Count == 1, "blocked head lends its slot");
        Ok(f.TogglePattern(a, "plate")); Finish(f);
        var p = f.Preview("plate", 300);
        Check(!p.ready && p.memory == 308 && p.error.Contains("存储"), "memory budget independent from CPU slots");
        var ram = Install(f, "job_memory", 6);
        Check(f.cpus == 1 && f.storageLimit == 1280 && f.dispatchLimit == 2, "RAM extends capacity, not CPU count");
        Ok(f.Submit("plate", 300)); Run(f, 3); Ok(f.Toggle(ram));
        Check(!f.orders[0].allocated && f.orders[0].suspended.Count == 1 && a.product == "", "storage loss preserves displaced batch");
        Ok(f.Toggle(ram)); f.Tick(); Check(a.progress > .4f, "restore same work after storage loss");
        Ok(f.Cancel(f.orders[0].number)); var accel = Install(f, "coprocessor", 6, 1);
        Install(f, "cable", 7);
        Install(f, "generator", 8); Install(f, "generator", 9);
        f.Add("assembler", 8); f.Add("rack_chip", 135); Ok(f.Upgrade(a, 9, 0));
        Ok(f.Submit("plate", 60)); f.Tick();
        Check(a.runningBays == 6 && f.dispatchUsed == 6 && f.cpus == 1, "co-processor accelerates dispatch");
        Ok(f.Toggle(accel)); Run(f, 2); Ok(f.Cancel(f.orders[0].number));
        Check(f.Count("plate") + f.Count("iron_ingot") == 900, "all scheduled iron conserved");
    }
    static void StockRules()
    {
        var f = Modern("automation", "dispatch", "storage");
        Install(f, "generator", 0); Install(f, "terminal", 1); var a = Install(f, "assembler", 2);
        f.Add("pattern", 1); f.Add("copper_ingot", 40);
        Bad(f.SetRestock("coal_ore", 1, 9)); Bad(f.SetRestock("wire", 21, 20));
        Ok(f.SetRestock("wire", 10, 20, 1)); Run(f, 20);
        Check(f.orders.Count == 0 && f.Restock("wire").status.Contains("蓄电"), "reserve power requirement");
        Install(f, "energy_cell", 3); Run(f, 40);
        Check(f.orders.Count == 0 && f.Restock("wire").status.Contains("样板"), "never silently enroll patterns");
        Ok(f.TogglePattern(a, "wire")); Ok(f.Submit("wire", 12)); Run(f, 10);
        Check(f.orders.Count == 2 && f.PendingOutput("wire") == 20 && f.orders.Single(o => o.automatic).count == 8, "planned output deducted");
        Run(f, 20); Check(f.orders.Count == 2, "no duplicate orders");
        f = Load(Save(f)); Finish(f); Run(f, 10);
        Check(f.Count("wire") == 20 && f.orders.Count == 0, "automatic completion");
        f.Add("wire", -10); Run(f, 30); Check(f.orders.Count == 0, "low threshold exclusive");
        f.Add("wire", -1); Run(f, 10); Ok(f.Cancel(f.orders.Single().number)); Run(f, 200);
        Check(f.orders.Count == 0, "cancel cooldown respected");
        f = Load(Save(f)); Run(f, 110); Check(f.orders.Count == 1 && f.orders[0].automatic, "resume replenishment after save");
        Ok(f.ToggleRestock("wire")); Finish(f); f.Add("wire", -100); Run(f, 30);
        Check(f.orders.Count == 0, "rule pause does not cancel active work");
        Ok(f.RemoveRestock("wire")); Bad(f.RemoveRestock("wire"));
    }
}
