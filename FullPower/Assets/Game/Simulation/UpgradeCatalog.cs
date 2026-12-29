namespace FullPower
{
    public static partial class Catalog
    {
        private static void RegisterUpgrades()
        {
            I("coal_generator", "燃煤机组", "设备", "按需燃煤发电，额定 320 kW。每块煤可供满载运转 24 秒，空载停烧。", "powergrid");
            I("solar_panel", "光伏阵列", "设备", "随昼夜变化发电，正午峰值 240 kW。可将富余电量存入蓄电站。", "storage");
            I("energy_cell", "蓄电站", "设备", "储存 36 MJ，单台充放电功率上限 720 kW。支撑启动峰值和夜间用电。", "storage");
            I("flux_sender", "通量发射端", "设备", "通过本世界命名频道发送电能。同级负载优先供应本地，多处接收端轮流受电。", "wireless");
            I("flux_receiver", "通量接收端", "设备", "从同名频道接收电能，默认主网。无线供电不会跨网传递自动化信号。", "wireless");
            I("job_memory", "合成存储器", "设备", "接入终端后增加 1024 单位工单存储，占 1 个频道，允许规划更复杂的工单。", "dispatch");
            I("coprocessor", "派发协处理器", "设备", "接入终端后每步多启动 4 批自动加工，占 1 个频道。", "dispatch");
            I("rack_chip", "机架控制片", "零件", "用于组装多工位控制板。完成对应档位的量产研究后，每工位用量从 15 片降至 4 片。", "industrial3");
            I("frame_hardened", "硬化升级套件", "零件", "加固机身，开放第 1 个扩展槽。每个工位需要一套。", "packs");
            I("frame_reinforced", "强化升级套件", "零件", "用于硬化机身，开放第 2 个扩展槽。", "frame2");
            I("frame_signal", "信素升级套件", "零件", "用于强化机身，开放第 3 个扩展槽。", "frame3");
            I("frame_resonant", "谐振升级套件", "零件", "用于信素机身，开放第 4 个扩展槽。", "frame4");
            I("augment_speed", "加速扩展", "零件", "每件使工位基础速度提高 50%，基础功率提高 75%，可叠加。", "packs");
            I("augment_efficiency", "节能扩展", "零件", "每件将工位实际功率降低 25%，可叠加。", "packs");
            I("augment_turbo", "超频扩展", "零件", "将速度翻倍，功率增至四倍。同一机身限装一组。", "frame3");
            I("augment_buffer", "保温扩展", "零件", "回收连续加工的余热，免除预热带来的额外功率消耗。", "preheat");
            I("augment_parallel", "并行接口", "零件", "已联网的工厂每步多启动 2 批自动加工。按整机安装，限装一件。", "dispatch");
            I("augment_separator","选矿分离器","零件","新版矿机专用。每消耗 8 份原生储量分离 1 份伴生材料。占 1 槽，运行功率 ×1.5。","beneficiation");
            I("augment_recovery","深层回收器","零件","新版矿机专用。强化机身起，每 2 份储量额外回收 1 份原矿对应的冶炼品。占 1 槽，运行功率 ×2。","ore_recovery");

            R("coal_generator", 1, 4, true, S("furnace"), S("plate", 4), S("circuit", 2));
            R("solar_panel", 1, 6, false, S("quartz", 8), S("silver_ingot", 4), S("circuit", 4), S("plate", 4));
            R("energy_cell", 1, 7, false, S("battery", 3), S("plate", 4), S("wire", 8));
            R("flux_sender", 1, 5, false, S("processor", 2), S("battery"), S("redstone", 8));
            R("flux_receiver", 2, 5, false, S("processor"), S("quartz", 4), S("circuit", 4));
            R("job_memory", 1, 4, false, S("processor"), S("quartz", 4), S("circuit", 4));
            R("coprocessor", 1, 4, false, S("processor", 2), S("gold_ingot", 2), S("wire", 6));
            R("rack_chip", 30, 2, false, S("redstone"), S("wire", 2), S("plate"));
            R("frame_hardened", 1, 2, false, S("tin_ingot", 2), S("plate", 2), S("circuit"));
            R("frame_reinforced", 1, 3, false, S("alloy", 3), S("circuit", 2), S("silver_ingot"));
            R("frame_signal", 1, 4, false, S("processor"), S("redstone", 6), S("alloy", 4));
            R("frame_resonant", 1, 6, false, S("battery"), S("platinum_ingot", 2), S("processor", 2));
            R("augment_speed", 1, 2, false, S("motor", 2), S("redstone", 3), S("circuit"));
            R("augment_efficiency", 1, 2, false, S("wire", 4), S("quartz", 2), S("circuit"));
            R("augment_turbo", 1, 4, false, S("processor", 2), S("motor", 3), S("gold_ingot", 2));
            R("augment_buffer", 1, 3, false, S("alloy", 2), S("coal", 2), S("circuit"));
            R("augment_parallel", 1, 4, false, S("processor"), S("quartz", 2), S("redstone", 4));
            R("augment_separator",1,4,false,S("alloy",2),S("circuit",2),S("motor"));
            R("augment_recovery",1,7,false,S("chassis"),S("diamond",2),S("processor",2),S("steel_ingot",3));

            T("powergrid", "燃料发电", "coal_generator", "解锁按负载耗煤的机组。单台额定 320 kW，可并网补充基础电源。", 12, "automation", S("coal", 4), S("circuit", 2));
            T("wireless", "无线通量", "flux_sender", "全世界范围的命名电网频道。接收端与能源输入仓均可接收远程供电。", 36, "powergrid storage parallel", S("processor", 2), S("battery", 2), S("redstone", 10));
            T("packs", "硬化机身", "frame_hardened", "采矿机、电炉和装配机可安装硬化套件，解锁加速与节能扩展。", 15, "automation", S("plate", 4), S("tin_ingot", 3), S("circuit", 2));
            T("frame2", "强化机身", "frame_reinforced", "二级套件增加一个扩展槽，可叠加相同的加速和节能扩展。", 22, "packs metallurgy", S("alloy", 4), S("frame_hardened", 2));
            T("frame3", "信素机身", "frame_signal", "三级套件将扩展槽增加到三个，并开放高耗能超频。", 35, "frame2 turbo", S("processor", 3), S("frame_reinforced", 2));
            T("frame4", "谐振机身", "frame_resonant", "四级套件开放最后一个扩展槽。已有扩展和制作进度保留。", 48, "frame3 fusion", S("battery", 3), S("platinum_ingot", 4), S("frame_signal", 2));
            T("dispatch", "智能调度", "coprocessor", "解锁合成存储器、协处理器、并行接口和仓库补货规则。", 25, "parallel", S("processor", 2), S("circuit", 4));
            T("preheat", "连续加工", "augment_buffer", "电炉和装配机连续同配方时逐批预热，最高缩短 25% 用时，功率增加 20%。缺料或停电保留，换配方重置。", 30, "frame2 parallel", S("alloy", 6), S("processor", 2));
            T("industrial3", "三工位工厂", "rack_chip", "将三台同级电炉或装配机合为一体，每个工位独立派工。", 18, "packs parallel", S("motor", 3), S("circuit", 4));
            T("industrial5", "五工位工厂", "rack_chip", "开放五工位机架，可复用旧机芯和扩展。", 26, "industrial3 frame2", S("rack_chip", 45), S("alloy", 8));
            T("volume3", "三工位量产", "rack_chip", "三工位控制板改用 12 片控制片，不追溯返还。", 26, "industrial5", S("rack_chip", 60), S("processor", 2));
            T("industrial7", "七工位工厂", "rack_chip", "开放七工位机架，同一机身仅占一个样板频道。", 38, "industrial5 frame3", S("rack_chip", 75), S("frame_signal", 2));
            T("volume5", "五工位量产", "rack_chip", "五工位控制板改用 20 片控制片。", 40, "industrial7", S("rack_chip", 90), S("processor", 4));
            T("industrial9", "九工位工厂", "rack_chip", "开放九工位机架，让多个订单和常驻配方并行。", 50, "industrial7 frame4", S("rack_chip", 105), S("frame_resonant", 2));
            T("volume7", "七工位量产", "rack_chip", "七工位控制板改用 28 片控制片。", 50, "industrial9", S("rack_chip", 120), S("battery", 3));
            T("volume9", "九工位量产", "rack_chip", "九工位控制板改用 36 片控制片。", 65, "industrial9 volume7", S("rack_chip", 150), S("core"));
            T("beneficiation","伴生矿分离","augment_separator","用选矿分离器从每 8 份实际开采的矿石中分离一份伴生材料。仅适用于新版矿脉。",22,"prospecting packs extraction",S("alloy",4),S("motor",2),S("quartz",6));
            T("ore_recovery","深层回收","augment_recovery","强化及以上矿机可装回收器。额外产出对应冶炼品，原矿等值产率达到 1.5 倍。",38,"beneficiation deep_survey frame2 plant",S("steel_ingot",8),S("diamond",2),S("processor",4));
            T("full_recovery","极限回收","augment_recovery","谐振机身上的深层回收器自动提升到 2 倍产率，运行功率倍率从 ×2 升至 ×2.5。",70,"ore_recovery orbit precision_survey frame4",S("quantum",2),S("superalloy",6),S("core",2));
        }
    }
}
