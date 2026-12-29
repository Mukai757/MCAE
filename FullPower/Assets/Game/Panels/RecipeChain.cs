using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class Panels
    {
        // This view retains the path down each branch, unlike the flattened
        // execution plan. Both sibling branches draw from the same leftovers.
        struct MaterialNode
        {
            public string id;
            public int units, level, supply, batches, extra;
            public Recipe recipe;
            public bool end, cyclic;
            public int guides;
        }
        static readonly int[] ChainAmounts = { 1, 5, 20 };
        static readonly string[] ChainChoices = { "1 批", "5 批", "20 批" };
        static readonly string[] ChainModes = { "全部展开", "抵扣库存" };
        readonly PanelScroll chainScroll = new PanelScroll();
        readonly List<MaterialNode> chain = new List<MaterialNode>();
        readonly Dictionary<string, int> ledger = new Dictionary<string, int>();
        readonly Dictionary<string, int> excess = new Dictionary<string, int>();
        readonly Dictionary<string, int> raw = new Dictionary<string, int>();
        readonly Dictionary<string, int> processFluids = new Dictionary<string, int>();
        readonly HashSet<string> path = new HashSet<string>();
        bool chainVisible;
        string chainRoot;
        int chainBatch, chainMode, rawPage, treeFrame = -1;

        void Expand(string id, int amount, int depth, bool end, int guides)
        {
            var recipe = Catalog.Recipe(id);
            var node = new MaterialNode { id = id, recipe = recipe, level = depth, units = amount, end = end, guides = guides };
            if (depth > 0)
            {
                excess.TryGetValue(id, out int surplus);
                node.extra = Math.Min(surplus, amount);
                excess[id] = surplus - node.extra;
                amount -= node.extra;
                if (chainMode == 1)
                {
                    if (!ledger.TryGetValue(id, out int left)) left = F.Count(id);
                    node.supply = Math.Min(left, amount);
                    ledger[id] = left - node.supply;
                    amount -= node.supply;
                }
            }
            if (amount == 0) { chain.Add(node); return; }
            if (recipe == null)
            {
                raw.TryGetValue(id, out int previous);
                raw[id] = amount + previous;
                chain.Add(node);
                return;
            }
            if (depth >= 22 || !path.Add(id))
            {
                node.cyclic = true;
                chain.Add(node);
                return;
            }
            node.batches = (amount + recipe.count - 1) / recipe.count;
            int fluidUnits = Factory.FluidCost(recipe.id);
            if (fluidUnits > 0)
            {
                string fluid = Factory.FluidFor(recipe.id);
                processFluids.TryGetValue(fluid, out int prior);
                processFluids[fluid] = prior + node.batches * fluidUnits;
            }
            chain.Add(node);
            int next = end ? guides : guides | 1 << depth;
            for (int i = 0; i < recipe.cost.Count; i++)
            {
                var part = recipe.cost[i];
                Expand(part.id, node.batches * part.count, depth + 1, i == recipe.cost.Count - 1, next);
            }
            path.Remove(id);
            excess[id] = node.batches * recipe.count - amount;
        }

        void DrawRecipeChain(Recipe recipe)
        {
            int batch = Strip(new Rect(DX, Top + 118, 212, 34), chainBatch, ChainChoices);
            int mode = Strip(new Rect(DX + 225, Top + 118, 228, 34), chainMode, ChainModes);
            if (Btn(new Rect(DX + DW - 155, Top + 118, 155, 34), "收起配方链", false, true, 15)) chainVisible = false;
            bool changed = batch != chainBatch || mode != chainMode || chainRoot != recipe.id;
            if (changed)
            {
                chainScroll.Reset();
                rawPage = 0;
            }
            chainRoot = recipe.id;
            chainBatch = batch;
            chainMode = mode;
            int qty = ChainAmounts[batch] * recipe.count;
            // One materialization per logical frame, even with many IMGUI events.
            if (changed || treeFrame != Time.frameCount)
            {
                treeFrame = Time.frameCount;
                chain.Clear();
                raw.Clear();
                processFluids.Clear();
                path.Clear();
                ledger.Clear();
                excess.Clear();
                Expand(recipe.id, qty, 0, true, 0);
            }

            Label(DX, Top + 168, 92, mode == 0 ? "原料总量" : "原料缺口", Ink);
            if (raw.Count == 0) Text(new Rect(DX + 96, Top + 166, DW - 96, 28), "库存已覆盖所需原料。", 15, Accent);
            const int perPage = 6;
            int pages = Math.Max(1, (raw.Count + perPage - 1) / perPage);
            rawPage = Math.Min(rawPage, pages - 1);
            if (pages > 1)
            {
                if (Btn(new Rect(DX + DW - 120, Top + 163, 31, 30), "‹", false, rawPage > 0)) rawPage--;
                Text(new Rect(DX + DW - 89, Top + 163, 58, 30), (rawPage + 1) + " / " + pages, 14, Muted, TextAnchor.MiddleCenter);
                if (Btn(new Rect(DX + DW - 31, Top + 163, 31, 30), "›", false, rawPage < pages - 1)) rawPage++;
            }
            int slot = 0;
            float span = pages > 1 ? 72 : 92;
            foreach (var req in raw)
            {
                int index = slot++;
                if (index / perPage != rawPage) continue;
                float x = DX + 95 + span * (index % perPage);
                Icon(new Rect(x, Top + 166, 24, 24), req.Key);
                Color c = mode == 1 || F.Count(req.Key) < req.Value ? Gold : Ink;
                Text(new Rect(x + 26, Top + 164, span - 26, 28), req.Value.ToString(), req.Value >= 10000 ? 13 : 15, c);
                if (Hit(new Rect(x, Top + 164, span, 28), true, $"{Name(req.Key)} × {Num(req.Value)}    /    可用 {Num(F.Count(req.Key))}"))
                    ShowItem(req.Key);
            }
            Divider(DX, Top + 203, DW);
            Label(DX, Top + 210, 238, "物品与依赖");
            Label(DX + 264, Top + 210, 69, "需求");
            Label(DX + 335, Top + 210, 132, "已有 / 余料");
            Label(DX + 459, Top + 210, 160, "生产方式");
            Rect viewport = new Rect(DX, Top + 241, DW, 226);
            const float pitch = 38;
            chainScroll.Begin(viewport, chain.Count * pitch - 2, Bg, Accent);
            int last = chainScroll.Last(pitch, chain.Count);
            for (int i = chainScroll.First(pitch); i < last; i++)
            {
                var n = chain[i];
                var row = new Rect(0, chainScroll.Y(i, pitch), chainScroll.Width, pitch - 2);
                float y = row.center.y;
                int depth = Math.Min(7, n.level);
                if (i == 0 || Hover(row)) Box(row, i == 0 ? Tint(Accent) : Raised);
                for (int j = 1; j <= depth; j++)
                {
                    float x = 4 + 19 * j;
                    if (j != depth && (n.guides & (1 << j)) == 0) continue;
                    Box(new Rect(x, row.y - 1, 1.5f, n.end && j == depth ? pitch / 2 : pitch), Edge);
                    if (j == depth) Box(new Rect(x, y, 11, 1.5f), Edge);
                }
                float left = 10 + 19 * depth;
                Icon(new Rect(left, y - 12, 24, 24), n.id);
                Text(new Rect(left + 34, row.y, 228 - left, row.height), Name(n.id), 15, depth == 0 ? Accent : Ink, TextAnchor.MiddleLeft, depth == 0);
                Text(new Rect(264, row.y, 68, row.height), "× " + n.units, 15, Ink);
                Text(new Rect(335, row.y, 123, row.height), (mode == 0 ? "—" : Num(n.supply)) + " / " + Num(n.extra), 14, n.supply + n.extra > 0 ? Accent : Muted);
                int open = n.units - n.supply - n.extra;
                string how = n.cyclic ? "循环依赖" : open == 0 ? "无需生产" : n.recipe == null ? $"采集 {open} 件" : $"{Name(n.recipe.machine)}  ·  {n.batches} 批";
                Text(new Rect(459, row.y, row.width - 463, row.height), how, 14, n.cyclic ? Red : open == 0 ? Accent : n.recipe == null ? Gold : Ink);
                if (Hit(row, true, n.recipe == null ? "查看矿区地图" : $"每批产出 {n.recipe.count} 件，点击查看直接配方。"))
                {
                    if (n.recipe == null && Catalog.IsOre(n.id)) Go("map");
                    else if (n.recipe == null) ShowItem(n.id);
                    else ToRecipe(n.id);
                }
            }
            chainScroll.End();
            Divider(DX, Bottom - 80, DW);
            if (processFluids.Count == 0)
                Text(new Rect(DX, Bottom - 66, DW - 212, 48), mode == 0 ? "忽略库存，按整批展开。多出的零件可供后续步骤使用。" :
                    "先用上一步的余料，再抵扣库存。终端会在提交时重新计算。", 15, Muted, TextAnchor.MiddleLeft, false, true);
            else
            {
                string fluids = "还需管网供给";
                foreach (var entry in processFluids) fluids += "    " + Name(entry.Key) + " × " + Num(entry.Value);
                Text(new Rect(DX, Bottom - 69, DW - 216, 25), fluids, 14, Blue);
                Text(new Rect(DX, Bottom - 43, DW - 216, 25), "流体由加工设备就地取用，不计入共享仓库抵扣。", 14, Muted);
            }
            if (Btn(new Rect(DX + DW - 202, Bottom - 64, 202, 42), "预览工单   × " + qty, true)) PrepareOrder(recipe.id, qty);
        }
    }
}
