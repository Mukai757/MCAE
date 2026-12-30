using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class Panels
    {
        readonly PanelScroll orderScroll = new PanelScroll(), queueScroll = new PanelScroll();
        readonly string[] terminalTabs = { "新建工单", "进行中", "历史工单" };
        static readonly string[] TerminalIcons = { "glyph_craft", "glyph_queue", "book" };
        readonly string[] basicPlanTabs = new string[4], processPlanTabs = new string[5];
        static readonly string[] InFlightTabs = { "剩余工序", "专用库存", "加工设备" };
        static readonly int[] Presets = { 1, 5, 10, 25, 100 };
        static readonly string[] TerminalGroups =
            { "全部物品", "可下单", "有库存", "已解锁", "有样板", "设备", "材料", "零件", "冶炼" };
        static readonly string[] TerminalHints =
        {
            "浏览本世界全部物品。原料可查看用途和获取方式。",
            "按当前资源检查能否下单 1 件。提交前再按指定数量核算。",
            "显示有可用库存的物品，不包含已被工单预留的数量。",
            "只看技术已解锁的工业配方。",
            "已在任意机器登记的配方。青绿色标记表示设备已连入合成网络。",
            "生产设备、网络和多方块组件。", "矿物加工产物与基础材料。",
            "电子零件与改装部件。", "电炉与电力高炉加工的物品。"
        };
        readonly HashSet<string> recorded = new HashSet<string>(), linked = new HashSet<string>();
        readonly HashSet<string> singleReady = new HashSet<string>();
        readonly HashSet<string> nextReady = new HashSet<string>();
        readonly List<string> readyCandidates = new List<string>();
        readonly List<(Machine machine, int bay)> assignedBays = new List<(Machine, int)>();
        int terminalTab, planTab, queueTab, currentOrder = -1, confirmCancel = -1;
        int catalogTick = -1, readyTick = -1;
        int readyFrame = -1, readyScan = -1;
        string armedProduct;
        int armedCount;
        bool sortTerminal, listTerminal;
        string quantity = "1", previewId;
        Plan cached;
        int previewCount, previewTick;
        float confirmEnd;
        const float CatalogWidth = 618, CatalogInner = CatalogWidth - 28;
        const float PX = L + CatalogWidth + 28, PW = R - 16 - PX;
        const float MX = L + 14;

        public void PrepareOrder(string id, int count)
        {
            request.Select(id);
            terminalTab = planTab = 0;
            quantity = Mathf.Clamp(count, 1, 999).ToString();
            cached = null;
            orderScroll.Reset();
            app.Open("terminal");
        }

        void DrawTerminal()
        {
            bool plan = terminalTab == 0;
            float split = plan ? CatalogWidth : LeftWidth;
            Skin(new Rect(L, Top, split, Height), "panel");
            Skin(new Rect(plan ? PX - 16 : RightX, Top, plan ? PW + 32 : RightWidth, Height), "panel");
            terminalTabs[1] = "进行中  " + F.orders.Count;
            int before = terminalTab;
            float tabWidth = (split - 24) / 3;
            for (int i = 0; i < terminalTabs.Length; i++)
            {
                var tab = new Rect(MX + i * tabWidth, Top + 14, tabWidth - 4, 38);
                bool active = i == terminalTab;
                Skin(tab, active ? "active" : Hover(tab) ? "button" : "tab");
                float iconX = tab.center.x - (i == 1 && F.orders.Count >= 10 ? 52 : 45);
                Icon(new Rect(iconX, tab.y + 9, 20, 20), TerminalIcons[i]);
                Text(new Rect(iconX + 28, tab.y, 85, 38), terminalTabs[i], 15, active ? Accent : Ink, TextAnchor.MiddleLeft, active);
                if (Hit(tab, !active)) terminalTab = i;
            }
            if (terminalTab != before || entering)
            {
                cached = null;
                confirmCancel = catalogTick = readyTick = readyScan = -1;
                armedProduct = null;
                if (before != terminalTab)
                {
                    queueScroll.Reset();
                    orderScroll.Reset();
                    currentOrder = -1;
                    queueTab = 0;
                    GUI.FocusControl(null);
                    return;
                }
            }
            if (plan)
            {
                DrawPlan(StockMatrix());
                TerminalNetwork(MX, Top + 478, CatalogInner);
            }
            else
            {
                DrawQueue(terminalTab == 2);
                TerminalNetwork(PadX, Top + 478, PadW);
            }
        }

        void TerminalNetwork(float x, float y, float w)
        {
            var terminal = FirstDevice("terminal");
            int active = 0;
            foreach (var o in F.orders) if (o.allocated) active++;
            bool wide = w > 500;
            float textW = w - (wide ? 220 : 107);
            string network = F.HasTerminal ?
                "工单位 " + active + "/" + F.cpus + "     频道 " + F.channels + "/" + F.channelLimit :
                terminal == null ? "尚未放置合成终端" : "合成终端离线";
            Divider(x, y, w);
            var link = new Rect(x, y + 8, textW, 28);
            Box(new Rect(x + 2, y + 18, 8, 8), F.HasTerminal ? Accent : Gold);
            Text(new Rect(x + 18, link.y, textW - 18, 28), network, 15, F.HasTerminal ? Accent : Gold, TextAnchor.MiddleLeft, true);
            Text(new Rect(x, y + 35, textW, 27), "空白样板 " + StockText(F.Count("pattern")) +
                "     已完成 " + StockText(F.completed) + " 单", 14, Muted);
            if (Hover(new Rect(x, y + 6, textW, 58))) Tip("在用工单位 " + active + " / " + Num(F.cpus) +
                "    频道 " + Num(F.channels) + " / " + Num(F.channelLimit) + "\n空白样板 " + Num(F.Count("pattern")) +
                "    累计完成 " + Num(F.completed) + " 单" +
                (F.DynamicEnergy ? "\n合成存储 " + Num(F.storageUsed) + " / " + Num(F.storageLimit) +
                "    本步派发 " + F.dispatchUsed + " / " + F.dispatchLimit : ""));
            if (wide && Btn(new Rect(x + w - 211, y + 15, 101, 41), "智能补货", false, true, 15,
                "查看补货规则、上下限与自动下单记录")) app.OpenUpgrade(null, 3);
            if (Btn(new Rect(x + w - 101, y + 15, 101, 41), terminal == null ? "建造终端" : "网络详情", false, true, 15))
            {
                if (terminal != null) ToMachine(terminal);
                else ToBuild("terminal");
            }
        }

        // One shared pattern index for all visible slots. Only the explicit
        // availability filter needs a recursive calculation for each product.
        void IndexTerminal()
        {
            if (catalogTick != F.ticks)
            {
                recorded.Clear(); linked.Clear();
                foreach (var m in F.machines)
                    foreach (string id in m.patterns)
                    {
                        recorded.Add(id);
                        if (m.connected) linked.Add(id);
                    }
                catalogTick = F.ticks;
            }
            if (request.filter != 1) return;
            if (!F.HasTerminal || F.orders.Count >= 64)
            {
                singleReady.Clear();
                readyTick = readyScan = -1;
                return;
            }
            if (readyScan < 0)
            {
                if (readyTick >= 0 && F.ticks - readyTick < 10) return;
                if (readyTick < 0) singleReady.Clear();
                readyCandidates.Clear();
                readyCandidates.AddRange(linked);
                nextReady.Clear();
                readyScan = 0;
            }
            // Large factories can have thousands of providers. Keep the last
            // complete result visible while scanning at most ~2 ms per frame.
            if (readyFrame == Time.frameCount) return;
            readyFrame = Time.frameCount;
            long end = System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency / 500;
            while (readyScan < readyCandidates.Count)
            {
                string id = readyCandidates[readyScan++];
                if (F.Unlocked(id) && F.Preview(id, 1).ready) nextReady.Add(id);
                if (System.Diagnostics.Stopwatch.GetTimestamp() >= end) return;
            }
            singleReady.Clear();
            singleReady.UnionWith(nextReady);
            readyTick = F.ticks;
            readyScan = -1;
        }

        bool TerminalIncludes(ItemDef item)
        {
            string id = item.id;
            var r = Catalog.Recipe(id);
            switch (request.filter)
            {
                case 1: return singleReady.Contains(id);
                case 2: return F.Count(id) > 0;
                case 3: return r != null && F.Unlocked(id);
                case 4: return recorded.Contains(id);
                case 5: return item.machine;
                case 6: return item.category == "材料" || item.category == "矿物";
                case 7: return item.category == "零件";
                case 8: return r != null && (r.machine == "furnace" || r.machine == "high_furnace");
                default: return true;
            }
        }

        static string ConsoleSearch(float x, float y, float width, string value, string placeholder)
        {
            var magnify = new Rect(x, y, 32, 36);
            var field = new Rect(x + 32, y, width - 72, 36);
            var clear = new Rect(x + width - 36, y, 36, 36);
            string next = UI.Input(field, value ?? "", placeholder, 28);
            Skin(magnify, Hover(magnify) ? "active" : "slot");
            Icon(new Rect(x + 5, y + 7, 22, 22), "glyph_search");
            if (Hit(magnify, true, "输入关键词搜索")) GUI.FocusControl("fpText" + field.x + "." + field.y);
            bool filled = !string.IsNullOrEmpty(next);
            Skin(clear, filled ? Hover(clear) ? "active" : "button" : "slot");
            Icon(new Rect(clear.x + 8, y + 8, 20, 20), "glyph_clear");
            if (!filled) Box(clear, A(Panel, .7f));
            if (Hit(clear, filled, "清空搜索")) return "";
            return next;
        }

        ItemDef StockMatrix()
        {
            string query = ConsoleSearch(MX, Top + 62, CatalogInner - 170, request.query, "搜索物品名称、分类或英文 ID");
            if (query != request.query)
            {
                request.query = query;
                request.scroll.Reset();
                request.scrollToSelection = true;
            }
            var view = new Rect(MX + CatalogInner - 163, Top + 62, 37, 36);
            Skin(view, Hover(view) ? "active" : "button");
            Icon(new Rect(view.x + 7, view.y + 7, 22, 22), listTerminal ? "glyph_grid" : "glyph_list");
            if (Hit(view, true, listTerminal ? "切换为物品网格" : "切换为名称列表"))
            {
                listTerminal = !listTerminal;
                request.scroll.Reset();
                request.scrollToSelection = true;
            }
            if (Btn(new Rect(MX + CatalogInner - 118, Top + 62, 118, 36), sortTerminal ? "库存排序" : "默认排序",
                false, true, 15, "切换默认顺序和可用库存从多到少"))
            {
                sortTerminal = !sortTerminal;
                request.scrollToSelection = true;
            }
            for (int i = 0; i < TerminalGroups.Length; i++)
            {
                var r = new Rect(MX, Top + 110 + 38 * i, 101, 34);
                bool selected = request.filter == i;
                Skin(r, selected ? "active" : Hover(r) ? "button" : "tab");
                if (!selected) Box(new Rect(r.x + 3, r.y + 1, r.width - 6, 3), A(Panel, .7f));
                Text(r, TerminalGroups[i], 15, selected ? Accent : Ink, TextAnchor.MiddleCenter, selected);
                if (Hit(r, !selected, TerminalHints[i]))
                {
                    request.filter = i;
                    request.scrollToSelection = true;
                    request.scroll.Reset();
                    readyTick = readyScan = -1;
                }
            }
            IndexTerminal();
            var hits = request.hits;
            hits.Clear();
            foreach (var item in Catalog.Items)
                if (TerminalIncludes(item) && (Match(item.name, query) || Match(item.id, query) || Match(item.category, query)))
                    hits.Add(item);
            if (sortTerminal)
                hits.Sort((a,b) =>
                {
                    int stockOrder = F.Count(b.id).CompareTo(F.Count(a.id));
                    return stockOrder != 0 ? stockOrder : string.CompareOrdinal(a.id,b.id);
                });
            int cols = listTerminal ? 1 : 8;
            const float pitch = 55;
            var panel = new Rect(MX + 110, Top + 108, CatalogInner - 110, 342);
            Skin(panel, "well");
            bool scanning = readyScan >= 0 && request.filter == 1;
            Text(new Rect(MX, Top + 450, 101, 25), scanning ? "核对中…" : hits.Count + " 项", 14, Muted, TextAnchor.MiddleCenter);
            Box(new Rect(panel.x + 4, Top + 460, 7, 7), Accent);
            Text(new Rect(panel.x + 19, Top + 450, 108, 25), "已联网样板", 13, Muted);
            Box(new Rect(panel.x + 133, Top + 460, 7, 7), Gold);
            Text(new Rect(panel.x + 148, Top + 450, 99, 25), "样板离线", 13, Muted);
            Text(new Rect(panel.x + 242, Top + 450, panel.width - 246, 25), "左键选中    右键查看配方或用途", 13, Muted, TextAnchor.MiddleRight);
            if (hits.Count == 0)
            {
                if (scanning) Empty(panel, "正在核对工单", "按每种物品 1 件检查当前材料、样板与机器。");
                else Empty(panel, "没有符合条件的物品", request.filter == 1 ?
                    "检查终端、电力、样板、材料和工单队列。" : "切换左侧分类，或清空搜索。");
                return null;
            }
            var area = new Rect(panel.x + 7, panel.y + 7, panel.width - 14, panel.height - 14);
            int current = hits.FindIndex(i => i.id == request.selected);
            if (current < 0)
            {
                current = 0;
                request.selected = hits[0].id;
                request.scroll.Reset();
            }
            var scroll = request.scroll;
            if (request.scrollToSelection)
            {
                scroll.Reveal(current / cols, pitch, area.height);
                request.scrollToSelection = false;
            }
            int rows = (hits.Count + cols - 1) / cols;
            bool inGrid = Hover(area);
            scroll.Begin(area, rows * pitch - 3, Bg, Accent);
            float dx = (scroll.Width + 3) / cols;
            int last = Math.Min(hits.Count, scroll.Last(pitch, rows) * cols);
            for (int i = scroll.First(pitch) * cols; i < last; i++)
            {
                var item = hits[i];
                var slot = new Rect(i % cols * dx, scroll.Y(i / cols, pitch), dx - 3, pitch - 3);
                bool hover = inGrid && Hover(slot);
                bool has = recorded.Contains(item.id);
                bool on = linked.Contains(item.id);
                bool known = F.Unlocked(item.id);
                int n = F.Count(item.id);
                Skin(slot, i == current ? "active" : "slot");
                float itemX = listTerminal ? slot.x + 13 : slot.center.x - 16;
                Icon(new Rect(itemX, slot.y + (listTerminal ? 10 : 4), 32, 32), item.id);
                if (!known) Box(new Rect(itemX, slot.y + (listTerminal ? 10 : 4), 32, 32), A(Bg, .42f));
                if (has) Box(new Rect(slot.x + 4, slot.y + 5, 6, 6), on ? Accent : Gold);
                if (hover) Border(slot, Accent);
                string amount = n > 0 ? StockText(n) : !known ? "锁定" : Catalog.Recipe(item.id) != null ? "合成" : "—";
                if (listTerminal)
                {
                    Recipe r = Catalog.Recipe(item.id);
                    string sub = !known ? "待研究   " + Name(item.tech) : r == null ? item.category :
                        Name(r.machine) + "    /    每批 " + r.count + " 件";
                    Text(new Rect(58, slot.y + 3, 222, 25), item.name, 16, i == current ? Accent : Ink, TextAnchor.MiddleLeft, true);
                    Text(new Rect(58, slot.y + 26, 222, 22), sub, 14, Muted);
                    Text(new Rect(slot.xMax - 180, slot.y, 166, slot.height), "库存 " + Num(n), 14,
                        n > 0 ? Ink : Muted, TextAnchor.MiddleRight);
                }
                else StackCount(new Rect(slot.x + 2, slot.y + 34, slot.width - 5, 17), amount, 12,
                        i == current ? Accent : n > 0 ? Ink : known ? Muted : Gold, TextAnchor.MiddleRight, true);
                if (hover)
                {
                    string kind = !known ? "需研究 " + Name(item.tech) : on ? "样板已联网" : has ? "样板离线" :
                        Catalog.Recipe(item.id) == null ? "无工业配方" : "尚未登记样板";
                    Tip(item.name + "    /    " + kind + "\n可用 " + Num(n) +
                        "    预留 " + Num(F.Reserved(item.id)) + "\n" + item.desc);
                    var e = Event.current;
                    if (e.type == EventType.MouseDown && e.button == 1)
                    {
                        e.Use(); Sound();
                        if (Catalog.Recipe(item.id) != null || Catalog.Pattern(item.id) != null) ToRecipe(item.id);
                        else ShowItem(item.id);
                    }
                }
                if (Hit(slot)) { request.selected = item.id; current = i; }
            }
            scroll.End();
            return hits[current];
        }

        int QuantityField()
        {
            float y = Top + 78;
            int.TryParse(quantity, out int old);
            Label(PX, y + 6, 38, "新增");
            float a = PX + 40;
            if (Btn(new Rect(a, y, 32, 36), "−", false, old > 1, 19)) quantity = (old - 1).ToString();
            quantity = UI.Input(new Rect(a + 36, y, 78, 36), quantity, "1～999", 3);
            if (Btn(new Rect(a + 118, y, 32, 36), "+", false, old < 999, 18)) quantity = Mathf.Max(1, old + 1).ToString();
            for (int i = 0; i < Presets.Length; i++)
            {
                int n = Presets[i];
                if (Btn(new Rect(PX + PW - 265 + 54 * i, y, 49, 36), "×" + n, false, true, 14, "数量设为 " + n + " 件"))
                    quantity = n.ToString();
            }
            return int.TryParse(quantity, System.Globalization.NumberStyles.None, null, out int count) && count >= 1 && count <= 999 ? count : 0;
        }

        void NonOrderable(ItemDef item)
        {
            bool ore = Catalog.IsOre(item.id);
            bool manual = Catalog.Pattern(item.id) != null;
            bool fluid = item.category == "流体";
            Divider(PX, Top + 83, PW);
            Text(new Rect(PX, Top + 101, PW, 29), "获取方式", 17, Ink, TextAnchor.MiddleLeft, true);
            string message = ore ? "将采矿机放在探明的矿脉上并接电。可打开矿区地图查找资源。" :
                manual ? "这是一张手工配方。可从配方书查看所需材料与工作站。" :
                item.id == "uu" ? "请在工业调度中管理物质制造机。" :
                fluid ? "由管网供应。用流体接口在管网和仓库之间转运。" :
                "这件物品无法由终端合成。点击下方按钮查看物品用途。";
            Text(new Rect(PX, Top + 140, PW, 60), message, 16, Muted, TextAnchor.UpperLeft, false, true);
            Text(new Rect(PX, Top + 210, PW, 25), "相关工业配方    /    点击成品预览工单", 15, Ink);
            var area = new Rect(PX, Top + 243, PW, 222);
            related.Clear();
            foreach (var r in Catalog.Recipes)
            {
                foreach (var cost in r.cost) if (cost.id == item.id) { related.Add(r); break; }
                if (fluid && Factory.FluidFor(r.id) == item.id) related.Add(r);
            }
            if (related.Count == 0) Empty(area, "暂无关联的工业配方", item.desc);
            else
            {
                const float pitch = 45;
                orderScroll.Begin(area, related.Count * pitch - 4, Bg, Accent);
                for (int i = orderScroll.First(pitch); i < orderScroll.Last(pitch, related.Count); i++)
                {
                    var r = related[i];
                    var row = new Rect(0, orderScroll.Y(i, pitch), orderScroll.Width, pitch - 4);
                    Skin(row, Hover(row) ? "button" : "slot");
                    Icon(new Rect(10, row.y + 6, 28, 28), r.id);
                    Text(new Rect(50, row.y, 180, row.height), r.name, 15);
                    Text(new Rect(row.width - 212, row.y, 196, row.height), Name(r.machine) + "  ›", 15, Muted, TextAnchor.MiddleRight);
                    if (Hit(row)) PrepareOrder(r.id, 1);
                }
                orderScroll.End();
            }
            Divider(PX, Bottom - 78, PW);
            if (Btn(new Rect(PX, Bottom - 64, 144, 42), "查看用途")) ShowItem(item.id);
            if (ore && Btn(new Rect(PX + 150, Bottom - 64, 132, 42), "建造采矿机")) ToBuild("miner");
            if (ore || manual || fluid || item.id == "uu" || Placeable(item))
            {
                if (Btn(new Rect(PX + PW - 174, Bottom - 64, 174, 42), ore ? "查看矿区地图" : manual ? "打开配方书" :
                    fluid || item.id == "uu" ? "工业调度" : "建造与绑定", true))
                {
                    if (ore) Go("map");
                    else if (manual) OpenBench(null, item.id);
                    else if (fluid || item.id == "uu") Go("industry");
                    else ToBuild(item.id);
                }
            }
        }
        readonly List<Recipe> related = new List<Recipe>();

        void DrawPlan(ItemDef item)
        {
            if (item == null)
            {
                Empty(new Rect(PX, Top, PW, Height), "选择工单成品", "预览所需的加工步骤、用料、缺口和样板。");
                return;
            }
            if (previewId != item.id)
            {
                previewId = item.id;
                planTab = 0;
                orderScroll.Reset();
                cached = null;
            }
            var icon = new Rect(PX, Top + 14, 53, 53);
            Skin(icon, "slot");
            Icon(new Rect(icon.x + 7, icon.y + 7, 39, 39), item.id);
            if (Hit(icon, true, "查看库存与用途")) ShowItem(item.id);
            Text(new Rect(PX + 65, Top + 10, 218, 35), item.name, 20, Ink, TextAnchor.MiddleLeft, true);
            Text(new Rect(PX + 65, Top + 43, 218, 24), "可用 " + Num(F.Count(item.id)) + " 件", 14, Muted);
            if (Catalog.Recipe(item.id) == null)
            {
                Badge(PX + PW - 122, Top + 23, 122, "无终端配方", Gold, 34);
                NonOrderable(item);
                return;
            }
            int count = QuantityField();
            if (count == 0)
            {
                Empty(new Rect(PX, Top + 145, PW, 300), "数量无效", "请输入 1～999 的整数。");
                return;
            }
            if (cached == null || F.ticks != previewTick || previewCount != count)
            {
                previewTick = F.ticks;
                previewCount = count;
                cached = F.Preview(item.id, count);
            }
            Plan p = cached;
            var total = new Rect(PX + PW - 188, Top + 11, 188, 55);
            int extra = p.output - count;
            Text(new Rect(total.x, total.y, 188, 31), "预计产出 " + Num(p.output) + " 件", 17, Accent, TextAnchor.MiddleRight, true);
            string duration = p.seconds < 3600 ? p.seconds.ToString("0.#") + " 秒" : (p.seconds / 3600).ToString("0.##") + " 小时";
            Text(new Rect(total.x, total.y + 31, 188, 23), "串行工时 " + duration, 14, Muted, TextAnchor.MiddleRight);
            if (Hover(total)) Tip("指定数量为额外生产的成品。按整批生产" +
                (extra > 0 ? "，多产 " + extra + " 件。" : "。") +
                "\n串行工时 " + p.seconds.ToString("0.#") + " 秒，按基础速度估算。供电与工位数量会影响实际时间。");

            string[] planTabs = p.fluids.Count > 0 ? processPlanTabs : basicPlanTabs;
            if (p.fluids.Count > 0) planTabs[4] = "流体 " + p.fluids.Count;
            if (planTab >= planTabs.Length) planTab = 0;
            planTabs[0] = "加工 " + p.steps.Count;
            planTabs[1] = "预留 " + p.reserve.Count;
            planTabs[2] = "缺料 " + p.missing.Count;
            planTabs[3] = "待登记 " + p.unregistered.Count;
            int tab = Strip(new Rect(PX, Top + 127, PW, 34), planTab, planTabs);
            if (tab != planTab) orderScroll.Reset();
            planTab = tab;
            Rect list = new Rect(PX, Top + 172, PW, 180);
            if (tab == 0)
                Stacks(list, p.steps, "还没有可执行的步骤", "先解锁配方，并检查递归用料。", true, false, p);
            else if (tab == 1)
                Stacks(list, p.reserve, "无需预留", "只有提交工单后才会占用物料。");
            else if (tab == 2)
                Stacks(list, p.missing, "没有原料缺口", "所需原料可以从现有库存中取得。", false, true);
            else if (tab == 4) PlanFluids(list, p);
            else Stacks(list, p.unregistered, "没有待登记的配方", "每台机器只需为每类配方登记一次样板。", true, true);

            bool full = F.orders.Count >= 64;
            bool ready = p.ready && !full;
            Rect note = new Rect(PX, Top + 363, PW, 51);
            Color state = ready ? Accent : Gold;
            Box(note, Tint(state, .09f));
            Box(new Rect(note.x, note.y, 3, note.height), state);
            string reason = full ? "队列已满。可在「进行中」查看或取消工单。" :
                !ready ? p.error : p.fluids.Count > 0 ? "可提交。只预留固体，开工时从管网取料。点「流体」检查供应。" :
                "可提交。确认后预留材料，成品与余料将在完成后入库。";
            Text(new Rect(note.x + 13, note.y, note.width - 24, note.height), reason, 15, state, TextAnchor.MiddleLeft, false, true);
            if (Hover(note)) Tip(reason);

            float y = Top + 426;
            string tech = !F.HasTech("automation") ? "automation" : !F.Unlocked(item.id) ? item.tech : null;
            if (tech == null) foreach (var s in p.steps)
                if (!F.Unlocked(s.id)) { tech = Catalog.Item(s.id).tech; break; }
            bool issue = p.problem != null;
            if (tech != null)
            {
                if (Btn(new Rect(PX, y, 254, 36), "前往研究   " + Name(tech), false, true, 15)) ToTech(tech);
            }
            else if (p.unregistered.Count > 0)
            {
                if (Btn(new Rect(PX, y, 141, 36), $"补齐 {p.unregistered.Count} 种样板", false, true, 14, "自动选择联网设备。每种缺少的配方消耗一张空白样板。"))
                {
                    Feedback(F.Register(p), "已补齐工单所需的样板");
                    cached = null;
                    catalogTick = readyTick = readyScan = -1;
                }
                if (Btn(new Rect(PX + 146, y, 117, 36), "制作空白样板", false, true, 14)) ToRecipe("pattern");
                if (!issue)
                {
                    foreach (var step in p.unregistered)
                    {
                        string host = Catalog.Recipe(step.id)?.machine;
                        if (host == null || FirstDevice(host) != null) continue;
                        if (Btn(new Rect(PX + PW - 197, y, 197, 36), "建造" + Name(host), false, true, 14)) ToBuild(host);
                        break;
                    }
                }
            }
            else if (p.missing.Count > 0)
            {
                if (Btn(new Rect(PX, y, 168, 36), "查看缺少物料", false, true, 15)) { planTab = 2; orderScroll.Reset(); }
                if (!issue && F.sampleBook.Count > 0) MissingCopies(p, y);
            }
            else
            {
                string mem = "合成存储  " + Num(p.memory) + (F.DynamicEnergy ? " / " + Num(F.storageLimit) : "");
                Text(new Rect(PX, y, 260, 36), mem, 14, F.DynamicEnergy && p.memory > F.storageLimit ? Gold : Muted);
                if (!issue && F.DynamicEnergy && p.memory > F.storageLimit &&
                    Btn(new Rect(PX + PW - 185, y, 185, 36), "扩充合成存储")) ToBuild("job_memory");
                else if (ready)
                {
                    int batches = 0;
                    foreach (var step in p.steps) batches += step.count / Catalog.Recipe(step.id).count;
                    Text(new Rect(PX + PW - 196, y, 196, 36), "合计 " + Num(batches) + " 批", 14, Muted, TextAnchor.MiddleRight);
                }
            }
            if (issue && Btn(new Rect(PX + PW - 197, y, 197, 36), "检查 " + Name(p.problem.id) + "  #" + p.problem.uid,
                false, true, 14, p.problem.status + "\n" + Coords(p.problem))) ToMachine(p.problem);
            Divider(PX, Bottom - 79, PW);
            if (Btn(new Rect(PX, Bottom - 64, 112, 42), "查看配方")) ToRecipe(item.id);
            if (Btn(new Rect(PX + 119, Bottom - 64, 100, 42), "库存用途")) ShowItem(item.id);
            var submit = new Rect(PX + PW - 239, Bottom - 64, 239, 42);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && Hover(submit))
            {
                armedProduct = item.id;
                armedCount = count;
            }
            if (Btn(submit, "提交工单   × " + count, true, ready, 17,
                ready ? "另行生产 " + count + " 件，按整批加工。" : reason))
            {
                // A live inventory filter can change the highlighted product
                // between press and release. Never silently order its neighbor.
                if (armedProduct != null && (armedProduct != item.id || armedCount != count))
                {
                    armedProduct = null;
                    app.Toast("库存已更新，请重新核对成品与数量。", true);
                    return;
                }
                armedProduct = null;
                cached = null;
                readyTick = readyScan = -1;
                if (Feedback(F.Submit(item.id, count), "已提交 " + item.name + " × " + count))
                {
                    terminalTab = 1;
                    int latest = F.orders.Count - 1;
                    currentOrder = latest >= 0 ? F.orders[latest].number : -1;
                    queueTab = 0;
                    queueScroll.Reset();
                    queueScroll.Reveal(latest, 65, Height - 162);
                    orderScroll.Reset();
                }
            }
        }

        void MissingCopies(Plan plan, float y)
        {
            // Offer an explicit, limited one-off copy. Never auto-link an order.
            foreach (var s in plan.missing)
            {
                string id = Factory.UUCost(s.id) > 0 ? s.id : Factory.OreProduct(s.id);
                if (Factory.UUCost(id) <= 0 || !F.sampleBook.Contains(id) ||
                    id != s.id && !plan.steps.Exists(step => step.id == id)) continue;
                var m = F.machines.Find(x => x.id == "replicator" && x.online && x.unit.copies == 0);
                if (m == null) return;
                int n = Math.Min(s.count, 16);
                if (Btn(new Rect(PX + PW - 266, y, 266, 36), "临时补件   " + Name(id) + " × " + n, false, true, 14,
                    "可用已扫描的成品替代缺少的原料。预计消耗 " + (n * Factory.UUCost(id)) + " UU。\n前往复制机确认，完成后请重新核对工单。"))
                    app.PreviewCopies(m, id, n);
                return;
            }
        }

        void PlanFluids(Rect area, Plan plan)
        {
            float y = area.y;
            foreach (var s in plan.fluids)
            {
                int stock = F.OrderFluid(plan, s.id, out var host, out int circuits, out int hosts);
                Skin(new Rect(area.x, y, area.width, 48), "slot");
                Icon(new Rect(area.x + 9, y + 8, 32, 32), s.id);
                Text(new Rect(area.x + 49, y, 145, 48), Name(s.id), 15, Ink, TextAnchor.MiddleLeft, true);
                string info = "需 " + Num(s.count) + " mB    可用 " + Num(stock);
                Text(new Rect(area.x + 127, y + 2, 230, 23), info, 14, stock < s.count ? Gold : Accent);
                Text(new Rect(area.x + 127, y + 23, 226, 21), circuits == 0 ? "未接通可供料的样板设备" :
                    hosts + " 台设备   /   " + circuits + " 条独立管网", 13, Muted);
                if (Btn(new Rect(area.xMax - 99, y + 7, 91, 34), host == null ? "接入设备" : "检查管网", false, true, 14))
                {
                    var who = host ?? FirstDevice("chemical");
                    if (who == null) ToBuild("chemical"); else ToMachine(who);
                }
                y += 50;
            }
            Text(new Rect(area.x + 2, area.yMax - 27, area.width, 26),
                "仅统计联网样板的管网。不同管网独立供料，缺料时工单等待。", 14, Muted);
        }

        void Stacks(Rect area, List<Stack> items, string emptyTitle, string emptyBody, bool showMachine = false, bool warning = false, Plan plan = null)
        {
            Skin(area, "well");
            if (items == null || items.Count == 0) { Empty(area, emptyTitle, emptyBody); return; }
            const float rowHeight = 46;
            orderScroll.Begin(area, items.Count * rowHeight - 4, Bg, Accent);
            int last = orderScroll.Last(rowHeight, items.Count);
            for (int i = orderScroll.First(rowHeight); i < last; i++)
            {
                Stack item = items[i];
                string id = item.id;
                Rect r = new Rect(0, orderScroll.Y(i, rowHeight), orderScroll.Width, rowHeight - 4);
                Recipe recipe = Catalog.Recipe(id);
                bool missing = false;
                if (plan != null) foreach (var s in plan.unregistered) if (s.id == id) { missing = true; break; }
                Skin(r, Hover(r) ? "button" : "slot");
                Text(new Rect(3, r.y, 32, r.height), (i + 1).ToString("00"), 13, Muted, TextAnchor.MiddleCenter);
                Icon(new Rect(37, r.y + 7, 28, 28), id);
                Text(new Rect(74, r.y, 134, r.height), Name(id), 15, Ink);
                string info;
                if (showMachine && recipe != null)
                {
                    int batches = Mathf.CeilToInt(item.count / (float)recipe.count);
                    info = Name(recipe.machine) + (warning || missing ? " · 待登记" : " · " + StockText(batches) + " 批");
                }
                else info = "可用 " + StockText(F.Count(id));
                Text(new Rect(209, r.y, r.width - 310, r.height), info, 13, missing ? Gold : Muted);
                Text(new Rect(r.xMax - 101, r.y, 90, r.height), (warning && !showMachine ? "缺 " : "× ") + StockText(item.count),
                    15, warning ? Gold : Accent, TextAnchor.MiddleRight, true);
                string help = showMachine && recipe != null ? "查看对应设备与样板" :
                    recipe != null ? "查看制作方式" : Catalog.IsOre(id) ? "打开采矿机目录" : "查看库存和用途";
                if (Hit(r, true, Name(id) + " × " + Num(item.count) + "    可用 " + Num(F.Count(id)) + "\n" + help))
                {
                    if (showMachine && recipe != null)
                    {
                        Machine machine = FirstDevice(recipe.machine, id);
                        if (machine != null) ToMachine(machine, id);
                        else ToBuild(recipe.machine);
                    }
                    else if (recipe != null) ToRecipe(id);
                    else if (Catalog.IsOre(id)) ToBuild("miner");
                    else ShowItem(id);
                }
            }
            orderScroll.End();
        }

        Machine OrderMachines(Order selected)
        {
            assignedBays.Clear();
            foreach (var m in F.machines)
                for (int i = 0; i < m.Stations; i++)
                    if (m.BayJob(i) == selected.number) assignedBays.Add((m,i));
            if (queueTab == 2)
            {
                Rect area = new Rect(DX, Top + 230, DW, 182);
                if (assignedBays.Count == 0)
                    Empty(area, "尚未派到设备", "等待分配工位。可在「剩余工序」中检查设备和样板。");
                else
                {
                    const float pitch = 55;
                    orderScroll.Begin(area, assignedBays.Count * pitch - 5, Bg, Accent);
                    for (int j = orderScroll.First(pitch); j < orderScroll.Last(pitch, assignedBays.Count); j++)
                    {
                        var pair = assignedBays[j];
                        Machine m = pair.machine;
                        int b = pair.bay;
                        float y = orderScroll.Y(j, pitch);
                        float w = orderScroll.Width;
                        string id = m.BayProduct(b);
                        Skin(new Rect(0, y, w, 50), "slot");
                        Icon(new Rect(12, y + 10, 30, 30), id);
                        Text(new Rect(53, y + 3, 300, 22), Name(m.id) + " #" + m.uid + "    /    工位 " + (b + 1), 15);
                        Text(new Rect(53, y + 25, 210, 20), Name(id), 14, Muted);
                        Text(new Rect(w - 302, y + 4, 70, 22), m.BayProgress(b).ToString("P0"), 14, Accent, TextAnchor.MiddleRight);
                        Bar(new Rect(266, y + 33, w - 501, 4), m.BayProgress(b), m.online && m.connected ? Accent : Gold);
                        if (Btn(new Rect(w - 217, y + 7, 110, 36), "查看设备", false, true, 15)) ToMachine(m, id, b);
                        if (Btn(new Rect(w - 99, y + 7, 89, 36), "定位", false, true, 15)) app.Focus(m);
                    }
                    orderScroll.End();
                }
            }
            return selected.problem ?? (assignedBays.Count == 0 ? null : assignedBays[0].machine);
        }

        void DrawQueue(bool history)
        {
            List<Order> list = history ? F.history : F.orders;
            Rect area = new Rect(PadX, Top + 68, PadW, Height - 162);
            if (list.Count == 0)
            {
                Empty(area, history ? "还没有历史工单" : "没有进行中的工单", history ? "这里保留最近 20 笔已结束的订单。" : "可在新建工单中查看配方与材料。");
                Empty(new Rect(DX, Top + 16, DW, 380), history ? "工单归档" : "等待派工", "完成后成品自动存入本世界的共享库存。");
                if (Btn(new Rect(DX + DW / 2 - 103, Top + 302, 206, 44), "新建工单", true)) terminalTab = 0;
                return;
            }
            Order selected = null;
            foreach (Order value in list) if (value.number == currentOrder) { selected = value; break; }
            if (selected == null)
            {
                selected = list[0];
                currentOrder = selected.number;
                queueScroll.Reset();
                orderScroll.Reset();
            }
            const float pitch = 65;
            queueScroll.Begin(area, list.Count * pitch - 6, Bg, Accent);
            int last = queueScroll.Last(pitch, list.Count);
            for (int i = queueScroll.First(pitch); i < last; i++)
            {
                var value = list[i];
                var row = new Rect(0, queueScroll.Y(i, pitch), queueScroll.Width, pitch - 6);
                if (ListItem(row, value == selected, value.id, "#" + value.number + "   " + Name(value.id), value.status, "× " + value.count, value.problem == null ? Accent : Gold, value.status))
                {
                    currentOrder = value.number;
                    selected = value;
                    confirmCancel = -1;
                    orderScroll.Reset();
                }
                if (!history) Bar(new Rect(6, row.yMax - 5, row.width - 12, 3), value.progress, value.problem != null ? Gold : Accent);
            }
            queueScroll.End();
            Color status = selected.problem == null ? Accent : Gold;
            string origin = selected.automatic ? "智能补货" : "手动下单";
            string allocation = history ? "" : selected.allocated ? "    /    已分配工单位" : "    /    等待分配";
            DetailHeading(selected.id, Name(selected.id) + "  × " + selected.count,
                selected.status + "    /    " + origin + allocation + "    /    存储 " + Num(selected.memory), "工单   #" + selected.number, status);
            Label(DX, Top + 122, DW - 160, $"成品完成   {selected.produced} / {selected.count}");
            Text(new Rect(DX + DW - 160, Top + 122, 160, 24), selected.progress.ToString("P0"), 16, status, TextAnchor.MiddleRight, true);
            Bar(new Rect(DX, Top + 155, DW, 8), selected.progress, status);
            if (!history)
            {
                int next = Strip(new Rect(DX, Top + 186, DW, 34), queueTab, InFlightTabs);
                if (queueTab != next) orderScroll.Reset();
                queueTab = next;
                if (queueTab == 0) Stacks(new Rect(DX, Top + 230, DW, 182), selected.steps, "没有待派工序", "已在机器中加工的批次不会重复派发。", true);
                else if (queueTab == 1) Stacks(new Rect(DX, Top + 230, DW, 182), selected.held, "没有待用材料", "已经送到机器中的材料不再计入这里。");
                Machine focus = OrderMachines(selected);
                if (queueTab == 2 && selected.problem == null)
                    Label(DX, Top + 433, DW, "本单已派发 " + assignedBays.Count + " 个工位    /    点击「查看设备」检查对应工位。");
                else if (focus != null)
                {
                    string name = Name(focus.id) + "  #" + focus.uid;
                    Label(DX, Top + 433, DW - 242, name + "   /   " + focus.status, status);
                    if (Btn(new Rect(DX + DW - 226, Top + 428, 108, 35), "查看设备", false, true, 15)) ToMachine(focus);
                    if (Btn(new Rect(DX + DW - 108, Top + 428, 108, 35), "定位设备", false, true, 15)) app.Focus(focus);
                }
            }
            else
                Empty(new Rect(DX, Top + 174, DW, 274), selected.status, "该工单已结束。再次生产会按当前库存重新计算加工步骤。");
            Divider(DX, Bottom - 79, DW);
            if (Btn(new Rect(DX + DW - 178, Bottom - 64, 178, 42), history ? "再做一单" : "新建工单", true))
            {
                ToOrder(selected.id);
                quantity = selected.count.ToString();
            }
            if (history) return;
            bool confirm = confirmCancel == selected.number && Time.unscaledTime < confirmEnd;
            if (Btn(new Rect(DX, Bottom - 64, 167, 42), confirm ? "再次点击确认" : "取消工单", false, true, 16, "取消未完成的工序，释放剩余物料"))
            {
                if (!confirm) { confirmCancel = selected.number; confirmEnd = Time.unscaledTime + 5f; }
                else
                {
                    Feedback(F.Cancel(selected.number), "工单已取消，剩余库存已释放");
                    readyScan = readyTick = confirmCancel = -1;
                    currentOrder = -1;
                }
            }
            if (confirm) Text(new Rect(DX + 182, Bottom - 64, DW - 376, 42), "确认后将释放未用物料", 14, Gold);
        }
    }
}
