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
        string deviceQuery = "", recipeQuery = "", recipeFocus, targetText;
        int targetDevice = -1;
        int deviceFilter, recipeFilter, bayFocus;
        int requestedBay = -1;
        Machine focusMachine;
        const float DeviceListW = 310, DeviceX = L + DeviceListW + 28, DeviceW = R - 16 - DeviceX;

        void ToMachine(Machine target, string recipe = null, int bay = -1)
        {
            deviceFilter = 0;
            recipeFilter = 0;
            recipeFocus = recipe;
            requestedBay = bay;
            focusMachine = target;
            deviceQuery = recipeQuery = "";
            Go("machine", target);
        }

        static string Coords(Machine m) => $"X {m.x}   Y {m.y}   Z {m.z}";
        static bool Fault(Machine m) => !m.enabled || (m.id != "workbench" && m.id != "kiln" && m.id != "pipe" &&
            (!m.online || m.rate < .9999f || !m.connected && (m.patterns.Count > 0 || m.id == "cpu" || m.id == "controller")));

        void DeviceList(Machine target)
        {
            const float x = L + 14, w = DeviceListW - 28;
            string query = ConsoleSearch(x, Top + 14, w, deviceQuery, "设备名、编号或英文 ID");
            int filter = Strip(new Rect(x, Top + 60, w, 34), deviceFilter, DeviceFilters);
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
            Rect area = new Rect(x, Top + 106, w, Height - 151);
            Text(new Rect(x, Bottom - 42, w, 31), $"筛选结果   {devices.Count} / {F.machines.Count} 台", 14, Muted);
            if (devices.Count == 0)
            {
                Empty(area, "没有符合条件的设备", filter == 3 ? "可切回全部设备查看各电网运行情况。" : "切换分类或清空搜索。");
                return;
            }
            const float pitch = 59;
            if (entering) deviceScroll.Reveal(selected, pitch, area.height);
            deviceScroll.Begin(area, devices.Count * pitch - 5, Bg, Accent);
            int last = deviceScroll.Last(pitch, devices.Count);
            for (int i = deviceScroll.First(pitch); i < last; i++)
            {
                var m = devices[i];
                Color tone = !m.enabled ? Muted : Fault(m) ? Gold : m.active ? Accent : Ink;
                var row = new Rect(0, deviceScroll.Y(i, pitch), deviceScroll.Width, pitch - 5);
                bool on = m == target;
                Skin(row, on ? "active" : Hover(row) ? "button" : "slot");
                Icon(new Rect(11, row.y + 11, 32, 32), m.id);
                Text(new Rect(53, row.y + 4, row.width - 64, 23), Name(m.id) + "   #" + m.uid, 15, on ? Accent : Ink, TextAnchor.MiddleLeft, true);
                string state = m.status ?? "";
                if (state.Length > 8) state = state.Substring(0, 7) + "…";
                Text(new Rect(53, row.y + 27, 112, 21), state, 13, tone);
                Text(new Rect(row.xMax - 93, row.y + 27, 81, 21), m.grid > 0 ? "网 " + m.grid : "未接入", 13, Muted, TextAnchor.MiddleRight);
                if (Hit(row, true, Coords(m) + "\n" + m.status + "    /    " + (m.grid > 0 ? "电网 #" + m.grid : "未接入")))
                {
                    recipeFocus = null;
                    recipeFilter = 0;
                    recipeQuery = "";
                    Go("machine", m);
                }
            }
            deviceScroll.End();
        }

        void DrawMachine(Machine m)
        {
            Skin(new Rect(L, Top, DeviceListW, Height), "panel");
            Skin(new Rect(DeviceX - 16, Top, DeviceW + 32, Height), "panel");
            if (m == null || F.At(m.x, m.y, m.z) != m)
            {
                Empty(new Rect(L, Top, Width, Height), "找不到设备", "这台设备已拆除。可从建造页重新放置。");
                if (Btn(new Rect(L + Width / 2 - 88, Top + 355, 176, 40), "打开建造目录")) Go("build");
                return;
            }
            if (entering || targetDevice != m.uid)
            {
                if (focusMachine != m) recipeFocus = null;
                targetText = m.target.ToString();
                targetDevice = m.uid;
                bayFocus = 0;
                for (int i = 0; i < m.Stations; i++)
                    if (m.BayProduct(i) != "" && (m.BayProduct(i) == recipeFocus || m.BayActive(i) && recipeFocus == null))
                    { bayFocus = i; break; }
                if (focusMachine == m && requestedBay >= 0) bayFocus = requestedBay;
                focusMachine = null;
                requestedBay = -1;
            }
            bayFocus = Mathf.Clamp(bayFocus, 0, m.Stations - 1);
            DeviceList(m);
            bool station = Factory.CanExpand(m);
            bool production = Factory.CanUpgrade(m);
            Color tone = !m.enabled ? Muted : Fault(m) ? Gold : Accent;
            const float x = DeviceX, w = DeviceW;
            Skin(new Rect(x, Top + 12, 50, 50), "slot");
            Icon(new Rect(x + 6, Top + 18, 38, 38), m.id);
            Text(new Rect(x + 64, Top + 8, 282, 30), Name(m.id) + "   #" + m.uid, 20, Ink, TextAnchor.MiddleLeft, true);
            Text(new Rect(x + 64, Top + 39, 285, 24), Coords(m), 14, Muted);
            var network = new Rect(x + 345, Top + 9, 238, 54);
            Text(new Rect(network.x, network.y, network.width, 27),
                "电网 " + m.grid + "    频道 " + m.channels + "/" + m.channelLimit, 14, Blue);
            Text(new Rect(network.x, network.y + 28, network.width, 24),
                "供需 " + StockText(m.supply) + " / " + StockText(m.demand) + " kW", 14, m.supply < m.demand ? Gold : Muted);
            if (Hover(network)) Tip("电网总供给 " + Num(m.supply) + " kW\n电网总需求 " + Num(m.demand) +
                " kW\n并行工单位 " + m.cpus + "    频道 " + m.channels + " / " + m.channelLimit);
            var status = new Rect(x + w - 185, Top + 12, 185, 50);
            string label = !m.enabled ? "已关闭" : string.IsNullOrEmpty(m.status) ? "待命" : m.status;
            Box(status, Tint(tone, .09f));
            Box(new Rect(status.x, status.y, 3, status.height), tone);
            Text(new Rect(status.x + 9, status.y, status.width - 16, status.height), label, 15, tone, TextAnchor.MiddleCenter, true, true);
            if (Hover(status)) Tip(label);

            if (production)
            {
                Workstations(m);
                DrawTarget(m);
                if (station) DrawPrograms(m);
                else DrawNetwork(m);
            }
            else DrawNetwork(m);

            Divider(x, Bottom - 72, w);
            float y = Bottom - 58;
            if (Btn(new Rect(x, y, 112, 42), m.enabled ? "关闭设备" : "开启设备", !m.enabled, true, 15,
                "关闭后设备停止工作，也不再传导电力和信号"))
                Feedback(F.Toggle(m), m.enabled ? "设备已开启" : "设备已关闭");
            if (Btn(new Rect(x + 120, y, 117, 42), "旋转  " + (90 * m.rot) + "°", false, true, 15))
                Feedback(F.Rotate(m), "已旋转设备");
            if (Btn(new Rect(x + 245, y, 84, 42), "定位", false, true, 15)) app.Focus(m);
            string product = Intent(m, bayFocus);
            if (Btn(new Rect(x + 337, y, 142, 42), "查看生产统计", false, true, 15))
                ToStats(string.IsNullOrEmpty(product) ? m.id : product);
            int job = m.BayJob(bayFocus);
            if (job == 0) for (int i = 0; i < m.Stations; i++) if (m.BayJob(i) > 0) { job = m.BayJob(i); break; }
            if (Btn(new Rect(x + w - 282, y, 282, 42), job > 0 ? "查看工单  #" + job : "打开合成终端", true, true, 16))
            {
                if (job > 0) ShowOrder(job);
                else Go("terminal");
            }
        }

        static string Mode(string id) => id == "*" ? "轮换加工" : string.IsNullOrEmpty(id) || id == "-" ? "仅执行工单" : Name(id);

        void DrawTarget(Machine m)
        {
            const float x = DeviceX + DeviceW - 282, y = Top + 225;
            const string hint = "每种产物的可用库存低于目标时才会开始下一批。\n设为 0 不限产量，自动工单始终优先。";
            if (Hover(new Rect(x, y, 282, 34))) Tip(hint);
            Text(new Rect(x, y, 111, 34), "补货 · 0 不限", 14, Muted, TextAnchor.MiddleRight);
            targetText = UI.Input(new Rect(x + 119, y, 88, 34), targetText, "0", 6);
            bool valid = int.TryParse(targetText, out int n) && n >= 0 && n <= 999999;
            if (Btn(new Rect(x + 214, y, 68, 34), valid && n == m.target ? "生效中" : "设置", false, valid && n != m.target, 14,
                valid ? hint : "请输入 0 到 999999 的整数"))
            {
                Feedback(F.SetTarget(m, n), n > 0 ? "补货目标已设为 " + n : "已取消库存上限");
                targetText = m.target.ToString();
            }
        }

        void DrawPrograms(Machine m)
        {
            const float x = DeviceX, w = DeviceW, y = Top + 268;
            Divider(x, y - 5, w);
            string mode = Mode(m.selected);
            bool overrides = false;
            for (int i = 0; i < m.Stations; i++) if (!string.IsNullOrEmpty(m.BayRecipe(i))) { overrides = true; break; }
            var caption = new Rect(x, y, 190, 33);
            Text(caption, (overrides ? "默认   " : "空闲时   ") + mode, 15, Ink);
            if (Hover(caption)) Tip(overrides ? "已单独配置的工位会优先使用自己的设置。进入工位派工可单独更改。" : "机器优先处理自动化工单。");
            if (Btn(new Rect(x + 190, y, 109, 33), "只执行工单", false, m.selected != "", 14, "所有跟随默认策略的工位停止常驻生产"))
                Feedback(F.SetRecipe(m, ""), "已关闭常驻生产");
            if (Btn(new Rect(x + 305, y, 100, 33), "轮换加工", false, m.selected != "*", 14, "按配方轮换消耗共享库存，工单优先"))
                Feedback(F.SetRecipe(m, "*"), "已启用轮换加工");
            var amount = new Rect(x + 413, y, 211, 33);
            Text(amount, "已登记 " + m.patterns.Count + "   空白 " + StockText(F.Count("pattern")), 14, Muted, TextAnchor.MiddleCenter);
            if (Hover(amount)) Tip("本机样板 " + m.patterns.Count + " 种\n可用空白样板 " + Num(F.Count("pattern")) + " 张");
            bool unlocked = F.HasTech("automation");
            if (Btn(new Rect(x + w - 144, y, 144, 33), unlocked ? "制作空白样板" : "解锁自动派工", false, true, 14))
            {
                if (unlocked) ToRecipe("pattern");
                else ToTech("automation");
            }

            int next = Strip(new Rect(x, y + 42, 358, 34), recipeFilter, RecipeFilters);
            string query = ConsoleSearch(x + 368, y + 41, w - 368, recipeQuery, "搜索产物或原料");
            if (recipeFilter != next || query != recipeQuery)
            {
                recipeScroll.Reset();
                recipeFocus = null;
                recipeFilter = next;
                recipeQuery = query;
            }
            machineRecipes.Clear();
            int reveal = -1;
            foreach (Recipe r in Catalog.Recipes)
            {
                if (r.machine != m.id) continue;
                if (recipeFilter > 0 && m.patterns.Contains(r.id) != (recipeFilter == 1)) continue;
                if (!Match(r.name, query) && !Match(r.id, query))
                {
                    bool found = false;
                    foreach (var c in r.cost)
                        if (Match(Name(c.id), query) || Match(c.id, query)) { found = true; break; }
                    if (!found) continue;
                }
                if (r.id == recipeFocus || string.IsNullOrEmpty(recipeFocus) && m.selected == r.id) reveal = machineRecipes.Count;
                machineRecipes.Add(r);
            }
            Rect area = new Rect(x, Top + 352, w, 132);
            if (machineRecipes.Count == 0)
            {
                Empty(area, "没有符合条件的配方", "清空搜索或切回全部配方。登记样板后，接入终端即可接单。");
                return;
            }
            const float pitch = 45;
            if (entering)
            {
                recipeScroll.Reset();
                recipeScroll.Reveal(reveal, pitch, area.height);
            }
            recipeScroll.Begin(area, machineRecipes.Count * pitch - 3, Bg, Accent);
            int last = recipeScroll.Last(pitch, machineRecipes.Count);
            bool canPattern = F.CanPattern(m);
            for (int i = recipeScroll.First(pitch); i < last; i++)
            {
                Recipe r = machineRecipes[i];
                bool registered = m.patterns.Contains(r.id);
                bool chosen = m.selected == r.id;
                bool locked = !F.Unlocked(r.id);
                float top = recipeScroll.Y(i, pitch), width = recipeScroll.Width;
                var row = new Rect(0, top, width, 42);
                Skin(row, chosen ? "active" : r.id == recipeFocus || Hover(row) ? "button" : "slot");
                Icon(new Rect(10, top + 7, 28, 28), r.id);
                Text(new Rect(49, top, 166, 42), r.name, 15, chosen ? Accent : Ink, TextAnchor.MiddleLeft, true);
                Text(new Rect(218, top, width - 489, 42), locked ? "待研究   " + Name(r.tech) :
                    $"{r.count} 件 / 批    ·    基础耗时 {r.seconds:0.#} 秒", 14, locked ? Gold : Muted);
                if (Hit(new Rect(0, top, width - 266, 42), true, "点击查看材料清单")) ToRecipe(r.id);
                if (locked)
                {
                    if (Btn(new Rect(width - 136, top + 5, 124, 32), "查看研究", false, true, 14)) ToTech(r.tech);
                    continue;
                }
                if (Btn(new Rect(width - 265, top + 5, 123, 32), chosen ? "停止常驻" : "持续生产", false, true, 14,
                    chosen ? "只执行工单" : "持续从共享库存取料，工单优先"))
                {
                    recipeFocus = r.id;
                    Feedback(F.SetRecipe(m, chosen ? "" : r.id), chosen ? "常驻生产已停止" : "常驻生产   " + r.name);
                }
                string help = !canPattern ? "需要研究自动派工" : registered ? "取消登记，返还一张空白样板" :
                    "登记将消耗一张空白样板，接通终端后可自动接单";
                if (Btn(new Rect(width - 136, top + 5, 124, 32), registered ? "取回样板" : "登记样板", registered, canPattern, 14, help))
                {
                    recipeFocus = r.id;
                    Feedback(F.TogglePattern(m, r.id), registered ? "已取回样板" : "已登记   " + r.name);
                }
            }
            recipeScroll.End();
        }

        void DrawNetwork(Machine m)
        {
            const float x = DeviceX, w = DeviceW;
            bool miner = m.id == "miner";
            bool generator = m.id == "generator" || m.id == "solar_panel" || m.id == "coal_generator";
            float y = miner ? Top + 268 : Top + 79;
            string info = Catalog.Item(m.id)?.desc ?? "";
            if (miner)
            {
                string geology = m.deepSeam ? "原生深矿" : "普通矿脉";
                if (m.seam != null)
                    geology += "    ·    钻位 " + m.seam.drills + "/" + m.seam.slots +
                        (F.ScanLevel >= 3 ? "    剩余 " + Num(m.seam.left) + " 份" : "");
                info = geology + "    ·    每批最多 " + OreBatch(m) + " 份，基础耗时 2.5 秒。" +
                    (m.deepSeam ? "产出计入深层勘探记录。" : "Y 32 及以下的原生富矿有额外产出。");
            }
            if (m.id == "generator" && m.capacity > 80) info = $"储能技术升级后，额定发电功率提高到 {m.capacity} kW。";
            if (!miner)
            {
                Skin(new Rect(x, y, w, 128), "well");
                PowerMeter(m, new Rect(x + 16, y + 13, 26, 102));
                Icon(new Rect(x + 65, y + 25, 34, 34), m.id);
                Text(new Rect(x + 112, y + 25, 184, 34), "电网 #" + m.grid, 20, Ink, TextAnchor.MiddleLeft, true);
                Text(new Rect(x + 65, y + 70, 246, 29), "供电比例   " + m.rate.ToString("P0"), 16, Gold);
                Text(new Rect(x + 296, y + 23, 318, 32), "并行工单位   " + m.cpus, 16, Blue);
                Text(new Rect(x + 296, y + 68, 318, 32), F.DynamicEnergy ?
                    "合成存储   " + Num(m.gridStorage) + "    派发 " + m.gridDispatch : "频道   " + m.channels + " / " + m.channelLimit, 16, Ink);
                SideAction(m, 2, "电网", "electric", y + 18, 42);
                SideAction(m, 3, "补货", "pattern", y + 67, 42);
                y += 148;
            }
            Text(new Rect(x, y, w, 49), info, 15, Ink, TextAnchor.UpperLeft, false, true);
            const float span = (w + 8) / 3;
            float cards = y + 49;
            if (miner)
            {
                Metric(x, cards, span - 8, "单机补货目标", m.target == 0 ? "不限" : Num(m.target));
                string rule = m.seam?.standby == true ? "备用矿站" : m.dispatch?.demand == true ? "按需开采" : "连续开采";
                Metric(x + span, cards, span - 8, "矿区策略", rule, m.seam?.standby == true ? Gold : Blue);
            }
            else
            {
                Metric(x, cards, span - 8, generator ? "当前供电能力" : "本机负荷", (generator ? m.capacity : m.power) + " kW");
                Metric(x + span, cards, span - 8, "电网总需求", Num(m.demand) + " kW", m.rate >= .9999f ? Accent : Gold);
            }
            Metric(x + 2 * span, cards, span - 8, "合成网络", m.connected ? "已连接" : m.terminal ? "频道不足" : "未连接", m.connected ? Accent : Muted);
            string note = !m.enabled ? "该设备已关闭，打开后会重新连接相邻设备。" :
                m.supply == 0 ? "当前电网没有供电。相邻放置发电机，或用线缆接到运行中的电网。" :
                m.rate < .9999f ? "电力不足。可扩大发电量，或在电网页调整用电优先级。" :
                !m.terminal ? "当前电网没有自动派工能力。接入合成终端与已登记样板的机器后即可下单。" :
                m.channels >= m.channelLimit ? "当前网段的频道已用满。增加频道控制器可让更多装配机或 CPU 同时工作。" :
                "终端自带一个工单位和四个频道。每台有样板的设备、合成 CPU、存储器和协处理器各占一个频道。";
            Text(new Rect(x, cards + 73, w, 43), note, 15, Muted, TextAnchor.MiddleLeft, false, true);
            string choice = m.rate < .9999f ? "generator" : !m.terminal ? "terminal" : m.channels >= m.channelLimit ? "controller" : "cpu";
            if (Btn(new Rect(x, Bottom - 123, 188, 38), "建造" + Name(choice), false, true, 15)) ToBuild(choice);
            if (Btn(new Rect(x + 197, Bottom - 123, 194, 38), "查看设备配方", false, true, 15)) ToRecipe(m.id);
            if (miner && Btn(new Rect(x + 400, Bottom - 123, 164, 38), "查看矿区地图", false, true, 15)) Go("map");
            if (!miner && Btn(new Rect(x + w - 180, Bottom - 123, 180, 38), "查看各电网", false, true, 15))
            {
                statsTab = 2;
                statsScroll.Reset();
                Go("stats");
            }
        }
    }
}
