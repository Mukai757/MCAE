using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class GameApp
    {
        int helpTab;
        static readonly string[] GuideSections = { "起步", "扩建", "进阶" };
        static readonly string[] FieldChapters =
        {
            "开局与采集", "铜铁生产线", "制作与研究", "样板与工单", "电网与补货", "立体开采", "地图与蓝图", "操作速查",
            "勘探与钻位", "矿区与备用站", "地面施工", "多工位工厂", "并网与储能", "自动调度", "独立存储网络", "聚能工程",
            "多方块设备", "热力与管网", "精密制造", "裂变与聚变", "UU 物质复制", "工业贸易", "轨道与恒星工程", "工业委托"
        };
        static readonly string[] FieldIcons =
        {
            "workbench", "miner", "motor", "pattern", "controller", "iron_pick", "map", "knowledge_book",
            "quartz_ore", "diamond_ore", "engineering", "rack_chip", "energy_cell", "job_memory", "me_drive", "core",
            "high_furnace", "steam_boiler", "advanced_circuit", "reactor", "uu_maker", "exchange", "rocket", "chest_face"
        };
        static readonly string[] QuickKeys =
        {
            "W A S D", "鼠标中键拖动", "滚轮", "Ctrl + 滚轮", "Shift + 滚轮",
            "左键", "右键", "Ctrl + 左键", "1 ～ 9", "Shift + 左键", "Z", "0", "J", "I", "F5", "F1", "F2", "F11", "Esc"
        };
        static readonly string[] QuickActions =
        {
            "移动镜头，按住 Shift 加速", "拖动视点", "以鼠标为中心缩放", "调整俯角，侧视时移动切片",
            "调整可见层高", "采集、放置或检查设备", "取消放置，空手可检查设备", "建造时快速拆除单格", "选取或收起快捷栏工具",
            "俯视时在设备顶面叠放", "切换采集和安全点击", "切回安全点击", "打开施工面板", "打开工业调度",
            "在主世界快速保存", "隐藏或显示主界面", "保存游戏截图", "切换全屏", "关闭窗口、取消操作或暂停"
        };

        void Guide()
        {
            Window(132, 45, 1176, 720, "工厂指南", "按 Esc 返回工厂");
            const float left = 156, top = 132, span = 235;
            const int size = 8;
            for (int i = 0; i < GuideSections.Length; i++)
            {
                if (Btn(new Rect(left + i * 80, top, 75, 40), GuideSections[i], helpTab / size == i, true, 16))
                    helpTab = i * size;
            }
            int start = helpTab / size * size;
            for (int i = start; i < start + size; i++)
            {
                Rect r = new Rect(left, top + 52 + (i - start) * 62, span, 55);
                bool selected = i == helpTab;
                Box(r, selected ? Color.Lerp(Panel, Accent, .15f) : Hover(r) ? Raised : Panel);
                if (selected) Box(new Rect(left, r.y, 3, r.height), Accent);
                Icon(new Rect(left + 15, r.y + 12, 30, 30), FieldIcons[i]);
                Text(new Rect(left + 59, r.y, 163, r.height), FieldChapters[i], 17, selected ? Accent : Ink, Left, selected);
                if (Hit(r)) helpTab = i;
            }
            if (Btn(new Rect(left, 693, span, 47), "返回工厂   Esc")) { Open(""); return; }
            Box(new Rect(412, 132, 872, 609), Panel);
            Border(new Rect(412, 132, 872, 609), Edge);
            Text(new Rect(439, 148, 590, 43), FieldChapters[helpTab], 23, Ink, Left, true);
            Text(new Rect(1075, 148, 181, 43), (helpTab + 1).ToString("00") + "   /   " + FieldChapters.Length.ToString("00"), 16, Muted, Right);
            Box(new Rect(439, 201, 817, 1), Edge);
            switch (helpTab)
            {
                case 0:
                    FieldStep(219, "log", "经典开局   /   从三根原木开始",
                        "按 Z 开启采集，点击树干。树叶会掉木棍。按 0 切回安全点击，点地面不会误挖。",
                        "按 " + PanelKey(2) + " 打开背包，原木做成木板。将 4 块木板摆成正方形，制作并放下工作台。");
                    FieldStep(328, "wood_pick", "点击工作台   /   跨入石器时代",
                        "选中配方后点「一键填充」，确认制作时才会扣料。也可选材料摆放，右键清除一格。",
                        "做木棍和木镐，采集 11 块石头。用 3 块石头做石镐、8 块石头做石炉。");
                    FieldStep(437, "kiln", "第一批铁锭   /   把矿机摆上矿石",
                        "采 6 份铁矿石和 1 份煤矿石，点击石炉烧铁。工作台各用 3 铁锭和 2 木棍做发电机、矿机。",
                        "两台设备紧挨摆放。第一次自动采矿送第二台矿机、电炉和线缆。镐永久升级，无需维修。");
                    FieldStep(546, "generator", "工业开局和创造模式",
                        "工业开局自带整套基础设备，可直接接入下一页的铜铁生产线。创造模式免费建造与制作。",
                        "这两种开局均已掌握钻石镐。停电、断线时仍要检查设备与供需。");
                    if (F.classic) GuideFooter("打开经典开局指引", "intro");
                    else GuideFooter("查看建筑目录", "build");
                    break;
                case 1:
                    StarterLayout();
                    FieldStep(358, "miner", "先放机器，再连电",
                        "初始快捷栏 1 是发电机，2 是采矿机。起点左边是铁矿，右边是铜矿。",
                        "在两处矿石上各放一台采矿机，确保底座正对矿石。");
                    FieldStep(461, "cable", "让矿机持续运行",
                        "在两矿之间放发电机。按 4 选线缆，依次点两台矿机，或直接拖线。",
                        "设备上、下、左、右、前、后六面都能导电，斜角相碰无法连接。");
                    FieldStep(564, "furnace", "熔炼出第一批金属",
                        "把电炉放在发电机旁，电炉会轮换提炼矿石。按 " + PanelKey(4) + " 查看任务并领取奖励。",
                        "若误挖矿石，可换一个相邻钻位。新世界重新铺设的矿石无法补充天然矿脉。");
                    GuideFooter("打开建筑目录", "build");
                    break;
                case 2:
                    FieldStep(219, "chest_face", "整个世界共用库存",
                        "矿机和电炉的产品会直接入库。按 " + PanelKey(1) + " 查找库存和生产去向。",
                        "同一世界的机器可以共用物料，不同世界的库存彼此独立。");
                    FieldStep(328, "motor", "手工制作第一个驱动器",
                        "经典开局先点工作台。用 1 铁锭做 1 铁板、1 铜锭做 2 铜线，再合成驱动器。",
                        "按 " + PanelKey(2) + " 进入制作。在工业配方里点「展开配方链」，切到「抵扣库存」查看原料缺口。");
                    FieldStep(437, "assembler", "投入研究，交给机器",
                        "按 " + PanelKey(5) + " 打开研究，投入 1 个驱动器研究自动派工。",
                        "再用 6 铁锭和 3 铜锭手工制作装配机与合成终端，把两台设备接入同一电网。");
                    FieldStep(546, "book", "在任务书里领取样板",
                        "任务会回溯已有的生产记录。自动派工完成后，找到「自动化的起点」领取 4 个空白样板。",
                        "后续也可用铁板和铜线制作样板。创造模式已开放全部技术。");
                    GuideFooter("打开手工制作", "craft");
                    break;
                case 3:
                    FieldStep(219, "pattern", "教装配机做矿机",
                        "点击装配机，在铁板、铜线、驱动器和采矿机四行点「登记样板」。",
                        "也可在终端预览工单时一次补齐。每种配方消耗 1 个空白样板，取回样板可重复使用。");
                    FieldStep(328, "terminal", "提交第一张递归工单",
                        "按 " + PanelKey(3) + " 打开终端，选择采矿机，数量设为 1。没有中间件时需 5 铁锭和 1 铜锭。",
                        "若要从原矿开始生产，还需在电炉上登记铁锭和铜锭的冶炼样板。");
                    FieldStep(437, "miner", "查看用料和生产进度",
                        "终端会抵扣已有零件，按批次计算缺口。提交后，预留物料只归这张工单使用。",
                        "点击「进行中」查看剩余工序和专用库存。所有工序完成后，成品和余料一同入库。");
                    FieldStep(546, "iron_ingot", "排查中断",
                        "缺原料就增加矿机，缺配方就登记样板。断电、断网时可在工单中定位相关设备。",
                        "取消工单会释放剩余材料，已经加工的零件不会还原成矿石。");
                    GuideFooter("打开合成终端", "terminal");
                    break;
                case 4:
                    FieldStep(219, "generator", "电力按网络分配",
                        "每台发电机初始提供 80 kW。同一电网供电不足，设备按比例降速。",
                        "各电网独立供电。即使总功率充足，也要在「供电与频道」中检查局部电网。");
                    FieldStep(328, "furnace", "定量补货",
                        "点击电炉、装配机或矿机，输入补货目标并点「设置」。0 表示不限量。",
                        "目标为 50 时，可用库存低于 50 才会开始下一批，整批可超出目标。工单不受限制。");
                    FieldStep(437, "assembler", "常驻生产和订单生产",
                        "「持续生产」反复做指定配方，「轮换加工」会依次尝试有料的配方。",
                        "机器会优先处理工单。想保留原料，可选择「只执行工单」，让设备在空闲时待命。");
                    FieldStep(546, "cpu", "扩展频道和并行能力",
                        "有终端的电网自带 1 个工单位和 4 个频道。每台登记了样板的设备占 1 个频道。",
                        "合成 CPU 占 1 个频道并增加 1 个工单位。每台控制器增加 8 个频道。");
                    GuideFooter("检查生产统计", "stats");
                    break;
                case 5:
                    FieldStep(219, "grass", "选择操作角度",
                        "用右侧按钮切换 40°、60° 或 90°，俯视时可用 Ctrl + 滚轮微调角度。",
                        "设备遮挡线缆时，切到 90° 更易选格。按 " + PanelKey(15) + " 切换网格。");
                    FieldStep(328, "stone", "分层开采",
                        "世界高度为 Y 0～255。按 " + PanelKey(17) + " 下移，" + PanelKey(16) + " 上移。配合 Shift 一次移动 8 层。",
                        "上方隐藏的地层保持原样。按 " + PanelKey(18) + " 回到地表。");
                    FieldStep(437, "quartz_ore", "侧面剖视",
                        "按 " + PanelKey(11) + " 切换侧视。W / S 上下移动，A / D 横移，Ctrl + 滚轮沿 Z 轴前后切片。",
                        "在切面空格中放置设备或线缆，就能纵向连接不同楼层。");
                    FieldStep(546, "platinum_ore", "找矿与挖掘",
                        "按 " + PanelKey(13) + " 扫描或从地图进入深层勘探。Y 32 及以下原生矿每批多产 1 份。",
                        "留住金框矿石，按 Z 采集正上方一格再放矿机。挖开相邻一格放发电机或线缆。");
                    GuideFooter("查看地图", "map");
                    break;
                case 6:
                    FieldStep(219, "map", "标记下一片矿区",
                        "按 " + PanelKey(7) + " 打开地图，拖动浏览，滚轮缩放。在矿区添加标记，定位过去继续建设。",
                        "镜头离开后，建成的工厂仍在生产。可随时在库存里查看另一片矿区的出料。");
                    FieldStep(328, "paper", "框选生产线",
                        "按 " + PanelKey(8) + " 打开蓝图，选择新建。回到世界后依次左键点矩形两角。",
                        "框内当前可见高度范围的设备与配置会一并记录。保存前留意上下叠放的机器。");
                    FieldStep(437, "assembler", "复用配置，重新备料",
                        "蓝图保留布局与生产配置，不会复制原有库存或在制工单。",
                        "检查材料、地基和矿石位置，按 " + PanelKey(10) + " 旋转，左键放置，右键取消。");
                    FieldStep(546, "comparator", "比较扩建前后的产量",
                        "按 " + PanelKey(6) + " 查看最近 12 档物料流量，每档 5 秒。把鼠标悬停在图表上查看具体数量。",
                        "检查设备利用率与各电网供需，判断是缺原料、加工速度不足还是供电不足。");
                    GuideFooter("打开蓝图库", "blueprint");
                    break;
                case 7:
                    DrawShortcutList();
                    break;
                case 15:
                    FieldStep(219, "circuit", "迈入并行制造",
                        "开采石英和红石，提炼后与铜线制成集成电路。研究并行计算后，备好金锭和红石。",
                        "用装配机生产运算处理器，再将合成 CPU 接入终端电网。");
                    FieldStep(328, "alloy", "推进两条技术路线",
                        "研究频道扩展，用银锭、锡锭和处理器制造控制器。另一条路线需要镍、锡和煤。",
                        "完成合金压制后即可生产镍锡合金，电炉加工速度也会提高 50%。");
                    FieldStep(437, "battery", "提升每台发电机的功率",
                        "研究高密度储能后，每台发电机可提供 140 kW。用镍锡合金、银锭和红石生产储能单元。",
                        "找到铂矿，准备 2 个储能单元、2 个运算处理器和 2 个铂锭研究聚能工程。");
                    FieldStep(546, "core", "用工单完成终极装配",
                        "准备 4 铂锭、4 储能单元、4 运算处理器和 2 驱动器，或者让网络补齐它们。",
                        "在合成终端下单生产 1 个聚能核心。完成后可以继续扩建，或尝试第一轮工业委托。");
                    GuideFooter("打开技术研究", "research");
                    break;
                case 23:
                    FieldStep(219, "chest_face", "完成聚能工程后解锁委托板",
                        "点击主界面的工业委托，每次可接一项。每轮完成三项即可进阶，全清额外获得 60 积分。",
                        "达到目标后回到委托板结算。在「物资兑换」中可用积分补充设备和原料。");
                    FieldStep(328, "cable", "分批供货与限时达产",
                        "供货时将库存分批装箱，放弃委托会退还已装箱的物资。",
                        "限时达产只统计接取后机器的新产出。提前备足原料，超时可以重新计时。");
                    FieldStep(437, "pattern", "样板专单",
                        "先接取委托，再从物资清单跳转到终端提交新工单。只有完成工单后入库的成品才计入目标。",
                        "提前下的单、手工制作和常驻生产都不计入专单。");
                    FieldStep(546, "controller", "电网验收",
                        "在同一张电网上接好终端和所需设备，确保供电充足。第一轮要连续达标 20 秒。",
                        "若进度中断，在生产统计中检查该电网的供需与频道。");
                    GuideFooter("打开委托板", "contracts");
                    break;
                default:
                    IndustrialGuide();
                    break;
            }
        }

        void IndustrialGuide()
        {
            switch (helpTab)
            {
                case 8:
                    FieldStep(219, "iron_ore", "先勘探，再起钻",
                        "按 " + PanelKey(7) + " 打开地图。起点铁、铜、煤已探明，勘探以地图选中的位置为中心。",
                        "地质剖面可按矿种筛选。地下资料不足时，先提升探测深度，再到目标位置勘探。");
                    FieldStep(328, "quartz_ore", "短程探矿   /   准备 2 铁锭和 2 铜线",
                        "研究短程探矿后，扫描半径扩大到 24 格，向下测 32 层。先找石英、红石和锡。",
                        "石英晶体和红石能做集成电路，镍锡合金和金锭会用在下一阶段。");
                    FieldStep(437, "diamond_ore", "深井测绘   /   追踪钻石与铂矿",
                        "研究深井测绘后，扫描半径扩大到 40 格，向下测 58 层。用铁镐可以采集钻石矿。",
                        "精密探地可测到基岩，显示精确储量。卫星入轨并完成卫星勘探后可测到更远的矿区。");
                    FieldStep(546, "miner", "矿机需要稳固的地基",
                        "在矿区卡选择「定位钻位」。钻头在正下方 3×3 格、深 3 层中寻找已探明的原生矿。",
                        "同一矿脉的钻位有限，手挖和自动采矿共用储量。重新铺回的矿石不能作为钻头目标。");
                    GuideFooter("查看地质地图", "map");
                    break;
                case 9:
                    FieldStep(219, "map", "查看矿区卡",
                        "在地图切到矿区卡，查看储量、预计采完时间、钻位占用和本世界的消耗速度。",
                        "同矿种可以有多处矿区。按矿种筛选，找到靠近现有设备或储量充裕的备用位置。");
                    FieldStep(328, "comparator", "给同种矿石设置上下限",
                        "打开「按需开采」，输入下限和上限后保存。世界库存跌到下限时开采，达到上限后停机。",
                        "单台设备的补货目标也会生效。库存不足时检查两边的数值，避免目标相互限制。");
                    FieldStep(437, "cable", "深井测绘   /   预选备用站",
                        "先在另一条同种矿脉架好矿机和电源，预选为备用站，再打开「自动换站」。",
                        "备用矿站平时暂停。主矿区储量即将耗尽时，系统会尝试让有电的备用矿站接替。");
                    FieldStep(546, "generator", "精密探地   /   允许自动建站",
                        "在目标矿种的矿区卡预存一套采矿机和发电机。套件与共享库存隔离，不会被工单用掉。",
                        "自动建站只使用已探明且有相邻空地的矿区。如果没有合适位置，就先手动挖出井口。");
                    GuideFooter("管理矿区", "map");
                    break;
                case 10:
                    FieldStep(219, "tiles", "先铺一层工作面",
                        "工作台可用 1 块石头做 4 块工业地板。按 J 打开施工面板，选择地板和目标高度。",
                        "返回世界依次选取矩形两角。先核对范围、材料和占用情况，再执行施工。");
                    FieldStep(328, "iron_pick", "铁镐解锁地表整地",
                        "在工作台把 3 个铁锭排在第一行，中间一列下方放 2 根木棍，制作永久铁镐。",
                        "选取地表范围，检查地形高差与待处理方块。施工只处理当前工具和技术允许的地层。");
                    FieldStep(437, "engineering", "工程施工   /   把大范围作业交给设备",
                        "研究工程施工后，通过终端生产工程站。把工程站接入电网，再在施工面板分配任务。",
                        "工业机壳要石头，烧玻璃要沙子。选「清空区域」并保留回收，工程站会自动收集。");
                    FieldStep(546, "stone", "保护既有设施和矿区",
                        "先确认范围、层高和设备地基。Y 0 基岩不能挖，未勘探的深层区域需要先测绘。",
                        "处理矿石时会扣减原生矿的储量。保留计划安装采矿机的矿脉，避免误挖。");
                    GuideFooter("打开施工面板", "site");
                    break;
                case 11:
                    FieldStep(219, "frame_hardened", "机身等级决定扩展槽",
                        "完成「硬化机身」后，点采矿机、电炉或装配机的「改装」，逐级投入机身套件。",
                        "硬化、强化、信素、谐振机身依次提供 1 至 4 个扩展槽。降级前先拆下多余的扩展。");
                    FieldStep(328, "rack_chip", "工位数决定同时加工的批次",
                        "电炉与装配机可扩成 3、5、7、9 工位。每次扩建要补足同类机器、控制片和对应的套件。",
                        "多工位共用一组样板，登记后只占 1 个频道。每个工位可分开加工，消耗各自的物料。");
                    FieldStep(437, "augment_speed", "把速度、用电和材料一起算进来",
                        "加速扩展提高速度，节能扩展减少用电。扩建前先看材料预览，多数扩展按工位数计费。",
                        "量产研究会降低该档工厂的新控制片成本。检查材料差额后，再决定扩建或拆回。");
                    FieldStep(546, "augment_buffer", "连续加工   /   让重复订单受益",
                        "研究连续加工后，同一工位连续生产相同配方会预热，最多缩短约四分之一的加工时间。",
                        "预热会增加用电，停电或缺料保留热度，换配方会重置。常用配方可固定在一个工位。");
                    GuideFooter("查看机身改装", "upgrade");
                    break;
                case 12:
                    FieldStep(219, "coal_generator", "基础供电与燃煤机组",
                        "基础发电机不耗燃料，可给矿机与电炉保底供电。把煤矿石炼成煤炭，再接燃煤机组。",
                        "机组按实际负载消耗煤炭。需要稳定供电时，检查煤炭库存和煤矿的按需开采阈值。");
                    FieldStep(328, "solar_panel", "光伏阵列与蓄电站",
                        "光伏受昼夜影响，白天有余电时可给蓄电站充电，夜间和启动大机器时再放出。",
                        "在设备中检查供电优先级。留足电力给终端、控制器和存储网络，避免网络掉线。");
                    FieldStep(437, "energy_hatch", "区分持续用电与启动峰值",
                        "高炉和反应堆启动时，电网必须一次满足额外的启动功率。稳定运行后这部分需求下降。",
                        "出现「等待启动功率」时，可以暂时停掉其他耗电设备，或并入已充电的蓄电站。");
                    FieldStep(546, "flux_sender", "无线通量   /   远程供电",
                        "将通量发射端接在电源侧，接收端或能源输入仓接在远端，设置相同的通量网络名称。",
                        "发射端优先供给本地负载。无线只传电力，远端若要自动加工，仍需接入终端网络。");
                    GuideFooter("查看电网与通量", "upgrade", 2);
                    break;
                case 13:
                    FieldStep(219, "cpu", "同时执行的订单数",
                        "每个有电的终端网络提供 1 个工单位。合成 CPU 增加工单位，控制器扩展频道上限。",
                        "先看进行中的工单。若在等空闲工单位，点开正在处理的大单检查是否缺电或缺样板。");
                    FieldStep(328, "job_memory", "合成存储与派发速度",
                        "工单需要存储材料和工序信息。合成存储器增加 1,024 单位可用存储，适合复杂订单。",
                        "派发协处理器提高同时开工的批次数。增加派发能力前，先确认机器有空工位。");
                    FieldStep(437, "pattern", "智能调度   /   让终端自动补货",
                        "建议驱动器、矿机、发电机先补到 16、1、1。三工位投产后再提高到 32、5、5。",
                        "系统会考虑在制品与待入库的工单，分批补足目标。设置最低储能后，电量充足才会下单。");
                    FieldStep(546, "terminal", "为什么没有自动下单",
                        "手动预览该物品的一张小单，检查原料、样板与设备。自动补货不会擅自替你登记样板。",
                        "长期缺料时可暂停规则。设备本身的常驻生产仍会继续，需要时切成「只执行工单」。");
                    GuideFooter("设置智能补货", "upgrade", 3);
                    break;
                case 14:
                    FieldStep(219, "me_drive", "保留主仓，按需增加子网",
                        "每台 ME 驱动器建立一个独立子网。接上稳定电源，点击设备或按 I 打开「ME 子网」。",
                        "装入 1K、4K、16K 或 64K 存储元件。每台有 10 个槽，容量由已安装的元件决定。");
                    FieldStep(328, "cell_1k", "先试一次手动转运",
                        "选中子网和物资，转入少量库存，再检查主仓和子网的数量。存储元件也可存放流体。",
                        "供电不足时子网暂停访问。取出元件前要保证剩余容量够用，可先将部分物资移回主仓。");
                    FieldStep(437, "ae_card", "用网络身份卡指定仓库",
                        "点击输入仓、输出仓或支持的单机，插入网络身份卡并指定子网。空卡槽默认使用主仓。",
                        "正在加工的批次需先结束再换仓。自动工单使用主仓，独立子网适合常驻配方。");
                    FieldStep(546, "output_hatch", "按规则转运",
                        "每条规则只管一种物品、一个方向。设定来源保留量、目标上限和每批数量。",
                        "先用小批次验证流向。让专用设施拥有独立库存，可以避免主仓工单耗尽预留的原料。");
                    GuideFooter("打开 ME 子网", "industry", 1);
                    break;
                case 16:
                    FieldStep(219, "high_furnace", "先摆控制器，再检查结构",
                        "研究大型设备。以电力高炉为例，准备 3×3 格地面和 4 层净空，先摆下控制器。",
                        "控制器位于底层前排中间。朝向决定结构展开的方向，放置前按 " + PanelKey(10) + " 可旋转。");
                    FieldStep(328, "casing", "补齐缺少的结构部件",
                        "点击控制器核对各层预览。若有冲突，先处理被占用的格子。缺料可到终端下单。",
                        "自动建造会利用已有的匹配部件，再从库存扣除所缺机壳、仓口、线圈等材料。");
                    FieldStep(437, "input_hatch", "输入、输出和供电",
                        "输入仓和输出仓位于控制器两侧，能源输入仓在后侧。确保三个仓口就位并保持启用。",
                        "能源输入仓支持本地供电，也能无线受电。原料与成品的仓库由输入、输出仓分别决定。");
                    FieldStep(546, "coil", "高炉温度不够时",
                        "基础高炉使用 1,800 K 线圈冶炼钢。更换线圈组可升至 3,600 K 冶炼钨钢。",
                        "高温合金需要 5,400 K。先看最低温度与当前线圈，再检查启动功率和工单状态。");
                    GuideFooter("查看大型设施", "industry");
                    break;
                case 17:
                    FieldStep(219, "pump", "热力与管道   /   先接取水泵",
                        "让取水泵通电，检查冷却水储量。流体设备或工业管道可以上下、左右、前后相连。",
                        "多方块设备优先接控制器或两侧的输入、输出仓。管道不输电，耗电设备要另接电网。");
                    FieldStep(328, "steam_boiler", "用煤和水产生高压蒸汽",
                        "将取水泵接入工业锅炉。锅炉消耗煤和冷却水，可设保留煤量，给推进剂留些燃料。",
                        "点击设备检查局部管网。若水量不足，增加取水泵或排查断开的管道。");
                    FieldStep(437, "turbine", "蒸汽发电并回收乏汽",
                        "把汽轮机接到有高压蒸汽的管网，再接入负载所在电网。汽轮机发电时会排出乏汽。",
                        "接一台冷凝器，把乏汽转回冷却水。取水泵可以保留，随时补充循环中的损耗。");
                    FieldStep(546, "fluid_port", "流体接口与电解",
                        "流体接口可按方向将指定流体送入仓库或取回管网。先检查流体类型，再设置传输速率。",
                        "电解机将冷却水分解为氢气和氧气。让电解机与化学反应器或聚变设备共用管网。");
                    GuideFooter("查看工业设施", "industry");
                    break;
                case 18:
                    FieldStep(219, "press", "先做铜箔与石英晶圆",
                        "用精密冲压机把铜锭加工成铜箔，再与玻璃压制覆铜基板。石英晶圆需要石英和钻石。",
                        "在制作页展开配方链，核对每种原料用量。复杂产品还会列出管网需要供应的流体。");
                    FieldStep(328, "chemical", "化学反应器按批取用流体",
                        "覆铜基板与红石加高压蒸汽做蚀刻电路板。石英晶圆与青金石加氧气做光刻芯片。",
                        "工单预览的「流体」页能查看管网余量。使用子网时请核对输入卡对应的流体库存。");
                    FieldStep(437, "line_factory", "有序装配线",
                        "建造 3×6×3 装配线。蚀刻电路板、集成电路和金锭可制成高级电路。",
                        "再用光刻芯片、高级电路、运算处理器和铂锭做量子处理器，为后续工程准备零件。");
                    FieldStep(546, "pattern", "让终端协调多道工序",
                        "把各工序的样板登记在支持该工艺的设备上，接好终端。输入、输出仓保持使用主仓。",
                        "先做一小单，逐台检查结构、温度、供电、流体与样板。确认畅通后再扩大批量。");
                    GuideFooter("查看工业配方", "craft");
                    break;
                case 19:
                    FieldStep(219, "reactor", "受控裂变",
                        "建好 5×5×4 反应堆，接上冷却水。用铀锭、铅锭和钢锭制作裂变燃料棒。",
                        "从较低负载开始，观察水量、温度与输出功率。剩余蒸汽可以接入汽轮机。");
                    FieldStep(328, "energy_cell", "为点火准备启动储能",
                        "升温阶段需要外部电力，不能依靠反应堆自己供给。并入蓄电站或其他稳定的发电装置。",
                        "显示等待启动时，先把普通负载降下来，保证短时间内有足够的启动功率。");
                    FieldStep(437, "fusion_plant", "聚变供电",
                        "建成 5×5×5 聚变设备。用取水泵供水、电解机供氢，接通电源后再启动。",
                        "聚变的启动峰值高于裂变。若启动后反复停机，通常要检查持续供氢和供水。");
                    FieldStep(546, "coolant", "冷却不足或过热",
                        "温度过高时系统会限功率或暂时停机。可调低负载，为冷却系统争取恢复时间。",
                        "检查冷却水流量、供电和管道。条件恢复后，仍有运行需求的设备会重新尝试启动。");
                    GuideFooter("查看供能设施", "industry");
                    break;
                case 20:
                    FieldStep(219, "scanner", "先取得一份实物",
                        "完成物质重构研究，建造并接通物质扫描仪。在「物质重构」选择允许复制的物品。",
                        "扫描时会暂时取走一件样品，完成后归还。扫描过的图样记录在这个世界中。");
                    FieldStep(328, "uu_maker", "用富余电力制造 UU",
                        "物质制造机满功率需要 1,000 kW，持续 30 秒制得 1 单位 UU。供电不足时生产放慢。",
                        "设置目标储备量，库存够用就停机。把供电优先级留给终端和关键设备。");
                    FieldStep(437, "replicator", "一次批准少量补件",
                        "复制机需要已记录的图样和足量 UU。先核对单价与总消耗，再批准 1 至 16 件。",
                        "开始时预扣整批所需的 UU。取消会返还还没用掉的部分，已完成的物品进入库存。");
                    FieldStep(546, "iridium_ingot", "按缺口判断是否值得复制",
                        "铁板只需 1 单位 UU，铱锭需要 40 单位。缺少关键零件时可用补件临时恢复生产。",
                        "长期供应请走常规矿区、工业贸易或轨道采矿。终端不会自动消耗 UU。");
                    GuideFooter("打开物质重构", "industry", 3);
                    break;
                case 21:
                    FieldStep(219, "exchange", "用贸易信标联络外部基地",
                        "研究工业通信，制作并接通贸易信标。点信标或按 I，在「工业调度」里查看贸易。",
                        "卖出物品会消耗共享库存。留意正在研究的项目和即将下单的配方，再决定供货量。");
                    FieldStep(328, "motor", "每批交付四份同类产品",
                        "可交付驱动器、集成电路、运算处理器、镍锡合金、高级电路或钢锭，换取工业券。",
                        "这与聚能核心之后的工业委托分别结算。工业券用于进货，委托积分用于物资兑换。");
                    FieldStep(437, "diamond", "优先补齐暂时短缺的矿物",
                        "新世界的贸易范围随勘探技术扩大。先买少量缺料打通工序，再决定是否远行开矿。",
                        "旧世界若缺少新增矿种，可通过通电的贸易信标取得对应物资。");
                    FieldStep(546, "gold_ingot", "留意矿业来函",
                        "完成工单、推进研究、采矿返航、对外供货都可能带来限量折扣。",
                        "下一轮优惠随生产进度刷新。在贸易页比较当前价格和剩余折扣数量。");
                    GuideFooter("打开工业贸易", "industry", 2);
                    break;
                case 22:
                    FieldStep(219, "launchpad", "先建轨道发射场",
                        "完成轨道工程研究。预留 5×5×2 空间，放下发射场控制器并完成结构，接入稳定电源。",
                        "第一次部署需要 1 颗测绘卫星、1 枚运载火箭和 2 份低温推进剂。推进剂生产要供应氢气。");
                    FieldStep(328, "satellite", "卫星入轨后开采小行星",
                        "近地矿带补给大量普通金属。深空冰岩带有钻石、钨、锇，铱质小行星有铱、铂和铀。",
                        "每趟准备新的火箭、钻头和推进剂。输出仓绑定子网时，要提前留出足够的卸货空间。");
                    FieldStep(437, "dyson", "建造恒星能源中枢",
                        "完成恒星能源工程研究。组装 3×3×5 恒星能源中枢，并保持轨道发射场在线。",
                        "每段恒星环都需要太阳帆、恒星框架、聚能核心、火箭与推进剂，后续阶段用量递增。");
                    FieldStep(546, "solar_sail", "分八段闭合恒星环",
                        "每建成一段，中枢就能向所在电网送出更多电力。完成八段后，轨道输出达到 100 MW。",
                        "把中枢接到高耗能工厂，或通过通量网络外送余电。注意接收端与本地电网的容量。");
                    GuideFooter("查看轨道工程", "industry", 4);
                    break;
            }
        }

        static void StarterLayout()
        {
            Box(new Rect(439, 217, 817, 123), Bg);
            Text(new Rect(455, 222, 512, 29), "起点示意   /   沿 X 轴，从铁矿铺到铜矿", 15, Muted);
            Box(new Rect(503, 281, 691, 3), Edge);
            for (int i = -4; i <= 4; i++)
            {
                float x = 848 + i * 86;
                string id = i == 0 ? "generator" : Mathf.Abs(i) == 4 ? "miner" : "cable";
                string name = i == 0 ? "发电机" : i == -4 ? "铁矿上方" : i == 4 ? "铜矿上方" : "线缆";
                Icon(new Rect(x - 20, 260, 40, 40), id);
                Text(new Rect(x - 43, 303, 86, 28), name, 14, id == "cable" ? Muted : Accent, Mid);
            }
        }

        static void FieldStep(float y, string icon, string title, string first, string second)
        {
            Box(new Rect(439, y + 5, 53, 53), Bg);
            Icon(new Rect(449, y + 15, 33, 33), icon);
            Text(new Rect(509, y, 746, 28), title, 18, Ink, Left, true);
            Text(new Rect(509, y + 31, 746, 24), first, 16, Muted);
            Text(new Rect(509, y + 55, 746, 24), second, 16, Muted);
        }

        void GuideFooter(string title, string destination, int tab = 0)
        {
            Box(new Rect(439, 671, 817, 1), Edge);
            if (Btn(new Rect(439, 686, 217, 40), title, true))
            {
                if (destination == "upgrade") OpenUpgrade(null, tab);
                else
                {
                    Open(destination);
                    if (destination == "industry") plantTab = tab;
                }
            }
            if (Btn(new Rect(970, 686, 136, 40), "上一页", false, helpTab > 0)) helpTab--;
            if (Btn(new Rect(1118, 686, 138, 40), "下一页", false, helpTab < FieldChapters.Length - 1)) helpTab++;
        }

        void DrawShortcutList()
        {
            for (int i = 0; i < Bindings.Length; i++)
            {
                float y = 213 + i * 25.6f;
                if (i % 2 == 0) Box(new Rect(439, y, 348, 25.6f), Bg);
                Text(new Rect(449, y, 158, 25.6f), PanelKey(i), 15, Accent, Left, true);
                Text(new Rect(613, y, 162, 25.6f), Bindings[i], 15);
            }
            for (int i = 0; i < QuickKeys.Length; i++)
            {
                float y = 213 + i * 23.4f;
                if (i % 2 == 0) Box(new Rect(805, y, 451, 23.4f), Bg);
                Text(new Rect(817, y, 154, 23.4f), QuickKeys[i], 15, Accent, Left, true);
                Text(new Rect(973, y, 274, 23.4f), QuickActions[i], 15);
            }
            Text(new Rect(810, 655, 444, 30), "左侧快捷键可在选项中修改。", 15, Muted);
            if (Btn(new Rect(810, 687, 213, 39), "回到开局指引")) helpTab = 0;
            if (Btn(new Rect(1035, 687, 219, 39), "下一页    勘探与钻位")) helpTab++;
        }

        void Victory()
        {
            bool star=F.space.complete;
            Window(296, 99, 848, 612, star?"恒星环闭合":"聚能核心交付", game.name + "    /    " + (F.creative ? "创造模式" : F.classic ? "经典生存" : "工业生存"));
            float t = Time.unscaledTime;
            const float ox = 720, oy = 276;
            // A ring of moving power cells echoes the generator status marks.
            for (int i = 0; i < 32; i++)
            {
                float phi = i * Mathf.PI / 16;
                float k = (Mathf.Sin(t * 3f - phi * 2) + 1) * .5f;
                float x = ox + Mathf.Sin(phi) * 82, y = oy - Mathf.Cos(phi) * 82;
                float w = i % 4 == 0 ? 9 : 6;
                Box(new Rect(x - w / 2, y - w / 2, w, w), Color.Lerp(Edge, i % 4 == 0 ? Gold : Accent, .22f + k * .78f));
            }
            for (int sideIndex = -1; sideIndex <= 1; sideIndex += 2)
                for (int i = 0; i < 18; i++)
                {
                    float x = ox + sideIndex * (117 + 13 * i);
                    float k = (1 + Mathf.Cos(t * 3 - i * .4f)) * .5f;
                    float high = 7f + 21f * k;
                    Box(new Rect(x - 3, oy - high / 2, 6, high), Color.Lerp(Edge, Accent, .75f * k));
                }
            if(star)Icon(new Rect(ox-64,oy-64,128,128),"helios_mark");
            else Icon(new Rect(ox-48,oy-48,96,96),"core");
            Text(new Rect(328, 369, 784, 57), star?"能量全满！":"聚能工程完成", 39, Ink, Mid, true);
            Text(new Rect(333, 436, 774, 33), star?"八个扇区全部并网，恒星能源中枢已获得 100 MW 发电能力。":"第一枚聚能核心已入库。工业委托已开放，按 I 查看通往恒星环的工程路线。", 18, Muted, Mid);
            VictoryStat(330, "工厂运行时长", TimeText(F.ticks));
            if(star)VictoryStat(594,"运载发射",F.space.launches+" 次");
            else VictoryStat(594, "已安装设备", F.machines.Count.ToString());
            VictoryStat(858, "完成工单", F.completed.ToString());
            if(star){
                if(Btn(new Rect(330,607,376,49),"回顾工程路线",false,true,17))Open("road");
                if(Btn(new Rect(728,607,382,49),"继续建设",true,true,18))Open("");
                Text(new Rect(328,664,784,30),$"太阳帆 {F.space.sails} 张    ·    恒星框架 {F.space.frames} 组    ·    采矿返航 {F.space.returnTrips} 次    ·    成果 {F.CompletedProjects} / {Factory.Projects.Length}",15,Muted,Mid);
                return;
            }
            bool claimed = F.Claimed("finish");
            if (Btn(new Rect(330, 607, 376, 49), claimed ? "查看工程路线" : "领取核心奖励", false, true, 17))
            {
                if (claimed) Open("road");
                else
                {
                    string error = F.Claim("finish");
                    if (string.IsNullOrEmpty(error))
                    {
                        if (Tracked == "finish") Tracked = "";
                        Toast("核心奖励已存入共享库存");
                        Save(false);
                    }
                    else Toast(error, true);
                }
            }
            if (Btn(new Rect(728, 607, 382, 49), "继续建设", true, true, 18)) Open("");
            Text(new Rect(330, 663, 780, 30), claimed ? "工业委托已开放，返回工厂后可继续挑战。" : "也可以稍后从任务书领取奖励。", 14, Muted, Mid);
        }

        static void VictoryStat(float x, string key, string value)
        {
            Box(new Rect(x, 493, 252, 86), Panel);
            Text(new Rect(x, 502, 252, 25), key, 15, Muted, Mid);
            Text(new Rect(x, 527, 252, 44), value, 24, Accent, Mid, true);
        }
    }
}
