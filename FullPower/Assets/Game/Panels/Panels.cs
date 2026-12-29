using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    /// <summary>Single in-game workbench shared by the production and progression pages.</summary>
    public sealed partial class Panels
    {
        readonly GameApp app;
        Factory F => app.F;
        const float X = 132, Y = 45, W = 1176, H = 720;
        const float L = X + 24, R = X + W - 24, Top = Y + 136, Bottom = Y + H - 24;
        const float Height = Bottom - Top, Width = R - L;
        const float LeftWidth = 416, RightX = L + LeftWidth + 18, RightWidth = R - RightX;
        const float DX = RightX + 22, DW = RightWidth - 44;
        const float PadX = L + 16, PadW = LeftWidth - 32;
        static readonly string[] Pages = { "build", "inventory", "craft", "terminal", "quests", "research", "stats", "machine" };
        static readonly string[] Names = { "建造", "库存", "制作", "终端", "任务", "研究", "统计" };
        static readonly string[] Titles = { "建筑目录", "共享库存", "手工制作", "合成终端", "任务书", "技术研究", "生产统计", "设备控制" };
        static readonly string[] Descriptions = {
            "选择设施并放置，或将常用设施固定在快捷栏",
            "同一世界共享库存，其他世界单独存放",
            "使用当前库存制作物品，每批按配方消耗材料",
            "预览完整用料，交给已联网的设备生产",
            "追踪建设目标，完成任务后领取物资",
            "投入生产材料，解锁更复杂的制造能力",
            "对比生产与消耗，找出限制工厂产能的环节",
            "查看运行情况并管理设备配置"
        };
        string lastPage;
        int lastDraw = -1;
        Machine previousTarget;
        bool entering;

        public Panels(GameApp app) => this.app = app;
        public void OrderItem(string id)=>ToOrder(id);
        public void BrowseRecipe(string id)=>ToRecipe(id);
        public void ResearchItem(string id)=>ToTech(id);
        public void BrowseBuild(string id)=>ToBuild(id);

        // HUD links open on the exact row shown in the status strip.
        public void ShowOrder(int number)
        {
            terminalTab = 1;
            queueTab = 0;
            currentOrder = number;
            orderScroll.Reset();
            queueScroll.Reset();
            int index = F.orders.FindIndex(job => job.number == number);
            if (index < 0)
            {
                terminalTab = 2;
                index = F.history.FindIndex(job => job.number == number);
            }
            queueScroll.Reveal(index, 65, Height - 162);
            app.Open("terminal");
        }

        public void ShowQuest(string id)
        {
            selectedQuest = id;
            chapter = 0;
            questScroll.Reveal(Catalog.Quests.IndexOf(Catalog.Quest(id)), 67, Height - 198);
            app.Open("quests");
        }

        public void ShowItem(string id)
        {
            if (F.Count(id) <= 0 && F.Reserved(id) <= 0) includeEmpty = true;
            stock.Select(id);
            usageScroll.Reset();
            app.Open("inventory");
        }

        public void Draw(string page, Machine target)
        {
            int index = Array.IndexOf(Pages, page);
            if (index < 0 || F == null) return;
            entering = lastPage != page || lastDraw < Time.frameCount - 1 ||
                ((index == 7 || index == 2) && previousTarget != target);
            if (entering)
            {
                GUI.FocusControl(null);
                lastPage = page;
                previousTarget = target;
            }
            lastDraw = Time.frameCount;
            Box(new Rect(X + 5, Y + 6, W, H), new Color(0, 0, 0, .35f));
            Box(new Rect(X, Y, W, H), Bg);
            Skin(new Rect(X, Y, W, 70), "panel");
            Border(new Rect(X, Y, W, H), Edge);
            Box(new Rect(X, Y + 1, 4, 68), Accent);
            Icon(new Rect(L, Y + 17, 36, 36), index < 7 ? GameApp.Signals[index] : target?.id ?? "miner");
            Text(new Rect(L + 52, Y + 12, 144, 46), Titles[index], 24, Ink, TextAnchor.MiddleLeft, true);
            Text(new Rect(L + 202, Y + 12, 510, 46), Descriptions[index], 15, Muted);
            if (F.creative)
                Badge(R - 212, Y + 21, 82, "创造模式", Gold);
            if (Btn(new Rect(R - 112, Y + 16, 112, 38), "关闭   Esc", false, true, 15))
            {
                Go("");
                return;
            }
            const float tw = (Width - 6 * 6) / 7;
            for (int i = 0; i < 7; i++)
            {
                var t = new Rect(L + (tw + 6) * i, Y + 82, tw, 38);
                bool on = index == i;
                FillChoice(t, on, false);
                Text(new Rect(t.x + 14, t.y, 41, t.height), Names[i], 16, on ? Accent : Ink, TextAnchor.MiddleLeft, on);
                Text(new Rect(t.xMax - 102, t.y, 90, t.height), app.PanelKey(i), 14, on ? Accent : Muted, TextAnchor.MiddleRight);
                if (Hit(t, !on))
                {
                    Go(Pages[i]);
                    return;
                }
            }
            switch (page)
            {
                case "build": DrawBuild(); break;
                case "inventory": DrawInventory(); break;
                case "craft": DrawCraft(target); break;
                case "terminal": DrawTerminal(); break;
                case "machine": DrawMachine(target); break;
                case "quests": DrawQuests(); break;
                case "research": DrawResearch(); break;
                case "stats": DrawStats(); break;
            }
        }

        void Go(string page, Machine target = null)
        {
            GUI.FocusControl(null);
            app.Open(page, target);
        }

        bool Feedback(string failure, string done)
        {
            bool ok = string.IsNullOrEmpty(failure);
            app.Toast(ok ? done : failure, !ok);
            return ok;
        }

        static string Num(int count) => count.ToString("N0", CultureInfo.InvariantCulture);
        static string Name(string id) => string.IsNullOrEmpty(id) ? "无" : Catalog.Name(id);
        static Color Tint(Color c, float ratio = .14f) => Color.Lerp(Panel, c, ratio);
        static bool Match(string name, string query) =>
            string.IsNullOrWhiteSpace(query) || (name ?? "").IndexOf(query.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;

        static void Split()
        {
            Surface(new Rect(L, Top, LeftWidth, Height));
            Surface(new Rect(RightX, Top, RightWidth, Height));
        }

        static void Surface(Rect area)
        {
            Box(area, Panel);
            Border(area, Edge);
        }

        static void Divider(float x, float y, float width) => Box(new Rect(x, y, width, 1), Edge);

        static void Label(float x, float y, float w, string text, Color? color = null)
        {
            Text(new Rect(x, y, w, 24), text, 14, color ?? Muted, TextAnchor.MiddleLeft, true);
        }

        static void Badge(float x, float y, float w, string text, Color c, float h = 28)
        {
            Rect r = new Rect(x, y, w, h);
            Box(r, Tint(c));
            Text(r, text, 14, c, TextAnchor.MiddleCenter, true);
        }

        static void FillChoice(Rect r, bool selected, bool vertical = true)
        {
            Box(r, selected ? Tint(Accent, .13f) : Hover(r) ? Color.Lerp(Raised, Ink, .06f) : Raised);
            if (!selected) return;
            Box(vertical ? new Rect(r.x, r.y, 3, r.height) : new Rect(r.x, r.yMax - 2, r.width, 2), Accent);
        }

        static bool Hit(Rect r, bool live = true, string tip = null)
        {
            if (!string.IsNullOrEmpty(tip) && Hover(r)) Tip(tip);
            if (!live || !GUI.Button(r, GUIContent.none, GUIStyle.none)) return false;
            GUI.FocusControl(null);
            Sound();
            return true;
        }

        static int Strip(Rect area, int current, string[] choices)
        {
            float width = (area.width + 4) / choices.Length - 4;
            for (int i = 0; i < choices.Length; i++)
            {
                var r = new Rect(area.x + (width + 4) * i, area.y, width, area.height);
                bool on = i == current;
                FillChoice(r, on, false);
                Text(r, choices[i], 15, on ? Accent : Ink, TextAnchor.MiddleCenter, on);
                if (Hit(r, !on)) current = i;
            }
            return current;
        }

        static string Search(float x, float y, float w, string value, string placeholder)
        {
            string next = UI.Input(new Rect(x, y, w - 40, 36), value ?? "", placeholder, 28);
            if (Btn(new Rect(x + w - 36, y, 36, 36), "×", false, !string.IsNullOrEmpty(next), 19, "清空搜索"))
            {
                GUI.FocusControl(null);
                return "";
            }
            return next;
        }

        static void Empty(Rect area, string title, string subtitle)
        {
            float cy = area.center.y;
            Text(new Rect(area.x, cy - 43, area.width, 32), title, 18, Ink, TextAnchor.MiddleCenter, true);
            Text(new Rect(area.x + 12, cy - 6, area.width - 24, 54), subtitle, 14, Muted, TextAnchor.UpperCenter, false, true);
        }

        static void DetailHeading(string id, string caption, string description, string flag, Color flagColor)
        {
            Box(new Rect(DX, Top + 21, 66, 66), Bg);
            Icon(new Rect(DX + 9, Top + 30, 48, 48), id);
            Text(new Rect(DX + 83, Top + 20, DW - 245, 36), caption, 23, Ink, TextAnchor.MiddleLeft, true);
            Text(new Rect(DX + 83, Top + 52, DW - 83, 46), description, 15, Muted, TextAnchor.MiddleLeft, false, true);
            if (!string.IsNullOrEmpty(flag)) Badge(DX + DW - 152, Top + 24, 152, flag, flagColor);
            Divider(DX, Top + 106, DW);
        }

        static void Metric(float x, float y, float w, string key, string value, Color? c = null)
        {
            Box(new Rect(x, y, w, 68), Bg);
            Text(new Rect(x + 14, y + 6, w - 24, 22), key, 14, Muted);
            Text(new Rect(x + 14, y + 28, w - 24, 32), value, 19, c ?? Ink, TextAnchor.MiddleLeft, true);
        }

        static bool ListItem(Rect row, bool chosen, string id, string label, string desc, string value, Color valueColor, string tip = null)
        {
            FillChoice(row, chosen);
            if (!string.IsNullOrEmpty(id))
                Icon(new Rect(row.x + 12, row.center.y - 17, 34, 34), id);
            float titleX = row.x + (string.IsNullOrEmpty(id) ? 14 : 58);
            Text(new Rect(titleX, row.y + 4, row.xMax - titleX - 108, 24), label, 16, chosen ? Accent : Ink, TextAnchor.MiddleLeft, true);
            Text(new Rect(titleX, row.y + 27, row.xMax - titleX - 8, 21), desc, 14, Muted);
            Text(new Rect(row.xMax - 117, row.y + 4, 106, 24), value, 14, valueColor, TextAnchor.MiddleRight);
            return Hit(row, true, tip);
        }
    }
}
