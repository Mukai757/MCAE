using System;
using System.Text;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class Panels
    {
        const float TrayX = DeviceX + 36, TrayW = DeviceW - 166, TrayY = Top + 73, TrayH = 144;

        int OreBatch(Machine m) => 1 + (m.deepSeam ? 1 : 0) + (F.HasTech("extraction") ? 1 : 0);

        // Product reflects a committed batch. An empty bay may still have a
        // fixed recipe. Keep its preview visibly distinct from a running job.
        static string Intent(Machine m, int bay)
        {
            if (m.id == "miner") return m.ore;
            string actual = m.BayProduct(bay);
            if (!string.IsNullOrEmpty(actual)) return actual;
            string selected = m.BayRecipe(bay);
            if (string.IsNullOrEmpty(selected)) selected = m.selected;
            return selected == "-" || selected == "*" ? "" : selected;
        }

        static string BayState(Machine m, int bay)
        {
            if (!m.enabled) return "已关闭";
            if (!m.online) return "未供电";
            if (m.BayJob(bay) != 0 && !m.connected) return "等待联网";
            string s = m.BayStatus(bay);
            return string.IsNullOrEmpty(s) ? "待命" : s;
        }

        static void PowerMeter(Machine m, Rect r)
        {
            bool cell = m.id == "energy_cell";
            float supply = cell ? m.stored / (float)Factory.CellEnergy : m.enabled && m.online ? m.rate : 0;
            float fraction = Mathf.Clamp01(supply);
            Skin(r, "well");
            float left = r.x + 5, width = r.width - 10, usable = r.height - 10;
            float level = usable * fraction;
            if (level > 0)
            {
                for (int seg = 0; seg < 12; seg++)
                {
                    float start = seg * usable / 12;
                    if (start >= level) break;
                    float top = Mathf.Min(level, (seg + 1) * usable / 12);
                    Box(new Rect(left, r.yMax - 5 - top, width, top - start),
                        Color.Lerp(Gold, Ink, .03f * seg));
                }
                Box(new Rect(left, r.yMax - 5 - level, 3, level), Color.Lerp(Gold, Ink, .35f));
                Box(new Rect(left + width - 4, r.yMax - 5 - level, 4, level), A(Bg, .28f));
            }
            for (int i = 1; i < 12; i++)
                Box(new Rect(left, r.y + 5 + usable * i / 12, width, 1), A(Bg, .74f));
            if (!cell && m.enabled && fraction < .9999f)
                Box(new Rect(left, r.y + 5, width, 5), A(Red, .7f + Mathf.Sin(Time.unscaledTime * 5) * .28f));
            if (!Hover(r)) return;
            Tip((cell ? "储能 " : "供电比例 ") + fraction.ToString("P1") +
                "\n本机负荷 " + Num(m.power) + " kW    启动附加 " + Num(m.startupKW) + " kW" +
                "\n电网供给 " + Num(m.supply) + " kW    需求 " + Num(m.demand) + " kW");
        }

        void SideAction(Machine m, int tab, string title, string sprite, float y, float height)
        {
            var r = new Rect(DeviceX + DeviceW - 120, y, 120, height);
            Skin(r, Hover(r) ? "active" : "tab");
            IconCaption(r, sprite, title, 20, 15, Hover(r) ? Accent : Ink, true, 8);
            string hint = tab == 0 ? Factory.Grades[m.grade] + "机身   扩展 " + (m.augments?.Count ?? 0) + "/" + m.grade +
                "\n模块速度 ×" + F.ModuleSpeed(m).ToString("0.#") + "    点击查看机身和扩展" :
                tab == 1 ? "为工位指定配方或工单策略" : tab == 2 ? "查看电网、优先级与通量网络" : "设置智能补货和自动下单";
            if (Hit(r, true, hint)) app.OpenUpgrade(m, tab);
        }

        void Workstations(Machine m)
        {
            const float y = TrayY;
            bool expand = Factory.CanExpand(m);
            Color tone = m.id == "furnace" ? Gold : Accent;
            PowerMeter(m, new Rect(DeviceX, y, 26, TrayH));
            Skin(new Rect(TrayX, y, TrayW, TrayH), "well");
            if (m.Stations > 1) BayRack(m, tone);
            else SingleStation(m, tone);

            if (expand)
            {
                SideAction(m, 0, "改装", "upgrade", y, 33);
                SideAction(m, 1, "工位派工", "rack_chip", y + 37, 33);
                SideAction(m, 2, "电网", "electric", y + 74, 33);
                SideAction(m, 3, "智能补货", "pattern", y + 111, 33);
            }
            else
            {
                SideAction(m, 0, "改装", "upgrade", y, 44);
                SideAction(m, 2, "电网", "electric", y + 50, 44);
                SideAction(m, 3, "智能补货", "pattern", y + 100, 44);
            }
            string power = "负荷 " + StockText(m.power) + " kW";
            string supply = "供电 " + m.rate.ToString("P0");
            string output = "产出 " + StockText(m.made);
            string utilization = "利用率 " + m.utilization.ToString("P0");
            const float x = DeviceX, statsY = Top + 226;
            Text(new Rect(x, statsY, 125, 32), power, 14, Ink);
            Text(new Rect(x + 127, statsY, 101, 32), supply, 14, m.rate < .9999f ? Gold : Muted);
            Text(new Rect(x + 233, statsY, 115, 32), utilization, 14, Muted);
            Text(new Rect(x + 350, statsY, 145, 32), output, 14, Accent);
            if (Hover(new Rect(x, statsY, 490, 32)))
                Tip("累计产出 " + Num(m.made) + " 件    利用率 " + m.utilization.ToString("P1") +
                    "\n本机负荷 " + Num(m.power) + " kW    运行工位 " + m.runningBays + " / " + m.Stations);
        }

        static void ProgressArrow(Rect area, float progress, Color lit, bool down)
        {
            float fraction = Mathf.Clamp01(progress);
            const int tip = 7;
            int length = (int)(down ? area.height : area.width) - tip;
            float filled = (length + tip) * fraction;
            Rect Axis(float pos, float size, float thickness) => down ?
                new Rect(area.center.x - thickness * .5f, area.y + pos, thickness, size) :
                new Rect(area.x + pos, area.center.y - thickness * .5f, size, thickness);
            Box(Axis(0, length, 6), Edge);
            if (filled > 0) Box(Axis(0, Mathf.Min(filled, length), 6), lit);
            for (int i = 0; i < tip; i++)
                Box(Axis(length + i, 1, (tip - i) * 2), filled >= length + i ? lit : Edge);
        }

        static void IngredientSlot(Rect slot, string id, string count, Color marker)
        {
            Skin(slot, "slot");
            if (string.IsNullOrEmpty(id)) return;
            bool numbered = !string.IsNullOrEmpty(count);
            // Marker, image and amount share an axis. Even at nine stations
            // the number has a reserved line below the item.
            Box(new Rect(slot.x + 4, slot.y + 3, slot.width - 8, 2), marker);
            float band = numbered ? 13 : 0;
            var image = new Rect(slot.x, slot.y + 5, slot.width, slot.height - 8 - band);
            CenterIcon(image, Mathf.Min(36, image.height), id);
            if (numbered)
            {
                var label = new Rect(slot.x + 2, image.yMax, slot.width - 4, band);
                StackCount(label, count, 12, Ink, TextAnchor.MiddleCenter);
            }
        }

        void SingleStation(Machine m, Color tone)
        {
            bool miner = m.id == "miner";
            string id = Intent(m, 0);
            bool started = !string.IsNullOrEmpty(m.product);
            bool example = !miner && !started && string.IsNullOrEmpty(id) && Catalog.Recipe(recipeFocus)?.machine == m.id;
            if (example) id = recipeFocus;
            var recipe = miner ? null : Catalog.Recipe(id);
            float x = TrayX + 15, y = TrayY + 11;
            string job = m.job > 0 ? "工单 #" + m.job : miner ? "采矿" : started ? "常驻生产" : example ? "配方预览" : "工位待命";
            string target = string.IsNullOrEmpty(id) ? "" : Name(id);
            int inputs = miner ? 1 : recipe?.cost.Count ?? 0;
            float inputWidth = Math.Max(1, inputs) * 55 - 5;
            Text(new Rect(x - 12, y, inputWidth + 24, 24), miner ? "矿脉" : "每批投入", 14, Blue, TextAnchor.MiddleCenter, true);
            Text(new Rect(x + 321, y, 52, 24), "产出", 14, Gold, TextAnchor.MiddleCenter, true);
            Text(new Rect(x + 375, y, 194, 24), job, 14, started ? tone : Muted, TextAnchor.MiddleRight, true);
            for (int i = 0; i < Math.Max(1, inputs); i++)
            {
                var slot = new Rect(x + i * 55, y + 32, 50, 50);
                string source = miner ? m.ore : recipe == null ? "" : recipe.cost[i].id;
                int units = miner || recipe == null ? 0 : recipe.cost[i].count;
                IngredientSlot(slot, source, units > 0 ? units.ToString() : "", Blue);
                if (!string.IsNullOrEmpty(source) && Hit(slot, true, miner ? "查看矿区地图" :
                    Name(source) + " × " + units + "\n可用库存 " + Num(F.Count(source)) + "    点击查看用途"))
                {
                    if (miner) Go("map");
                    else ShowItem(source);
                }
            }
            if (miner)
            {
                Text(new Rect(x + 62, y + 32, 148, 23), target, 16, Ink);
                Text(new Rect(x + 62, y + 56, 148, 24), m.deepSeam ? "原生深矿" : "普通矿脉", 14, Muted);
            }
            float rate = started ? m.progress : 0;
            ProgressArrow(new Rect(x + 222, y + 48, 85, 18), rate, tone, false);
            Text(new Rect(x + 218, y + 20, 92, 23), started ? rate.ToString("P0") : "待机", 14, started ? tone : Muted, TextAnchor.MiddleCenter, true);
            var result = new Rect(x + 321, y + 31, 52, 52);
            int count = miner ? OreBatch(m) : recipe?.count ?? 0;
            IngredientSlot(result, id, count > 0 ? count.ToString() : "", Gold);
            if (!string.IsNullOrEmpty(id) && Hit(result, true, miner ? "查看矿物库存与用途" : "查看制作配方"))
            {
                if (miner) ShowItem(id);
                else ToRecipe(id);
            }
            bool configured = !string.IsNullOrEmpty(m.BayRecipe(0));
            string mode = Mode(configured ? m.BayRecipe(0) : m.selected);
            Text(new Rect(x + 389, y + 29, 180, 28), target == "" ? "暂无在制品" : target, 17, Ink, TextAnchor.MiddleLeft, true);
            string amount = target == "" ? "等待派工或原料" : "可用 " + StockText(F.Count(id)) + " 件";
            Text(new Rect(x + 389, y + 57, 180, 24), amount, 14, Muted);
            string note = miner ? "采矿速度 ×" + (m.miningSpeed * F.ModuleSpeed(m)).ToString("0.##") :
                configured ? "工位指定    " + mode :
                !started && example ? "预览不消耗物资，点「持续生产」开工。" :
                !started ? "在下方选配方持续生产，或登记样板接单。" :
                (F.HasTech("preheat") ? "预热 " + m.warmth + " / 5     " : "") + "模块速度 ×" + F.ModuleSpeed(m).ToString("0.##");
            Text(new Rect(x, y + 93, 355, 27), note, 14, Muted);
            Text(new Rect(x + 357, y + 93, 212, 27), Factory.Grades[m.grade] + "机身    扩展 " + (m.augments?.Count ?? 0) + "/" + m.grade,
                14, Muted, TextAnchor.MiddleRight);
        }

        void BayRack(Machine m, Color tone)
        {
            int n = m.Stations;
            float pitch = (TrayW - 14) / n;
            float left = TrayX + (TrayW - n * pitch) / 2;
            for (int i = 0; i < n; i++)
            {
                var col = new Rect(left + pitch * i + 1, TrayY + 5, pitch - 2, TrayH - 10);
                int job = m.BayJob(i);
                string id = Intent(m, i);
                var recipe = Catalog.Recipe(id);
                bool started = !string.IsNullOrEmpty(m.BayProduct(i));
                bool active = started && m.enabled && m.online && m.BayActive(i);
                string state = BayState(m, i);
                bool warning = !active && (started || !m.online || state.Contains("等待原料") || state.Contains("缺少"));
                Color c = warning ? Gold : active ? tone : Muted;
                if (i == bayFocus || Hover(col))
                {
                    Box(col, A(i == bayFocus ? Accent : Blue, .09f));
                    Border(col, i == bayFocus ? Accent : Blue);
                }
                float fraction = started ? m.BayProgress(i) : 0;
                string text = (n < 7 ? "工位 " : "") + (i + 1).ToString("00") + "  " + (started ? fraction.ToString("0%") : "—");
                Text(new Rect(col.x, col.y, col.width, 19), text, n < 7 ? 13 : 12, c, TextAnchor.MiddleCenter, true);
                var input = new Rect(col.center.x - 19, col.y + 19, 38, 38);
                if (recipe != null && recipe.cost.Count > 0)
                {
                    int visible = Math.Min(recipe.cost.Count, n == 3 ? 4 : n == 5 ? 2 : 1);
                    for (int j = 0; j < visible; j++)
                    {
                        var part = recipe.cost[j];
                        string badge = j == visible - 1 && recipe.cost.Count > visible ?
                            "+" + (recipe.cost.Count - visible) : part.count.ToString();
                        var cell = new Rect(input.x + (j - (visible - 1) * .5f) * 42, input.y, 38, 38);
                        IngredientSlot(cell, part.id, badge, Blue);
                        if (warning) Border(cell, Gold);
                    }
                }
                else
                {
                    IngredientSlot(input, null, null, Blue);
                    if (warning) Border(input, Gold);
                }
                var output = new Rect(input.x, col.y + 77, 38, 38);
                IngredientSlot(output, id, recipe?.count.ToString(), Gold);
                ProgressArrow(new Rect(col.center.x - 9, col.y + 58, 18, 18), fraction, c, true);
                string flag = active ? job > 0 ? "工单" : "常驻" : state;
                if (flag.Length > 4 && n >= 7) flag = flag.Substring(0, 3) + "…";
                if (recipe != null && (n == 3 || n == 5 && recipe.name.Length + flag.Length <= 7))
                    flag = recipe.name + "  ·  " + flag;
                Text(new Rect(col.x, col.y + 115, col.width, 18), flag, 12, c, TextAnchor.MiddleCenter);
                if (Hover(col))
                {
                    var tip = new StringBuilder("工位 ").Append(i + 1).Append("    ").Append(state);
                    if (job > 0) tip.Append("    工单 #").Append(job);
                    if (recipe != null)
                    {
                        foreach (var part in recipe.cost) tip.Append("\n").Append(Name(part.id)).Append(" × ").Append(part.count);
                        tip.Append("\n产出    ").Append(recipe.name).Append(" × ").Append(recipe.count);
                    }
                    string fixedId = m.BayRecipe(i);
                    tip.Append("\n预热 ").Append(m.BayWarmth(i)).Append("/5    ");
                    tip.Append(string.IsNullOrEmpty(fixedId) ? "跟随默认策略" : Mode(fixedId));
                    tip.Append("\n点击选中并查看对应工单与统计");
                    Tip(tip.ToString());
                }
                if (Hit(col)) bayFocus = i;
            }
        }
    }
}
