using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class Panels
    {
        static readonly string[] StatViews = { "物料收支", "设备利用率", "供电与频道" };
        readonly PanelScroll statsScroll = new PanelScroll();
        readonly List<Machine> statsMachines = new List<Machine>();
        readonly HashSet<int> statsGrids = new HashSet<int>();
        int statsTab;

        void ToStats(string id)
        {
            report.Select(id);
            statsTab = 0;
            Go("stats");
        }

        void DrawStats()
        {
            Split();
            int next = Strip(new Rect(PadX, Top + 16, PadW, 36), statsTab, StatViews);
            if (next != statsTab) statsScroll.Reset();
            statsTab = next;
            if (statsTab != 0)
            {
                DrawFleet(statsTab == 2);
                return;
            }
            ItemDef item = Browser(report, Source.Stats, Top + 66);
            if (item == null)
            {
                Empty(new Rect(RightX, Top, RightWidth, Height), "没有可显示的物料", "选择全部查看物料清单。");
                return;
            }
            string id = item.id;
            int output = F.Recent(id), input = F.Recent(id, true);
            int diff = output - input;
            Icon(new Rect(DX, Top + 19, 46, 46), id);
            Text(new Rect(DX + 62, Top + 16, 270, 29), Name(id), 21, Ink, TextAnchor.MiddleLeft, true);
            Text(new Rect(DX + 62, Top + 45, 380, 22), "可用库存   " + Num(F.Count(id)) + "     /     已预留   " + Num(F.Reserved(id)), 14, Muted);
            Badge(DX + DW - 144, Top + 23, 144, "每 5 秒一档", Blue);
            const float sw = (DW - 16) / 3;
            Metric(DX, Top + 83, sw, "近 60 秒产出", "+" + Num(output), Accent);
            Metric(DX + sw + 8, Top + 83, sw, "近 60 秒消耗", "−" + Num(input), Gold);
            Metric(DX + 2 * (sw + 8), Top + 83, sw, "净产出", (diff > 0 ? "+" : "") + Num(diff), diff >= 0 ? Ink : Red);
            Rect chart = new Rect(DX, Top + 167, DW, 236);
            Histogram(chart, id);
            Label(DX, Top + 419, DW, $"累计产出   {Num(F.Made(id))}      /      累计消耗   {Num(F.Used(id))}");
            Text(new Rect(DX, Top + 446, DW, 24), "仅统计生产与加工的物料流动。建造、拆除、科研和任务奖励不会计入。", 14, Muted);
            Divider(DX, Bottom - 79, DW);
            var recipe = Catalog.Recipe(id);
            if (recipe != null)
            {
                if (Btn(new Rect(DX, Bottom - 64, 156, 42), "查看配方")) ToRecipe(id);
                if (Btn(new Rect(DX + 168, Bottom - 64, 156, 42), "发起工单")) ToOrder(id);
            }
            string device = recipe != null ? recipe.machine : Catalog.IsOre(id) ? "miner" : "";
            if (device == "")
            {
                if (Btn(new Rect(DX + DW - 182, Bottom - 64, 182, 42), "打开建筑目录", true)) ToBuild(id);
            }
            else
            {
                Machine m = null;
                foreach (var x in F.machines)
                {
                    if (x.id != device) continue;
                    if (x.ore == id || x.selected == id || x.product == id || x.patterns.Contains(id)) { m = x; break; }
                    if (x.id != "miner" && m == null) m = x;
                }
                if (Btn(new Rect(DX + DW - 182, Bottom - 64, 182, 42), (m == null ? "建造" : "检查") + Name(device), true))
                {
                    if (m == null) ToBuild(device); else ToMachine(m, id);
                }
            }
        }

        void Histogram(Rect area, string id)
        {
            Box(area, Bg);
            Label(area.x + 15, area.y + 10, 228, "最近 12 档   /   件", Ink);
            Box(new Rect(area.xMax - 163, area.y + 17, 10, 10), Accent);
            Text(new Rect(area.xMax - 145, area.y + 10, 60, 24), "产出", 14);
            Box(new Rect(area.xMax - 87, area.y + 17, 10, 10), Gold);
            Text(new Rect(area.xMax - 69, area.y + 10, 60, 24), "消耗", 14);
            int peak = 0;
            for (int i = 0; i < 12; i++) peak = Math.Max(peak, Math.Max(F.Bucket(id, i), F.Bucket(id, i, true)));
            if (peak == 0)
            {
                Empty(new Rect(area.x, area.y + 32, area.width, area.height - 32), "最近没有收支记录", "开动设备或手工制作后，这里将显示每档的产出和消耗。");
                return;
            }
            float x = area.x + 73, y = area.y + 57, width = area.width - 91, height = area.height - 98;
            int step = Math.Max(1, Mathf.CeilToInt(peak / 3f));
            float limit = step * 3;
            for (int line = 0; line <= 3; line++)
            {
                float yy = y + height * (3 - line) / 3f;
                Divider(x, yy, width);
                Text(new Rect(area.x + 2, yy - 10, 62, 20), Num(step * line), 13, Muted, TextAnchor.MiddleRight);
            }
            float pitch = width / 12f;
            for (int i = 0; i < 12; i++)
            {
                int age = 11 - i;
                int made = F.Bucket(id, age), spent = F.Bucket(id, age, true);
                float center = x + pitch * (i + .5f), half = pitch * .26f;
                Rect hover = new Rect(center - pitch * .5f, y - 7, pitch, height + 32);
                string label = age == 0 ? "当前" : "−" + age * 5 + "s";
                if (Hover(hover))
                {
                    Box(hover, A(Blue, .1f));
                    Tip((age == 0 ? "当前采样档" : "前 " + age + " 档") + "   ·   产出 " + made + "   /   消耗 " + spent);
                }
                float a = height * made / limit, b = height * spent / limit;
                if (made > 0) Box(new Rect(center - half - 1, y + height - a, half, a), Accent);
                if (spent > 0) Box(new Rect(center + 1, y + height - b, half, b), Gold);
                if ((age & 1) != 0 && age != 11) continue;
                Text(new Rect(center - pitch * .5f, y + height + 7, pitch, 24), label, 13, Muted, TextAnchor.MiddleCenter);
            }
        }

        void DrawFleet(bool grids)
        {
            statsMachines.Clear();
            statsGrids.Clear();
            int stopped = 0, running = 0, offline = 0;
            float util = 0;
            foreach (Machine m in F.machines)
            {
                if (!m.online) offline++;
                if (grids)
                {
                    if (m.grid < 1 || !statsGrids.Add(m.grid)) continue;
                    if (m.rate < 1f) stopped++;
                }
                else
                {
                    if (m.id != "miner" && m.id != "furnace" && m.id != "assembler") continue;
                    util += m.utilization;
                    if (m.active) running++; else stopped++;
                }
                statsMachines.Add(m);
            }
            Label(PadX, Top + 74, PadW, grids ? "全图电网" : "生产设备", Ink);
            if (grids)
            {
                Metric(PadX, Top + 111, PadW, "全部电网供需  (kW)", F.supply + " / " + F.demand, F.supply < F.demand ? Gold : Accent);
                Metric(PadX, Top + 188, PadW, "频道占用 / 总容量", F.channels + " / " + F.channelLimit, Blue);
                Metric(PadX, Top + 265, PadW, "并行工单位 / 进行中工单", F.cpus + " / " + F.orders.Count);
                Metric(PadX, Top + 342, PadW, "未供电或关闭的设备", Num(offline), offline > 0 ? Gold : Ink);
            }
            else
            {
                Metric(PadX, Top + 111, PadW, "正在生产 / 生产设备总数", running + " / " + statsMachines.Count, Accent);
                Metric(PadX, Top + 188, PadW, "平均利用率", statsMachines.Count > 0 ? (util / statsMachines.Count).ToString("P1") : "—");
                Metric(PadX, Top + 265, PadW, "没有生产的设备", Num(stopped), stopped > 0 ? Gold : Ink);
                Metric(PadX, Top + 342, PadW, "完成的递归工单", Num(F.completed), Blue);
            }
            Text(new Rect(PadX, Top + 430, PadW, 100), grids ?
                "电力按相连的电网分配。即使总发电量充足，局部电网也可能缺电。点击右侧电网可以检查其中的设备。" :
                "利用率计算设备从放置到现在，实际加工时间占总运行时间的比例。点击设备可以查看原因或调整生产配置。", 15, Muted, TextAnchor.UpperLeft, false, true);
            Text(new Rect(DX, Top + 18, DW - 170, 34), grids ? "各电网运行情况" : "生产设备明细", 20, Ink, TextAnchor.MiddleLeft, true);
            Text(new Rect(DX + DW - 170, Top + 18, 170, 34), grids ? "供电不足   " + stopped + " 网" : statsMachines.Count + " 台设备", 15, grids && stopped > 0 ? Gold : Muted, TextAnchor.MiddleRight);
            Divider(DX, Top + 64, DW);
            Rect area = new Rect(DX, Top + 79, DW, Height - 100);
            if (statsMachines.Count == 0)
            {
                Empty(area, grids ? "没有启用的电网" : "还没有生产设备", "打开建筑目录放置发电机和采矿机，接通电源后这里会实时更新。");
                if (Btn(new Rect(area.center.x - 96, area.center.y + 53, 192, 41), "打开建筑目录", true)) ToBuild(grids ? "generator" : "miner");
                return;
            }
            const float pitch = 69;
            statsScroll.Begin(area, statsMachines.Count * pitch - 6, Bg, Accent);
            int last = statsScroll.Last(pitch, statsMachines.Count);
            for (int i = statsScroll.First(pitch); i < last; i++)
            {
                Machine item = statsMachines[i];
                float w = statsScroll.Width;
                Rect row = new Rect(0, statsScroll.Y(i, pitch), w, pitch - 6);
                Box(row, Hover(row) ? Raised : Bg);
                Icon(new Rect(10, row.y + 14, 33, 33), grids ? "generator" : item.id);
                string name = grids ? "电网 #" + item.grid : Name(item.id) + " #" + item.uid;
                string desc = grids ? $"供需 {item.supply} / {item.demand} kW    ·    频道 {item.channels} / {item.channelLimit}" : Coords(item) + "    ·   " + item.status;
                float value = grids ? item.rate : item.utilization;
                Color color = value < .7f ? Gold : Accent;
                Text(new Rect(56, row.y + 5, w - 248, 24), name, 16, Ink, TextAnchor.MiddleLeft, true);
                Text(new Rect(56, row.y + 31, w - 248, 23), desc, 14, Muted);
                Text(new Rect(w - 181, row.y + 8, 165, 22), (grids ? "供电率   " : "利用率   ") + value.ToString("P0"), 14, color, TextAnchor.MiddleRight);
                Bar(new Rect(w - 181, row.y + 39, 165, 6), value, color);
                if (Hit(row, true, grids ? "查看此电网的设备" : "检查这台设备"))
                {
                    ToMachine(item);
                    if (grids) deviceFilter = 1;
                }
            }
            statsScroll.End();
        }
    }
}
