using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class Panels
    {
        enum Source { Build, Inventory, Craft, Order, Stats }
        sealed class CatalogView
        {
            public string query = "", selected;
            public int filter;
            public bool scrollToSelection;
            public readonly PanelScroll scroll = new PanelScroll();
            public readonly List<ItemDef> hits = new List<ItemDef>();

            public CatalogView(string id) { Select(id); }
            public void Select(string id)
            {
                query = "";
                selected = id;
                scrollToSelection = true;
                filter = 0;
            }
        }

        static readonly string[] BuildingGroups = { "全部", "生产", "能源", "网络", "方块" };
        static readonly string[] CraftGroups = { "全部", "可手作", "设备", "零件", "冶炼" };
        static readonly string[] OrderGroups = { "全部", "已解锁", "设备", "零件", "冶炼" };
        static readonly string[] InventoryGroups = { "全部", "设备", "矿物", "材料", "零件", "地形" };
        static readonly string[] StatsGroups = { "全部", "有产出", "有消耗", "矿物", "设备" };
        readonly CatalogView build = new CatalogView("miner");
        readonly CatalogView stock = new CatalogView("iron_ore");
        readonly CatalogView craft = new CatalogView("plate");
        readonly CatalogView request = new CatalogView("miner");
        readonly CatalogView report = new CatalogView("iron_ore");
        readonly PanelScroll buildCost = new PanelScroll(), craftCost = new PanelScroll(), usageScroll = new PanelScroll();
        readonly List<Recipe> uses = new List<Recipe>();
        bool sortByCount, includeEmpty;

        static bool Placeable(ItemDef item)
        {
            if (item == null) return false;
            if (item.machine || Catalog.IsOre(item.id)) return true;
            switch (item.id)
            {
                case "grass": case "dirt": case "stone": case "sand": case "leaves": case "log": return true;
                default: return false;
            }
        }

        static int BuildingGroup(ItemDef item)
        {
            switch (item.id)
            {
                case "furnace": case "assembler": case "miner": return 1;
                case "generator": case "cable": return 2;
                default: return item.machine ? 3 : 4;
            }
        }

        bool Include(ItemDef item, Source source, int filter)
        {
            switch (source)
            {
                case Source.Build:
                    return Placeable(item) && (filter == 0 || filter == BuildingGroup(item));
                case Source.Inventory:
                    return (filter == 0 || item.category == InventoryGroups[filter]) &&
                        (includeEmpty || F.creative || F.Count(item.id) > 0 || F.Reserved(item.id) > 0);
                case Source.Stats:
                    return filter == 0 || filter == 1 && F.Made(item.id) > 0 ||
                        filter == 2 && F.Used(item.id) > 0 || item.category == StatsGroups[filter];
                default:
                    Recipe recipe = Catalog.Recipe(item.id);
                    if (recipe == null) return false;
                    if (filter == 1) return F.Unlocked(item.id) && (source == Source.Order || recipe.hand || F.creative);
                    if (filter == 2) return item.machine;
                    if (filter == 3) return item.category == "零件";
                    return filter != 4 || recipe.machine == "furnace";
            }
        }

        // The same filter and selection state is used by the drawer and all
        // shortcuts that jump directly from one item or technology to another.
        ItemDef Browser(CatalogView view, Source source, float top = Top + 16, float bottom = Bottom - 16)
        {
            bool grid = source == Source.Inventory;
            string[] filters = source == Source.Build ? BuildingGroups : grid ? InventoryGroups :
                source == Source.Craft ? CraftGroups : source == Source.Order ? OrderGroups : StatsGroups;
            string query = Search(PadX, top, grid ? PadW - 88 : PadW, view.query, "按名称或英文 ID 搜索");
            if (grid && Btn(new Rect(PadX + PadW - 82, top, 82, 36), sortByCount ? "按数量" : "按类别", false, true, 14, "切换库存排序"))
            {
                sortByCount = !sortByCount;
                view.scroll.Reset();
            }
            int filter = Strip(new Rect(PadX, top + 46, PadW, 34), view.filter, filters);
            if (filter != view.filter || query != view.query)
            {
                view.query = query;
                view.filter = filter;
                view.scroll.Reset();
            }
            var hits = view.hits;
            hits.Clear();
            foreach (var item in Catalog.Items)
                if ((Match(item.name, query) || Match(item.id, query)) && Include(item, source, filter))
                    hits.Add(item);
            if (grid) hits.Sort((a, b) =>
            {
                int by = sortByCount ? F.Count(b.id).CompareTo(F.Count(a.id)) :
                    Array.IndexOf(InventoryGroups, a.category).CompareTo(Array.IndexOf(InventoryGroups, b.category));
                return by == 0 ? string.CompareOrdinal(a.id, b.id) : by;
            });
            Rect area = new Rect(PadX, top + 93, PadW, bottom - top - 93);
            if (hits.Count == 0)
            {
                Empty(area, grid && filter == 0 && query == "" ? "库存为空" : "没有符合条件的物品",
                    grid && query == "" ? "采集的矿石和生产出的物品会自动入库" : "请切换分类或清空搜索");
                return null;
            }
            int current = -1;
            for (int i = 0; i < hits.Count; i++) if (hits[i].id == view.selected) { current = i; break; }
            if (current < 0)
            {
                current = 0;
                view.selected = hits[0].id;
                view.scroll.Reset();
            }
            int columns = grid ? 4 : 1;
            float pitch = grid ? 88 : 60;
            int rows = (hits.Count + columns - 1) / columns;
            var scroll = view.scroll;
            if (view.scrollToSelection)
            {
                scroll.Reveal(current / columns, pitch, area.height);
                view.scrollToSelection = false;
            }
            scroll.Begin(area, rows * pitch - 6, Bg, Accent);
            int last = Math.Min(scroll.Last(pitch, rows) * columns, hits.Count);
            for (int i = scroll.First(pitch) * columns; i < last; i++)
            {
                ItemDef item = hits[i];
                float span = (scroll.Width + 6) / columns;
                var row = new Rect(i % columns * span, scroll.Y(i / columns, pitch), span - 6, pitch - 6);
                bool click;
                if (grid)
                {
                    FillChoice(row, current == i);
                    Icon(new Rect(row.center.x - 17, row.y + 21, 34, 34), item.id);
                    int count = F.Count(item.id);
                    Text(new Rect(row.x + 3, row.y + 1, row.width - 10, 20), Num(count), 13, count > 0 ? Ink : Muted, TextAnchor.MiddleRight);
                    Text(new Rect(row.x + 2, row.y + 56, row.width - 4, 24), item.name, 14, current == i ? Accent : Ink, TextAnchor.MiddleCenter);
                    click = Hit(row, true, item.name + "   ·   " + item.category + "\n" + item.desc);
                }
                else click = CatalogRow(row, source, item, current == i);
                if (click)
                {
                    current = i;
                    view.selected = item.id;
                    buildCost.Reset();
                    craftCost.Reset();
                    usageScroll.Reset();
                }
            }
            scroll.End();
            return hits[current];
        }

        bool CatalogRow(Rect row, Source source, ItemDef item, bool on)
        {
            int qty = F.Count(item.id);
            string sub = item.category, right = "库存 " + Num(qty);
            Color color = qty > 0 ? Accent : Muted;
            bool unlocked = F.Unlocked(item.id);
            var recipe = Catalog.Recipe(item.id);
            if (source == Source.Build)
            {
                sub = BuildingGroups[BuildingGroup(item)] + (item.machine ? "   /   已放置 " + Num(F.Built(item.id)) : "   /   地形编辑");
                if (F.creative) { right = "无限"; color = Gold; }
            }
            else if (source == Source.Stats)
            {
                sub = "近 60 秒    +" + Num(F.Recent(item.id)) + "     −" + Num(F.Recent(item.id, true));
            }
            else if (recipe != null)
            {
                sub = Name(recipe.machine) + "   /   每批 " + recipe.count + " 件";
                if (source == Source.Craft)
                {
                    bool hand = recipe.hand || F.creative;
                    int max = hand ? F.HandMax(item.id) : 0;
                    right = !hand ? "机器专用" : F.creative ? "无限" : max == 0 ? "缺料" : "可做 " + Num(max) + " 批";
                    color = hand && (max > 0 || F.creative) ? Accent : Muted;
                }
            }
            if (!unlocked && source != Source.Stats) { right = "待研究"; color = Gold; }
            return ListItem(row, on, item.id, item.name, sub, right, color, item.desc);
        }

        void ToRecipe(string id)
        {
            craft.Select(id);
            chainVisible = false;
            craftCost.Reset();
            Go("craft");
        }

        void ToOrder(string id)
        {
            PrepareOrder(id, 1);
        }

        void ToTech(string id)
        {
            selectedTech = id;
            techScroll.Reset();
            Go("research");
        }

        void ToBuild(string id)
        {
            build.Select(id);
            Go("build");
        }

        void DrawBuild()
        {
            Split();
            ItemDef item = Browser(build, Source.Build);
            if (item == null) { Empty(new Rect(RightX, Top, RightWidth, Height), "选择建筑或方块", "左侧可以筛选类型和搜索名称"); return; }
            var recipe = Catalog.Recipe(item.id);
            bool known = F.Unlocked(item.id);
            int count = F.Count(item.id);
            bool canPlace = known && (F.creative || count > 0);
            DetailHeading(item.id, item.name, item.desc, !known ? "待研究" : F.creative ? "创造模式" : "可用 " + Num(count), canPlace ? Accent : Gold);
            Label(DX, Top + 120, DW, recipe == null ? "采集与放置" : $"制造一批   /   产出 {recipe.count} 件");
            if (recipe == null)
                Text(new Rect(DX, Top + 153, DW, 76), Catalog.IsOre(item.id) ?
                    "把矿石铺回地面，再把采矿机放到矿石正上方。矿机通电后会持续产矿。" :
                    "挖掘地表可获得对应方块。用它填平地面或抬高平台，给设备留出放置空间。", 16, Ink, TextAnchor.UpperLeft, false, true);
            else Costs(new Rect(DX, Top + 148, DW, 136), recipe.cost, buildCost);

            float pinY = Top + 309;
            Label(DX, pinY, DW, "快捷栏   /   点击格子替换绑定");
            const float sw = (DW + 5) / 9 - 5;
            for (int i = 0; i < 9; i++)
            {
                Rect slot = new Rect(DX + (sw + 5) * i, pinY + 31, sw, 60);
                string old = app.Hotbar[i];
                Box(slot, Hover(slot) ? Raised : Bg);
                if (!string.IsNullOrEmpty(old)) Icon(new Rect(slot.center.x - 15, slot.y + 19, 30, 30), old);
                Text(new Rect(slot.x + 6, slot.y + 1, 22, 18), (i + 1).ToString(), 13, old == item.id ? Accent : Muted);
                if (old == item.id || i == app.Slot) Border(slot, old == item.id ? Accent : Edge, 2);
                if (Hit(slot, true, $"将 {item.name} 绑定到 {i + 1} 号位\n当前物品   {Name(old)}"))
                {
                    app.Pin(item.id, i);
                    app.Toast(item.name + " 已固定到 " + (i + 1) + " 号位");
                }
            }
            string hint = !known ? "需要研究   " + Name(item.tech) :
                !canPlace ? recipe == null ? "库存不足，先到地图上采集该方块。" : "库存不足，先制作一批或从合成终端下单。" :
                item.id == "miner" ? "把采矿机放在矿石上方，与电源直接相邻或通过线缆接电。" :
                "点击下方按钮进入放置模式，按 Esc 取消放置。";
            Text(new Rect(DX, Top + 418, DW, 50), hint, 16, canPlace ? Muted : Gold, TextAnchor.MiddleLeft, false, true);
            Divider(DX, Bottom - 83, DW);
            if (recipe != null)
            {
                if (Btn(new Rect(DX, Bottom - 64, 166, 42), known ? "查看制作" : "前往研究"))
                {
                    if (known) ToRecipe(item.id);
                    else ToTech(item.tech);
                }
                if (Btn(new Rect(DX + 178, Bottom - 64, 160, 42), "自动下单")) ToOrder(item.id);
            }
            if (Btn(new Rect(DX + DW - 214, Bottom - 64, 214, 42), "开始放置", true, canPlace, 17, canPlace ? null : hint))
                app.Select(item.id);
        }

        void DrawInventory()
        {
            Split();
            bool showAll = includeEmpty || F.creative;
            if (Btn(new Rect(PadX, Bottom - 55, PadW, 38), F.creative ? "创造模式显示全部物品" : showAll ? "隐藏库存为零的物品" : "显示库存为零的物品", false, !F.creative, 15))
            {
                includeEmpty = !includeEmpty;
                if (!includeEmpty) stock.selected = null;
                stock.scroll.Reset();
            }
            ItemDef item = Browser(stock, Source.Inventory, Top + 16, Bottom - 69);
            if (item == null)
            {
                Empty(new Rect(RightX, Top, RightWidth, Height), "同世界共享库存", "采矿、熔炼和装配的成品会自动存入这里。");
                return;
            }
            var recipe = Catalog.Recipe(item.id);
            DetailHeading(item.id, item.name, item.desc, item.category, Blue);
            const float card = (DW - 18) / 3;
            int qty = F.Count(item.id), reserved = F.Reserved(item.id);
            Metric(DX, Top + 123, card, "当前可用", Num(qty), Accent);
            Metric(DX + card + 9, Top + 123, card, "订单预留", Num(reserved), reserved > 0 ? Gold : Ink);
            Metric(DX + 2 * (card + 9), Top + 123, card, "累计产出", Num(F.Made(item.id)));
            uses.Clear();
            foreach (Recipe r in Catalog.Recipes)
                foreach (Stack cost in r.cost)
                    if (cost.id == item.id) { uses.Add(r); break; }
            Label(DX, Top + 211, DW, "制作去向   /   点击查看对应配方");
            if (uses.Count > 0)
            {
                Rect area = new Rect(DX, Top + 245, DW, 211);
                int rows = (uses.Count + 1) / 2;
                usageScroll.Begin(area, rows * 52 - 6, Bg, Accent);
                float tw = (usageScroll.Width + 6) / 2;
                int last = Math.Min(usageScroll.Last(52, rows) * 2, uses.Count);
                for (int i = usageScroll.First(52) * 2; i < last; i++)
                {
                    Recipe use = uses[i];
                    var r = new Rect(i % 2 * tw, usageScroll.Y(i / 2, 52), tw - 6, 46);
                    Box(r, Hover(r) ? Raised : Bg);
                    Icon(new Rect(r.x + 10, r.y + 9, 28, 28), use.id);
                    Text(new Rect(r.x + 48, r.y, r.width - 132, 46), use.name, 15);
                    int n = 0;
                    foreach (var part in use.cost) if (part.id == item.id) n += part.count;
                    Text(new Rect(r.xMax - 89, r.y, 80, 46), "每批 ×" + n, 14, Muted, TextAnchor.MiddleRight);
                    if (Hit(r)) ToRecipe(use.id);
                }
                usageScroll.End();
            }
            else Text(new Rect(DX, Top + 249, DW, 66), Placeable(item) ? "可直接放到世界中。" : "当前配方没有使用该物品。", 16, Muted, TextAnchor.UpperLeft);
            Divider(DX, Bottom - 83, DW);
            if (Btn(new Rect(DX, Bottom - 64, 138, 42), "产量详情"))
            {
                ToStats(item.id);
            }
            if (recipe != null)
            {
                if (Btn(new Rect(DX + 148, Bottom - 64, 144, 42), "查看配方")) ToRecipe(item.id);
                if (Btn(new Rect(DX + 302, Bottom - 64, 144, 42), "自动下单", !Placeable(item))) ToOrder(item.id);
            }
            if (Placeable(item) && Btn(new Rect(DX + DW - 180, Bottom - 64, 180, 42), "建造与绑定", true)) ToBuild(item.id);
        }

        void DrawCraft()
        {
            Split();
            ItemDef item = Browser(craft, Source.Craft);
            if (item == null) { Empty(new Rect(RightX, Top, RightWidth, Height), "选择配方", "选择左侧配方查看材料和加工方式"); return; }
            Recipe recipe = Catalog.Recipe(item.id);
            bool known = F.Unlocked(item.id), hand = recipe.hand || F.creative;
            int qty = F.Count(item.id);
            int max = F.HandMax(item.id);
            DetailHeading(item.id, item.name, item.desc, "现有 " + Num(qty), Ink);
            if (chainVisible)
            {
                DrawRecipeChain(recipe);
                return;
            }
            if (Btn(new Rect(DX + DW - 158, Top + 113, 158, 33), "展开配方链", false, true, 15, "逐层查看每种零件、原料和批量需求"))
            {
                chainVisible = true;
                chainBatch = 0;
                chainScroll.Reset();
            }
            Label(DX, Top + 122, DW, $"每批所需   /   产出 {recipe.count} 件");
            Costs(new Rect(DX, Top + 154, DW, 172), recipe.cost, craftCost);
            string method = !known ? "研究 " + Name(recipe.tech) + " 后解锁该配方。" :
                !hand ? $"需要{ Name(recipe.machine) }加工。在已放置的设备上选择此配方，或在终端申请自动生产。" :
                F.creative ? "创造模式可直接制作，不消耗材料。" :
                max == 0 ? "材料不足。点击上方材料查看制作方式，或从终端申请自动生产。" :
                $"当前材料最多可手工做 {Num(max)} 批，共 {Num(max * recipe.count)} 件。";
            Text(new Rect(DX, Top + 331, DW, 57), method, 16, !known || hand && max == 0 && !F.creative ? Gold : Ink, TextAnchor.MiddleLeft, false, true);
            if (Btn(new Rect(DX, Top + 406, 174, 39), "前往合成终端")) ToOrder(item.id);
            if (!known)
            {
                if (Btn(new Rect(DX + 187, Top + 406, 166, 39), "查看所需研究")) ToTech(recipe.tech);
            }
            else
            {
                Machine producer = FirstDevice(recipe.machine, recipe.id);
                if (Btn(new Rect(DX + 187, Top + 406, 166, 39), (producer == null ? "建造" : "配置") + Name(recipe.machine)))
                {
                    if (producer == null) ToBuild(recipe.machine);
                    else ToMachine(producer, recipe.id);
                }
                if (Placeable(item) && Btn(new Rect(DX + DW - 166, Top + 406, 166, 39), "前往放置", false, qty > 0 || F.creative)) ToBuild(item.id);
            }
            Divider(DX, Bottom - 83, DW);
            const float slot = (DW - 20) / 3;
            int last = F.creative ? 100 : max;
            for (int i = 0; i < 3; i++)
            {
                int amount = i == 0 ? 1 : i == 1 ? 5 : last;
                string title = i == 2 && !F.creative ? "制作最大数量" : "制作 " + amount + " 批";
                var r = new Rect(DX + (slot + 10) * i, Bottom - 64, slot, 42);
                bool ok = known && hand && amount > 0 && (F.creative || max >= amount);
                if (Btn(r, title, i == 0, ok, 16, ok ? $"获得 {amount * recipe.count} 个{item.name}" : method))
                    Feedback(F.Hand(item.id, amount), $"已制作 {item.name} × {Num(amount * recipe.count)}");
            }
        }

        void Costs(Rect area, List<Stack> costs, PanelScroll scroll, bool paid = false)
        {
            if (costs == null || costs.Count == 0)
            {
                Text(area, "无需材料", 16, Accent, TextAnchor.UpperLeft);
                return;
            }
            int rows = (costs.Count + 1) / 2;
            const float pitch = 54;
            scroll.Begin(area, rows * pitch - 6, Bg, Accent);
            float span = (scroll.Width + 8) / 2;
            int last = Math.Min(scroll.Last(pitch, rows) * 2, costs.Count);
            for (int i = scroll.First(pitch) * 2; i < last; i++)
            {
                Stack input = costs[i];
                string id = input.id;
                int n = F.Count(id);
                Rect r = new Rect(i % 2 * span, scroll.Y(i / 2, pitch), span - 8, pitch - 6);
                bool enough = F.creative || n >= input.count || paid;
                Box(r, Hover(r) ? Raised : Bg);
                Icon(new Rect(r.x + 10, r.y + 9, 30, 30), id);
                Text(new Rect(r.x + 50, r.y, r.width - 150, 48), Name(id), 16);
                Text(new Rect(r.xMax - 116, r.y, 104, 48), paid ? "已投入 " + input.count : Num(n) + " / " + input.count, 15, enough ? Accent : Gold, TextAnchor.MiddleRight);
                bool recipe = Catalog.Recipe(id) != null;
                if (Hit(r, true, recipe ? "打开配方   " + Name(id) : "查看来源   " + Name(id)))
                {
                    if (recipe) ToRecipe(id);
                    else if (Catalog.IsOre(id)) ToBuild("miner");
                    else
                    {
                        ToStats(id);
                    }
                }
            }
            scroll.End();
        }

        Machine FirstDevice(string id, string recipe = null)
        {
            Machine best = null;
            int bestScore = -1;
            foreach (Machine m in F.machines)
            {
                if (m.id != id) continue;
                // Prefer a machine that owns this pattern, even if offline:
                // it is the one to reconnect when an existing order stalls.
                int score = m.connected ? 4 : m.online ? 2 : 0;
                if (recipe != null)
                {
                    if (m.patterns.Contains(recipe)) score += 8;
                    if (m.product == recipe || m.selected == recipe) score++;
                }
                if (score <= bestScore) continue;
                best = m;
                bestScore = score;
            }
            return best;
        }
    }
}
