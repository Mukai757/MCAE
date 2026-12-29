using System;
using System.Linq;
using System.Text.Json;
using FullPower;

internal sealed partial class Campaign
{
    Machine Bench => f.At(5, 65, 1);
    Machine Kiln => f.At(6, 65, 1);
    int bundles, restores, rejected, peakIronBays;

    // A failed action must not take ingredients, advance a lesson, modify
    // production statistics, or change any other persistent factory state.
    void Reject(string action, Func<string> operation)
    {
        var before = JsonSerializer.SerializeToUtf8Bytes(f, Json);
        string reason = operation();
        Check(!string.IsNullOrEmpty(reason), "经典限制无效 " + action);
        Check(before.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(f, Json)), "拒绝操作后状态变化 " + action);
        rejected++;
    }
    void Lesson(int n)
    {
        Check(f.IntroStep == n && f.ShowIntro == (n < f.IntroCount),
            $"经典引导应在第 {n} 步，当前 {f.IntroStep} {f.IntroTitle}");
    }
    void Craft(string id, Machine station, int batches = 1, bool starter = true, string[] grid = null)
    {
        var p = Catalog.Pattern(id, starter);
        Check(p != null, "缺少配方 " + id);
        if (grid == null)
        {
            grid = new string[9];
            p.Fill(grid, f.GridSize(station));
        }
        Check(f.MatchGrid(grid, station, p) == p, "合成格不匹配 " + id);
        Check(f.GridMax(p, station) >= batches, "材料不足 " + id);
        int before = f.Count(id), made = f.Made(id);
        Ok(f.CraftGrid(grid, station, batches, p), "合成格 " + id);
        int count = p.count * batches;
        Check(f.Count(id) == before + count && f.Made(id) == made + count, "合成产出错误 " + id);
        Acc(hand, id, count); handActions++;
    }
    void Harvest(string id, int n, int floor = 64)
    {
        // These are real starter-area cells visible in the section view.
        // Leave row z=0 and the northern factory pad intact for future devices.
        string item = f.DropId(id);
        int before = f.Count(item), made = f.Made(item);
        for (int y = 70; y >= floor && n > 0; --y)
        for (int x = -8; x <= 8 && n > 0; ++x)
        for (int z = -7; z <= 7 && n > 0; ++z)
        {
            if (z == 0 || z >= -3 && z < 0 && x >= -4 && x <= 4 || world.Get(x, y, z) != id) continue;
            var body = f.OreAt(x, y, z);
            int reserve = body?.left ?? 0;
            Dig(x, y, z);
            Check(world.Get(x, y, z) == "air" && !world.Untouched(x, y, z), "采集后方块仍在 " + id);
            if (Catalog.IsOre(id)) Check(body != null && body.left == reserve - 1, "手挖未扣除矿脉储量 " + id);
            Check(f.Count(item) == ++before && f.Made(item) == made, "采集不应增加生产统计 " + id);
            n--;
        }
        Check(n == 0, "落地区可采方块不足 " + id);
    }
    void ResumeClassic(int step)
    {
        var oldStation = Bench;
        var copy = RestoreCheckpoint(out var restoredTerrain);
        f = copy.factory; world = restoredTerrain; edits = copy.edits;
        Check(copy.seed == seed && f.modern && f.ModernGeology && f.classic && !f.creative, "读档丢失经典世界状态");
        Check(f.PickTier == 2 && f.kilnHeat == 2 && f.NeedsBench && f.learned.Count == 0, "读档丢失镐级、余火或制作门槛");
        Check(Bench != null && Kiln != null && oldStation != Bench, "工作站未随存档重建");
        foreach (var e in edits)
            Check(world.Get(e.x, e.y, e.z) == e.id && !world.Untouched(e.x, e.y, e.z), "读档后出现已采方块");
        Check(f.OreAt(-4, 64, 0).left == f.OreAt(-4, 64, 0).capacity - 6 - f.Made("iron_ore"), "初始铁矿读档后储量变化");
        Check(f.UpdateSurvival() == null, "读档后重复或提前发放启蒙奖励");
        Lesson(step);
        var board = new string[9]; Catalog.Pattern("generator").Fill(board, 3);
        Reject("已失效的旧工作台", () => f.CraftGrid(board, oldStation));
        restores++;
    }
    void CheckStarterReward()
    {
        Check(++bundles == 1 && f.starterReward && f.Made("iron_ore") == 1 && f.Made("copper_ore") == 0, "启蒙奖励触发时机错误");
        Check(f.Count("miner") == 1 && f.Count("furnace") == 1 && f.Count("cable") == 32 && f.Count("stick") == 4,
            "首批机器、线缆或工具手柄奖励不符");
        Acc(rewards, "miner", 1); Acc(rewards, "furnace", 1); Acc(rewards, "cable", 32); Acc(rewards, "stick", 4);
    }
    void ClassicTick()
    {
        if (f.UpdateSurvival() != null) CheckStarterReward();
        var furnace = f.At(0, 65, 1);
        if (furnace == null || furnace.Stations <= peakIronBays) return;
        int iron = 0;
        for (int bay = 0; bay < furnace.Stations; bay++)
            if (furnace.BayProduct(bay) == "iron_ingot") iron++;
        peakIronBays = Math.Max(peakIronBays, iron);
    }
    void ClassicOpening()
    {
        Check(f.PickTier == 0 && f.NeedsBench && !f.starterReward && f.IntroCount == 11, "经典工具或引导初始化失败");
        Lesson(0);
        Reject("空手采石", () => f.Gather("stone"));
        Reject("空手采铁", () => f.Gather("iron_ore"));
        Reject("空包研究", () => f.StartResearch("automation"));
        Reject("提前领取采矿奖励", () => f.Claim("dig"));
        Harvest("log", 3); Lesson(1);
        Craft("plank", null, 3, true, new[] { null, "log", null, null }); Lesson(2);
        Craft("workbench", null, 1, true, new[] { "plank", "plank", "plank", "plank" });
        Base("workbench", 5, 1); Lesson(3);
        Craft("stick", null, 2, true, new[] { null, "plank", null, "plank" }); Lesson(4);
        Check(f.Count("stick") == 8 && f.Count("plank") == 4, "工作台和木棍耗材错误");
        var woodPick = new[] { "plank", "plank", "plank", null, "stick", null, null, "stick", null };
        Reject("随身格隐藏工作台材料", () => f.CraftGrid(woodPick, null));
        Ok(f.Toggle(Bench));
        Reject("关闭的工作台", () => f.CraftGrid(woodPick, Bench));
        Ok(f.Toggle(Bench));
        Reject("工具一次合成两把", () => f.CraftGrid(woodPick, Bench, 2));
        Craft("wood_pick", Bench, grid: woodPick); Lesson(5);
        Check(f.PickTier == 1, "木镐未生效");
        Reject("木镐采铁", () => f.Gather("iron_ore"));
        Harvest("stone", 11);
        Craft("stone_pick", Bench); Lesson(6);
        Check(f.PickTier == 2, "石镐未生效");
        Reject("跳级制作钻石镐", () => f.CheckPattern(Catalog.Pattern("diamond_pick"), Bench));
        Reject("石镐采钻石", () => f.Gather("diamond_ore"));
        Craft("kiln", Bench); Base("kiln", 6, 1); Lesson(7);
        Harvest("iron_ore", 6, 63);
        Check(f.UpdateSurvival() == null && f.FuelCapacity == 1, "手挖六铁应无奖励且仅余一块木板作燃料");
        Reject("燃料不足一次烧六铁", () => f.CraftGrid(new[] { "iron_ore" }, Kiln, 6));
        Reject("工作台代替石炉", () => f.CraftGrid(new[] { "iron_ore", null, null, null, null, null, null, null, null }, Bench));
        Harvest("coal_ore", 1);
        Check(f.HandMax("iron_ingot") == 0, "经典开局允许直接制作");
        Reject("直接手搓铁锭", () => f.Hand("iron_ingot", 6));
        Craft("iron_ingot", Kiln, 6, false, new[] { "iron_ore" }); Lesson(8);
        Check(f.Count("coal_ore") == 0 && f.kilnHeat == 2 && f.Count("plank") == 1 && f.Count("iron_ingot") == 6,
            "烧六铁应消耗一煤并剩余两份炉火");
        ResumeClassic(8);
        ClassicDetours();
        Craft("generator", Bench); Lesson(9);
        Craft("miner", Bench); Lesson(10);
        Check(f.Count("iron_ingot") == 0 && f.Count("stick") == 0 && f.Count("cable") == 0, "首对机器成本不正确");
        var drill = Base("miner", -4, 0);
        Ok(f.SetTarget(drill, Limit("iron_ore")));
        Check(!drill.online && f.UpdateSurvival() == null, "放置未通电矿机提前发放奖励");
        Base("generator", -3, 0);
        Check(drill.online && f.UpdateSurvival() == null, "矿机未产出即发奖或未通电");
        Until(() => f.starterReward, "矿源/启蒙首矿", 30);
        Lesson(11);
        ResumeClassic(11);
        Check(bundles == 1 && f.Count("stick") == 4 && f.Count("cable") == 32, "读档后奖励数量变化");
        Ok(f.Remove(-3, 65, 0), "移动原发电机");
        Acc(hardware, "generator", -1);
        Check(f.Count("generator") == 1 && f.Count("miner") == 1 && f.Built("miner") == 1, "移动发电机损失设备");
        Console.WriteLine($"经典启蒙    空包采 3 原木、11 石、6 铁、1 煤，{f.IntroCount} 步全部完成。{f.ticks / 10.0:F1}s 首次自动产矿，奖励 {bundles} 次。");
        Mark("铁铜自动化");
    }
    // Continue separate copies of the same real six-ingot start. These probes
    // cannot feed the main campaign resources or affect its elapsed game time.
    Campaign ForkStarter()
    {
        var copy = RestoreCheckpoint(out var terrain);
        return new Campaign(seed, false, false, false, true) { f = copy.factory, world = terrain, edits = copy.edits };
    }
    void ClassicDetours()
    {
        // New players often upgrade their tool immediately. The remaining
        // two units of heat and one spare plank cover the missing three ingots.
        var a = ForkStarter();
        a.Craft("iron_pick", a.Bench);
        Check(a.f.Count("stick") == 2 && a.f.Count("iron_ingot") == 3, "提前做铁镐的成本不正确");
        a.Harvest("leaves", 2); a.Harvest("iron_ore", 3, 62);
        a.Craft("iron_ingot", a.Kiln, 3, false);
        Check(a.f.kilnHeat == 0 && a.f.Count("plank") == 0, "石炉没有先用余火再用木板");
        a.Craft("generator", a.Bench); a.Craft("miner", a.Bench);
        a.Base("generator", -3, 0); a.Base("miner", -4, 0);
        a.Until(() => a.f.starterReward, "矿源/补救首矿", 30);
        Check(a.bundles == 1 && a.f.PickTier == 3, "铁镐优先的补救路线未通关");
        Console.WriteLine("经典分支    先做铁镐后补挖 3 铁、2 树叶，余火加木板可完成两台设备并正常领取奖励。");

        // Kiln production and manual copper smelting used to allow a research
        // shortcut. Verify both gates even before the first automatically mined ore.
        Check(f.electricIron == 0 && f.Progress(Catalog.Quest("smelt")) == 0, "手工石炉计入电炉目标");
        Reject("石炉领取第一炉铁", () => f.Claim("smelt"));

        var c = ForkStarter();
        c.Harvest("copper_ore", 1); c.Craft("copper_ingot", c.Kiln, 1, false);
        c.Manual("motor", 1);
        Check(c.f.Count("motor") == 1 && !c.f.hadPower && c.f.CanResearch("automation") != null, "有驱动器即可绕过经典启蒙");
        c.Reject("未自动采矿即研究自动派工", () => c.f.StartResearch("automation"));
        c.Harvest("iron_ore", 1, 63); c.Craft("iron_ingot", c.Kiln, 1, false);
        c.Craft("generator", c.Bench); c.Craft("miner", c.Bench);
        c.Base("generator", -3, 0); c.Base("miner", -4, 0);
        c.Reject("矿机刚通电就研究", () => c.f.StartResearch("automation"));
        for (int i = 0; i < 100 && c.f.Made("iron_ore") == 0; i++) c.f.Tick();
        Check(c.f.minedFirstBatch && !c.f.starterReward, "首份产出到奖励入库前的标记缺失");
        Ok(c.f.Remove(-4, 65, 0));
        var saved = c.RestoreCheckpoint(out _).factory;
        Check(saved.UpdateSurvival() != null && saved.starterReward && saved.UpdateSurvival() == null,
            "首次采矿后拆机、读档导致奖励丢失或重复发放");
        Ok(saved.StartResearch("automation"), "首次自动采矿后没有解除研究门槛");
        Console.WriteLine("经典分支    石炉不能领取第一炉铁。手挖铜制驱动器不能提前研究。采矿后拆机再读档，仍可领取一次奖励并启动研究。");
    }
    void NextTool(int tier)
    {
        string material = tier == 3 ? "iron_ingot" : "diamond";
        string id = Catalog.PickIds[tier];
        Have(material, 3);
        int handles = f.Count("stick");
        Craft(id, Bench);
        Check(f.PickTier == tier && handles == f.Count("stick") + 2, "进阶镐或手柄消耗不正确 " + id);
        Reject("重复解锁同级镐", () => f.CheckPattern(Catalog.Pattern(id), Bench));
        if (tier == 3)
        {
            Ok(f.CanDig("diamond_ore"));
            Reject("铁镐手挖铱", () => f.Gather("iridium_ore"));
        }
        else
        {
            Ok(f.CanDig("iridium_ore"));
            Reject("钻石镐破坏基岩", () => f.Gather("bedrock"));
        }
        Console.WriteLine($"工具升级    {f.PickName}    {f.ticks / 10.0:F1}s    余 {f.Count("stick")} 木棍");
    }
    void CheckClassicFinish(Machine retrofit)
    {
        Check(f.classic && f.pickLevel == 4 && !f.NeedsBench && !f.ShowIntro && f.starterReward, "终局经典标记或工具丢失");
        Check(bundles == 1 && restores == 2 && f.UpdateSurvival() == null, "奖励发放或读档次数异常");
        Check(f.Count("stick") == 0 && f.Count("wood_pick") == 1 && f.Count("stone_pick") == 1 &&
            f.Count("iron_pick") == 1 && f.Count("diamond_pick") == 1, "手柄或镐账本异常");
        int expectedIron = f.Made("iron_ingot") - Get(hand, "iron_ingot") - retrofit.recoveryMade + f.RecoveryWaiting("iron_ore");
        Check(peakIronBays >= 2 && f.electricIron == expectedIron,
            $"并行电炉计数不符。同时炼铁工位 {peakIronBays}，预期 {expectedIron}，实际 {f.electricIron}");
        Console.WriteLine($"经典专属    {restores} 次直接读档继续，主线 {rejected} 次拒绝越级或违规操作，奖励 {bundles} 次，全部 4 级工具和全部工业设备。");
        Console.WriteLine($"电炉产铁    共 {f.electricIron} 锭，峰值同时 {peakIronBays} 个炼铁工位，已排除手工和回收产出。");
    }
}
