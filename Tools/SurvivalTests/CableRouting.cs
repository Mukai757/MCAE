using System.Collections.Generic;
using FullPower;
using UnityEngine;

partial class Program
{
    static void CableRouting()
    {
        var path = new CablePath();
        var f = new Factory();
        var blocks = new HashSet<Vector3Int>();
        var start = new Vector3Int(0, 65, 0);
        var straight = new Vector3Int(4, 65, 0);
        var corner = new Vector3Int(3, 65, 2);
        var firstX = new Vector3Int(1, 65, 0);
        var firstZ = new Vector3Int(0, 65, 1);
        string Block(Vector3Int p) => blocks.Contains(p) ? "stone" : "air";
        string Plan(Vector3Int goal, bool xFirst = true, bool side = false) =>
            path.Plan(f, Block, start, goal, side, xFirst);
        void Connect()
        {
            using (f.Batch())
                foreach (var p in path.cells) Ok(f.Place("cable", p.x, p.y, p.z, 0, ""));
        }

        foreach (bool modern in new[] { false, true })
        {
            f.Initialize(false);
            f.modern = modern;
            Ok(f.Place("generator", 0, 65, 0, 0, ""));
            Ok(f.Place("miner", 4, 65, 0, 0, "copper_ore"));
            Ok(f.Place("miner", 3, 65, 2, 0, "iron_ore"));
            Ok(Plan(corner));
            Check(!path.turned && path.cells[0] == firstX, "lost preferred bend");
            Ok(Plan(corner, false));
            Check(!path.turned && path.cells[0] == firstZ, "manual bend ignored");
            foreach (string id in new[] { "workbench", "kiln", "pipe" })
            {
                if (!f.Unlocked(id)) f.learned.Add(Catalog.Item(id).tech);
                f.Add(id, 1);
                Ok(f.Place(id, 1, 65, 0, 0, ""));
                Fail(Plan(straight));
                Fail(Plan(firstX));
                Ok(Plan(corner));
                Check(path.turned && path.cells.Count == 4 && path.cells[0] == firstZ, "detour around " + id);
                Check(f.At(1, 65, 0).grid == 0 && !f.At(3, 65, 2).online, "nonconductive obstacle was connected");
                Ok(f.Remove(1, 65, 0));
            }
            Ok(f.Place("furnace", 1, 65, 0, 0, ""));
            var furnace = f.At(1, 65, 0);
            Ok(Plan(straight));
            Check(path.cells.Count == 2 && path.cells[0].x == 2, "existing machine overcharged");
            Ok(f.Toggle(furnace));
            Fail(Plan(straight));
            Fail(Plan(firstX));
            Fail(path.Plan(f, Block, firstX, straight, false, true));
            Check(f.Count("cable") == 32 && !f.At(4, 65, 0).online, "preview edited grid");
            blocks.Add(firstZ);
            Fail(Plan(corner));
            blocks.Clear();
            Ok(Plan(corner));
            Connect();
            Check(f.At(3, 65, 2).online && f.Count("cable") == 28, "detour did not power miner");
            Ok(Plan(corner));
            Check(path.cells.Count == 0, "detour double charge");
            Ok(f.Toggle(furnace));
            Ok(Plan(straight));
            Connect();
            Check(f.At(4, 65, 0).online && f.Count("cable") == 26, "reuse conducting furnace");
        }

        f.Initialize(false);
        Ok(f.Place("generator", 0, 65, 0, 0, ""));
        Ok(f.Place("miner", 3, 65, 2, 0, "iron_ore"));
        Ok(f.Place("cable", 2, 65, 0, 0, ""));
        blocks.Add(firstX);
        Fail(Plan(corner)); // Avoid silently charging one additional cable.
        Ok(Plan(corner, false));
        Check(path.cells.Count == 4 && !path.turned, "manual longer direction");
        blocks.Clear();
        f.Add("cable", 3 - f.Count("cable"));
        Ok(Plan(corner, false));
        Check(path.turned && path.cells.Count == 3, "cheaper bend under stock limit");
        f.Add("cable", -1);
        Fail(Plan(corner));
        Check(f.Count("cable") == 2, "insufficient stock debit");

        f.Initialize(false);
        Ok(f.Place("generator", 0, 65, 0, 0, ""));
        var upper = new Vector3Int(3, 67, 0);
        Ok(f.Place("miner", 3, 67, 0, 0, "copper_ore"));
        Fail(Plan(upper));
        blocks.Add(firstX);
        Ok(Plan(upper, true, true));
        Check(path.turned && path.cells.Count == 4 && path.cells[0].y == 66, "side view vertical bend");
        Connect();
        Check(f.At(3, 67, 0).online, "side view line did not connect");
        blocks.Clear();
        f.Initialize(true);
        Ok(Plan(new Vector3Int(255, 65, 0)));
        Check(path.cells.Count == 256, "maximum span");
        Fail(Plan(new Vector3Int(256, 65, 0)));
        Fail(Plan(new Vector3Int(0, 0, 0), true, true));
    }
}
