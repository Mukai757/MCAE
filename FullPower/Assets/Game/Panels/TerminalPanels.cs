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
        readonly string[] planTabs = new string[4];
        static readonly string[] InFlightTabs = { "剩余工序", "专用库存" };
        static readonly int[] Presets = { 1, 5, 10, 25, 100 };
        int terminalTab, planTab, queueTab, currentOrder = -1, confirmCancel = -1;
        string quantity = "1", previewId;
        Plan cached;
        int previewCount, previewTick;
        float confirmEnd;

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
            Split();
            terminalTabs[1] = "进行中  " + F.orders.Count;
            int before = terminalTab;
            terminalTab = Strip(new Rect(PadX, Top + 16, PadW, 38), terminalTab, terminalTabs);
            if (terminalTab != before || entering)
            {
                cached = null;
                confirmCancel = -1;
                if (before != terminalTab)
                {
                    queueScroll.Reset();
                    orderScroll.Reset();
                    currentOrder = -1;
                    queueTab = 0;
                }
            }
            Divider(PadX, Bottom - 77, PadW);
            var terminal = FirstDevice("terminal");
            bool online = F.HasTerminal;
            string network = online ? $"并行槽 {F.cpus}     频道 {F.channels} / {F.channelLimit}" : terminal == null ? "尚未放置合成终端" : "合成终端离线";
            Text(new Rect(PadX, Bottom - 63, PadW - 110, 22), network, 15, online ? Accent : Gold, TextAnchor.MiddleLeft, true);
            Text(new Rect(PadX, Bottom - 40, PadW - 110, 21), $"空白样板 {Num(F.Count("pattern"))}     累计完成 {F.completed} 单", 14, Muted);
            if (Btn(new Rect(PadX + PadW - 100, Bottom - 60, 100, 41), terminal == null ? "建造终端" : "网络详情", false, true, 14))
            {
                if (terminal != null) ToMachine(terminal);
                else ToBuild("terminal");
            }
            if (terminalTab == 0) DrawPlan();
            else DrawQueue(terminalTab == 2);
        }

        int QuantityField()
        {
            float y = Top + 88;
            const float a = DX + 95;
            Label(DX, y + 6, 89, "新增数量");
            int.TryParse(quantity, out int old);
            if (Btn(new Rect(a, y, 34, 36), "−", false, old > 1, 19)) quantity = (old - 1).ToString();
            quantity = UI.Input(new Rect(a + 39, y, 81, 36), quantity, "1～999", 3);
            if (Btn(new Rect(a + 125, y, 34, 36), "+", false, old < 999, 18)) quantity = Mathf.Max(1, old + 1).ToString();
            for (int i = 0; i < Presets.Length; i++)
            {
                int n = Presets[i];
                if (Btn(new Rect(DX + DW - 354 + 72 * i, y, 66, 36), "×" + n, false, true, 14))
                    quantity = n.ToString();
            }
            return int.TryParse(quantity, System.Globalization.NumberStyles.None, null, out int count) && count >= 1 && count <= 999 ? count : 0;
        }

        void DrawPlan()
        {
            ItemDef item = Browser(request, Source.Order, Top + 67, Bottom - 91);
            if (item == null) { Empty(new Rect(RightX, Top, RightWidth, Height), "选择工单成品", "可先预览材料需求，再建造终端和生产设备。"); return; }
            if (previewId != item.id)
            {
                planTab = 0;
                orderScroll.Reset();
            }
            int count = QuantityField();
            Icon(new Rect(DX, Top + 21, 49, 49), item.id);
            Text(new Rect(DX + 65, Top + 14, 256, 36), item.name, 22, Ink, TextAnchor.MiddleLeft, true);
            Text(new Rect(DX + 65, Top + 48, 266, 24), $"现有 {Num(F.Count(item.id))} 件   /   成品额外生产", 14, Muted);
            if (count == 0)
            {
                Empty(new Rect(DX, Top + 145, DW, 300), "数量无效", "请输入 1～999 的整数。");
                return;
            }
            if (cached == null || F.ticks != previewTick || previewCount != count || previewId != item.id)
            {
                previewTick = F.ticks;
                previewId = item.id;
                previewCount = count;
                cached = F.Preview(item.id, count);
            }
            Plan p = cached;
            Text(new Rect(DX + DW - 310, Top + 14, 310, 36), "预计产出   " + Num(p.output) + " 件", 19, Accent, TextAnchor.MiddleRight, true);
            Text(new Rect(DX + DW - 310, Top + 48, 310, 24), $"串行工时 {p.seconds:0.#} 秒   /   {p.steps.Count} 项工序", 14, Muted, TextAnchor.MiddleRight);
            planTabs[0] = "加工步骤  " + p.steps.Count;
            planTabs[1] = "预留用料  " + p.reserve.Count;
            planTabs[2] = "缺少物料  " + p.missing.Count;
            planTabs[3] = "待登记  " + p.unregistered.Count;
            int tab = Strip(new Rect(DX, Top + 142, DW, 34), planTab, planTabs);
            if (planTab != tab) orderScroll.Reset();
            planTab = tab;
            Rect list = new Rect(DX, Top + 187, DW, 180);
            if (tab == 0)
                Stacks(list, p.steps, "还没有可执行的步骤", "先解锁配方，并检查递归用料。", true, false, p);
            if (tab == 1)
                Stacks(list, p.reserve, "无需预留", "只有提交工单后才会占用物料。");
            if (tab == 2)
                Stacks(list, p.missing, "没有原料缺口", "所需原料可以从现有库存中取得。", false, true);
            if (tab == 3)
                Stacks(list, p.unregistered, "没有待登记的配方", "每台机器只需为每类配方登记一次样板。", true, true);

            Rect note = new Rect(DX, Top + 378, DW, 48);
            Color state = p.ready ? Accent : Gold;
            Box(note, Tint(state, .09f));
            string reason = p.ready ? "可以提交。系统会重新核对库存并预留材料，整批多产的零件将回到库存。" : p.error;
            Text(new Rect(note.x + 12, note.y, note.width - 24, note.height), reason, 15, state, TextAnchor.MiddleLeft, false, true);
            bool needsTech = !F.Unlocked(item.id) || !F.HasTech("automation");
            string tech = !F.HasTech("automation") ? "automation" : item.tech;
            bool needsPattern = p.unregistered.Count > 0;
            float actionY = Top + 438;
            if (needsTech)
            {
                if (Btn(new Rect(DX, actionY, 214, 34), "前往研究   " + Name(tech), false, true, 15)) ToTech(tech);
            }
            else if (needsPattern)
            {
                if (Btn(new Rect(DX, actionY, 204, 34), $"补齐 {p.unregistered.Count} 种样板", false, true, 15, "自动选择联网的机器，登记全部缺少的样板"))
                {
                    Feedback(F.Register(p), "已补齐工单所需的样板");
                    cached = null;
                }
                if (Btn(new Rect(DX + 214, actionY, 150, 34), "制作空白样板", false, true, 15)) ToRecipe("pattern");
            }
            else if (p.missing.Count > 0)
            {
                if (Btn(new Rect(DX, actionY, 168, 34), "查看缺少物料", false, true, 15)) { planTab = 2; orderScroll.Reset(); }
            }
            if (p.problem != null && Btn(new Rect(DX + DW - 212, actionY, 212, 34), "检查 " + Name(p.problem.id) + "  #" + p.problem.uid, false, true, 15))
                ToMachine(p.problem);
            Divider(DX, Bottom - 78, DW);
            if (Btn(new Rect(DX, Bottom - 64, 142, 42), "查看配方")) ToRecipe(item.id);
            if (Btn(new Rect(DX + DW - 241, Bottom - 64, 241, 42), "提交工单   × " + count, true, p.ready, 17, p.ready ? null : p.error))
            {
                cached = null;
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

        void Stacks(Rect area, List<Stack> items, string emptyTitle, string emptyBody, bool showMachine = false, bool warning = false, Plan plan = null)
        {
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
                Box(r, Hover(r) ? Raised : Bg);
                Text(new Rect(0, r.y, 42, r.height), (i + 1).ToString("00"), 13, Muted, TextAnchor.MiddleCenter);
                Icon(new Rect(44, r.y + 7, 28, 28), id);
                Text(new Rect(86, r.y, 162, r.height), Name(id), 16, Ink);
                string info;
                if (showMachine && recipe != null)
                {
                    int batches = Mathf.CeilToInt(item.count / (float)recipe.count);
                    info = Name(recipe.machine) + (warning || missing ? "   /   待登记" : "   /   " + batches + " 批");
                }
                else info = "当前可用   " + Num(F.Count(id));
                Text(new Rect(245, r.y, 221, r.height), info, 14, missing ? Gold : Muted);
                Text(new Rect(r.xMax - 154, r.y, 138, r.height), (warning && !showMachine ? "缺 " : "× ") + Num(item.count), 16, warning ? Gold : Accent, TextAnchor.MiddleRight, true);
                if (Hit(r, true, showMachine && recipe != null ? "查看对应设备与样板" : recipe != null ? "查看制作方式" : "打开采矿机目录"))
                {
                    if (showMachine && recipe != null)
                    {
                        Machine machine = FirstDevice(recipe.machine, id);
                        if (machine != null) ToMachine(machine, id);
                        else ToBuild(recipe.machine);
                    }
                    else if (recipe != null) ToRecipe(id);
                    else ToBuild("miner");
                }
            }
            orderScroll.End();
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
            DetailHeading(selected.id, Name(selected.id) + "  × " + selected.count, selected.status, "工单   #" + selected.number, status);
            Label(DX, Top + 122, DW - 160, $"成品完成   {selected.produced} / {selected.count}");
            Text(new Rect(DX + DW - 160, Top + 122, 160, 24), selected.progress.ToString("P0"), 16, status, TextAnchor.MiddleRight, true);
            Bar(new Rect(DX, Top + 155, DW, 8), selected.progress, status);
            if (!history)
            {
                int next = Strip(new Rect(DX, Top + 186, DW, 34), queueTab, InFlightTabs);
                if (queueTab != next) orderScroll.Reset();
                queueTab = next;
                if (queueTab == 0) Stacks(new Rect(DX, Top + 230, DW, 182), selected.steps, "没有待派工序", "已在机器中加工的批次不会重复派发。", true);
                else Stacks(new Rect(DX, Top + 230, DW, 182), selected.held, "没有待用材料", "已经送到机器中的材料不再计入这里。");
                Machine focus = selected.problem;
                if (focus == null) foreach (var m in F.machines) if (m.job == selected.number) { focus = m; break; }
                if (focus != null)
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
                    confirmCancel = -1;
                    currentOrder = -1;
                }
            }
            if (confirm) Text(new Rect(DX + 182, Bottom - 64, DW - 376, 42), "确认后将释放未用物料", 14, Gold);
        }
    }
}
