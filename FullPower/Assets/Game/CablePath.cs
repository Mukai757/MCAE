using System;
using System.Collections.Generic;
using UnityEngine;

namespace FullPower
{
    // A preview never edits the factory. Only the cells that need a wire
    // are returned, so joining an existing line costs exactly the difference.
    internal sealed class CablePath
    {
        public readonly List<Vector3Int> cells = new List<Vector3Int>(64);
        readonly List<Vector3Int> alternate = new List<Vector3Int>(64);
        public bool turned { get; private set; }

        public static string ContactIssue(Machine m)
        {
            if (m == null || Factory.ConductsPower(m)) return null;
            return Catalog.Name(m.id) + (m.enabled ? "不导电，请绕行或移动设备" : "已关闭，请开启设备或绕行");
        }

        public void Clear()
        {
            cells.Clear();
            turned = false;
        }

        public string Plan(Factory f, Func<Vector3Int, string> block, Vector3Int start,
            Vector3Int goal, bool side, bool xFirst)
        {
            Clear();
            var endpoint = f.At(goal.x, goal.y, goal.z);
            string contact = ContactIssue(f.At(start.x, start.y, start.z)) ?? ContactIssue(endpoint);
            if (contact != null) return contact;
            // A horizontal line can land directly above/below a machine.
            // For larger height gaps the player must add a vertical segment.
            if (!side && endpoint != null && Math.Abs(start.y - goal.y) > 1)
                return "设备高差超过 1 格，请用侧面剖视铺设竖线";
            if (side) goal.z = start.z;
            else goal.y = start.y;
            if (Math.Abs(start.x - goal.x) + Math.Abs(start.y - goal.y) + Math.Abs(start.z - goal.z) > 255)
                return "单段线路最多 256 格";

            string error = Walk(f, block, start, goal, xFirst, cells);
            if (error == null || start.x == goal.x || start.y == goal.y && start.z == goal.z) return error;

            // Keep the requested bend whenever feasible. Only automatically
            // swap corners if the other path is legal and no more expensive.
            alternate.Clear();
            string other = Walk(f, block, start, goal, !xFirst, alternate);
            if (other != null) return error;
            if (!f.creative && alternate.Count > cells.Count)
                return "此方向有障碍，切换拐角可用 " + alternate.Count + " 根线缆接通";
            cells.Clear();
            cells.AddRange(alternate);
            turned = true;
            return null;
        }

        static string Walk(Factory f, Func<Vector3Int, string> block, Vector3Int p, Vector3Int goal,
            bool xFirst, List<Vector3Int> cells)
        {
            string issue = null;
            while (true)
            {
                var machine = f.At(p.x, p.y, p.z);
                if (!Factory.ConductsPower(machine))
                {
                    cells.Add(p);
                    if (machine != null) issue ??= ContactIssue(machine);
                    else if (p.y < 1 || p.y > 255 || block(p) != "air" || f.ReservedCell(p.x, p.y, p.z))
                        issue ??= "路径被方块占用，请换向或清理地形";
                }
                if (p == goal) break;
                if (p.x != goal.x && (xFirst || p.y == goal.y && p.z == goal.z)) p.x += Math.Sign(goal.x - p.x);
                else if (p.y != goal.y) p.y += Math.Sign(goal.y - p.y);
                else p.z += Math.Sign(goal.z - p.z);
            }
            if (issue != null) return issue;
            int missing = cells.Count - f.Count("cable");
            return !f.creative && missing > 0 ? "还缺 " + missing + " 根线缆" : null;
        }
    }
}
