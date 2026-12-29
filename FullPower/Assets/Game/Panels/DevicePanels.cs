using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class Panels
    {
        static readonly string[] DeviceFilters = { "全部", "本电网", "同类", "异常" };
        static readonly string[] RecipeFilters = { "全部配方", "已登记", "未登记" };
        readonly PanelScroll deviceScroll = new PanelScroll(), recipeScroll = new PanelScroll();
        readonly List<Machine> devices = new List<Machine>();
        readonly List<Recipe> machineRecipes = new List<Recipe>();
        string deviceQuery = "", recipeFocus, targetText;
        int targetDevice = -1;
        int deviceFilter, recipeFilter;

        void ToMachine(Machine target, string recipe = null)
        {
            deviceFilter = 0;
            recipeFilter = 0;
            recipeFocus = recipe;
            deviceQuery = "";
            Go("machine", target);
        }

        static string Coords(Machine m) => $"X {m.x}   Y {m.y}   Z {m.z}";
        static bool Fault(Machine m) =>
            !m.online || m.rate < 1 || !m.connected && (m.patterns.Count > 0 || m.id == "cpu" || m.id == "controller");

        void DeviceList(Machine target)
        {
            string query = Search(PadX, Top + 16, PadW, deviceQuery, "按设备名称或编号搜索");
            int filter = Strip(new Rect(PadX, Top + 62, PadW, 34), deviceFilter, DeviceFilters);
            if (query != deviceQuery || filter != deviceFilter)
            {
                deviceQuery = query;
                deviceFilter = filter;
                deviceScroll.Reset();
            }
            devices.Clear();
            int selected = -1;
            foreach (var m in F.machines)
            {
                if (filter == 1 && (m.grid == 0 || m.grid != target.grid) ||
                    filter == 2 && m.id != target.id || filter == 3 && !Fault(m)) continue;
                if (query != "" && !Match(Name(m.id), query) && !Match("#" + m.uid, query) && !Match(m.id, query)) continue;
                if (m == target) selected = devices.Count;
                devices.Add(m);
            }
            Rect area = new Rect(PadX, Top + 109, PadW, Height - 157);
            Text(new Rect(PadX, Bottom - 43, PadW, 34), $"筛选结果   {devices.Count} / {F.machines.Count} 台", 14, Muted);
            if (devices.Count == 0)
            {
                Empty(area, "没有符合条件的设备", filter == 3 ? "可以切回全部设备查看各电网运行情况。" : "切换分类或清空搜索。");
                return;
            }
            const float pitch = 60;
            if (entering) deviceScroll.Reveal(selected, pitch, area.height);
            deviceScroll.Begin(area, devices.Count * pitch - 6, Bg, Accent);
            int last = deviceScroll.Last(pitch, devices.Count);
            for (int i = deviceScroll.First(pitch); i < last; i++)
            {
                var m = devices[i];
                Color tone = !m.enabled ? Muted : Fault(m) ? Gold : m.active ? Accent : Ink;
                var row = new Rect(0, deviceScroll.Y(i, pitch), deviceScroll.Width, pitch - 6);
                string state = m.status != null && m.status.Length > 7 ? m.status.Substring(0, 6) + "…" : m.status;
                if (ListItem(row, m == target, m.id, Name(m.id) + "   #" + m.uid, Coords(m), state, tone, m.status + "   /   " + (m.grid > 0 ? "电网 #" + m.grid : "未接入")))
                {
                    recipeFocus = null;
                    recipeFilter = 0;
                    Go("machine", m);
                }
            }
            deviceScroll.End();
        }

        void DrawMachine(Machine m)
        {
            Split();
            if (m == null || F.At(m.x, m.y, m.z) != m)
            {
                Empty(new Rect(L, Top, Width, Height), "找不到设备", "这台设备已拆除。可从建造页重新放置。");
                return;
            }
            DeviceList(m);
            bool station = m.id == "assembler" || m.id == "furnace";
            bool production = station || m.id == "miner";
            Color tone = !m.enabled ? Muted : Fault(m) ? Gold : Accent;
            Icon(new Rect(DX, Top + 20, 48, 48), m.id);
            Text(new Rect(DX + 64, Top + 15, 306, 30), Name(m.id) + "   #" + m.uid, 22, Ink, TextAnchor.MiddleLeft, true);
            Text(new Rect(DX + 64, Top + 45, 380, 24), Coords(m) + (m.grid > 0 ? "     /     电网 " + m.grid : "     /     未接入"), 14, Muted);
            string tag = m.status ?? "";
            if (tag.Length < 14) Badge(DX + DW - 202, Top + 24, 202, tag, tone, 34);
            else Text(new Rect(DX + DW - 252, Top + 14, 252, 54), tag, 15, tone, TextAnchor.MiddleRight, true, true);
            const float span = (DW + 8) / 3;
            Metric(DX, Top + 84, span - 8, "电网供给 / 需求  (kW)", m.supply + " / " + m.demand, m.rate < 1 ? Gold : Accent);
            Metric(DX + span, Top + 84, span - 8, "频道占用 / 容量", m.channels + " / " + m.channelLimit, !m.connected && m.terminal ? Gold : Blue);
            if (production) DrawTarget(m, DX + 2 * span, Top + 84, span - 8);
            else Metric(DX + 2 * span, Top + 84, span - 8, "电网并行工单位", m.cpus.ToString());
            if (production)
            {
                string work = m.id == "miner" ? Name(m.ore) : m.product != "" ? Name(m.product) : Mode(m.selected);
                string source = m.job != 0 ? "工单 #" + m.job : m.id == "miner" ? "开采" : "常驻";
                Text(new Rect(DX, Top + 161, DW - 323, 29), source + "    /    " + work, 16, Ink, TextAnchor.MiddleLeft, true);
                Text(new Rect(DX + DW - 323, Top + 161, 323, 29), "利用率 " + m.utilization.ToString("P0") + "    ·    产出 " + Num(m.made) + "    ·    " + m.progress.ToString("P0"), 15, tone, TextAnchor.MiddleRight);
                Bar(new Rect(DX, Top + 194, DW, 6), m.progress, tone);
            }
            if (station) DrawPrograms(m);
            else DrawNetwork(m);
            Divider(DX, Bottom - 79, DW);
            float y = Bottom - 64;
            if (Btn(new Rect(DX, y, 116, 42), m.enabled ? "关闭设备" : "开启设备", !m.enabled, true, 15, "关闭后设备停止工作，也不再传导电力和信号"))
                Feedback(F.Toggle(m), m.enabled ? "设备已开启" : "设备已关闭");
            if (Btn(new Rect(DX + 126, y, 124, 42), "旋转  " + (90 * m.rot) + "°", false, true, 15))
                Feedback(F.Rotate(m), "已旋转设备");
            if (Btn(new Rect(DX + 260, y, 149, 42), "定位到地图", false, true, 15)) app.Focus(m);
            if (Btn(new Rect(DX + DW - 192, y, 192, 42), m.job > 0 ? "查看工单  #" + m.job : "打开合成终端", true, true, 16))
            {
                if (m.job > 0) ShowOrder(m.job);
                else Go("terminal");
            }
        }

        static string Mode(string id) => id == "*" ? "轮换加工" : string.IsNullOrEmpty(id) ? "仅执行工单" : Name(id);

        void DrawTarget(Machine m, float x, float y, float width)
        {
            if (entering || targetDevice != m.uid)
            {
                targetText = m.target.ToString();
                targetDevice = m.uid;
            }
            Rect r = new Rect(x, y, width, 68);
            Box(r, Bg);
            Text(new Rect(x + 10, y + 3, width - 20, 22), "补货目标   ·   0 不限", 14, Muted);
            const string hint = "每种产物的可用库存低于目标时才会开始下一批。\n设为 0 不限产量，自动工单始终优先。";
            if (Hover(r)) Tip(hint);
            targetText = UI.Input(new Rect(x + 9, y + 28, width - 88, 32), targetText, "0", 6);
            bool valid = int.TryParse(targetText, out int n) && n >= 0 && n <= 999999;
            if (Btn(new Rect(x + width - 73, y + 28, 64, 32), valid && n == m.target ? "生效中" : "设置", false, valid && n != m.target, 14, valid ? hint : "请输入 0 到 999999 的整数"))
            {
                Feedback(F.SetTarget(m, n), n > 0 ? "补货目标已设为 " + n : "已取消库存上限");
                targetText = m.target.ToString();
            }
        }

        void DrawPrograms(Machine m)
        {
            const float top = Top + 214;
            Text(new Rect(DX, top, 285, 34), "空闲时   " + Mode(m.selected), 15, Ink);
            if (Btn(new Rect(DX + DW - 309, top, 148, 34), "只执行工单", false, m.selected != "", 14, "关闭常驻生产，只处理自动化工单"))
                Feedback(F.SetRecipe(m, ""), "已关闭常驻生产");
            if (Btn(new Rect(DX + DW - 150, top, 150, 34), "轮换加工", false, m.selected != "*", 14, "按配方轮换消耗共享库存，工单优先"))
                Feedback(F.SetRecipe(m, "*"), "已启用轮换加工");
            var filters = new Rect(DX, top + 44, 302, 34);
            int next = Strip(filters, recipeFilter, RecipeFilters);
            if (recipeFilter != next) { recipeScroll.Reset(); recipeFocus = null; }
            recipeFilter = next;
            Text(new Rect(DX + 310, top + 44, 174, 34), "已登记 " + m.patterns.Count + "   空白 " + F.Count("pattern"), 14, Muted, TextAnchor.MiddleCenter);
            bool unlocked = F.HasTech("automation");
            if (Btn(new Rect(DX + DW - 155, top + 44, 155, 34), unlocked ? "制作空白样板" : "解锁自动派工", false, true, 14))
            {
                if (unlocked) ToRecipe("pattern");
                else ToTech("automation");
            }
            machineRecipes.Clear();
            int reveal = -1;
            foreach (Recipe r in Catalog.Recipes)
            {
                if (r.machine != m.id) continue;
                if (recipeFilter > 0 && m.patterns.Contains(r.id) != (recipeFilter == 1)) continue;
                if (r.id == recipeFocus || string.IsNullOrEmpty(recipeFocus) && m.selected == r.id) reveal = machineRecipes.Count;
                machineRecipes.Add(r);
            }
            Rect area = new Rect(DX, top + 88, DW, 164);
            if (machineRecipes.Count == 0)
            {
                Empty(area, "没有符合条件的配方", "在全部配方中登记样板，设备就能接收匹配的工单。");
                return;
            }
            const float pitch = 55;
            if (entering)
            {
                recipeScroll.Reset();
                recipeScroll.Reveal(reveal, pitch, area.height);
            }
            recipeScroll.Begin(area, machineRecipes.Count * pitch - 5, Bg, Accent);
            int last = recipeScroll.Last(pitch, machineRecipes.Count);
            bool canPattern = F.CanPattern(m);
            for (int i = recipeScroll.First(pitch); i < last; i++)
            {
                Recipe r = machineRecipes[i];
                bool registered = m.patterns.Contains(r.id);
                bool chosen = m.selected == r.id;
                bool locked = !F.Unlocked(r.id);
                float y = recipeScroll.Y(i, pitch);
                float w = recipeScroll.Width;
                var row = new Rect(0, y, w, 50);
                Box(row, chosen ? Tint(Accent) : r.id == recipeFocus ? Tint(Blue) : Bg);
                Icon(new Rect(11, y + 10, 30, 30), r.id);
                Text(new Rect(53, y + 3, w - 327, 25), r.name, 16, chosen ? Accent : Ink, TextAnchor.MiddleLeft, true);
                Text(new Rect(53, y + 27, w - 328, 20), locked ? "待研究   " + Name(r.tech) : $"{r.count} 件 / 批    ·    基础耗时 {r.seconds:0.#} 秒", 14, locked ? Gold : Muted);
                if (Hit(new Rect(0, y, w - 284, 50), true, "点击查看材料清单")) ToRecipe(r.id);
                if (locked)
                {
                    if (Btn(new Rect(w - 140, y + 8, 130, 34), "查看研究", false, true, 14)) ToTech(r.tech);
                    continue;
                }
                if (Btn(new Rect(w - 280, y + 8, 130, 34), chosen ? "停止常驻" : "持续生产", false, true, 14, chosen ? "只执行工单" : "持续从共享库存取料，工单优先"))
                {
                    recipeFocus = r.id;
                    Feedback(F.SetRecipe(m, chosen ? "" : r.id), chosen ? "常驻生产已停止" : "常驻生产   " + r.name);
                }
                string help = !canPattern ? "需要研究自动派工" : registered ? "取消登记，返还一张空白样板" : "登记将消耗一张空白样板，接通终端后可自动接单";
                if (Btn(new Rect(w - 140, y + 8, 130, 34), registered ? "取回样板" : "登记样板", registered, canPattern, 14, help))
                {
                    recipeFocus = r.id;
                    Feedback(F.TogglePattern(m, r.id), registered ? "已取回样板" : "已登记   " + r.name);
                }
            }
            recipeScroll.End();
        }

        void DrawNetwork(Machine m)
        {
            bool miner = m.id == "miner";
            float y = miner ? Top + 224 : Top + 177;
            string info = Catalog.Item(m.id)?.desc ?? "";
            if (miner) info = (m.deepSeam ? "原生深矿    ·    " : "普通矿脉    ·    ") + "每批 " + (1+(F.HasTech("extraction")?1:0)+(m.deepSeam?1:0)) + " 份。满功率每 2.5 秒一批。" +
                (m.deepSeam ? "产出同时计入深层勘探记录。" : "在地图中查找 Y 32 及以下的原生富矿。");
            if (m.id == "generator" && m.capacity > 80) info = $"储能技术升级后，额定发电功率提高到 {m.capacity} kW。";
            Text(new Rect(DX, y, DW, 54), info, 16, Ink, TextAnchor.UpperLeft, false, true);
            const float span = (DW + 8) / 3;
            Metric(DX, y + 61, span - 8, m.id == "generator" ? "额定供电" : "本机功率", (m.id == "generator" ? m.capacity : m.power) + " kW");
            Metric(DX + span, y + 61, span - 8, "供电比例", m.rate.ToString("P0"), m.rate >= 1 ? Accent : Gold);
            Metric(DX + 2 * span, y + 61, span - 8, "合成网络", m.connected ? "已连接" : m.terminal ? "频道不足" : "未连接", m.connected ? Accent : Muted);
            string note = !m.enabled ? "该设备已关闭，打开后会重新连接相邻设备。" :
                m.supply == 0 ? "当前电网没有供电。相邻放置发电机，或用线缆接到运行中的电网。" :
                m.rate < 1 ? "电力不足，同一电网内的设备会按供电比例降速。添加发电机可恢复产能。" :
                !m.terminal ? "当前电网没有自动派工能力。接入合成终端与已登记样板的机器后即可下单。" :
                m.channels >= m.channelLimit ? "当前网段的频道已用满。增加频道控制器可让更多装配机或 CPU 同时工作。" :
                "终端自带一个工单位和四个频道。有样板的设备与合成 CPU 分别占用一个频道。";
            Text(new Rect(DX, y + 146, DW, 54), note, 15, Muted, TextAnchor.UpperLeft, false, true);
            if (Btn(new Rect(DX, Bottom - 141, 165, 39), "查看生产统计", false, true, 15))
            {
                ToStats(miner ? m.ore : m.id);
            }
            string choice = m.rate < 1f ? "generator" : !m.terminal ? "terminal" : m.channels >= m.channelLimit ? "controller" : "cpu";
            if (Btn(new Rect(DX + 176, Bottom - 141, 185, 39), "建造" + Name(choice), false, true, 15)) ToBuild(choice);
        }
    }
}
