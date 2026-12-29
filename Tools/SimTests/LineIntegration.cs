using System;
using System.Linq;
using FullPower;

internal static partial class Program
{
    static void EqualThroughput()
    {
        // Same grade, same power, same output. Only hosts, controllers and control
        // components change. The factory layout is a continuous row.
        foreach (int size in new[] { 1, 3, 5 })
        {
            var f = Modern("automation", "parallel", "channels", "industrial3", "volume3", "industrial5");
            int count = 15 / size;
            int x = 0;
            for (int i = 0; i < 4; ++i) Install(f, "generator", x++);
            Install(f, "terminal", x++);
            while (f.channelLimit < count) Install(f, "controller", x++);
            f.Add("assembler", 15); f.Add("pattern", count); f.Add("rack_chip", 300);
            for (int i = 0; i < count; ++i)
            {
                var a = Install(f, "assembler", x++);
                if (size > 1) Ok(f.Upgrade(a, size, 0));
                Ok(f.TogglePattern(a, "plate"));
                Ok(f.SetRecipe(a, "plate"));
            }
            int price = 1500 + 2 * (300 - f.Count("rack_chip"));
            Check(price == (size == 1 ? 1500 : size == 3 ? 1620 : 1950), "actual 15-bay pricing");
            Check(f.channels == count && f.Count("assembler") == 0, "physical cores and one channel per machine");
            f.Add("iron_ingot", 150); Run(f, 90);
            int activePower = f.machines.Where(m => m.id == "assembler").Sum(m => m.power);
            Check(activePower == 270 && f.Count("plate") == 150 && f.Count("iron_ingot") == 0, "same-grade energy and throughput");
            f.Tick();
            Check(f.machines.Where(m => m.id == "assembler").All(m => m.power == 0), "all empty stations power down");
            Console.WriteLine($"15 bays in {count} hosts, {f.channels} channels: {price} normalized cost, 150 plates / 9 s, {activePower} kW.");
        }
    }
    static void RecursiveIndustry()
    {
        var f = Modern("plant", "automation", "parallel", "storage", "industrial3", "channels", "dispatch");
        for (int z = -4; z <= -1; ++z) Install(f, "generator", 0, z);
        Install(f, "terminal", 1, -1);
        Install(f, "press", 2, -1);
        var hf = Install(f, "high_furnace", 0);
        var smelter = Install(f, "furnace", 3, -1);
        f.Add("furnace", 2); f.Add("rack_chip", 45);
        Ok(f.Upgrade(smelter, 3, 0)); Ok(f.SetRecipe(smelter, ""));
        f.Add("iron_ore", 8); f.Add("coal_ore", 1); f.Add("aluminum_ore", 8);
        f.Add("pattern", 5);
        var p = f.Preview("chassis", 8);
        Bad(f.Register(p)); Check(f.Count("pattern") == 5, "atomic failure before structure assembly");
        foreach (var item in f.PlanStructure(hf).cost) f.Add(item.id, item.count);
        Ok(f.AssembleStructure(hf));
        p = f.Preview("chassis", 8);
        Check(p.unregistered.Count == 5 && Amount(p.steps, "steel_ingot") == 8 && p.missing.Count == 0, "exact intermediate batches for industrial recipes");
        Ok(f.Register(p)); Check(f.channels == 3 && f.Count("pattern") == 0, "register across three host types");
        Bad(f.TogglePattern(hf, "heat_alloy"));
        Ok(f.Submit("chassis", 8));
        int timeout = 350;
        while (hf.progress < .2f && timeout-- > 0) f.Tick();
        Check(timeout > 0 && hf.product == "steel_ingot" && hf.job != 0, "industrial dispatch receives staged intermediates");
        float previous = hf.progress;
        Ok(f.Toggle(f.At(0, 70, -1)));
        Run(f, 100);
        Check(hf.progress == previous && !hf.active, "industrial order paused on blackout");
        f = Load(Save(f)); Ok(f.Toggle(f.At(0, 70, -1)));
        Finish(f);
        Check(f.Count("chassis") == 8 && f.Count("iron_ingot") == 0 && f.Count("coal") == 0 && f.Count("steel_ingot") == 0, "industrial chain complete once");
        Check(f.Used("aluminum_ingot") == 8 && f.Used("steel_ingot") == 8 && f.Used("iron_ingot") == 8, "industrial consumption accounting");
    }
    static void ProviderChoice()
    {
        var f = Modern("automation", "plant", "channels", "dispatch", "parallel", "industrial9");
        for (int i = 0; i < 5; ++i) Install(f, "generator", i);
        Install(f, "terminal", 5); Install(f, "controller", 6); Install(f, "cpu", 7);
        var first = Install(f, "press", 8); var preferred = Install(f, "press", 9);
        var line = Install(f, "assembler", 10);
        f.Add("rack_chip", 135); f.Add("assembler", 8); f.Add("pattern", 5);
        Ok(f.Upgrade(line, 9, 0)); Ok(f.TogglePattern(first, "foil")); Ok(f.TogglePattern(preferred, "foil"));
        Ok(f.TogglePattern(line, "plate")); Ok(f.SetPatternPriority(preferred, 2));
        f.Add("iron_ingot", 200); f.Add("copper_ingot", 2);
        Ok(f.Submit("plate", 200)); Ok(f.Submit("foil", 4));
        f.Tick();
        Check(first.job == 0 && preferred.job == 2 && line.runningBays == 3 && f.dispatchUsed == 4, "process controller takes reserved launch, preferred machine first");
        Run(f, 16); Check(f.Count("foil") == 4, "industrial step not starved during mass production");
        Ok(f.Cancel(f.orders.Single().number));
        Ok(f.TogglePattern(line, "wire")); Ok(f.TogglePattern(line, "motor"));
        Ok(f.PreferPattern(line, "wire")); Bad(f.PreferPattern(line, "foil"));
        f.Add("plate", -f.Count("plate")); f.Add("copper_ingot", 1);
        Ok(f.Submit("motor", 1)); f.Tick();
        Check(line.BayProduct(0) == "wire", "preferred recipe applied to first station");
        Finish(f); Ok(f.TogglePattern(line, "wire"));
        Check(line.preferredPattern == "", "unregistered priority card cleared");
    }
    static void DispatchBlackout()
    {
        var f = Modern("automation", "industrial3", "industrial5", "industrial7", "industrial9", "parallel", "dispatch", "channels");
        for (int x = 0; x < 3; ++x) Install(f, "generator", x);
        var terminal = Install(f, "terminal", 3);
        var a = Install(f, "assembler", 2, 1);
        f.Add("pattern", 1); Ok(f.TogglePattern(a, "plate"));
        f.Add("rack_chip", 135); f.Add("assembler", 8); Ok(f.Upgrade(a, 9, 0));
        Install(f, "controller", 4); Install(f, "coprocessor", 5); Install(f, "coprocessor", 6);
        f.Add("iron_ingot", 100); Ok(f.Submit("plate", 45)); Run(f, 4);
        float p = a.BayProgress(8);
        Check(p > 0 && f.Reserved("iron_ingot") == 36 && a.runningBays == 9, "all stations running");
        Ok(f.Toggle(terminal)); Run(f, 70);
        Check(a.BayProgress(8) == p && a.power == 0 && !a.active, "disconnected work not charged");
        f = Load(Save(f)); terminal = f.At(3, 70, 0); a = f.At(2, 70, 1);
        Ok(f.Toggle(terminal)); Run(f, 5);
        Check(f.Made("plate") == 9 && f.Reserved("iron_ingot") == 36, "resume all lanes after save");
        Ok(f.Cancel(f.orders[0].number));
        Check(f.Count("iron_ingot") == 91 && f.Count("plate") == 9, "cancel returns completed parts and only unused input");
    }
}
