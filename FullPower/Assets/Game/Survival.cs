using System;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class GameApp
    {
        // The onboarding view reads live inventory and never grants rewards.
        // Closing it mid-step, reloading or rebuilding a station is always safe.
        sealed class FirstSteps
        {
            public readonly string icon, title, note, tip, need;
            public readonly string[] supplies;
            public FirstSteps(string icon, string title, string note, string tip, string need, params string[] supplies)
            {
                this.icon = icon; this.title = title; this.note = note;
                this.tip = tip; this.need = need; this.supplies = supplies;
            }
        }
        static readonly FirstSteps[] WorkshopSteps =
        {
            new FirstSteps("log","采集原木","按 Z 切到采集模式，左键点树干。先取 3 根原木。","树叶也能采集，每格给 1 根木棍。按 0 切回安全点击。","起点西南侧    X −7   Z −5","log","leaves","stick"),
            new FirstSteps("plank","原木制板","在背包的 2×2 合成格里放 1 根原木，做出 4 块木板。","点配方书里的木板，再点「一键填充」和「制作 3 批」。","前期合计需要 12 块木板","log","plank"),
            new FirstSteps("workbench","搭建工作台","把 4 块木板排成正方形做成工作台，选中后放在草地上。","切回安全点击，点工作台进入 3×3 合成。工作台和石炉都不用接电。","初始快捷栏第 7 格","plank","workbench"),
            new FirstSteps("stick","准备木棍","把 2 块木板上下相邻放好，每批得到 4 根木棍。点「制作 2 批」，留 3 块木板做镐。","有序配方可整体平移或左右翻转。无序配方只看材料与数量。","两把镐和两台设备共用 8 根木棍","plank","stick"),
            new FirstSteps("wood_pick","制作木镐","进入工作台，第一排横放 3 块木板，下面两排中间各放 1 根木棍。","木镐自动生效，解锁石头和煤矿。所有镐都能永久使用。","工作台    3 木板 + 2 木棍","plank","stick","wood_pick"),
            new FirstSteps("stone_pick","升级石镐","按 Z，采集露出地表的石头。把木镐配方的木板换成石头。","石镐能采集铁、铜和锡矿。先别急着做铁镐，第一批铁留给设备。","石头    X −5   Z −4    共需 11 块","stone","stick","stone_pick"),
            new FirstSteps("kiln","搭建石炉","工作台的 3×3 格子中，除正中间外都放石头。做好后放在空地上。","石炉手动烧矿。每份煤矿石或煤炭能烧 8 批，木板能烧 1 批。","初始快捷栏第 8 格","stone","kiln","coal_ore"),
            new FirstSteps("iron_ingot","烧炼六锭铁","采集 6 份铁矿石和 1 份煤矿石。留一块地表铁矿给采矿机。","点石炉选铁锭，一键填充后烧炼 6 批。没用完的火力可留到下次。","铁矿 X −4   Z 0      煤矿 X −1   Z 5","iron_ore","coal_ore","iron_ingot"),
            new FirstSteps("generator","简易发电机","在工作台选择发电机的开局配方，用 3 个铁锭和 2 根木棍制作。","发电机不用燃料。把它放在未挖掉的铁矿旁，给矿机留出位置。","初始快捷栏第 1 格","iron_ingot","stick","generator"),
            new FirstSteps("miner","第一台采矿机","在工作台选择采矿机的开局配方，用剩下 3 个铁锭和 2 根木棍制作。","把矿机放在铁矿正上方。若还缺材料，可再采集铁矿或树叶。","初始快捷栏第 2 格","iron_ingot","stick","miner"),
            new FirstSteps("cable","接通电源","发电机和矿机的方块面要直接相接，斜着摆无法供电。","首台矿机出矿后，第二台矿机、电炉、32 根线缆和 4 根备用木棍自动入库。","奖励仅发放一次","miner","furnace","cable"),
            new FirstSteps("terminal","进入工业时代","把第二台矿机放在铜矿上，接入发电机。把电炉接上同一条线。","用铁锭做铁板，铜锭做铜线，在工作台合成驱动器并研究自动派工。","完成自动派工后可随处直接制作工业配方","plate","wire","motor")
        };
        int introViewed = -1, introFrame = -1;
        Factory introWorld;

        void SurvivalGuide()
        {
            int current = F.IntroStep;
            if (introWorld != F || introFrame < Time.frameCount - 1 || introViewed < 0) introViewed = current;
            introWorld = F;
            introFrame = Time.frameCount;
            Window(132, 45, 1176, 720, "从原木到矿机", "经典开局    /    " + F.PickName + "    ·    永久使用");
            float x = 156, y = 132;
            int count = F.IntroCount;
            for (int i = 0; i < WorkshopSteps.Length; i++)
            {
                var step = WorkshopSteps[i];
                var row = new Rect(x, y + i * 46, 326, 41);
                bool viewed = i == introViewed;
                Box(row, viewed ? Color.Lerp(Panel, Accent, .14f) : Hover(row) ? Raised : Panel);
                if (viewed) Box(new Rect(x, row.y, 3, row.height), Accent);
                Icon(new Rect(x + 13, row.y + 7, 27, 27), step.icon);
                Text(new Rect(x + 54, row.y, 181, 41), (i < count ? (i + 1).ToString("00") : "后续") + "   " + step.title, 16, viewed ? Accent : Ink, Left, viewed);
                Text(new Rect(x + 238, row.y, 75, 41), i < current ? "已完成" : i == current ? "当前" : "", 14, i == current ? Gold : Muted, Right);
                if (Hit(row)) introViewed = i;
            }
            if (Btn(new Rect(x, 693, 326, 47), current < count ? "回到当前步骤   " + (current + 1) + " / " + count : "查看后续目标")) introViewed = current;
            var data = WorkshopSteps[introViewed];
            Box(new Rect(500, y, 784, 609), Panel);
            Border(new Rect(500, y, 784, 609), Edge);
            Icon(new Rect(530, 159, 58, 58), data.icon);
            Text(new Rect(613, 151, 442, 44), data.title, 24, Ink, Left, true);
            Text(new Rect(613, 193, 603, 30), data.need, 16, Muted);
            Bar(new Rect(530, 243, 724, 4), (float)current / count, Accent);
            Text(new Rect(530, 270, 724, 64), data.note, 17, Ink, Left, false, true);
            Text(new Rect(530, 334, 724, 64), data.tip, 16, Muted, Left, false, true);
            Text(new Rect(530, 414, 724, 28), "当前库存    /    点击物品查看用途", 15, Muted);
            for (int i = 0; i < data.supplies.Length; i++)
            {
                string id = data.supplies[i];
                Rect r = new Rect(530 + i * 245, 456, 234, 83);
                Box(r, Hover(r) ? Raised : Bg);
                Icon(new Rect(r.x + 16, r.y + 20, 43, 43), id);
                Text(new Rect(r.x + 73, r.y + 10, 150, 30), Catalog.Name(id), 16, Ink, Left, true);
                Text(new Rect(r.x + 73, r.y + 42, 150, 28), "× " + F.Count(id), 16, Accent);
                if (Hit(r)) panels.ShowItem(id);
            }
            Text(new Rect(530, 557, 724, 53), F.ShowIntro ? "当前目标    " + F.IntroHint : "第一条采矿线已投产。打开任务书继续建设自动化工厂。", 16, Gold, Left, true);
            Box(new Rect(530, 631, 724, 1), Edge);
            if (Btn(new Rect(530, 664, 157, 48), "返回工厂    Esc")) Open("");
            if (Btn(new Rect(699, 664, 144, 48), "工厂指南")) Open("help");
            int selected = introViewed;
            if (selected == 0 || selected == 10)
            {
                if (Btn(new Rect(1010, 664, 244, 48), selected == 0 ? "定位起点树林" : "查看铁矿区", true))
                    Jump(selected == 0 ? -7 : -4, selected == 0 ? -5 : 0);
            }
            else if (selected == count)
            {
                if (Btn(new Rect(1010, 664, 244, 48), "打开任务书", true)) Open("quests");
            }
            else
            {
                var pattern = Catalog.Pattern(data.icon);
                if (pattern == null) return;
                string kind = pattern.pocket ? null : pattern.kiln ? "kiln" : "workbench";
                Machine station = kind == null ? null : F.machines.Find(m => m.id == kind && m.enabled);
                if (F.Count(data.icon) > 0 && Catalog.IsMachine(data.icon))
                {
                    if (Btn(new Rect(1010, 664, 244, 48), "放置" + Catalog.Name(data.icon), true)) Select(data.icon);
                }
                else if (kind != null && station == null && F.Count(kind) > 0)
                {
                    if (Btn(new Rect(1010, 664, 244, 48), "先放置" + Catalog.Name(kind), true)) Select(kind);
                }
                else
                {
                    if (station != null && Btn(new Rect(855, 664, 143, 48), "定位" + Catalog.Name(kind))) Focus(station);
                    string button = station == null ? "查看配方" : "进入" + Catalog.Name(kind);
                    if (Btn(new Rect(1010, 664, 244, 48), button + "   ·   " + Catalog.Name(data.icon), true))
                        panels.OpenBench(station, data.icon);
                }
            }
        }
    }
}
