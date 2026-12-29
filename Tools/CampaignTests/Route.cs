using System;
using System.Linq;
using FullPower;

internal sealed partial class Campaign
{
    void Travel(Machine launchpad, int type)
    {
        var needs = Factory.Payload(type, f.space.segments);
        EnsureAll(needs);
        Ok(f.Launch(launchpad, type), "发射 " + Factory.Voyages[type]);
        foreach (var s in needs) Acc(payload, s.id, s.count);
        Until(() => launchpad.unit.mission == 0, "航程/" + Factory.Voyages[type], Factory.TravelSeconds(type) * 4);
        foreach (var s in Factory.Cargo(type)) Acc(cargo, s.id, s.count);
    }
    void WireRoom()
    {
        // A below-ground workshop accessible via the section view. The utility
        // shaft carries AE and power. A separate pipe row runs under the cables.
        Base("cable", 0, 3);
        Have("cable", 112);
        using (f.Batch())
        {
            for (int y = 64; y >= 37; --y) Place("cable", 0, y, 3);
            for (int z = 4; z <= 11; ++z) Place("cable", 0, 37, z);
            for (int x = -18; x <= 14; ++x)
            {
                Place("cable", x, 38, 12);
                if (x <= -4) Place("cable", x, 37, 12);
                else if (x == 0 || x == 1 || x == 2 || x == 13 || x == 14) Place("cable", x, 38, 13);
            }
            Place("cable", 0, 38, 11);
        }
        Check(f.At(-18, 37, 12).terminal, "地下母线未接到主网");
    }
    void Start()
    {
        Console.WriteLine($"{(classic ? "经典空包生存" : "现代工业生存")}    地形种子 {seed}    {(ramp ? "分阶段补货贸易" : continuous ? "持续贸易与补货" : "串行")}    {(lean ? "低库存" : "标准库存")}");
        if (classic) ClassicOpening();
        Base("generator", 0, 0); Claim("power");
        for (int x = 1; x <= 3; ++x) { Base("cable", x, 0); Base("cable", -x, 0); }
        if (!classic) Ok(f.SetTarget(Base("miner", -4, 0), Limit("iron_ore")));
        Ok(f.SetTarget(Base("miner", 4, 0), Limit("copper_ore")));
        var furnace = Base("furnace", 0, 1);
        Until(() => f.Made("iron_ore") != 0 && f.Made("copper_ore") != 0, "矿源/开局");
        Claim("dig");
        if (classic)
        {
            Until(() => f.electricIron == 2, "加工/开局", 60);
            Check(f.Progress(Catalog.Quest("smelt")) == 2, "电炉炼铁中途进度不符");
            Reject("仅电炉两锭提前领奖", () => f.Claim("smelt"));
        }
        Until(() => f.Made("iron_ingot") >= (classic ? 9 : 3), "加工/开局");
        Claim("smelt"); Ok(f.SetRecipe(furnace, ""));
        Manual("motor", 1); Claim("drive");
        Study("automation"); Claim("study");
        Check(!f.NeedsBench && f.HasTech("automation"), "自动派工后仍受工作台限制");
        Base("terminal", 0, -1); var assembler = Base("assembler", 1, -1); Claim("network");
        ae = true;
        Produce("miner", 1); Claim("teach"); Claim("expand");
        firstMiner = f.ticks;
        Base("generator", -1, -1);
        if (classic) NextTool(3);
        Mark("近地采掘与 CPU");
        Produce("pattern", 16);

        Study("prospecting");
        Activate("coal_ore");
        var fuel = Base("furnace", 0, 2);
        Ok(f.SetRecipe(fuel, "coal")); Ok(f.SetTarget(fuel, 96));
        foreach (string ore in new[] { "quartz", "redstone", "tin", "nickel", "gold", "silver" }) Activate(ore + "_ore");
        Produce("circuit", 8); Claim("silicon");
        Study("parallel"); Base("cpu", -2, -1); Claim("multitask");
        Study("channels"); Base("controller", -3, -1); Claim("bandwidth");
        Study("dispatch"); Base("job_memory", 2, -1); Base("coprocessor", 3, -1);
        Study("powergrid"); Base("coal_generator", -1, -2);
        if (continuous)
        {
            Study("trade"); Base("exchange", -1, -3);
            SetTradeTargets(ramp);
            autoRules = f.restocks.Count;
            nextSale = f.ticks + 400;
            trading = true;
        }
        Study("metallurgy"); Produce("alloy", 14); Claim("steel");
        Study("extraction"); Study("storage");
        Produce("battery", 4); Claim("cells");
        Base("energy_cell", 0, -2); Base("solar_panel", 1, -2);
        Study("deep_survey"); Study("precision_survey");
        Mark("深层资源与聚能核心");

        foreach (string ore in new[] { "platinum", "aluminum", "lapis", "diamond", "lead", "tungsten", "osmium", "uranium" })
        {
            Activate(ore + "_ore");
            if (classic && ore == "diamond") NextTool(4);
        }
        PlanStandby();
        Produce("platinum_ingot", 12); Claim("expedition");
        Study("fusion"); Produce("core", 1); Claim("finish");
        Check(f.NextQuest() == null && f.orderedCores >= 1, "基础任务未通关");
        Base("generator", 2, -2); Base("generator", 3, -2); Base("cpu", -2, -2);
        Base("controller", -3, -2);
        Mark("工厂升级与场地");

        Study("packs"); Study("frame2"); Study("turbo"); Study("preheat");
        Study("beneficiation");
        var retrofit = f.At(ironStandby.x, ironStandby.y + 1, ironStandby.z);
        Upgrade(retrofit, 1, 1); Module(retrofit, Factory.Separator);
        int separationStart = ironStandby.left;
        Study("industrial3"); Upgrade(assembler, 3, 1); Upgrade(furnace, 3, 1);
        Module(furnace, "augment_speed"); Module(assembler, "augment_speed");
        if (ramp) SetTradeTargets(false);
        Study("industrial5"); Study("volume3");
        Study("wireless"); Base("flux_sender", 4, -2);
        Base("flux_receiver", -7, 2);
        Study("plant"); Study("earthmoving");
        Base("engineering", 4, -1);
        if (continuous)
        {
            var wire = Base("assembler", 5, -1);
            Ok(f.SetTarget(wire, 128)); Ok(f.SetRecipe(wire, "wire"));
            var metal = Base("furnace", 6, -1);
            Ok(f.SetTarget(metal, 32)); Ok(f.SetRecipe(metal, "copper_ingot"));
            Ok(f.SetRestock("circuit", 32, 80));
            Ok(f.SetRestock("processor", 8, 24));
            autoRules = f.restocks.Count;
        }
        WireRoom();
        Study("fluids");
        Have("pipe", 20);
        using (f.Batch()) for (int x = -3; x <= 14; ++x) Place("pipe", x, 37, 12);
        Mark("高炉与精密工艺");

        var blast = Shell("high_furnace", -12);
        Place("press", -10, 37, 13);
        Produce("steel_ingot", 16);
        Study("ore_recovery");
        Upgrade(retrofit, 1, 2); Module(retrofit, Factory.Recovery);
        int recoveryStart = ironStandby.left;
        Check(f.RecoveryFactor(retrofit) == 1.5f, "强化机身回收率错误");
        Have("coil2", 1); Ok(f.FitCoils(blast)); Acc(hardware, "coil2", 1);
        Study("precision");
        Have("coil3", 1); Ok(f.FitCoils(blast)); Acc(hardware, "coil3", 1);
        Base("coal_generator", 0, -3); Base("coal_generator", 1, -3);
        Base("energy_cell", 2, -3); Base("solar_panel", 3, -3);
        Place("pump", 0, 37, 13);
        Shell("steam_boiler", -2);
        var chem = Place("chemical", 1, 37, 13);
        Place("electrolyzer", 2, 37, 13);
        Shell("line_factory", -6);
        Tick();
        Check(f.PipeCount(chem) >= 16 && f.FluidAmount(chem, "coolant") > 0, "化工管网未连通");
        Produce("advanced_circuit", 12);
        Produce("quantum", 4);
        Mark("裂变与聚变");

        Study("nuclear");
        var reactor = Shell("reactor", 5);
        Produce("fuel_rod", 4);
        Until(() => reactor.unit.ignited && reactor.capacity > 0, "供电/裂变", 40);
        Study("plasma");
        Place("pump", 13, 37, 13);
        Place("electrolyzer", 14, 37, 13);
        var fusion = Shell("fusion_plant", 10);
        Until(() => fusion.unit.ignited && fusion.capacity > 0, "供电/聚变", 60);
        Console.WriteLine($"额定装机    裂变 {reactor.capacity} kW    聚变 {fusion.capacity} kW");
        Mark("轨道勘探与航天运输");

        Study("orbit");
        var launch = Shell("launchpad", -15, 11, 2);
        Travel(launch, 0); Check(f.space.satellites == 1, "卫星任务未完成");
        Study("satellite_survey");
        for (int type = 1; type <= 3; ++type) Travel(launch, type);
        Check(f.space.returnTrips == 3, "矿船未全部返航");
        Mark("其余研究与设备");

        Study("trade"); if (!continuous) Base("exchange", -1, -3);
        Have("motor", 4); Ok(f.SellProduct(0));
        Ok(f.BuySupply(0)); Acc(imported, Factory.Imports[0], 1);
        Study("subnets"); var drive = Base("me_drive", -2, -3);
        Have("cell_4k", 1); Ok(f.InstallCell(drive.uid, "cell_4k")); Acc(hardware, "cell_4k", 1);
        SteamLoop();
        Study("replication");
        var scanner = Base("scanner", -3, -3);
        Base("uu_maker", -4, -3);
        var copier = Base("replicator", -4, -2);
        Have("plate", 1);
        Ok(f.BeginScan(scanner, "plate"));
        Until(() => f.sampleBook.Contains("plate") && f.Count("uu") >= 1, "复制/预备", 90);
        Ok(f.BeginCopies(copier, "plate", 1));
        Until(() => copier.unit.copies == 0, "复制/铁板");
        Study("frame3"); Study("frame4"); Study("industrial7"); Study("volume5");
        Study("full_recovery"); Upgrade(retrofit, 1, 4);
        int topTierStart = ironStandby.left;
        Check(f.RecoveryFactor(retrofit) == 2f, "谐振机身回收率错误");
        Study("industrial9"); Study("volume7"); Study("volume9");
        Upgrade(assembler, 9, 1); Upgrade(furnace, 9, 1);
        Study("helios");
        Check(f.learned.Count == Catalog.Techs.Count, "未完成研究 " + string.Join(", ", Catalog.Techs.Where(t => !f.HasTech(t.id)).Select(t => t.id)));
        Mark("恒星中枢与首段");

        var star = Shell("dyson", -8, 11, 2);
        for (int i = 0; i < Factory.StarGoal; ++i)
        {
            Travel(star, 4);
            Check(f.space.segments == i + 1, "未增加恒星环段数");
            Mark("恒星环第 " + (i + 2) + " 段");
        }
        trading = false;
        foreach (var r in f.restocks) if (r.enabled) Ok(f.ToggleRestock(r.id));
        Until(() => f.orders.Count == 0, "加工/最终补货");
        Tick();
        Check(f.space.complete && f.space.starUid == star.uid && f.OrbitPower == star.capacity && star.capacity == 100000, "恒星环供电未进入真实电网");
        Check(f.space.segments == 8 && f.space.sails == 288 && f.space.frames == 40, "恒星环投入与预期不符");
        Check(f.orders.Count == 0 && !f.creative && f.claimed.Count == 15, "最终状态异常");
        Check(ironSwitch > 0 && copperSwitch > 0 && ironStandby.left < ironStandby.capacity && autoCopper.left < autoCopper.capacity,
            "备用铁站和自动铜站必须均真实开采");
        Check(retrofit.separatorMade > 0 && retrofit.separatorMade == (separationStart - ironStandby.left) / 8, "伴生产物与真实矿耗不符");
        Check(retrofit.recoveryMade > 0 && retrofit.recoveryMade == (recoveryStart - topTierStart) / 2 + topTierStart - ironStandby.left, "回收产物与真实矿耗不符");
        Console.WriteLine($"选矿    伴生 {retrofit.separatorMade} 镍锭，回收 {retrofit.recoveryMade} 铁锭，待入库 {f.RecoveryWaiting(retrofit.ore)}。");
        if (continuous) Check(sold > 0 && autoRules >= 5 && f.completed > ordersByItem.Values.Sum(), "持续贸易和自动工单未生效");
        Check(Catalog.Items.Where(t => t.machine && (classic || t.id != "workbench" && t.id != "kiln")).All(t => built.Contains(t.id)), "工业设备未建齐");
        if (classic) CheckClassicFinish(retrofit);
        Console.WriteLine($"终局    {f.space.segments} 段，{f.space.sails} 帆，{f.space.frames} 框架，实际并网 {star.capacity:N0} kW");
    }

    void SetTradeTargets(bool small)
    {
        Ok(f.SetRestock("motor", 16, small ? 16 : 32));
        Ok(f.SetRestock("miner", small ? 1 : 2, small ? 1 : 5));
        Ok(f.SetRestock("generator", small ? 1 : 2, small ? 1 : 5));
    }

    void SteamLoop()
    {
        for (int x = -6; x <= -4; ++x) Place("cable", x, 37, 11);
        Place("pump", -4, 37, 10);
        var boiler = Shell("steam_boiler", -2, 10, 2);
        var condenser = Place("condenser", -6, 37, 10);
        var port = Place("fluid_port", -4, 37, 9);
        var turbine = Place("turbine", -5, 37, 10);
        Check(f.PipeStations(turbine) >= 5, "独立蒸汽回路未接通");
        Until(() => turbine.capacity > 0 && condenser.unit.tanks[0] > 0, "供电/汽轮冷凝", 30);
        Console.WriteLine($"独立热力回路    汽轮 {turbine.capacity} kW    冷凝回收 {condenser.unit.tanks[0]}");
        Ok(f.Toggle(boiler));
    }
}
