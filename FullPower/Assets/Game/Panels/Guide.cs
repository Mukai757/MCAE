using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class GameApp
    {
        int helpTab;
        static readonly string[] FieldChapters =
        {
            "第一条生产线", "制作与研究", "样板与工单", "电网与补货",
            "立体开采", "地图与蓝图", "聚能工程", "工业委托", "操作速查"
        };
        static readonly string[] FieldIcons =
        {
            "miner", "motor", "pattern", "controller", "iron_pickaxe", "map", "core", "chest_face", "knowledge_book"
        };
        static readonly string[] QuickKeys =
        {
            "W A S D", "鼠标中键拖动", "滚轮", "Ctrl + 滚轮", "Shift + 滚轮",
            "左键", "右键", "Ctrl + 左键", "1 ～ 9", "Shift + 左键", "F5", "F1", "F2", "F11", "Esc"
        };
        static readonly string[] QuickActions =
        {
            "移动镜头，按住 Shift 加速", "拖动视点", "以鼠标为中心缩放", "调整俯角，侧视时移动切片",
            "调整可见层高", "采集、放置或检查设备", "取消放置，空手可检查设备", "快速拆除单格", "选取或收起快捷栏工具",
            "俯视时在设备顶面叠放", "在主世界快速保存", "隐藏或显示主界面", "保存游戏截图", "切换全屏", "关闭窗口、取消操作或暂停"
        };

        void Guide()
        {
            Window(132, 45, 1176, 720, "工厂指南", "按 Esc 返回工厂");
            const float left = 156, top = 132, span = 235;
            for (int i = 0; i < FieldChapters.Length; i++)
            {
                Rect r = new Rect(left, top + i * 61, span, 54);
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
                    StarterLayout();
                    FieldStep(358, "miner", "先放机器，再连电",
                        "初始快捷栏 1 是发电机，2 是采矿机。起点左边是铁矿，右边是铜矿。",
                        "在两处矿石上各放一台采矿机，确保底座正对矿石。");
                    FieldStep(461, "cable", "让矿机持续运行",
                        "在两矿之间放发电机。按 4 选线缆，依次点两台矿机，或直接拖线。",
                        "设备上、下、左、右、前、后六面都能导电，斜角相碰无法连接。");
                    FieldStep(564, "furnace", "熔炼出第一批金属",
                        "把电炉放在发电机旁，电炉会轮换提炼矿石。按 " + PanelKey(4) + " 查看任务并领取奖励。",
                        "误挖的矿石可从建筑目录铺回地上，再把采矿机装上去。");
                    GuideFooter("打开建筑目录", "build");
                    break;
                case 1:
                    FieldStep(219, "chest_face", "整个世界共用库存",
                        "矿机和电炉的产品会直接入库。按 " + PanelKey(1) + " 查找库存和生产去向。",
                        "同一世界的机器可以共用物料，不同世界的库存彼此独立。");
                    FieldStep(328, "motor", "手工制作第一个驱动器",
                        "按 " + PanelKey(2) + " 打开制作。用 1 铁锭做 1 铁板、1 铜锭做 2 铜线，再做驱动器。",
                        "点「展开配方链」可追溯所需原矿，切换「抵扣库存」查看缺口。");
                    FieldStep(437, "assembler", "投入研究，交给机器",
                        "按 " + PanelKey(5) + " 打开研究，投入 1 个驱动器研究自动派工。",
                        "再用 6 铁锭和 3 铜锭手工制作装配机与合成终端，把两台设备接入同一电网。");
                    FieldStep(546, "book", "在任务书里领取样板",
                        "任务会回溯已有的生产记录。自动派工完成后，找到「自动化的起点」领取 4 个空白样板。",
                        "后续也可用铁板和铜线制作样板。创造模式已开放全部技术。");
                    GuideFooter("打开手工制作", "craft");
                    break;
                case 2:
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
                case 3:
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
                case 4:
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
                        "保留金框矿石，空手挖开正上方一格放矿机，挖开隔壁一格放发电机。");
                    GuideFooter("查看地图", "map");
                    break;
                case 5:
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
                case 6:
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
                case 7:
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
                case 8:
                    DrawShortcutList();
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

        void GuideFooter(string title, string destination)
        {
            Box(new Rect(439, 671, 817, 1), Edge);
            if (Btn(new Rect(439, 686, 217, 40), title, true)) Open(destination);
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
                float y = 213 + i * 28.4f;
                if (i % 2 == 0) Box(new Rect(805, y, 451, 28.4f), Bg);
                Text(new Rect(817, y, 154, 28.4f), QuickKeys[i], 15, Accent, Left, true);
                Text(new Rect(973, y, 274, 28.4f), QuickActions[i], 15);
            }
            Text(new Rect(810, 650, 444, 36), "左侧快捷键可在选项中修改。", 15, Muted);
            if (Btn(new Rect(810, 687, 444, 39), "回到第一条生产线")) helpTab = 0;
        }

        void Victory()
        {
            Window(296, 99, 848, 612, "聚能工程完成", game.name + "    /    " + (F.creative ? "创造模式" : "标准模式"));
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
            Icon(new Rect(ox - 48, oy - 48, 96, 96), "core");
            Text(new Rect(328, 369, 784, 57), "能量全满！", 39, Ink, Mid, true);
            Text(new Rect(333, 436, 774, 33), "第一枚聚能核心已入库。你可以继续建设这座工厂。", 18, Muted, Mid);
            VictoryStat(330, "工厂运行时长", TimeText(F.ticks));
            VictoryStat(594, "已安装设备", F.machines.Count.ToString());
            VictoryStat(858, "完成工单", F.completed.ToString());
            bool claimed = F.Claimed("finish");
            if (Btn(new Rect(330, 607, 376, 49), claimed ? "查看任务书" : "领取终章奖励", false, true, 17))
            {
                if (claimed) Open("quests");
                else
                {
                    string error = F.Claim("finish");
                    if (string.IsNullOrEmpty(error))
                    {
                        if (Tracked == "finish") Tracked = "";
                        Toast("终章奖励已存入共享库存");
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
