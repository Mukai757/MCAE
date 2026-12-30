using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class GameApp
    {
        static readonly string[] RetrofitTabs = { "机身改装", "工位派工", "电网与通量", "智能补货" };
        static readonly string[] LoadClasses = { "可中断", "普通", "优先", "保底" };
        Factory retrofitWorld;
        Machine retrofitHost;
        int retrofitPage, retrofitTab, retrofitGrade, retrofitSize, bayTab, bayPage, stockPage, fluxPage;
        string retrofitSearch = "", baySearch = "", fluxEdit = "", stockId = "", stockLow = "", stockHigh = "", stockBattery = "";
        bool bayPriority, retrofitOnlyFaults, revealRetrofit;
        readonly List<Machine> retrofitCandidates = new List<Machine>();
        readonly List<string> retrofitRecipes = new List<string>(), retrofitRadios = new List<string>();

        public void OpenUpgrade(Machine m, int tab = 0)
        {
            Open("upgrade", m);
            retrofitWorld = F;
            PickRetrofitTab(tab);
            PickRetrofitHost(m);
            PickStockRule(F.restocks.Count > 0 ? F.restocks[0].id : "wire");
        }
        void PickRetrofitTab(int tab)
        {
            retrofitTab = Mathf.Clamp(tab, 0, 3);
            retrofitSearch = "";
            retrofitOnlyFaults = false;
            retrofitPage = stockPage = 0;
            focusClear = true;
        }
        void PickRetrofitHost(Machine m)
        {
            target = retrofitHost = m;
            retrofitGrade = m?.grade ?? 0;
            retrofitSize = m?.Stations ?? 1;
            bayTab = bayPage = fluxPage = 0;
            bayPriority = false;
            baySearch = "";
            fluxEdit = m == null ? Factory.MainFlux : Factory.Channel(m);
            if (m != null)
            {
                revealRetrofit = true;
                int i = retrofitCandidates.IndexOf(m);
                if (i >= 0) retrofitPage = i / 8;
            }
            focusClear = true;
        }
        bool RetrofitNotice(string error, string success)
        {
            Toast(error ?? success, error != null); return error == null;
        }
        void UpgradePanel(Machine m)
        {
            if (retrofitWorld != F || m != retrofitHost)
            {
                retrofitWorld = F;
                PickRetrofitTab(m != null && !Factory.CanUpgrade(m) ? 2 : 0);
                PickRetrofitHost(m);
                PickStockRule(F.restocks.Count > 0 ? F.restocks[0].id : "wire");
            }
            if (m != null && F.At(m.x, m.y, m.z) != m) { PickRetrofitHost(null); m = null; }
            Window(62, 40, 1316, 730, "工业控制");
            Text(new Rect(255, 55, 756, 36),
                $"工单槽 {F.cpus}      频道 {F.channels} / {F.channelLimit}      合成存储 {F.storageUsed} / {F.storageLimit}      每步派发 {F.dispatchUsed} / {F.dispatchLimit}", 15, Muted);
            if (Btn(new Rect(1018, 54, 90, 36), "定位", false, m != null, 15)) { Focus(m); return; }
            if (Btn(new Rect(1118, 54, 98, 36), "设备详情", false, m != null, 15)) { Open(Factory.Industrial(m.id) ? "plant" : "machine", m); return; }
            if (Btn(new Rect(1226, 54, 130, 36), "返回   Esc", false, true, 15)) { Open(""); return; }
            for (int i = 0; i < 4; ++i)
                if (Btn(new Rect(84 + i * 188, 120, 178, 43), RetrofitTabs[i], retrofitTab == i, true, 17)) PickRetrofitTab(i);
            if (m != null && retrofitTab != 3)
            {
                Icon(new Rect(844, 125, 32, 32), m.id);
                Text(new Rect(886, 121, 470, 41), $"{Catalog.Name(m.id)}  #{m.uid}     X {m.x}     Y {m.y}     Z {m.z}", 16, Ink, Right, true);
            }
            else if (retrofitTab == 3)
                Text(new Rect(858, 120, 498, 42), $"本世界共享库存    /    {F.restocks.Count} 项补货规则", 16, Muted, Right);
            Box(new Rect(84, 180, 288, 568), Panel);
            if (retrofitTab == 3)
            {
                StockSelector();
                StockEditor();
                return;
            }
            RetrofitSelector();
            m = retrofitHost;
            if (m == null)
            {
                Box(new Rect(388, 180, 968, 568), Panel);
                Icon(new Rect(839, 325, 66, 66), retrofitTab == 2 ? "generator" : "assembler");
                Text(new Rect(445, 422, 854, 38), "还没有匹配的设备", 22, Ink, Mid, true);
                Text(new Rect(435, 472, 874, 44), "可从建造目录放置设备，也可清除左侧筛选条件。", 16, Muted, Mid);
                if (Btn(new Rect(765, 547, 214, 46), "打开建造目录", true)) Open("build");
                return;
            }
            if (retrofitTab == 0) RetrofitEditor(m);
            else if (retrofitTab == 1) BayEditor(m);
            else FluxEditor(m);
        }

        static void RetrofitPager(float x, float y, float w, int total, int perPage, ref int page)
        {
            int pages = Math.Max(1, (total + perPage - 1) / perPage);
            page = Mathf.Clamp(page, 0, pages - 1);
            if (Btn(new Rect(x, y, 64, 32), "上页", false, page > 0, 14)) --page;
            Text(new Rect(x + 65, y, w - 130, 32), $"{page + 1} / {pages}", 15, Muted, Mid);
            if (Btn(new Rect(x + w - 64, y, 64, 32), "下页", false, page + 1 < pages, 14)) ++page;
        }
        static bool FilterEntry(string id, string query) => query == "" || id.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
            Catalog.Name(id).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        static bool FaultyHost(Machine m) => !m.enabled || !m.online || !m.startupOK || m.rate < 1 || m.patterns.Count > 0 && !m.connected;
        bool SuitableHost(Machine m)
        {
            if (m == null) return false;
            switch (retrofitTab)
            {
                case 0: return Factory.CanUpgrade(m);
                case 1: return Factory.CanExpand(m) || Factory.ProcessHost(m.id);
                default: return m.id != "workbench" && m.id != "kiln" && m.id != "pipe" &&
                    (m == retrofitHost || retrofitSearch != "" || m.id != "cable" && (!Factory.ShellPart(m.id) || m.id == "energy_hatch"));
            }
        }
        void RetrofitSelector()
        {
            var search = UI.Input(new Rect(98, 195, 180, 38), retrofitSearch, "设备名或编号", 18);
            if (search != retrofitSearch) { retrofitSearch = search; retrofitPage = 0; }
            if (Btn(new Rect(284, 195, 74, 38), "异常", retrofitOnlyFaults, true, 14, "只列出未供电、被限电或缺频道的设备"))
            {
                retrofitOnlyFaults = !retrofitOnlyFaults; retrofitPage = 0;
            }
            retrofitCandidates.Clear();
            foreach (var device in F.machines)
            {
                if (!SuitableHost(device) || retrofitOnlyFaults && !FaultyHost(device)) continue;
                if (!FilterEntry(device.id, retrofitSearch) && retrofitSearch != device.uid.ToString()) continue;
                retrofitCandidates.Add(device);
            }
            if (!SuitableHost(retrofitHost) && (retrofitHost != null || retrofitCandidates.Count > 0)) PickRetrofitHost(retrofitCandidates.Count == 0 ? null : retrofitCandidates[0]);
            if (revealRetrofit)
            {
                int selected = retrofitCandidates.IndexOf(retrofitHost);
                if (selected >= 0) retrofitPage = selected / 8;
                revealRetrofit = false;
            }
            RetrofitPager(98, 702, 260, retrofitCandidates.Count, 8, ref retrofitPage);
            for (int i = 0; i < 8; i++)
            {
                int idx = retrofitPage * 8 + i;
                if (idx >= retrofitCandidates.Count) break;
                var m = retrofitCandidates[idx];
                var row = new Rect(94, 244 + 56 * i, 268, 53);
                bool on = m == retrofitHost;
                Box(row, on ? Color.Lerp(Panel, Accent, .14f) : Hover(row) ? Raised : Panel);
                if (on) Box(new Rect(row.x, row.y, 3, row.height), Accent);
                Icon(new Rect(108, row.y + 10, 32, 32), m.id);
                Text(new Rect(151, row.y + 1, 201, 27), Catalog.Name(m.id) + "  #" + m.uid, 15, Ink, Left, true);
                string sub = retrofitTab == 2 ? $"网 {m.grid}   {m.power + m.startupKW} kW" :
                    Factory.CanUpgrade(m) ? Factory.Grades[m.grade] + " · " + m.Stations + " 工位" : m.patterns.Count + " 张样板";
                Text(new Rect(151, row.y + 25, 113, 24), sub, 13, Muted);
                Text(new Rect(258, row.y + 25, 94, 24), !m.enabled ? "已关闭" : !m.online ? "未供电" : !m.startupOK ? "等峰值" :
                    m.rate < .999f ? "限电" : m.patterns.Count > 0 && !m.connected ? "缺频道" : m.active ? "运行" : "待机", 13, FaultyHost(m) ? Gold : Accent, Right);
                if (Hover(row)) Tip($"X {m.x}   Y {m.y}   Z {m.z}    {m.status}");
                if (Hit(row)) PickRetrofitHost(m);
            }
            if (retrofitCandidates.Count == 0)
            {
                Text(new Rect(100, 348, 255, 34), "没有匹配的设备", 15, Muted, Mid);
                if (Btn(new Rect(140, 401, 176, 38), "清除筛选", false, true, 15)) { retrofitSearch = ""; retrofitOnlyFaults = false; }
            }
        }
        void RetrofitEditor(Machine m)
        {
            Box(new Rect(388, 180, 555, 568), Panel);
            Text(new Rect(408, 193, 180, 32), "改装预览", 19, Ink, Left, true);
            Text(new Rect(590, 194, 333, 32), $"现有  {Factory.Grades[m.grade]}  /  {m.Stations} 工位", 15, Muted, Right);
            Text(new Rect(408, 232, 510, 28), "机身等级     每升一级开放一个扩展槽", 15, Muted);
            for (int i = 0; i < 5; ++i)
            {
                bool unlocked = i == 0 || F.Unlocked(Factory.Kits[i]);
                if (Btn(new Rect(408 + i * 104, 265, 97, 39), Factory.Grades[i] + (unlocked ? "" : " · 锁"), i == retrofitGrade, true, 15,
                    i == 0 ? "基础机身无扩展槽" : $"开放 {i} 个槽位。{Catalog.Item(Factory.Kits[i]).desc}")) retrofitGrade = i;
            }
            bool mining=m.id=="miner"&&F.ModernGeology;
            if(mining)RecoveryReadout(m);
            else Text(new Rect(408, 316, 510, 28), Factory.CanExpand(m) ? "并行工位     每个开工的工位单独计费" : "采矿机独占钻位，支持机身升级", 15, Muted);
            for (int i = 0; !mining && i < 5; ++i)
            {
                int n = Factory.Sizes[i];
                bool volume = n > 1 && F.HasTech("volume" + n);
                bool unlocked = n == 1 || F.HasTech("industrial" + n);
                if (Btn(new Rect(408 + i * 104, 350, 97, 39), n == 1 ? "单工位" : n + (volume ? " · 量产" : unlocked ? " 工位" : " · 锁"),
                    retrofitSize == n, n == 1 || Factory.CanExpand(m), 15, n == 1 ? "拆分时退回真实机芯和已安装的部件" :
                    $"控制板消耗 {F.ControlCost(n)} 片。每个工位需要同等级机芯和性能扩展。")) retrofitSize = n;
            }
            var quote = F.QuoteUpgrade(m, retrofitSize, retrofitGrade);
            bool changed = retrofitGrade != m.grade || retrofitSize != m.Stations;
            Text(new Rect(408, 404, 510, 33), "本次材料变动", 17, Ink, Left, true);
            Text(new Rect(575, 405, 346, 31), "扣除已装部件   ·   点击物品预览工单", 14, Muted, Right);
            if (quote.delta.Count == 0)
            {
                Text(new Rect(426, 465, 470, 74), "选择目标等级或工位数，查看新机身还需哪些材料。原有的样板和保留工位上的加工进度会一起迁移。", 16, Muted, Left, false, true);
            }
            for (int i = 0; i < quote.delta.Count; ++i)
            {
                var s = quote.delta[i];
                float x = 408 + i % 2 * 261, y = 445 + (i / 2) * 37;
                var r = new Rect(x, y, 251, 34);
                bool missing = !F.creative && F.Count(s.id) < s.count;
                Box(r, Hover(r) ? Raised : Bg);
                Icon(new Rect(x + 5, y + 5, 24, 24), s.id);
                Text(new Rect(x + 37, y, 138, 34), Catalog.Name(s.id), 14, Ink);
                Text(new Rect(x + 169, y, 75, 34), s.count < 0 ? "退 " + -s.count : "需 " + s.count, 14, missing ? Red : s.count < 0 ? Accent : Gold, Right);
                if (Hover(r)) Tip($"库存 {F.Count(s.id)}    " + Catalog.Item(s.id).desc);
                if (Hit(r, s.count > 0)) { panels.PrepareOrder(s.id, Math.Max(1, s.count - F.Count(s.id))); return; }
            }
            Text(new Rect(408, 631, 515, 41), quote.error ?? (quote.removedBatches > 0 ? $"将终止 {quote.removedBatches} 批加工并退料，工单会重新排队。" :
                mining?"分离与回收各限一件，拆下保留本机累计进度。完成极限回收研究后，谐振机身可达 2 倍等值产率。":
                F.creative ? "创造模式改装无需材料。" : "机身共用样板。满载功率与同级同数量的单机相同。"), 15, quote.error != null ? Gold : Muted, Left, false, true);
            if (Btn(new Rect(408, 688, 115, 42), "还原", false, changed)) { retrofitSize = m.Stations; retrofitGrade = m.grade; }
            if (Btn(new Rect(536, 688, 115, 42), "研究", false)) { Open("research"); return; }
            if (Btn(new Rect(664, 688, 259, 42), "应用改装", changed && quote.ready, changed && quote.ready, 17))
            {
                int size = retrofitSize, grade = retrofitGrade;
                void Apply()
                {
                    if (RetrofitNotice(F.Upgrade(m, size, grade), "改装完成")) PickRetrofitHost(m);
                }
                if (size < m.Stations) Ask("拆分机架", "拆下的工位会退回机芯、扩展和在制材料，独立配方设置会随工位移除。继续拆分？", Apply);
                else Apply();
            }
            RetrofitParts(m);
        }

        void RecoveryReadout(Machine m)
        {
            string companion=Factory.Companion(m.ore),refined=Factory.OreProduct(m.ore);
            bool installed=F.Separating(m);
            float factor=F.RecoveryFactor(m);
            Text(new Rect(408,316,518,28),Catalog.Name(m.ore)+"   /   每 8 份分离 1 份伴生材料，回收品直接入库",15,Muted);
            var a=new Rect(408,349,253,44);
            var b=new Rect(669,349,252,44);
            Box(a,Bg);Box(b,Bg);
            Icon(new Rect(416,355,32,32),companion);
            Icon(new Rect(677,355,32,32),refined);
            Text(new Rect(457,350,201,23),"分离 "+Catalog.Name(companion)+"   "+(installed?m.separatorProgress+" / 8":"未安装"),14,installed?Accent:Muted);
            Text(new Rect(457,371,201,21),"累计 "+m.separatorMade+" 份",13,Muted);
            Text(new Rect(718,350,198,23),"回收 "+Catalog.Name(refined)+"   "+(factor>1?$"×{factor:0.#}":"未安装"),14,factor>1?Accent:Muted);
            Text(new Rect(718,371,198,21),$"累计 {m.recoveryMade} 份"+(m.recoveryHalves>0?"  ·  余半份":""),13,Muted);
            if(Hover(a))Tip("只累计装有分离器时实际消耗的原生矿石。拆下后在同台矿机上重装可继续累计。");
            if(Hover(b))Tip("本机额外回收量按冶炼配方折算。库存达到上限时暂存到下次补货，当前全世界待发 "+F.RecoveryWaiting(m.ore)+" 份。");
        }

        void RetrofitParts(Machine m)
        {
            Box(new Rect(959, 180, 397, 568), Panel);
            int slots = m.augments?.Count ?? 0;
            Text(new Rect(978, 192, 205, 32), $"扩展槽   {slots} / {m.grade}", 19, Ink, Left, true);
            Text(new Rect(1166, 193, 171, 32), Factory.Grades[m.grade] + "机身", 15, Accent, Right);
            for (int i = 0; i < 4; ++i)
            {
                float y = 235 + i * 45;
                var r = new Rect(978, y, 359, 40);
                Box(r, i < m.grade ? Bg : A(Bg, .45f));
                Text(new Rect(990, y, 33, 40), (i + 1).ToString("00"), 14, Muted);
                if (i < slots)
                {
                    string id = m.augments[i];
                    Icon(new Rect(1027, y + 6, 28, 28), id);
                    Text(new Rect(1067, y, 180, 40), $"{Catalog.Name(id)}   × {Factory.PartCount(id, m.Stations)}", 15, Ink);
                    if (Btn(new Rect(1261, y + 4, 70, 32), "拆下", false, true, 14, Catalog.Item(id).desc))
                    {
                        RetrofitNotice(F.RemovePart(m, i), "扩展已退回"); return;
                    }
                }
                else Text(new Rect(1029, y, 270, 40), i < m.grade ? "空槽" : Factory.Grades[i + 1] + "后开放", 15, i < m.grade ? Accent : Muted);
            }
            Text(new Rect(978, 427, 160, 29), "可安装扩展", 17, Ink, Left, true);
            Text(new Rect(1134, 427, 203, 29), "库存 / 需求    点击图标订制", 13, Muted, Right);
            int index = 0;
            foreach (string id in Factory.Parts)
            {
                if (!Factory.AllowedPart(m, id)||Factory.MinePart(id)&&!F.ModernGeology) continue;
                int n = Factory.PartCount(id, m.Stations);
                float y = 465 + index++ * 44;
                var row = new Rect(978, y, 359, 39);
                if (Hover(row)) Tip(Catalog.Item(id).desc);
                var icon = new Rect(983, y + 3, 32, 32);
                Icon(icon, id);
                if (Hit(icon)) { panels.PrepareOrder(id, Math.Max(1, n - F.Count(id))); return; }
                Text(new Rect(1029, y, 123, 39), Catalog.Name(id), 15, F.Unlocked(id) ? Ink : Muted);
                Text(new Rect(1144, y, 100, 39), $"{F.Count(id)} / {n}", 14, F.Count(id) < n ? Gold : Muted, Right);
                if (Btn(new Rect(1261, y + 2, 70, 35), "安装", false, true, 14, Catalog.Item(id).desc))
                {
                    RetrofitNotice(F.InstallPart(m, id), "扩展已安装"); return;
                }
            }
            Text(new Rect(979, 689, 359, 40), $"模块速度  ×{F.ModuleSpeed(m):0.##}     每工位  {F.ModulePower(m, m.id == "miner" ? 12 : m.id == "furnace" ? 16 : 18, 0)} kW", 15, Accent);
        }
        static string StationPolicy(string value) => value == "" ? "跟随机身" : value == "-" ? "仅工单" : Catalog.Name(value);
        void BayEditor(Machine m)
        {
            bool regular = Factory.CanExpand(m);
            bayTab = Mathf.Clamp(bayTab, 0, m.Stations - 1);
            Box(new Rect(388, 180, 555, 568), Panel);
            Text(new Rect(408, 194, 270, 33), $"工位   {m.Stations}     /     样板   {m.patterns.Count}", 19, Ink, Left, true);
            Text(new Rect(680, 194, 245, 33), m.connected ? "终端已连接" : m.terminal ? "频道不足" : "未接入终端", 15, m.connected ? Accent : Gold, Right);
            Text(new Rect(409, 234, 510, 30), "编号       配方与进度                        状态                  预热", 14, Muted);
            for (int i = 0; i < m.Stations; i++)
            {
                float y = 267 + i * 43;
                var row = new Rect(405, y, 521, 40);
                bool picked = i == bayTab;
                Box(row, picked ? Color.Lerp(Panel, Accent, .14f) : Hover(row) ? Raised : Bg);
                if (picked) Box(new Rect(row.x, y, 3, 40), Accent);
                Text(new Rect(417, y, 31, 40), (i + 1).ToString("00"), 14, picked ? Accent : Muted);
                string product = m.BayProduct(i);
                string policy = m.BayRecipe(i);
                string actual = policy == "" ? m.selected : policy;
                if (product == "" && !regular) product = m.unit?.activeRecipe ?? "";
                string display = product == "" ? actual == "" || actual == "-" ? "仅工单" : Catalog.Name(actual) : Catalog.Name(product);
                string sprite = product == "" ? actual : product;
                if (Catalog.Item(sprite) != null) Icon(new Rect(454, y + 5, 28, 28), sprite);
                Text(new Rect(492, y, 161, 35), display, 14, Ink, Left, true);
                Bar(new Rect(491, y + 33, 160, 3), m.BayProgress(i));
                int job = m.BayJob(i);
                Text(new Rect(665, y, 159, 40), job != 0 ? "工单  #" + job : m.BayStatus(i) ?? "待机", 14, m.BayActive(i) ? Accent : Muted);
                Text(new Rect(824, y, 88, 40), regular ? $"{m.BayWarmth(i)} / 5" : "工艺", 14, m.BayWarmth(i) > 0 ? Gold : Muted, Right);
                if (Hover(row)) Tip(regular ? $"常驻设置   {StationPolicy(policy)}     {m.BayStatus(i)}" : m.status);
                if (Hit(row)) { bayTab = i; bayPriority = false; bayPage = 0; }
            }
            if (m.Stations < 7)
            {
                float y = 289 + m.Stations * 43;
                Text(new Rect(412, y, 506, 83), regular ? "工单优先于常驻生产。同一机架里的工位可并行执行不同样板。右侧能让某个工位固定配方或只接工单。" :
                    "此设备由工艺控制器加工。可在右侧设置优先样板，或打开设备详情设置常驻工艺。", 16, Muted, Left, false, true);
                if (regular && m.Stations < 5)
                    Text(new Rect(412, y + 87, 506, 85), F.HasTech("preheat") ? "每完成一批同配方加工，下批时间缩短 5%，功率增加 4%。最多五层，缺料、缺电保留，换配方重置。" :
                        "研究「连续加工」后，相同配方的工位可积累预热，最多缩短 25% 加工时间。", 15, Gold, Left, false, true);
            }
            Text(new Rect(409, 661, 512, 30), "机身派工优先级    工单优先匹配高优先级设备", 15, Muted);
            for (int i = -2; i <= 2; ++i)
                if (Btn(new Rect(408 + (i + 2) * 104, 696, 97, 35), i == 0 ? "普通" : i > 0 ? "+" + i : i.ToString(), m.patternPriority == i))
                    RetrofitNotice(F.SetPatternPriority(m, i), "已调整派工优先级");

            Box(new Rect(959, 180, 397, 568), Panel);
            if (!regular) bayPriority = true;
            if (Btn(new Rect(978, 198, 174, 39), $"工位  {(bayTab + 1):00}", !bayPriority, regular)) { bayPriority = false; baySearch = ""; bayPage = 0; }
            if (Btn(new Rect(1163, 198, 174, 39), "优先样板", bayPriority)) { bayPriority = true; baySearch = ""; bayPage = 0; }
            string current = bayPriority ? m.preferredPattern : m.BayRecipe(bayTab);
            if (bayPriority)
            {
                Text(new Rect(979, 247, 225, 36), "优先  " + (current == "" ? "跟随工单" : Catalog.Name(current)), 15, Gold);
                if (Btn(new Rect(1216, 247, 121, 36), "取消偏好", false, current != "", 15))
                    RetrofitNotice(F.PreferPattern(m, ""), "已取消偏好");
            }
            else
            {
                string[] policy = { "", "-", "*" };
                for (int i = 0; i < 3; i++)
                    if (Btn(new Rect(978 + i * 122, 247, 115, 36), StationPolicy(policy[i]), current == policy[i], true, 15))
                        RetrofitNotice(F.SetBayRecipe(m, bayTab, policy[i]), "已更新工位设置");
            }
            var search = UI.Input(new Rect(978, 297, 359, 38), baySearch, bayPriority ? "在已登记样板中查找" : "搜索常驻配方", 20);
            if (baySearch != search) { baySearch = search; bayPage = 0; }
            retrofitRecipes.Clear();
            foreach (var r in Catalog.Recipes)
                if (r.machine == m.id && (bayPriority ? m.patterns.Contains(r.id) : F.Unlocked(r.id)) && FilterEntry(r.id, baySearch)) retrofitRecipes.Add(r.id);
            RetrofitPager(978, 612, 359, retrofitRecipes.Count, 6, ref bayPage);
            for (int i = 0; i < 6; i++)
            {
                int n = bayPage * 6 + i;
                if (n >= retrofitRecipes.Count) break;
                string id = retrofitRecipes[n];
                var r = new Rect(978, 347 + 43 * i, 359, 40);
                Box(r, current == id ? Color.Lerp(Panel, Accent, .18f) : Hover(r) ? Raised : Bg);
                Icon(new Rect(987, r.y + 6, 28, 28), id);
                Text(new Rect(1029, r.y, 195, 40), Catalog.Name(id), 15, Ink);
                Text(new Rect(1220, r.y, 104, 40), current == id ? "已选" : "× " + Catalog.Recipe(id).count, 14, current == id ? Accent : Muted, Right);
                if (Hover(r)) Tip(Catalog.Item(id).desc);
                if (Hit(r))
                {
                    if (bayPriority) RetrofitNotice(F.PreferPattern(m, id), "已优先派发" + Catalog.Name(id));
                    else RetrofitNotice(F.SetBayRecipe(m, bayTab, id), "已更新常驻配方");
                }
            }
            if (retrofitRecipes.Count == 0)
                Text(new Rect(981, 405, 353, 90), bayPriority ? "没有匹配的样板。\n可从设备详情或工单预览登记。" : "没有匹配的已解锁配方", 15, Muted, Mid);
            Text(new Rect(978, 655, 359, 80), bayPriority ? "同一工单有多种可加工步骤时优先执行此样板。多个工单间按等待顺序轮换。" :
                "切换常驻配方会退回未完成批次的原料。已开工订单不受影响。", 15, Muted, Left, false, true);
        }

        static string EnergyUnits(long units) => units >= 10000 ? $"{units / 10000f:0.##} MJ" : $"{units / 10f:0.#} kJ";
        static void RetrofitMeter(float x, float y, float width, string caption, string detail, float fraction, Color color)
        {
            Text(new Rect(x, y, width * .45f, 28), caption, 15, Muted);
            Text(new Rect(x + width * .43f, y, width * .57f, 28), detail, 15, color, Right, true);
            Bar(new Rect(x, y + 34, width, 5), Mathf.Clamp01(fraction), color);
        }
        void FluxEditor(Machine m)
        {
            Box(new Rect(388, 180, 487, 568), Panel);
            Text(new Rect(408, 192, 222, 35), $"本地电网  #{m.grid}", 19, Ink, Left, true);
            Text(new Rect(628, 192, 226, 35), m.status, 15, FaultyHost(m) ? Gold : Accent, Right);
            RetrofitMeter(408, 242, 446, "负载 / 可用功率", $"{m.demand:N0} / {m.supply:N0} kW", m.supply == 0 ? 0 : (float)m.demand / m.supply, m.supply < m.demand ? Red : Accent);
            RetrofitMeter(408, 298, 446, "自动化频道", m.terminal ? $"已用 {m.channels} / {m.channelLimit}" : "无在线终端", m.channelLimit == 0 ? 0 : (float)m.channels / m.channelLimit, Blue);
            Text(new Rect(408, 348, 445, 29), $"输入 {m.gridIn} kW      输出 {m.gridOut} kW      工单槽 {m.cpus}", 15, Muted);
            Text(new Rect(408, 380, 444, 29), $"合成存储 {m.gridStorage}         每步派发 {m.gridDispatch} 批", 15, Muted);
            Box(new Rect(408, 421, 446, 1), Edge);
            Text(new Rect(408, 434, 205, 34), "设备负载", 17, Ink, Left, true);
            Text(new Rect(586, 435, 268, 33), $"常规 {m.power}   +   启动 {m.startupKW} kW", 15, m.startupOK ? Ink : Gold, Right);
            for (int i = 0; i < 4; i++)
                if (Btn(new Rect(408 + i * 113, 476, 107, 38), LoadClasses[i], m.priority == i - 1, true, 15))
                    RetrofitNotice(F.SetPowerPriority(m, i - 1), "已调整负载优先级");
            Text(new Rect(409, 524, 441, 60), F.DynamicEnergy ?
                "优先保障高等级负载。同级设备按比例降速，启动峰值不足时等待储能。供电恢复后自动续作。" :
                "当前为旧版均分供电。使用新版发电设备或改装工厂后会启用动态负载分配。", 14, Muted, Left, false, true);
            if (m.id == "energy_cell")
            {
                RetrofitMeter(408, 593, 446, "本站电量", EnergyUnits(m.stored) + " / 36 MJ", (float)m.stored / Factory.CellEnergy, Accent);
                if (Btn(new Rect(408, 646, 446, 38), m.chargeFuel ? "允许燃煤充电" : "仅使用富余发电充电", m.chargeFuel, true, 15,
                    "默认不为蓄电消耗额外煤炭。开启后，用燃煤机组填充电池。")) RetrofitNotice(F.FuelCharging(m, !m.chargeFuel), "已调整充电策略");
            }
            else
            {
                string detail = m.id == "coal_generator" ? $"余热 {EnergyUnits(m.fuel)}    本步供电 {m.fuelFlow} kW\n库存煤炭 {F.Count("coal")}   ·   每块煤可满载 24 秒" :
                    m.id == "solar_panel" ? $"光伏输出  {F.DayPower} / 240 kW\n昼夜周期 240 秒，建议搭配蓄电站。" :
                    m.id == "generator" ? $"基础电源  {m.capacity} kW\n保持通电即可持续供能，不消耗燃料。" :
                    m.startupKW > 0 && !m.startupOK ? "启动功率不足。可接入蓄电站临时支撑，或增加发电设备。" :
                    $"实际工作速率  {m.rate:P0}\n终端信号只经相邻设备或线缆传输。";
                Text(new Rect(408, 594, 446, 82), detail, 15, Ink, Left, false, true);
            }
            if (Btn(new Rect(408, 696, 446, 35), m.enabled ? "关闭设备" : "启用设备", !m.enabled, true, 15,
                "关闭设备会切断其所在位置的线缆传导。")) RetrofitNotice(F.Toggle(m), m.enabled ? "设备已开启" : "设备已关闭");

            Box(new Rect(891, 180, 465, 568), Panel);
            Text(new Rect(912, 193, 235, 35), "全世界无线通量", 19, Ink, Left, true);
            Text(new Rect(1122, 194, 212, 32), $"传输   {F.wirelessKW:N0} kW", 15, Accent, Right);
            RetrofitMeter(912, 242, 422, "全网储能", EnergyUnits(F.batteryStored) + " / " + EnergyUnits(F.batteryCapacity),
                F.batteryCapacity == 0 ? 0 : (float)F.batteryStored / F.batteryCapacity, Gold);
            Text(new Rect(912, 293, 421, 30), $"用电 {F.consumedKW:N0}    充电 {F.chargingKW:N0}    放电 {F.dischargedKW:N0} kW", 15, Muted);
            bool port = Factory.HasFluxPort(m);
            bool unlocked = F.HasTech("wireless");
            if (port)
            {
                Text(new Rect(912, 336, 419, 31), $"{(m.id == "flux_sender" ? "发射" : "接收")}频道  ·  {Factory.Channel(m)}", 16, Ink, Left, true);
                fluxEdit = UI.Input(new Rect(912, 374, 270, 39), fluxEdit, "留空使用主网", 16);
                if (Btn(new Rect(1192, 374, 142, 39), "应用并接通", true, unlocked, 15))
                {
                    if (RetrofitNotice(F.ConfigureFlux(m, fluxEdit), "已连接指定频道")) fluxEdit = Factory.Channel(m);
                }
                if (Btn(new Rect(912, 425, 203, 37), m.fluxMode == 0 ? "启用无线" : "断开无线", false, unlocked, 15))
                    RetrofitNotice(F.ConfigureFlux(m, Factory.Channel(m), m.fluxMode == 0), m.fluxMode == 0 ? "无线已断开" : "无线已开启");
                Text(new Rect(1121, 425, 213, 37), !unlocked ? "需研究无线通量" : $"此端传输 {m.fluxFlow:N0} kW", 15, unlocked ? Muted : Gold, Right);
            }
            else
            {
                Text(new Rect(912, 330, 420, 78), "将发射端连接供电厂，远端使用接收端或能源输入仓。相同名字的频道共享电力，不会传输样板和工单信号。", 15, Muted, Left, false, true);
                if (Btn(new Rect(912, 424, 202, 38), "查看发射端", false, true, 15)) { retrofitSearch = "flux_sender"; retrofitPage = 0; retrofitOnlyFaults = false; }
                if (Btn(new Rect(1128, 424, 206, 38), unlocked ? "查看接收端" : "研究无线通量", false, true, 15))
                {
                    if (!unlocked) { Open("research"); return; }
                    retrofitSearch = "flux_receiver"; retrofitPage = 0; retrofitOnlyFaults = false;
                }
            }
            retrofitRadios.Clear();
            retrofitRadios.Add(Factory.MainFlux);
            foreach (var device in F.machines)
                if (Factory.HasFluxPort(device) && !retrofitRadios.Contains(Factory.Channel(device))) retrofitRadios.Add(Factory.Channel(device));
            Text(new Rect(912, 477, 422, 31), port ? "选择已有频道，应用后生效" : "已有频道    点击定位对应端口", 15, Muted);
            RetrofitPager(912, 696, 422, retrofitRadios.Count, 4, ref fluxPage);
            for (int i = 0; i < 4; i++)
            {
                int index = fluxPage * 4 + i;
                if (index >= retrofitRadios.Count) break;
                string id = retrofitRadios[index];
                Machine first = null;
                int tx = 0, rx = 0, kw = 0;
                foreach (var d in F.machines)
                {
                    if (!Factory.HasFluxPort(d) || Factory.Channel(d) != id) continue;
                    first ??= d;
                    if (!d.enabled) continue;
                    if (d.fluxMode == 1) { tx++; kw += d.fluxFlow; }
                    if (d.fluxMode == 2) rx++;
                }
                var row = new Rect(912, 514 + 43 * i, 422, 40);
                Box(row, port && id == fluxEdit ? Color.Lerp(Panel, Accent, .14f) : Hover(row) ? Raised : Bg);
                Text(new Rect(925, row.y, 184, 40), id.Length > 10 ? id.Substring(0, 10) + "…" : id, 15, Ink, Left, true);
                Text(new Rect(1102, row.y, 217, 40), $"{tx} 发   {rx} 收     {kw:N0} kW", 14, tx > 0 && rx > 0 ? Accent : Muted, Right);
                if (Hover(row)) Tip(id);
                if (Hit(row))
                {
                    if (port) fluxEdit = id;
                    else if (first != null) PickRetrofitHost(first);
                }
            }
        }
        void PickStockRule(string id)
        {
            stockId = id;
            var s = F.Restock(id);
            stockLow = (s?.low ?? 16).ToString();
            stockHigh = (s?.high ?? 64).ToString();
            stockBattery = (s?.minBattery ?? 0).ToString();
            focusClear = true;
        }
        void StockSelector()
        {
            var query = UI.Input(new Rect(98, 195, 260, 38), retrofitSearch, "搜索合成产物", 18);
            if (query != retrofitSearch) { retrofitSearch = query; retrofitPage = 0; }
            retrofitRecipes.Clear();
            foreach (var r in Catalog.Recipes) if (FilterEntry(r.id, retrofitSearch)) retrofitRecipes.Add(r.id);
            RetrofitPager(98, 702, 260, retrofitRecipes.Count, 10, ref retrofitPage);
            for (int i = 0; i < 10; i++)
            {
                int k = retrofitPage * 10 + i;
                if (k >= retrofitRecipes.Count) break;
                string id = retrofitRecipes[k];
                var row = new Rect(95, 245 + i * 45, 266, 42);
                Box(row, id == stockId ? Color.Lerp(Panel, Accent, .14f) : Hover(row) ? Raised : Panel);
                Icon(new Rect(104, row.y + 6, 30, 30), id);
                Text(new Rect(144, row.y, 150, 42), Catalog.Name(id), 15, F.Unlocked(id) ? Ink : Muted);
                Text(new Rect(277, row.y, 75, 42), F.Restock(id) != null ? "已设" : F.Unlocked(id) ? F.Count(id).ToString() : "未解锁", 13, F.Restock(id) != null ? Accent : Muted, Right);
                if (Hover(row)) Tip(Catalog.Item(id).desc);
                if (Hit(row)) PickStockRule(id);
            }
        }
        void StockEditor()
        {
            var rule = F.Restock(stockId);
            int available = F.Count(stockId), pending = F.PendingOutput(stockId);
            bool unlocked = F.HasTech("dispatch");
            Box(new Rect(388, 180, 482, 568), Panel);
            Icon(new Rect(411, 202, 48, 48), stockId);
            Text(new Rect(480, 195, 372, 33), Catalog.Name(stockId), 20, Ink, Left, true);
            Text(new Rect(480, 229, 372, 30), $"可用  {available}       在制  {pending}       预留  {F.Reserved(stockId)}", 15, Muted);
            Text(new Rect(411, 283, 218, 37), "库存低于", 16, Ink);
            stockLow = UI.Number(new Rect(632, 282, 216, 40), stockLow, "触发数量", 6);
            Text(new Rect(411, 335, 218, 37), "自动补至", 16, Ink);
            stockHigh = UI.Number(new Rect(632, 334, 216, 40), stockHigh, "目标数量", 6);
            Text(new Rect(411, 387, 218, 37), "最低全网储能  (%)", 16, Ink);
            stockBattery = UI.Number(new Rect(632, 386, 216, 40), stockBattery, "填 0 忽略储能", 3);
            bool lowOK = int.TryParse(stockLow, out int low);
            bool highOK = int.TryParse(stockHigh, out int high);
            bool powerOK = int.TryParse(stockBattery, out int power);
            bool valid = lowOK && highOK && powerOK && low >= 1 && high >= low && high <= 999999 && power >= 0 && power <= 100;
            string next = !unlocked ? "研究「智能调度」后开放自动补货。" : !F.Unlocked(stockId) ? "尚未解锁此产物。" : !valid ?
                "下限至少为 1，上限不低于下限。储能范围为 0 至 100。" : rule?.status ?? "低于下限时，扣除在制品后自动下单。";
            Text(new Rect(411, 435, 437, 61), next, 15, valid && unlocked && F.Unlocked(stockId) ? Accent : Gold, Left, false, true);
            if (Btn(new Rect(411, 505, 210, 43), unlocked ? rule == null ? "新增规则" : "保存并启用" : "查看研究", true, !unlocked || valid, 16))
            {
                if (!unlocked) { Open("research"); return; }
                if (RetrofitNotice(F.SetRestock(stockId, low, high, power), "已保存补货规则"))
                {
                    stockPage = F.restocks.IndexOf(F.Restock(stockId)) / 7;
                    return;
                }
            }
            int qty = valid ? Math.Max(1, Mathf.Clamp(high - available - pending, 1, 999)) : 1;
            if (Btn(new Rect(633, 505, 215, 43), "预览工单", false, true, 16, "在终端检查材料、派工设备和缺失的样板。")) { panels.PrepareOrder(stockId, qty); return; }
            if (Btn(new Rect(411, 561, 210, 39), rule?.enabled != false ? "暂停规则" : "恢复规则", false, rule != null, 15))
                RetrofitNotice(F.ToggleRestock(stockId), "规则状态已调整");
            if (Btn(new Rect(633, 561, 215, 39), "删除规则", false, rule != null, 15))
            {
                string id = stockId;
                Ask("删除补货规则", "删除「" + Catalog.Name(id) + "」的补货规则？已经提交的工单仍会继续生产。", () =>
                {
                    if (RetrofitNotice(F.RemoveRestock(id), "规则已删除")) PickStockRule(id);
                });
            }
            Text(new Rect(411, 620, 437, 107),
                "每秒核对一次库存，整批制作。只使用已登记样板和库存，不会自动申请物质复制。撤销补货工单后等待 30 秒再检查。暂停规则不会撤销已下达的工单。", 15, Muted, Left, false, true);
            Box(new Rect(886, 180, 470, 568), Panel);
            Text(new Rect(907, 196, 195, 35), "补货规则", 19, Ink, Left, true);
            Text(new Rect(1105, 196, 228, 35), $"当前储能  {F.BatteryPercent}%", 15, F.BatteryPercent > 0 ? Gold : Muted, Right);
            RetrofitPager(907, 696, 428, F.restocks.Count, 7, ref stockPage);
            if (F.restocks.Count == 0)
            {
                Icon(new Rect(1086, 340, 66, 66), "coprocessor");
                Text(new Rect(913, 427, 415, 65), "从左侧选择一个零件\n设置库存下限与补货目标", 17, Muted, Mid);
            }
            for (int i = 0; i < 7; i++)
            {
                int idx = stockPage * 7 + i;
                if (idx >= F.restocks.Count) break;
                var s = F.restocks[idx];
                var row = new Rect(907, 244 + i * 63, 428, 59);
                Box(row, s.id == stockId ? Color.Lerp(Panel, Accent, .14f) : Hover(row) ? Raised : Bg);
                Icon(new Rect(921, row.y + 12, 34, 34), s.id);
                Text(new Rect(970, row.y + 2, 185, 30), Catalog.Name(s.id), 16, Ink, Left, true);
                Text(new Rect(1155, row.y + 2, 165, 30), $"{F.Count(s.id)} / {s.high}", 14, s.enabled ? Accent : Muted, Right);
                Text(new Rect(970, row.y + 29, 350, 25), s.status ?? "等待检查", 14, Muted);
                if (Hover(row)) Tip($"下限 {s.low}     目标 {s.high}     储能要求 {s.minBattery}%");
                if (Hit(row)) PickStockRule(s.id);
            }
        }
    }
}
