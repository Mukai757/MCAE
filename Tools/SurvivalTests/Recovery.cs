using System;
using System.Collections.Generic;
using FullPower;

partial class Program
{
    // An alternate classic route. Only natural blocks are gathered here.
    // Deliberate mistakes include using up planks, overproducing generators,
    // spending the first iron on a pick and digging away the whole drill pad.
    static void RecoverMistakes()
    {
        worldSeed = 731;
        var f = new Factory();
        f.Initialize(false, true);
        f.modern = true;
        f.InitMining(worldSeed);
        var edits = new List<BlockEdit>();
        var land = new VoxelTerrain(worldSeed, edits, f);
        string Take(int x, int y, int z)
        {
            string id = land.Get(x, y, z);
            Ok(land.CanExcavate(x, y, z, true));
            Ok(f.Gather(id));
            land.Set(x, y, z, "air");
            return id;
        }
        void Fill(int x, int y, int z, string id)
        {
            Check(f.Count(id) > 0 && land.Get(x, y, z) == "air", "floor placement");
            f.Add(id, -1);
            land.Set(x, y, z, id);
        }
        void Chop(int x, int z)
        {
            for (int y = 70; y >= 65; --y)
                if (land.Get(x, y, z) != "air") Take(x, y, z);
        }
        Machine Place(string id, int x, int z)
        {
            Check(land.Get(x, 65, z) == "air" && land.Get(x, 64, z) != "air", "device placement");
            Ok(f.Place(id, x, 65, z, 0, land.Get(x, 64, z)));
            return f.At(x, 65, z);
        }
        // The player took the opposite tree and converted all boards into benches.
        Chop(7, 6);
        Check(f.Count("stick") == 2 && f.Count("log") >= 3 && f.Count("leaves") == 0, "other tree");
        int benches = f.Count("log");
        Grid(f, "plank", benches);
        Grid(f, "workbench", benches);
        Check(f.Count("plank") == 0, "exhausted planks");
        var table = Place("workbench", 0, 0);
        Chop(-7, 6);
        Grid(f, "plank", 3);
        Grid(f, "stick", 2);
        Grid(f, "wood_pick", 1, table);
        Ok(f.Remove(0, 65, 0));
        for (int x = -6; x <= -2; ++x)
            for (int z = -6; z <= -3; ++z)
                if (land.Get(x, 64, z) == "stone") Take(x, 64, z);
        Check(f.Count("stone") >= 12, "surface stone");
        var grid = new string[9];
        Catalog.Pattern("stone_pick").Fill(grid, 3);
        int before = f.Count("stone");
        Fail(f.CraftGrid(grid, table));
        Fail(f.CraftGrid(grid, null));
        var moved = Place("workbench", 0, 0);
        Fail(f.CraftGrid(grid, table));
        Fail(f.CraftGrid(grid, moved, 2));
        Check(before == f.Count("stone") && f.Count("workbench") == benches - 1, "stale station consumed materials");
        Grid(f, "stone_pick", 1, moved);
        Grid(f, "kiln", 1, moved);
        var kiln = Place("kiln", 1, 0);
        Take(-1, 64, 5);
        Take(4, 64, 0);
        for (int x = -6; x <= -2; x++)
            for (int z = -2; z <= 2; ++z)
                if (land.Get(x, 64, z) == "iron_ore") Take(x, 64, z);
        Check(f.Count("iron_ore") >= 12 && f.UpdateSurvival() == null, "pre-miner ore gathering");
        Grid(f, "iron_ingot", 6, kiln);
        Grid(f, "iron_pick", 1, moved);
        Grid(f, "plate", 1, moved);
        Grid(f, "copper_ingot", 1, kiln);
        Grid(f, "wire", 1, moved);
        Grid(f, "motor", 1, moved);
        Fail(f.StartResearch("automation"));
        Fail(f.Claim("smelt"));
        Check(f.Count("motor") == 1 && f.Progress(Catalog.Quest("smelt")) == 0, "stone kiln advanced electric furnace objective");
        Ok(f.Remove(1, 65, 0));
        f = Load(f);
        land = new VoxelTerrain(worldSeed, edits, f);
        Check(f.kilnHeat == 1 && f.PickTier == 3, "lost heat or tools after reload");
        moved = f.At(0, 65, 0);
        kiln = Place("kiln", 1, 0);
        Take(-1, 63, 5);
        Grid(f, "iron_ingot", 6, kiln);
        Grid(f, "generator", 2, moved);
        Catalog.Pattern("miner").Fill(grid, 3);
        Fail(f.CraftGrid(grid, moved));
        Check(f.Count("iron_ingot") == 2 && f.Count("stick") == 2, "wrong recipe cost not atomic");
        Take(-3, 63, 0);
        Grid(f, "iron_ingot", 1, kiln);
        Grid(f, "miner", 1, moved);
        if (f.Count("iron_ore") == 0) Take(-4, 63, 0);
        int left = f.OreAt(-4, 64, 0).left;
        int ore = f.Count("iron_ore");
        for (int i = 0; i < 16; ++i)
        {
            Fill(-4, 64, 0, "iron_ore");
            Fail(f.CheckMine(-4, 65, 0, out _));
            Take(-4, 64, 0);
        }
        Check(f.Count("iron_ore") == ore && f.OreAt(-4, 64, 0).left == left, "ore placement duplicated stock or reserve");
        Fill(-4, 64, 0, "stone");
        Fill(-3, 64, 0, "stone");
        for (int i = 0; i < 16; ++i)
        {
            Place("generator", -3, 0);
            Place("miner", -4, 0);
            Ok(f.Remove(-4, 65, 0));
            Ok(f.Remove(-3, 65, 0));
            Check(f.Count("miner") == 1 && f.Count("generator") == 2 && f.UpdateSurvival() == null, "recycling inflated stock");
        }
        Place("generator", -3, 0);
        Place("miner", -4, 0);
        for (int i = 0; i < 60; ++i) { f.Tick(); f.UpdateSurvival(); }
        Check(f.starterReward && f.Count("cable") == 32 && f.Made("iron_ore") > 0, "repaired drill pad");
        Ok(f.StartResearch("automation"));
        for (int i = 0; i < 90; ++i) f.Tick();
        Check(!f.NeedsBench && f.UpdateSurvival() == null, "cannot transition after recovery");
    }

    // These fixtures deliberately inject near-limit counters, independently
    // of all progression tests. A rejected operation must leave its input intact.
    static void StockLimits()
    {
        var f = new Factory();
        f.Initialize(false, true);
        f.Add("stick", int.MaxValue);
        Fail(f.Gather("leaves"));
        Ok(f.Gather("log", 2));
        f.Add("plank", int.MaxValue - 7);
        var board = new string[9];
        var p = Catalog.Pattern("plank");
        p.Fill(board, 2);
        Check(f.GridMax(p, null) == 1, "grid max exceeds capacity");
        Fail(f.CraftGrid(board, null, 2));
        Check(f.Count("log") == 2 && f.Made("plank") == 0, "stock cap consumed input");
        Grid(f, "plank");
        f.Add("workbench", 1);
        Ok(f.Place("workbench", 0, 65, 0, 0, ""));
        f.Add("workbench", int.MaxValue);
        Fail(f.Remove(0, 65, 0));
        Check(f.Built("workbench") == 1 && f.Count("workbench") == int.MaxValue, "full stock destroyed device");
        f.Add("workbench", -1);
        Ok(f.Remove(0, 65, 0));
        f.Add("generator", 1);
        f.Add("miner", 1);
        Ok(f.Place("generator", 0, 65, 0, 0, ""));
        Ok(f.Place("miner", 1, 65, 0, 0, "iron_ore"));
        for (int i = 0; i < 40; ++i) f.Tick();
        Check(f.UpdateSurvival() != null && !f.starterReward && f.Count("furnace") == 0, "partial reward on overflow");
        Ok(f.Remove(1, 65, 0));
        f = Load(f);
        f.Add("stick", -4);
        Check(f.UpdateSurvival() != null && f.starterReward && f.Count("miner") == 2 &&
            f.Count("stick") == int.MaxValue && f.Count("cable") == 32 && f.Count("furnace") == 1, "lost deferred reward");
        Check(f.UpdateSurvival() == null, "reward paid twice");
        f.Add("cable", int.MaxValue);
        Fail(f.Claim("power"));
        Check(!f.Claimed("power"), "full quest marked as claimed");
        f.Add("cable", -12);
        Ok(f.Claim("power"));
        Check(f.Count("cable") == int.MaxValue, "quest reward lost");
    }

    static void Recovery()
    {
        RecoverMistakes();
        StockLimits();
        var f = new Factory();
        f.Initialize(false);
        Ok(f.Place("generator", 0, 65, 0, 0, ""));
        Ok(f.Place("miner", 1, 65, 0, 0, "iron_ore"));
        f = Load(f);
        for (int i = 0; i < 60; ++i) f.Tick();
        Check(!f.classic && !f.NeedsBench && f.PickTier == 4 && f.Made("iron_ore") > 0, "old industrial mode");
        Ok(f.Hand("iron_ingot"));
        Check(f.UpdateSurvival() == null && f.Count("miner") == 1, "classic reward duplicated on industrial save");
    }
}
