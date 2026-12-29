using System;
using System.Linq;
using FullPower;

internal static partial class Program
{
    static void LegacySave()
    {
        // Deliberately omit every new serialized field as well as optional lists.
        const string data = "{\"creative\":false,\"ticks\":120,\"machines\":[" +
            "{\"id\":\"generator\",\"uid\":1,\"x\":0,\"y\":70,\"enabled\":true}," +
            "{\"id\":\"furnace\",\"uid\":2,\"x\":1,\"y\":70,\"enabled\":true,\"product\":\"iron_ingot\",\"selected\":\"*\",\"progress\":0.5}]}";
        var f = Load(data);
        var m = f.At(1, 70, 0);
        Check(!f.modern && !f.DynamicEnergy && m.online && m.grade == 0 && m.Stations == 1, "old save starts on old rules");
        Run(f, 8); Check(f.Count("iron_ingot") == 1 && m.product == "", "older half-smelted batch preserved");
        f.learned.Add("powergrid"); Install(f, "coal_generator", 2);
        Check(f.DynamicEnergy && !f.modern, "new hardware migrates only the electric simulation");
        Ok(f.Remove(2, 70, 0)); f = Load(Save(f));
        Check(f.DynamicEnergy && !f.modern && f.Count("iron_ingot") == 1, "power choice survives removal and reload");
    }
    static void RefundSafety()
    {
        var f = Modern("automation", "industrial3");
        Install(f, "generator", 0);
        var a = Install(f, "assembler", 1);
        Install(f, "terminal", 2);
        f.Add("assembler", 2); f.Add("rack_chip", 45); f.Add("pattern", 1); f.Add("iron_ingot", 12);
        Ok(f.Upgrade(a, 3, 0)); Ok(f.TogglePattern(a, "plate")); Ok(f.SetRecipe(a, "plate"));
        Run(f, 3);
        f.Add("iron_ingot", int.MaxValue); var snapshot = Save(f);
        Bad(f.SetBayRecipe(a, 2, "-")); Bad(f.SetRecipe(a, "")); Bad(f.Upgrade(a, 1, 0)); Bad(f.Remove(1, 70, 0));
        Check(snapshot == Save(f), "insufficient space leaves in-flight work and upgrade parts intact");
        f.Add("iron_ingot", -3); Ok(f.SetRecipe(a, ""));
        Check(f.Count("iron_ingot") == int.MaxValue, "refund exactly to warehouse capacity");
        Ok(f.Submit("plate", 4)); Run(f, 2);
        f.Add("iron_ingot", 1); snapshot = Save(f); Bad(f.Cancel(f.orders[0].number));
        Check(snapshot == Save(f), "full warehouse cancellation is atomic");
        f.Add("iron_ingot", -1); Ok(f.Cancel(f.orders[0].number));
        Check(f.Count("iron_ingot") == int.MaxValue, "cancel when space is restored");
    }
    static void BusyGridFallback()
    {
        var f = Modern("automation");
        Install(f, "generator", 0); Install(f, "terminal", 1);
        var noPower = Install(f, "assembler", 2);
        Install(f, "generator", 20); Install(f, "terminal", 21);
        var backup = Install(f, "assembler", 22);
        f.Add("iron_ingot", 5); f.Add("copper_ingot", 90); f.Add("pattern", 2);
        Ok(f.TogglePattern(noPower, "plate")); Ok(f.SetPatternPriority(noPower, 2));
        Ok(f.TogglePattern(backup, "plate"));
        for (int i = 0; i < 5; i++)
        {
            var draw = Install(f, "assembler", 3 + i);
            Ok(f.SetRecipe(draw, "wire")); Ok(f.SetPowerPriority(draw, 1));
        }
        f.Tick();
        Check(noPower.online && noPower.connected && !noPower.dispatchEligible && backup.dispatchEligible, "power-aware dispatch prediction");
        Ok(f.Submit("plate", 1)); f.Tick();
        Check(noPower.job == 0 && backup.job == 1, "do not trap work on high-priority host with no energy");
        Finish(f, 12); Check(f.Count("plate") == 1, "fallback delivers");
    }
    static void EnergyStress()
    {
        var f = Modern("automation", "powergrid", "storage", "wireless");
        f.Add("coal", 3); f.Add("iron_ingot", 100000);
        using (f.Batch())
            for (int group = 0; group < 4; ++group)
            {
                int x = group * 30;
                Install(f, group == 0 ? "generator" : group == 1 ? "solar_panel" : "coal_generator", x);
                Install(f, "coal_generator", x + 1);
                var bat = Install(f, "energy_cell", x + 2); Ok(f.FuelCharging(bat, group % 2 == 0));
                var rx = Install(f, "flux_receiver", x + 3);
                var tx = Install(f, "flux_sender", x + 4);
                var rx2 = Install(f, "flux_receiver", x + 5);
                var tx2 = Install(f, "flux_sender", x + 6);
                Ok(f.ConfigureFlux(rx, "A")); Ok(f.ConfigureFlux(tx, "A"));
                Ok(f.ConfigureFlux(rx2, "B")); Ok(f.ConfigureFlux(tx2, "B"));
                for (int i = 0; i < 10; i++)
                {
                    var a = Install(f, "assembler", x + 7 + i);
                    Ok(f.SetRecipe(a, "plate")); Ok(f.SetPowerPriority(a, i % 4 - 1));
                }
            }
        var rng = new Random(123);
        for (int tick = 0; tick < 1800; ++tick)
        {
            if (tick % 27 == 0)
            {
                int x = rng.Next(4) * 30 + 7 + rng.Next(10);
                var host = f.At(x, 70, 0);
                if (tick % 54 == 0) Ok(f.Toggle(host)); else Ok(f.SetPowerPriority(host, rng.Next(-1, 3)));
            }
            if (tick % 300 == 0) f = Load(Save(f));
            int old = f.Count("coal"), fuel = f.machines.Sum(m => m.fuel);
            int stored = f.machines.Sum(m => m.stored);
            f.Tick();
            int generated = f.machines.Where(m => m.id == "generator" || m.id == "solar_panel").Sum(m => m.capacity);
            int fromFuel = (old - f.Count("coal")) * Factory.CoalEnergy + fuel - f.machines.Sum(m => m.fuel);
            int fromCells = stored - f.machines.Sum(m => m.stored);
            Check(fromFuel == f.machines.Sum(m => m.fuelFlow) && f.machines.All(m => m.fuel >= 0), "fuel conservation " + tick);
            Check(fromCells == f.dischargedKW - f.chargingKW && f.machines.All(m => m.stored >= 0 && m.stored <= Factory.CellEnergy), "cell conservation " + tick);
            Check(generated + fromFuel + fromCells >= f.consumedKW, "no free power " + tick);
            Check(f.wirelessKW == f.machines.Where(m => m.fluxMode == 1).Sum(m => m.fluxFlow) &&
                f.wirelessKW == f.machines.Where(m => m.fluxMode == 2).Sum(m => m.fluxFlow), "radio routing balance " + tick);
            Check(Math.Abs(f.machines.Sum(m => m.rate * m.power) - f.consumedKW) < .01, "metered demand " + tick);
        }
        Check(f.Count("coal") == 0 && f.Used("coal") == 3, "shared fuel charged once across all generators");
    }
}
