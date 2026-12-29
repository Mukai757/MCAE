using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class Panels
    {
        readonly PanelScroll questScroll = new PanelScroll(), techScroll = new PanelScroll(), techCost = new PanelScroll();
        readonly List<Quest> chapterQuests = new List<Quest>();
        readonly List<string> chapters = new List<string>();
        string[] chapterNames;
        string selectedQuest, selectedTech;
        string researchSearch = "";
        bool onlyAvailable;
        readonly List<Tech> shownTechs = new List<Tech>();
        int chapter;
        float cancelTechUntil;

        void IndexChapters()
        {
            if (chapterNames != null) return;
            foreach (Quest q in Catalog.Quests) if (!chapters.Contains(q.chapter)) chapters.Add(q.chapter);
            chapterNames = new string[chapters.Count + 1];
            chapterNames[0] = "全部";
            for (int i = 0; i < chapters.Count; i++)
            {
                string title = chapters[i];
                int dot = title.IndexOf('·');
                chapterNames[i + 1] = dot < 0 ? title : title.Substring(dot + 1).Trim();
            }
        }

        void DrawQuests()
        {
            Split();
            IndexChapters();
            Quest next = F.NextQuest();
            if (entering)
            {
                Quest tracked = Catalog.Quest(app.Tracked);
                if (tracked != null && !F.Claimed(tracked.id)) selectedQuest = tracked.id;
                else if (selectedQuest == null || F.Claimed(selectedQuest)) selectedQuest = next?.id ?? "finish";
                if (chapter != 0 && Catalog.Quest(selectedQuest)?.chapter != chapters[chapter - 1]) chapter = 0;
            }
            int claimed = 0, ready = 0;
            foreach (Quest q in Catalog.Quests)
            {
                if (F.Claimed(q.id)) claimed++;
                else if (F.Progress(q) >= q.goal) ready++;
            }
            Label(PadX, Top + 14, 210, $"已领取   {claimed} / {Catalog.Quests.Count}", Ink);
            Text(new Rect(PadX + PadW - 172, Top + 14, 172, 24), ready > 0 ? $"{ready} 份奖励待领取" : next == null ? "全章完成" : "自动记录进度", 14, ready > 0 ? Gold : Muted, TextAnchor.MiddleRight);
            Bar(new Rect(PadX, Top + 48, PadW, 5), claimed / (float)Math.Max(1, Catalog.Quests.Count));
            int newChapter = Strip(new Rect(PadX, Top + 68, PadW, 34), chapter, chapterNames);
            if (newChapter != chapter) { chapter = newChapter; questScroll.Reset(); }
            chapterQuests.Clear();
            int active = -1;
            foreach (var q in Catalog.Quests)
            {
                if (chapter != 0 && chapters[chapter - 1] != q.chapter) continue;
                if (selectedQuest == q.id) active = chapterQuests.Count;
                chapterQuests.Add(q);
            }
            if (chapterQuests.Count == 0) return;
            if (active < 0)
            {
                active = 0;
                selectedQuest = chapterQuests[0].id;
            }
            Rect area = new Rect(PadX, Top + 117, PadW, Height - 198);
            const float pitch = 67;
            if (entering) questScroll.Reveal(active, pitch, area.height);
            questScroll.Begin(area, chapterQuests.Count * pitch - 6, Bg, Accent);
            int last = questScroll.Last(pitch, chapterQuests.Count);
            for (int i = questScroll.First(pitch); i < last; i++)
            {
                var q = chapterQuests[i];
                int progress = F.Progress(q);
                bool done = F.Claimed(q.id);
                Color hue = done ? Muted : progress >= q.goal ? Gold : Accent;
                string tag = done ? "已领取" : progress >= q.goal ? "可领取" : progress + " / " + q.goal;
                Rect row = new Rect(0, questScroll.Y(i, pitch), questScroll.Width, pitch - 6);
                if (ListItem(row, active == i, q.icon, q.name, q.chapter + (app.Tracked == q.id && !done ? "   /   追踪中" : ""), tag, hue))
                {
                    selectedQuest = q.id;
                    active = i;
                }
                Bar(new Rect(6, row.yMax - 5, row.width - 12, 3), (float)progress / q.goal, hue);
            }
            questScroll.End();
            if (Btn(new Rect(PadX, Bottom - 62, PadW, 42), next != null ? "前往当前目标    ·    " + next.name : "全部任务已完成", false, next != null, 15))
            {
                chapter = 0;
                selectedQuest = next.id;
                questScroll.Reveal(Catalog.Quests.IndexOf(next), pitch, area.height);
            }
            QuestDetail(chapterQuests[active]);
        }

        void QuestDetail(Quest q)
        {
            int p = F.Progress(q);
            bool paid = F.Claimed(q.id), ready = p >= q.goal, tracked = app.Tracked == q.id;
            Color hue = paid ? Muted : ready ? Gold : Accent;
            string state = paid ? "已领取" : ready ? "可领取奖励" : tracked ? "正在追踪" : "进行中";
            DetailHeading(q.icon, q.name, q.chapter, state, hue);
            Text(new Rect(DX, Top + 124, DW, 68), q.desc, 17, Ink, TextAnchor.UpperLeft, false, true);
            Label(DX, Top + 198, DW - 154, "目标进度");
            Text(new Rect(DX + DW - 154, Top + 198, 154, 24), p + " / " + q.goal, 16, hue, TextAnchor.MiddleRight, true);
            Bar(new Rect(DX, Top + 231, DW, 8), (float)p / q.goal, hue);
            Label(DX, Top + 265, DW, "任务奖励   /   领取后存入共享库存");
            int slots = Math.Max(3, q.rewards.Count);
            float span = (DW + 8) / slots;
            for (int i = 0; i < q.rewards.Count; i++)
            {
                var reward = q.rewards[i];
                var r = new Rect(DX + span * i, Top + 298, span - 8, 60);
                Box(r, Bg);
                Icon(new Rect(r.x + 12, r.y + 14, 32, 32), reward.id);
                Text(new Rect(r.x + 55, r.y + 6, r.width - 62, 24), Name(reward.id), 15, Ink, TextAnchor.MiddleLeft, true);
                Text(new Rect(r.x + 55, r.y + 30, r.width - 62, 24), "× " + reward.count, 15, paid ? Muted : Gold);
                if (Hover(r)) Tip(Catalog.Item(reward.id)?.desc);
            }
            Label(DX, Top + 383, DW, "相关操作");
            QuestLinks(q);
            Divider(DX, Bottom - 81, DW);
            if (Btn(new Rect(DX, Bottom - 64, 176, 42), tracked && !paid ? "取消追踪" : "追踪任务", false, !paid, 16))
            {
                app.Tracked = tracked ? "" : q.id;
                app.Toast(tracked ? "已取消追踪" : "正在追踪   " + q.name);
            }
            if (Btn(new Rect(DX + DW - 222, Bottom - 64, 222, 42), paid ? "已领取奖励" : "领取奖励", true, !paid && ready, 17, !ready ? "达成上方目标后即可领取" : null))
            {
                bool ok = Feedback(F.Claim(q.id), q.id == "finish" ? "能量全满！你已经完成聚能核心，仍可继续建造。" : "奖励已存入共享库存");
                if (ok && app.Tracked == q.id) app.Tracked = F.NextQuest()?.id ?? "";
            }
        }

        void QuestLinks(Quest q)
        {
            int i = 0;
            bool Link(string text) => Btn(new Rect(DX + i++ * 214, Top + 415, 204, 40), text, false, true, 15);
            void Build(string id) { if (Link("建造" + Name(id))) ToBuild(id); }
            void Craft(string id) { if (Link("配方   " + Name(id))) ToRecipe(id); }
            void Tech(string id) { if (Link("研究   " + Name(id))) ToTech(id); }
            void Order(string id) { if (Link("下单   " + Name(id))) ToOrder(id); }
            switch (q.id)
            {
                case "power": Build("generator"); Build("cable"); break;
                case "dig": Build("miner"); Build("cable"); if (Link("查看矿区地图")) Go("map"); break;
                case "smelt": Build("furnace"); Craft("iron_ingot"); break;
                case "drive": Craft("plate"); Craft("wire"); Craft("motor"); break;
                case "study": Tech("automation"); Craft("motor"); break;
                case "network": Craft("terminal"); Craft("assembler"); Build("cable"); break;
                case "teach":
                    if (Link("配置装配机"))
                    {
                        var m = FirstDevice("assembler");
                        if (m != null) ToMachine(m, "plate"); else ToBuild("assembler");
                    }
                    Craft("pattern"); Order("miner"); break;
                case "expand": Order("miner"); Build("miner"); break;
                case "silicon": Craft("circuit"); Craft("quartz"); Craft("redstone"); break;
                case "multitask": Tech("parallel"); Craft("processor"); Craft("cpu"); break;
                case "bandwidth": Tech("channels"); Craft("controller"); Build("controller"); break;
                case "steel": Tech("metallurgy"); Craft("alloy"); Order("alloy"); break;
                case "cells": Tech("storage"); Order("battery"); Craft("battery"); break;
                case "expedition": if (Link("查看矿区地图")) Go("map"); Craft("platinum_ingot"); Build("miner"); break;
                case "finish": Tech("fusion"); Order("core"); Craft("core"); break;
                default: if (Link("查看共享库存")) Go("inventory"); break;
            }
        }

        void DrawResearch()
        {
            Split();
            if (Catalog.Techs.Count == 0) return;
            if (entering) { cancelTechUntil = 0; researchSearch = ""; onlyAvailable = false; }
            if (Catalog.Tech(selectedTech) == null)
                selectedTech = !string.IsNullOrEmpty(F.research) ? F.research : Catalog.Techs[0].id;
            int total = 0;
            foreach (var value in Catalog.Techs) if (F.HasTech(value.id)) total++;
            Label(PadX, Top + 14, PadW - 128, $"已掌握   {total} / {Catalog.Techs.Count}", Ink);
            Text(new Rect(PadX + PadW - 128, Top + 14, 128, 24), F.creative ? "全技术开放" : !string.IsNullOrEmpty(F.research) ? "研究中" : "待选项目", 14, Accent, TextAnchor.MiddleRight);
            Bar(new Rect(PadX, Top + 45, PadW, 5), (float)total / Catalog.Techs.Count);
            string filter = UI.Input(new Rect(PadX, Top + 62, 246, 35), researchSearch, "搜索科技或作用", 24);
            if (filter != researchSearch) { researchSearch = filter; techScroll.Reset(); }
            if (Btn(new Rect(PadX + 254, Top + 62, 130, 35), onlyAvailable ? "只看待研究" : "全部研究", onlyAvailable, true, 15, "切换为尚未掌握的研究")) {
                onlyAvailable = !onlyAvailable; techScroll.Reset();
            }
            shownTechs.Clear();
            foreach (var t in Catalog.Techs) {
                if (onlyAvailable && F.HasTech(t.id)) continue;
                if (filter != "" && (t.name + t.id + t.desc).IndexOf(filter, StringComparison.OrdinalIgnoreCase)<0) continue;
                shownTechs.Add(t);
            }
            Rect area = new Rect(PadX, Top + 111, PadW, Height - 127);
            const float step = 60;
            if (shownTechs.Count == 0) Text(new Rect(PadX, Top + 123, PadW, 55), "没有符合条件的研究", 16, Muted, TextAnchor.MiddleCenter);
            if (shownTechs.Count>0 && !shownTechs.Contains(Catalog.Tech(selectedTech))) {
                selectedTech=shownTechs[0].id;techCost.Reset();cancelTechUntil=0;
            }
            if (entering) techScroll.Reveal(shownTechs.IndexOf(Catalog.Tech(selectedTech)), step, area.height);
            techScroll.Begin(area, shownTechs.Count * step - 6, Bg, Accent);
            int last = techScroll.Last(step, shownTechs.Count);
            for (int i = techScroll.First(step); i < last; i++)
            {
                Tech value = shownTechs[i];
                bool done = F.HasTech(value.id), busy = F.research == value.id;
                string reason = F.CanResearch(value.id);
                Color hue = done ? Muted : busy ? Blue : reason == null ? Accent : Gold;
                string state = done ? "已掌握" : busy ? F.researchProgress.ToString("P0") : reason == null ? "可研究" : "待解锁";
                string caption = value.requires.Count > 0 ? "前置   " + Name(value.requires[0]) : "基础研究";
                if (value.requires.Count == 2) caption += "、" + Name(value.requires[1]);
                if (value.requires.Count > 2) caption += " 等 " + value.requires.Count + " 项";
                Rect r = new Rect(0, techScroll.Y(i, step), techScroll.Width, step - 6);
                if (ListItem(r, selectedTech == value.id, value.icon, value.name, caption, state, hue, value.desc))
                {
                    selectedTech = value.id;
                    cancelTechUntil = 0;
                    techCost.Reset();
                }
            }
            techScroll.End();
            ResearchDetail(Catalog.Tech(selectedTech));
        }

        void ResearchDetail(Tech t)
        {
            bool busy = F.research == t.id, known = F.HasTech(t.id);
            string need = F.CanResearch(t.id);
            string label = known ? "已掌握" : busy ? "研究中" : need == null ? "可开始" : "待解锁";
            DetailHeading(t.icon, t.name, t.desc, label, known || need == null ? Accent : busy ? Blue : Gold);
            Label(DX, Top + 123, 104, "前置研究");
            if (t.requires.Count == 0) Text(new Rect(DX + 105, Top + 119, DW - 105, 35), "无前置要求", 15, Muted);
            for (int i = 0; i < t.requires.Count; i++)
            {
                string req = t.requires[i];
                float step = Mathf.Min(225, (DW - 98) / t.requires.Count);
                string status = F.HasTech(req) ? "已掌握" : "查看";
                if (Btn(new Rect(DX + 104 + step * i, Top + 117, step - 6, 36), Name(req) + (step < 172 ? "" : "  ·  " + status), F.HasTech(req), true, 14, Name(req) + "  ·  " + status))
                {
                    selectedTech = req;
                    cancelTechUntil = 0;
                    researchSearch = ""; onlyAvailable=false; techCost.Reset();
                    techScroll.Reveal(Catalog.Techs.IndexOf(Catalog.Tech(req)), 60, Height - 127);
                }
            }
            Label(DX, Top + 173, DW, $"研究材料   /   耗时 {t.seconds} 秒");
            Costs(new Rect(DX, Top + 208, DW, 110), t.cost, techCost, busy || known && !F.creative);
            Label(DX, Top + 337, DW, "研究进度");
            float fraction = known ? 1 : busy ? F.researchProgress : 0;
            Text(new Rect(DX + DW - 180, Top + 337, 180, 24), fraction.ToString("P0"), 16, Accent, TextAnchor.MiddleRight, true);
            Bar(new Rect(DX, Top + 373, DW, 8), fraction);
            string help = known ? "该技术已生效。" : busy ? $"预计还需 {Mathf.CeilToInt(t.seconds * (1 - fraction))} 秒。取消研究可退回材料。" :
                need ?? "开始研究会立即扣除上方材料。建造和生产可照常进行。";
            Text(new Rect(DX, Top + 398, DW, 55), help, 16, known || busy || need == null ? Ink : Gold, TextAnchor.MiddleLeft, false, true);
            Divider(DX, Bottom - 81, DW);
            if (busy)
            {
                bool armed = cancelTechUntil > Time.unscaledTime;
                if (Btn(new Rect(DX + DW - 211, Bottom - 64, 211, 42), armed ? "再次点击确认取消" : "取消研究"))
                {
                    if (armed) { Feedback(F.CancelResearch(), "已取消研究并退回材料"); cancelTechUntil = 0; }
                    else cancelTechUntil = Time.unscaledTime + 5;
                }
            }
            else
            {
                if (!string.IsNullOrEmpty(F.research) && Btn(new Rect(DX, Bottom - 64, 225, 42), "查看   " + Name(F.research)))
                    ToTech(F.research);
                else if (string.IsNullOrEmpty(F.research) && Btn(new Rect(DX, Bottom - 64, 157, 42), "查看任务书")) Go("quests");
                if (Btn(new Rect(DX + DW - 211, Bottom - 64, 211, 42), known ? "研究已完成" : "开始研究", true, need == null, 17, need))
                {
                    cancelTechUntil = 0;
                    Feedback(F.StartResearch(t.id), "已开始研究   " + t.name);
                }
            }
        }
    }
}
