using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class Panels
    {
        static readonly string[] BenchFilters = { "全部", "起步", "可做", "工作台", "石炉" };
        static readonly string[] BenchTabs = { "配方书", "摆放材料" };
        static readonly string[] IntroProducts = { "plank", "plank", "workbench", "stick", "wood_pick",
            "stone_pick", "kiln", "iron_ingot", "generator", "miner", "miner", "plate" };
        readonly PanelScroll bookScroll = new PanelScroll(), paletteScroll = new PanelScroll(), costsScroll = new PanelScroll();
        readonly List<HandPattern> foundPatterns = new List<HandPattern>();
        readonly List<ItemDef> palette = new List<ItemDef>();
        readonly string[] board = new string[9];
        readonly string[] previewCells = new string[9];
        string bookQuery = "", paletteQuery = "", brush;
        bool showGrid, bookRequest, revealPattern, justCleared, requestIndustrial;
        HandPattern selectedPattern, requestedPattern;
        // Keep deliberate recipe choices separately for pocket, bench and
        // kiln. Boards are previews only and can be safely rebuilt on entry.
        readonly HandPattern[] remembered = new HandPattern[4];
        HandPattern batchConfirm;
        int batchButton, batchCount;
        float batchUntil;
        int bookTab, bookFilter;
        Machine openStation;

        public void OpenBench(Machine station, string id = null, bool preferStarter = true)
        {
            bookRequest = true;
            requestedPattern = Catalog.Pattern(id, preferStarter);
            Go("craft", station);
        }

        void SelectPattern(HandPattern p, bool remember = false)
        {
            if (remember) remembered[F.GridSize(openStation)] = p;
            batchConfirm = null;
            selectedPattern = p;
            justCleared = false;
            Array.Clear(board, 0, board.Length);
            brush = null;
            costsScroll.Reset();
        }

        static string Partner(string id) => id == "generator" ? "miner" : id == "miner" ? "generator" : null;

        string NextHandItem()
        {
            if (F.ShowIntro)
            {
                if (F.Made("miner") > 0 && F.Made("generator") == 0) return "generator";
                if (F.Made("generator") > 0 && F.Made("miner") == 0) return "miner";
                return IntroProducts[F.IntroStep];
            }
            if (!F.NeedsBench) return null;
            if (F.Count("plate") == 0 && F.Count("motor") == 0) return "plate";
            if (F.Count("wire") < 2 && F.Count("motor") == 0) return "wire";
            return "motor";
        }

        void DrawCraft(Machine station)
        {
            if (station != null && station.id != "workbench" && station.id != "kiln") station = null;
            if (bookRequest || entering || openStation != station || requestIndustrial)
            {
                openStation = station;
                showGrid = bookRequest || !requestIndustrial && (F.NeedsBench || station != null);
                requestIndustrial = false;
                if (showGrid)
                {
                    bool kiln = station?.id == "kiln";
                    var p = requestedPattern ?? remembered[F.GridSize(station)];
                    if (p == null)
                    {
                        string id = kiln ? "iron_ingot" : NextHandItem() ?? (station == null ? "plank" : "plate");
                        p = Catalog.Pattern(id);
                        if (station?.id == "workbench" && p?.kiln == true) p = Catalog.Pattern("plate");
                    }
                    SelectPattern(p ?? Catalog.Pattern("plank"), requestedPattern != null);
                    bookQuery = paletteQuery = "";
                    bookTab = 0;
                    bookFilter = kiln && selectedPattern.kiln ? 4 : 0;
                    revealPattern = true;
                    bookScroll.Reset(); paletteScroll.Reset();
                }
                requestedPattern = null;
                bookRequest = false;
            }
            if (!showGrid) { DrawIndustrialRecipe(); return; }
            Split();
            int next = Strip(new Rect(PadX, Top + 16, PadW, 36), bookTab, BenchTabs);
            if (next != bookTab)
            {
                bookTab = next;
                if (next == 0) { brush = null; revealPattern = true; }
            }
            if (bookTab == 0) PatternBook(station);
            else IngredientPalette(station);
            if (Btn(new Rect(PadX, Bottom - 55, (PadW - 8) / 2, 38), F.classic ? "开局指引" : "工厂指南", false, true, 15))
                Go(F.classic ? "intro" : "help");
            if (Btn(new Rect(PadX + (PadW + 8) / 2, Bottom - 55, (PadW - 8) / 2, 38), "工业配方", false, true, 15,
                F.NeedsBench ? "可预览自动化配方，研究自动派工后可直接制作。" : "查看完整配方链与工业机器"))
            {
                if (Catalog.Recipe(selectedPattern?.id) != null) craft.Select(selectedPattern.id);
                chainVisible = false;
                showGrid = false;
            }
            DrawBoard(station);
        }

        static string StationName(HandPattern p) => p.kiln ? "石炉" : p.pocket ? "背包" : "工作台";

        void DrawPatternDetails(ItemDef item, HandPattern p)
        {
            DetailHeading(item.id, item.name, item.desc, StationName(p) + "    × " + p.count, Accent);
            int size = p.pocket ? 2 : 3;
            p.Fill(previewCells, size);
            DrawCells(size, true, size);
            DrawHandCosts(p, null);
            Label(DX, Top + 315, DW, p.shaped ? "有序合成    /    按图示摆放材料，可整体平移或左右翻转。" : "无序合成    /    材料可放在任意位置。");
            string note = p.tool != 0 && !F.creative && F.PickTier >= p.tool ? "该工具已永久解锁，无需再次制作。" :
                p.pocket ? "在随身背包中使用 2×2 合成格，无需放置机器。" :
                "进入已放置的工作台，在 3×3 合成格摆放，或使用「一键填充」。";
            Text(new Rect(DX, Top + 358, DW, 60), note, 16, Ink, TextAnchor.MiddleLeft, false, true);
            Divider(DX, Bottom - 83, DW);
            if (Btn(new Rect(DX, Bottom - 64, 165, 42), "查看用途")) ShowItem(item.id);
            if (item.machine && (F.creative || F.Count(item.id) > 0) &&
                Btn(new Rect(DX + 177, Bottom - 64, 170, 42), "放置" + item.name)) app.Select(item.id);
            if (p.pocket)
            {
                if (Btn(new Rect(DX + DW - 210, Bottom - 64, 210, 42), "进入背包制作", true)) OpenBench(null, item.id);
            }
            else StationLink("workbench", item.id, DX + DW - 210, Bottom - 64, 210, 42);
        }

        void PatternBook(Machine station)
        {
            string query = Search(PadX, Top + 62, PadW, bookQuery, "查找产物或用料");
            int filter = Strip(new Rect(PadX, Top + 108, PadW, 34), bookFilter, BenchFilters);
            if (filter != bookFilter || query != bookQuery)
            {
                bookQuery = query;
                bookFilter = filter;
                bookScroll.Reset();
            }
            foundPatterns.Clear();
            int focused = -1;
            foreach (HandPattern p in Catalog.Patterns)
            {
                if (filter == 1 && !p.starter || filter == 2 && F.GridMax(p, station) == 0 ||
                    filter == 3 && (p.kiln || p.pocket) || filter == 4 && !p.kiln) continue;
                if (!string.IsNullOrWhiteSpace(query) && !Match(Name(p.id), query) && !Match(p.id, query))
                {
                    bool hit = false;
                    foreach (var input in p.cost)
                        if (Match(Name(input.id), query) || Match(input.id, query)) { hit = true; break; }
                    if (!hit) continue;
                }
                if (p == selectedPattern) focused = foundPatterns.Count;
                foundPatterns.Add(p);
            }
            Rect list = new Rect(PadX, Top + 155, PadW, Height - 224);
            if (foundPatterns.Count == 0)
            {
                Empty(list, "暂无匹配配方", filter == 2 ? "缺少原料，或需要进入对应的工作站。" : "可以试试其他名称或筛选条件。");
                return;
            }
            const float pitch = 57;
            if (revealPattern) { bookScroll.Reveal(focused, pitch, list.height); revealPattern = false; }
            bookScroll.Begin(list, pitch * foundPatterns.Count - 5, Bg, Accent);
            int last = bookScroll.Last(pitch, foundPatterns.Count);
            for (int i = bookScroll.First(pitch); i < last; i++)
            {
                HandPattern p = foundPatterns[i];
                int n = F.GridMax(p, station);
                string line = StationName(p) + "   /   " + (p.kiln ? "烧炼" : p.shaped ? "有序" : "无序") + "   ·   每批 " + p.count;
                if (p.starter && (p.id == "generator" || p.id == "miner")) line = "工作台   /   开局配方   ·   每批 1";
                Rect r = new Rect(0, bookScroll.Y(i, pitch), bookScroll.Width, pitch - 5);
                bool done = p.tool > 0 && F.PickTier >= p.tool;
                string tag = done ? "已掌握" : n > 0 ? "可做 " + n + " 批" : !F.Unlocked(p.id) ? "待研究" :
                    F.CheckPattern(p, station) != null ? StationName(p) : "缺料";
                if (ListItem(r, p == selectedPattern, p.id, Name(p.id), line, tag, n > 0 ? Accent : Muted, Catalog.Item(p.id).desc))
                    SelectPattern(p, true);
            }
            bookScroll.End();
        }

        void IngredientPalette(Machine station)
        {
            string query = Search(PadX, Top + 62, PadW, paletteQuery, "搜索已有材料");
            if (query != paletteQuery) { paletteQuery = query; paletteScroll.Reset(); }
            Text(new Rect(PadX, Top + 106, PadW, 34), brush == null ? "选择一种材料，再点击右侧格子" : "正在摆放   " + Name(brush) + "   /   右键清除格子", 15, Muted);
            palette.Clear();
            foreach (var def in Catalog.Items)
            {
                if (!F.creative && F.Count(def.id) == 0 || !Match(def.name, query) && !Match(def.id, query)) continue;
                foreach (var p in Catalog.Patterns)
                    if (p.Uses(def.id) && (station?.id == "kiln" ? p.kiln : !p.kiln))
                    { palette.Add(def); break; }
            }
            Rect pane = new Rect(PadX, Top + 155, PadW, Height - 224);
            if (palette.Count == 0)
            {
                Empty(pane, "没有可用材料", "收集材料或切回配方书查看用料。");
                return;
            }
            const int cols = 4;
            const float pitch = 82;
            int rows = (palette.Count + cols - 1) / cols;
            paletteScroll.Begin(pane, rows * pitch - 6, Bg, Accent);
            float span = (paletteScroll.Width + 6) / cols;
            int last = Math.Min(palette.Count, cols * paletteScroll.Last(pitch, rows));
            for (int i = paletteScroll.First(pitch) * cols; i < last; i++)
            {
                var obj = palette[i];
                Rect r = new Rect(i % cols * span, paletteScroll.Y(i / cols, pitch), span - 6, pitch - 6);
                FillChoice(r, brush == obj.id);
                CenterIcon(r, 30, obj.id);
                StackCount(new Rect(r.x + 4, r.y + 3, r.width - 8, 18), StockText(F.Count(obj.id)), 13, Muted, TextAnchor.MiddleCenter, false);
                Text(new Rect(r.x + 3, r.yMax - 22, r.width - 6, 20), obj.name, 14, brush == obj.id ? Accent : Ink, TextAnchor.MiddleCenter);
                if (Hit(r, true, obj.name + "    × " + Num(F.Count(obj.id)) + "\n" + obj.desc)) brush = obj.id;
            }
            paletteScroll.End();
        }

        void DrawBoard(Machine station)
        {
            int size = F.GridSize(station);
            bool kiln = station?.id == "kiln";
            string where = station == null ? "随身背包    2×2" : kiln ? "石炉    /    手动烧炼" : "工作台    3×3";
            Icon(new Rect(DX, Top + 17, 39, 39), station?.id ?? "chest_face");
            Text(new Rect(DX + 53, Top + 15, 302, 42), where, 21, Ink, TextAnchor.MiddleLeft, true);
            if (station != null && Btn(new Rect(DX + DW - 260, Top + 18, 120, 35), "返回背包", false, true, 15)) OpenBench(null);
            if (!kiln && station != null && Btn(new Rect(DX + DW - 128, Top + 18, 128, 35), "定位工作台", false, true, 15)) app.Focus(station);
            if (station == null) StationLink("workbench", selectedPattern?.kiln == true ? null : selectedPattern?.id, DX + DW - 176, Top + 18, 176, 35, selectedPattern?.starter == true);
            if (kiln) StationLink("workbench", null, DX + DW - 130, Top + 18, 130, 35);
            Divider(DX, Top + 69, DW);

            var match = F.MatchGrid(board, station, selectedPattern);
            bool any = false;
            for (int i = 0; i < size * size; i++) if (board[i] != null) { any = true; break; }
            var p = any ? match : selectedPattern;
            bool ghost = !any && !justCleared && bookTab == 0 && selectedPattern != null;
            int showSize = ghost ? selectedPattern.kiln ? 1 : selectedPattern.pocket && size < 3 ? 2 : 3 : size;
            if (ghost) selectedPattern.Fill(previewCells, showSize);
            string title = p == null ? "尚未匹配配方" : Name(p.id) + "   × " + p.count;
            Text(new Rect(DX, Top + 78, 304, 37), title, 19, p == null ? Muted : Ink, TextAnchor.MiddleLeft, true);
            Label(DX + 326, Top + 85, DW - 326, p == null ? "材料" : "每批所需   /   可用库存");
            DrawCells(showSize, ghost, size);
            float axis = Top + BoardTop + BoardWidth / 2;
            Rect output = new Rect(DX + 215, axis - 40, 80, 80);
            Box(output, Bg);
            Border(output, match != null ? Accent : Edge);
            if (p != null)
            {
                CenterIcon(new Rect(output.x, output.y + 7, output.width, 46), 46, p.id);
                Text(new Rect(output.x + 4, output.yMax - 25, output.width - 8, 20), "×" + p.count, 13, Ink, TextAnchor.MiddleCenter);
                if (Hit(output, true, "点击查看用途和库存")) ShowItem(p.id);
            }
            Text(new Rect(DX + BoardWidth, axis - 19, output.x - DX - BoardWidth, 38), "›", 28, Muted, TextAnchor.MiddleCenter);
            Text(new Rect(output.center.x - 66, output.yMax + 5, 132, 29), ghost ? "摆法预览" : match == null ? "待匹配" : "已匹配", 14,
                match == null ? Muted : Accent, TextAnchor.MiddleCenter);
            if (p != null) DrawHandCosts(p, station);
            else Empty(new Rect(DX + 326, Top + 121, DW - 326, 180), "自由摆放材料", "点击左侧的「摆放材料」选取物品。");
            string reason = p == null ? null : F.CheckPattern(p, station);
            bool allowed = p != null && reason == null;
            float y = Top + 314;
            if (Btn(new Rect(DX, y, 144, 36), "一键填充", false, selectedPattern != null && F.CheckPattern(selectedPattern, station) == null, 15,
                "按选中配方放入材料标记，确认制作时才消耗库存。"))
            {
                selectedPattern.Fill(board, size);
                batchConfirm = null;
                justCleared = false;
            }
            if (Btn(new Rect(DX + 152, y, 100, 36), "清空", false, any || ghost, 15))
            {
                Array.Clear(board, 0, board.Length);
                batchConfirm = null;
                justCleared = true;
            }
            if (p != null)
            {
                if (Btn(new Rect(DX + 260, y, 135, 36), "查看用途", false, true, 15)) ShowItem(p.id);
                // Recommending the other machine must leave the first one's
                // placement button available until the player has used it.
                string place = p.id;
                if (F.ShowIntro && F.Count(place) == 0) place = Partner(p.id) ?? p.id;
                if (Catalog.IsMachine(place) && (F.Count(place) > 0 || F.creative) &&
                    Btn(new Rect(DX + DW - 190, y, 190, 36), "放置" + Name(place), true, true, 15)) app.Select(place);
            }

            int max = allowed ? F.GridMax(p, station) : 0;
            string info = p == null ? "先选择材料，再点格子摆放。右键可清除单格。" :
                reason ?? (F.Count(p.id) > int.MaxValue - p.count ? "成品库存已满，请先使用部分" + Name(p.id) + "。" :
                max == 0 ? kiln ? "缺少矿石或燃料。可用煤矿石、煤炭或木板生火。" : "库存不足，请先备齐上方所需材料。" :
                ghost || match == null ? "点「一键填充」套用摆法，或在左侧选择材料手动摆放。" :
                "材料足够，可做 " + max + " 批。制作时按实际批数从共享库存扣除。");
            Text(new Rect(DX, Top + 363, DW, 34), info, 16, allowed && max > 0 || p == null ? Ink : Gold);
            if (kiln)
            {
                Text(new Rect(DX, Top + 403, DW, 26), "余火 " + F.kilnHeat + " 批      煤矿石 " + StockText(F.Count("coal_ore")) +
                    "      煤炭 " + StockText(F.Count("coal")) + "      木板 " + StockText(F.Count("plank")), 15, Accent);
                Text(new Rect(DX, Top + 432, DW, 26), "先用余火，再用煤矿石、煤炭（每份 8 批），最后用木板（每份 1 批）。", 14, Muted);
            }
            else
            {
                Text(new Rect(DX, Top + 400, DW, 30), p == null ? "只摆材料标记，不会预扣物资。" :
                    p.kiln ? "矿石需在石炉烧炼，或交给通电的电炉自动加工。" :
                    p.shaped ? "有序合成    /    保持形状，可整体平移或左右翻转。" :
                    "无序合成    /    按数量放入材料即可，无需固定摆法。", 15, Muted);
                Text(new Rect(DX, Top + 432, DW, 26), F.ShowIntro ? "当前目标    " + F.IntroHint :
                    F.NeedsBench ? "制作驱动器后，按 " + app.PanelKey(5) + " 投入「自动派工」研究，即可直接手作工业配方。" :
                    "点击右上方按钮切换工作站，点击材料查看它的制作方式。", 14, Muted);
            }
            Divider(DX, Bottom - 82, DW);
            if (p != null && !F.Unlocked(p.id))
            {
                if (Btn(new Rect(DX, Bottom - 64, 213, 42), "查看所需研究", true)) ToTech(Catalog.Item(p.id).tech);
            }
            else if (p != null && (p.kiln && !kiln || !p.kiln && (kiln || !p.pocket && size < 3)))
            {
                StationLink(p.kiln ? "kiln" : "workbench", p.id, DX, Bottom - 64, 214, 42, p.starter);
                Text(new Rect(DX + 228, Bottom - 64, DW - 228, 42), "进入对应的工作站后才可填充并制作。", 15, Muted);
            }
            else
            {
                const float width = (DW - 18) / 3;
                // Leave three planks for the wooden pick when following the
                // three-log route. The other common first batch is six ingots.
                int batch = F.ShowIntro && p?.id == "stick" ? 2 :
                    F.ShowIntro && p?.id == "iron_ingot" && F.IntroStep == 7 ? 6 : 3;
                string partner = F.ShowIntro ? Partner(match?.id) : null;
                bool needPartner = partner != null && F.Made(partner) == 0;
                for (int i = 0; i < 3; i++)
                {
                    int n = i == 0 ? 1 : i == 1 ? batch : max;
                    bool ok = match != null && n > 0 && n <= max;
                    string action = kiln ? "烧炼" : "制作";
                    string label = i == 2 ? "最大数量   × " + max : action + " " + n + " 批";
                    bool confirm = ok && needPartner && n > 1;
                    bool confirmed = confirm && batchConfirm == match && batchButton == i && batchCount == n && Time.unscaledTime < batchUntil;
                    if (confirmed) label = "再次点击制作 " + n + " 台";
                    if (Btn(new Rect(DX + i * (width + 9), Bottom - 64, width, 42), label, i == 0, ok, 16,
                        ok ? Name(match.id) + " × " + n * match.count : info))
                    {
                        if (confirm && !confirmed)
                        {
                            batchConfirm = match;
                            batchButton = i; batchCount = n; batchUntil = Time.unscaledTime + 5;
                            app.Toast("第一条采矿线只需各 1 台。请为" + Name(partner) + "预留材料，确认批量制作请再点一次。");
                            continue;
                        }
                        batchConfirm = null;
                        string before = NextHandItem();
                        if (Feedback(F.CraftGrid(board, station, n, match), "已" + action + "   " + Name(match.id) + " × " + n * match.count))
                        {
                            selectedPattern = match;
                            string after = NextHandItem();
                            bool advance = after != null && before != after && before == match.id && !Catalog.IsMachine(match.id);
                            if (advance || F.ShowIntro && (before == match.id || needPartner) && Catalog.IsMachine(match.id))
                                for (int j = 1; j < remembered.Length; j++)
                                    if (remembered[j] == match) remembered[j] = null;
                            if (needPartner || advance)
                            {
                                var next = Catalog.Pattern(needPartner ? partner : after);
                                if (next != null && F.CheckPattern(next, station) == null)
                                {
                                    SelectPattern(next, needPartner);
                                    revealPattern = true;
                                    bookFilter = 0;
                                    bookQuery = "";
                                    bookTab = 0;
                                }
                            }
                        }
                    }
                }
            }
        }

        const float BoardWidth = 177, BoardTop = 122;

        void DrawCells(int size, bool ghost, int actualSize)
        {
            float pitch = size == 3 ? 60 : 80;
            float pad = (BoardWidth - size * pitch + 4) / 2;
            for (int i = 0; i < size * size; i++)
            {
                string id = (ghost ? previewCells : board)[i];
                Rect r = new Rect(DX + pad + i % size * pitch, Top + BoardTop + pad + i / size * pitch, pitch - 4, pitch - 4);
                Box(r, Hover(r) ? Raised : Bg);
                if (id != null)
                {
                    float w = size == 3 ? 35 : 46;
                    CenterIcon(r, w, id);
                    if (ghost) Box(r, new Color(0, 0, 0, .41f));
                    if (Hover(r)) Tip(Name(id) + "   /   可用 " + Num(F.Count(id)));
                }
                Border(r, Hover(r) ? Accent : Edge);
                if (ghost)
                {
                    if (Hit(r, id != null))
                    {
                        if (Catalog.Pattern(id) != null) OpenBench(openStation, id);
                        else ShowItem(id);
                    }
                    continue;
                }
                if (size != actualSize) continue;
                var evt = Event.current;
                if (Hover(r) && evt.type == EventType.MouseDown && evt.button == 1)
                {
                    batchConfirm = null;
                    board[i] = null;
                    justCleared = true;
                    evt.Use();
                }
                if (Hit(r))
                {
                    batchConfirm = null;
                    if (brush != null) board[i] = brush;
                    else if (board[i] != null) { board[i] = null; justCleared = true; }
                    else bookTab = 1;
                }
            }
        }

        void DrawHandCosts(HandPattern p, Machine station)
        {
            const float pitch = 43;
            var list = new Rect(DX + 326, Top + 122, DW - 326, 178);
            costsScroll.Begin(list, p.cost.Count * pitch - 4, Bg, Accent);
            int last = costsScroll.Last(pitch, p.cost.Count);
            for (int i = costsScroll.First(pitch); i < last; i++)
            {
                var cost = p.cost[i];
                Rect r = new Rect(0, costsScroll.Y(i, pitch), costsScroll.Width, pitch - 4);
                Box(r, Hover(r) ? Raised : Bg);
                Icon(new Rect(7, r.y + 6, 27, 27), cost.id);
                int available = F.Count(cost.id);
                Text(new Rect(45, r.y, r.width - 158, r.height), Name(cost.id), 15);
                Text(new Rect(r.width - 125, r.y, 114, r.height), StockText(available) + " / " + cost.count, 15, F.creative || available >= cost.count ? Accent : Gold, TextAnchor.MiddleRight);
                if (Hit(r, true, Name(cost.id) + "    × " + Num(available) + "\n" + Catalog.Item(cost.id).desc))
                {
                    if (Catalog.Pattern(cost.id) != null) OpenBench(station, cost.id);
                    else ShowItem(cost.id);
                }
            }
            costsScroll.End();
        }

        void StationLink(string kind, string recipe, float x, float y, float w, float h, bool preferStarter = true)
        {
            Machine found = null;
            foreach (var m in F.machines) if (m.id == kind && m.enabled) { found = m; break; }
            bool place = F.creative || F.Count(kind) > 0;
            string verb = found != null ? "进入" : place ? "放置" : "制作";
            if (!Btn(new Rect(x, y, w, h), verb + Name(kind), true, true, 15)) return;
            if (found != null) OpenBench(found, recipe, preferStarter);
            else if (place) app.Select(kind);
            else OpenBench(null, kind);
        }
    }
}
