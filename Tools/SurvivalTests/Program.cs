using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using FullPower;

// Outside the Unity editor: dotnet run --project Tools/SurvivalTests -c Release
class Program
{
    static int checks;
    static int worldSeed;
    static void Check(bool ok, string msg)
    {
        checks++;
        if (!ok) throw new Exception("Seed " + worldSeed + " — " + msg);
    }
    static void Ok(string error) => Check(error == null, error ?? "");
    static void Fail(string error) => Check(!string.IsNullOrEmpty(error), "unexpected success");

    static Factory Load(Factory f)
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            for (int i = info.Properties.Count - 1; i >= 0; i--)
                if (!(info.Properties[i].AttributeProvider is FieldInfo field) || field.IsDefined(typeof(NonSerializedAttribute)))
                    info.Properties.RemoveAt(i);
        });
        var options = new JsonSerializerOptions { IncludeFields = true, TypeInfoResolver = resolver };
        Factory fresh = JsonSerializer.Deserialize<Factory>(JsonSerializer.Serialize(f, options), options);
        fresh.AfterLoad();
        return fresh;
    }
    static void Grid(Factory f, string id, int times = 1, Machine station = null)
    {
        var p = Catalog.Pattern(id);
        Check(p != null, "missing entry: " + id);
        var board = new string[9];
        p.Fill(board, f.GridSize(station));
        Check(f.MatchGrid(board, station, p) == p, "wrong grid: " + id);
        Check(f.GridMax(p, station) >= times, "not enough stock: " + id);
        int prior = f.Count(id);
        Ok(f.CraftGrid(board, station, times, p));
        Check(f.Count(id) == prior + p.count * times, "bad output: " + id);
    }
    static void Opening(int seed)
    {
        worldSeed = seed;
        var f = new Factory();
        f.Initialize(false, true);
        f.modern = true;
        f.InitMining(seed);
        var edits = new List<BlockEdit>();
        var terrain = new VoxelTerrain(seed, edits, f);
        Check(f.stock.Count == 0 && f.PickTier == 0 && f.ShowIntro && f.IntroStep == 0, "not an empty start");
        void Pickup(string id, int count)
        {
            for (int y = 70; y >= 64 && count > 0; y--)
            for (int x = -8; x <= 8 && count > 0; x++)
            for (int z = -7; z <= 7 && count > 0; z++)
            {
                if (z == 0 || terrain.Get(x, y, z) != id) continue;
                Ok(terrain.CanExcavate(x, y, z, true));
                Ok(f.Gather(id));
                terrain.Set(x, y, z, "air");
                count--;
            }
            Check(count == 0, "not enough natural: " + id);
        }
        Machine Install(string id, int x, int z)
        {
            Check(terrain.Get(x, 65, z) == "air" && terrain.Get(x, 64, z) != "air", "placement blocked: " + id);
            Ok(f.Place(id, x, 65, z, 0, ""));
            return f.At(x, 65, z);
        }
        Fail(f.Gather("stone")); Fail(f.Gather("iron_ore")); Fail(f.Gather("bedrock"));
        Pickup("log", 3);
        Check(f.IntroStep == 1, "log step");
        Grid(f, "plank", 3);
        Check(f.IntroStep == 2, "plank step");
        Grid(f, "workbench"); var bench = Install("workbench", 0, -2);
        Check(f.IntroStep == 3, "bench step");
        Grid(f, "stick", 2);
        Check(f.IntroStep == 4, "stick step");
        Grid(f, "wood_pick", 1, bench);
        Check(f.PickTier == 1 && f.IntroStep == 5, "wood pick");
        Fail(f.Gather("iron_ore"));
        Pickup("stone", 11); Pickup("coal_ore", 1);
        Grid(f, "stone_pick", 1, bench);
        Check(f.PickTier == 2 && f.IntroStep == 6, "stone pick");
        Grid(f, "kiln", 1, bench); var kiln = Install("kiln", 1, -2);
        Check(f.IntroStep == 7, "kiln step");
        Pickup("iron_ore", 6);
        Check(f.OreAt(-4, 64, 0).capacity == 512 && f.OreAt(-4, 64, 0).left == f.OreAt(-4, 64, 0).capacity - 6, "manual mining must consume reserve");
        Fail(f.Hand("iron_ingot"));
        Grid(f, "iron_ingot", 6, kiln);
        Check(f.kilnHeat == 2 && f.Count("coal_ore") == 0 && f.IntroStep == 8, "fuel accounting");
        if (seed == 0)
        {
            f = Load(f);
            terrain = new VoxelTerrain(seed, edits, f);
            Check(f.kilnHeat == 2 && f.PickTier == 2 && f.IntroStep == 8, "load halfway");
            var board = new string[9]; Catalog.Pattern("miner").Fill(board, 3);
            Fail(f.CraftGrid(board, bench));
            bench = f.At(0, 65, -2);
        }
        Grid(f, "generator", 1, bench);
        Check(f.IntroStep == 9, "generator step");
        Grid(f, "miner", 1, bench);
        Check(f.IntroStep == 10 && !f.starterReward && f.Count("iron_ingot") == 0, "miner step");
        Install("generator", -3, 0);
        Install("miner", -4, 0);
        int gifts = 0;
        void Advance(int frames)
        {
            for (int i = 0; i < frames; i++) { f.Tick(); if (f.UpdateSurvival() != null) gifts++; }
        }
        Advance(60);
        Check(gifts == 1 && f.Count("miner") == 1 && f.Count("cable") == 32 && f.Count("furnace") == 1 &&
            f.Count("stick") == 4 &&
            !f.ShowIntro && f.IntroStep == f.IntroCount, "starter bundle");
        Install("miner", 4, 0); Install("furnace", -3, 1);
        for (int x = -2; x <= 3; x++) Install("cable", x, 0);
        Advance(600);
        Check(f.Made("iron_ore") > 0 && f.Made("copper_ore") > 0, "automatic mining");
        Grid(f, "iron_pick", 1, bench);
        Check(f.PickTier == 3 && f.Count("stick") == 2, "enough handles for diamond pick");
        Fail(f.Hand("motor"));
        Grid(f, "plate", 1, bench); Grid(f, "wire", 1, bench); Grid(f, "motor", 1, bench);
        Ok(f.StartResearch("automation")); Advance(91);
        Check(!f.NeedsBench && f.HasTech("automation"), "industrial transition");
        Ok(f.Claim("study")); Ok(f.Hand("terminal")); Ok(f.Hand("assembler"));
        Install("terminal", -2, 1); Install("assembler", -1, 1);
        var plan = f.Preview("miner", 1);
        Check(plan.unregistered.Count == 4, "expected four patterns");
        Ok(f.Register(plan));
        Ok(f.Submit("miner", 1));
        Advance(650);
        Check(f.orderedMiners == 1 && f.Count("miner") == 1 && f.orders.Count == 0 && gifts == 1,
            "starter to AE handoff failed");
        if (seed == 0)
        {
            var restored = Load(f);
            Check(restored.starterReward && restored.UpdateSurvival() == null && restored.orderedMiners == 1,
                "duplicate bundle on restore");
        }
    }

    static void Patterns()
    {
        var f = new Factory(); f.Initialize(false, true);
        f.Add("workbench", 1); f.Add("kiln", 1);
        Ok(f.Place("workbench", 0, 65, 0, 0, "")); Ok(f.Place("kiln", 1, 65, 0, 0, ""));
        var table = f.At(0,65,0); var kiln = f.At(1,65,0);
        foreach (var p in Catalog.Patterns)
        {
            var cells = new string[9];
            Machine station = p.kiln ? kiln : p.pocket ? null : table;
            Check(Catalog.Item(p.id) != null, "missing item " + p.id);
            foreach (var c in p.cost) Check(Catalog.Item(c.id) != null && c.count > 0, "invalid cost");
            p.Fill(cells, f.GridSize(station));
            Check(f.MatchGrid(cells, station, p) == p, "book mismatch " + p.id);
            if (station == table) Fail(f.CheckPattern(p, null));
        }
        var move = new string[9];
        move[5] = move[8] = "plank";
        Check(f.MatchGrid(move, table)?.id == "stick", "vertical offset");
        move[5] = null; move[7] = "plank";
        Check(f.MatchGrid(move, table) == null, "rotation of ordered pattern");
        Array.Clear(move); move[1] = "wire"; move[5] = "plate"; move[8] = "wire";
        Check(f.MatchGrid(move, table)?.id == "motor", "shapeless motor");
        move[3] = "log";
        Check(f.MatchGrid(move, table) == null, "extra ingredient");
        Array.Clear(move); move[1] = move[8] = "log";
        Check(f.MatchGrid(move, null) == null, "hidden ingredient in pocket");
        Catalog.Pattern("plank").Fill(move, 2);
        Check(f.MatchGrid(move, null)?.id == "plank", "autofill leaves hidden cells");
        f.Add("coal_ore", 1);
        var fire = new string[] { "coal_ore" };
        Fail(f.CraftGrid(fire, kiln));
        Check(f.Count("coal_ore") == 1 && f.FuelCapacity == 8 && f.kilnHeat == 0, "input used as fuel");
        f.Add("plank", 1);
        Ok(f.CraftGrid(fire, kiln));
        Check(f.Count("plank") == 0 && f.Count("coal") == 2, "alternative fuel");
        Fail(f.CanDig("diamond_ore"));
        foreach (var floor in new[] { "plank", "concrete", "tiles", "steel_floor", "glass", "brick", "grate" })
            Ok(f.CanDig(floor));
        Ok(f.Gather("leaves", 8)); Check(f.Count("stick") == 8, "sticks from leaves");
        f.Add("plank", 3); f.Add("stone", 3); f.Add("iron_ingot", 3); f.Add("diamond", 3);
        Fail(f.CheckPattern(Catalog.Pattern("stone_pick"), table));
        for (int i = 1; i <= 4; i++)
        {
            Grid(f, Catalog.PickIds[i], 1, table);
            Check(f.PickTier == i, "tier");
            Fail(f.CheckPattern(Catalog.Pattern(Catalog.PickIds[i]), table));
            if (i == 3) { Ok(f.CanDig("diamond_ore")); Fail(f.CanDig("iridium_ore")); }
        }
        Ok(f.CanDig("iridium_ore")); Fail(f.CanDig("bedrock"));
        Ok(f.Remove(0,65,0)); Fail(f.CheckPattern(Catalog.Pattern("plank"), table));
        f.Initialize(false); Check(!f.classic && !f.ShowIntro && f.Count("miner") == 2 && f.PickTier == 4, "old start");
        f.Initialize(true, true); Check(f.creative && !f.classic && f.Count("miner") == 999, "creative");
    }
    static void Main()
    {
        Patterns();
        for (int i = 0; i < 32; ++i) Opening(unchecked(i * 631271029));
        Console.WriteLine("PASS — 32 seeded starts, " + Catalog.Patterns.Count + " patterns, " + checks +
            " checks, six hand-mined iron per start; no stock injection during progression.");
    }
}
