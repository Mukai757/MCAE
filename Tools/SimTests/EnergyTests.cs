using System;
using System.Linq;
using FullPower;

internal static partial class Program
{
    static void Wireless()
    {
        var f = Modern("automation", "wireless", "plant");
        Install(f, "generator", 0);
        var tx = Install(f, "flux_sender", 1); Install(f, "terminal", 2);
        var rx = Install(f, "flux_receiver", 101);
        var a = Install(f, "assembler", 102); f.Add("iron_ingot", 22);
        Ok(f.SetRecipe(a, "plate")); f.Tick();
        Check(a.online && a.rate == 1 && !a.terminal && !a.connected, "wireless power does not bridge AE channels");
        Check(a.grid != tx.grid && a.gridIn == 18 && tx.gridOut == 18 && f.wirelessKW == 18 && f.supply == 80 && f.consumedKW == 24, "single-account transfer");
        Ok(f.ConfigureFlux(rx, "高炉线路"));
        float p = a.progress; Run(f, 5);
        Check(!a.online && f.wirelessKW == 0 && p == a.progress, "different names are isolated");
        Bad(f.ConfigureFlux(tx, "012345678912345678")); Bad(f.ConfigureFlux(a, "abc"));
        Ok(f.ConfigureFlux(tx, " 高炉线路 ")); f.Tick();
        Check(a.progress > p && tx.fluxFlow == 18, "live channel reassignment");
        var other = Modern("wireless"); Install(other, "flux_receiver", 101); other.Tick();
        Check(!other.At(101, 70, 0).online, "same channel never crosses worlds");
        var hatch = Install(f, "energy_hatch", 201);
        var furnace = Install(f, "furnace", 202); f.Add("gold_ore", 5);
        Check(!hatch.online && hatch.fluxMode == 2 && Factory.Channel(hatch) == Factory.MainFlux, "input hatch starts in main channel");
        Ok(f.ConfigureFlux(hatch, "高炉线路")); f.Tick();
        Check(furnace.active && hatch.fluxFlow == 16 && tx.fluxFlow == 34, "named hatch receiver");
        var sender = Install(f, "flux_sender", 103);
        Ok(f.ConfigureFlux(sender, "再送")); Ok(f.ConfigureFlux(hatch, "再送"));
        f.Tick(); Check(!furnace.online && sender.fluxFlow == 0 && tx.fluxFlow == 18, "no cascading radio supply or loops");
        Ok(f.ConfigureFlux(rx, "高炉线路", false)); f.Tick(); Check(!a.online && f.wirelessKW == 0, "disabled receiver");
        Ok(f.ConfigureFlux(rx, "高炉线路"));
        var copy = Load(Save(f)); Run(f, 100); Run(copy, 100);
        Check(Save(f) == Save(copy), "wireless save deterministic");
        var manual = Modern("automation", "fluids", "plant");
        for (int i = 0; i < 3; i++)
        {
            int x = 10 * i;
            Install(manual, "generator", x);
            Install(manual, new[] { "pipe", "workbench", "kiln" }[i], x + 1);
            Check(!Install(manual, "assembler", x + 2).online, "passive equipment isolated");
        }
        var locked = Install(manual, "energy_hatch", 40);
        Bad(manual.ConfigureFlux(locked, "主网")); Ok(manual.ConfigureFlux(locked, "", false));
    }

    static void PowerPriorities()
    {
        var f = Modern("automation");
        Install(f, "generator", 0); f.Add("iron_ingot", 1000);
        for (int i = 1; i <= 6; ++i)
        {
            var a = Install(f, "assembler", i);
            Ok(f.SetRecipe(a, "plate"));
        }
        var first = f.At(1, 70, 0); var last = f.At(6, 70, 0);
        Ok(f.SetPowerPriority(first, 2)); Ok(f.SetPowerPriority(last, -1)); Bad(f.SetPowerPriority(first, 5)); f.Tick();
        Check(first.rate == 1 && Math.Abs(f.At(3, 70, 0).rate - 62f / 72) < 0.001 && last.rate == 0 && last.progress == 0, "protected load first, share shortage by class");
        Check(f.demand == 108 && f.consumedKW == 80, "never overspend the electrical budget");
        Install(f, "generator", 7); f.Tick();
        Check(last.rate == 1 && last.progress > 0 && f.consumedKW == 108, "automatic power recovery");
        Run(f, 100); Check(f.Made("plate") > 60, "restored loads run");
    }

    static void FuelAndBatteries()
    {
        var f = Modern("powergrid", "storage", "automation", "wireless");
        var g = Install(f, "coal_generator", 0); var a = Install(f, "assembler", 1);
        f.Add("iron_ingot", 100); Ok(f.SetRecipe(a, "plate")); Run(f, 4);
        Check(!a.online && a.progress == 0 && g.fuel == 0, "no coal, no work");
        f.Add("coal", 1); Run(f, 11);
        Check(f.Count("coal") == 0 && f.Used("coal") == 1 && g.fuel == Factory.CoalEnergy - 180, "proportional burn");
        Ok(f.SetRecipe(a, "")); int remaining = g.fuel;
        var cell = Install(f, "energy_cell", 2);
        Run(f, 50); Check(g.fuel == remaining && cell.stored == 0, "no idle fuel use or forced charging");
        Ok(f.FuelCharging(cell, true)); Run(f, 50);
        Check(cell.stored == 50 * 320 && g.fuel + cell.stored == remaining, "optional coal charging");
        for (int i = 0; i < 50; ++i) { Ok(f.Toggle(g)); Ok(f.Toggle(g)); }
        Check(g.fuel + cell.stored == remaining, "topology previews never create or burn resources");
        Ok(f.Toggle(g)); Ok(f.SetRecipe(a, "plate")); int saved = cell.stored;
        Run(f, 50); Check(cell.stored == saved - 900 && f.dischargedKW == 18, "discharge balance");
        var copy = Load(Save(f)); Run(copy, 30); Run(f, 30); Check(Save(f) == Save(copy), "battery and coal resume deterministically");
        Ok(f.SetRecipe(a, "")); Ok(f.Toggle(g)); Run(f, 400);
        Check(g.fuel == 0 && cell.stored == remaining - 1440, "fuel exhausted once even with partial last tick");

        var solar = Modern("storage", "automation", "wireless");
        var panel = Install(solar, "solar_panel", 0);
        var tx = Install(solar, "flux_sender", 1);
        var rx = Install(solar, "flux_receiver", 4);
        var storage = Install(solar, "energy_cell", 5);
        var line = Install(solar, "assembler", 6);
        solar.Add("iron_ingot", 500); Ok(solar.SetRecipe(line, "plate"));
        long generated = 0, used = 0;
        for (int i = 0; i < Factory.DayTicks; ++i)
        {
            solar.Tick(); generated += panel.capacity; used += solar.consumedKW;
            Check(tx.fluxFlow == rx.fluxFlow && storage.stored >= 0 && storage.stored <= Factory.CellEnergy, "radio ledger and battery range");
            if (i == 1200) Check(panel.capacity == 0 && line.active && solar.dischargedKW == 18, "overnight autonomous battery");
        }
        Check(generated == used + storage.stored, "complete daylight cycle conservation");
        Run(solar, Factory.DayTicks * 4);
        Check(storage.stored == Factory.CellEnergy, "cell clamps cleanly at full capacity");
    }

    static void Startup()
    {
        var f = Modern("plant", "automation", "storage");
        var furnace = Install(f, "high_furnace", 4);
        foreach (var item in f.PlanStructure(furnace).cost) f.Add(item.id, item.count);
        Ok(f.AssembleStructure(furnace));
        Check(f.Formed(furnace), "assembled high furnace");
        var g = Install(f, "generator", 4, -1);
        f.Add("iron_ingot", 32); f.Add("coal", 12);
        Ok(f.SelectProcess(furnace, "steel_ingot", 0)); f.Tick();
        Check(furnace.startupKW > 0 && !furnace.startupOK && furnace.progress == 0 && f.consumedKW == 0, "unsafe peak waits without draw");
        var cell = Install(f, "energy_cell", 4, -2);
        f.Tick(); Check(cell.stored == 140 && !furnace.startupOK, "insufficient reserve charges while waiting");
        f.Tick();
        Check(furnace.startupOK && furnace.progress > 0 && cell.stored == 0 && f.consumedKW == 280, "peak covered by battery plus generator once");
        var previous = furnace.progress;
        f.Tick();
        Check(furnace.startupKW == 0 && furnace.progress > previous && f.consumedKW == 120 && cell.stored == 20, "normal running power after startup");
        Ok(f.Toggle(g)); previous = furnace.progress; Run(f, 15);
        Check(furnace.progress == previous && f.Count("steel_ingot") == 0, "blackout retains industrial batch");
        Ok(f.Toggle(g)); Run(f, 46);
        Check(f.Count("steel_ingot") >= 8, "restart without reissuing work");
    }
    static void RadioPriorities()
    {
        var f = Modern("plant", "automation", "storage", "wireless");
        var furnace = Install(f, "high_furnace", 0);
        foreach (var item in f.PlanStructure(furnace).cost) f.Add(item.id, item.count);
        Ok(f.AssembleStructure(furnace));
        Install(f, "generator", 0, -1);
        Install(f, "generator", 20);
        var tx = Install(f, "flux_sender", 21);
        var load = Install(f, "assembler", 1, -1);
        f.Add("iron_ingot", 24); f.Add("coal", 4);
        Ok(f.SetRecipe(load, "plate")); Ok(f.SetPowerPriority(furnace, 2));
        Ok(f.SelectProcess(furnace, "steel_ingot", 0)); f.Tick();
        Check(furnace.startupOK && furnace.progress > 0 && tx.fluxFlow == 140 && load.rate == 0,
            "protected startup combines wireless and local power before lower loads");
        f.Tick(); Check(load.rate == 1 && load.progress > 0, "load returns after startup");

        f = Modern("automation", "wireless");
        Install(f, "generator", 0); Install(f, "flux_sender", 1);
        f.Add("iron_ingot", 1000);
        for (int i = 1; i <= 2; ++i)
        {
            Install(f, "flux_receiver", 20 * i);
            for (int j = 1; j <= 5; ++j)
                Ok(f.SetRecipe(Install(f, "assembler", 20 * i + j), "plate"));
        }
        Run(f, 220);
        int first = f.At(21, 70, 0).made, second = f.At(41, 70, 0).made;
        Check(first > 0 && first == second && f.wirelessKW == 80, "equal-tier remote circuits share scarce supply");
    }
}
