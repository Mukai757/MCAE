using System;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class GameApp
    {
        CommissionState commissionView;
        bool commissionShop;
        int selectedCommission;

        void CommissionPanel()
        {
            Window(144, 56, 1152, 696, "工业委托");
            if (Btn(new Rect(1128, 70, 142, 36), "返回工厂   Esc", false, true, 15)) { Open(""); return; }
            if (!F.CommissionsOpen)
            {
                Icon(new Rect(672, 239, 96, 96), "core");
                Text(new Rect(354, 361, 732, 42), "聚能工程完成后开放", 24, Ink, Mid, true);
                Text(new Rect(248, 414, 944, 64), "在合成终端用工单制造一枚聚能核心，接手外部订单和网络验收任务。", 17, Muted, Mid);
                if (Btn(new Rect(594, 506, 252, 48), "查看聚能工程", true)) Open("research");
                return;
            }
            var a = F.commissions;
            if (commissionView != a)
            {
                commissionView = a; commissionShop = false; selectedCommission = 0;
                for (int i = 0; i < 4; ++i) if (F.Offer(i).id == a.active) selectedCommission = i;
            }
            Text(new Rect(310, 69, 230, 38), $"第 {a.round:00} 轮    /    {a.done.Count} 项完成", 16, Muted);
            Text(new Rect(734, 69, 362, 38), $"累计交付 {a.wins} 项       积分   {a.points:N0}", 17, Gold, Right, true);
            if (Btn(new Rect(168, 141, 164, 42), "委托板", !commissionShop)) commissionShop = false;
            if (Btn(new Rect(344, 141, 164, 42), "物资兑换", commissionShop)) commissionShop = true;
            if (commissionShop) { CommissionStore(); return; }
            for (int i = 0; i < 4; ++i)
            {
                var c = F.Offer(i);
                bool selected = i == selectedCommission, active = a.active == c.id, done = a.done.Contains(c.id);
                var r = new Rect(168, 201 + i * 100, 340, 90);
                Color tone = done ? Muted : active ? a.failed ? Red : a.ready ? Accent : Gold : Blue;
                string state = done ? "已交付" : !active ? "+" + c.points + " 分" : a.failed ? "已超时" : a.ready ? "可结算" : "进行中";
                Box(r, selected ? Color.Lerp(Panel, Accent, .12f) : Hover(r) ? Raised : Panel);
                if (selected) Box(new Rect(r.x, r.y, 4, r.height), Accent);
                Icon(new Rect(r.x + 20, r.y + 25, 40, 40), c.icon);
                Text(new Rect(r.x + 78, r.y + 14, 237, 30), c.name, 18, done ? Muted : Ink, Left, true);
                Text(new Rect(r.x + 78, r.y + 45, 122, 27), c.TypeName, 15, Muted);
                Text(new Rect(r.x + 191, r.y + 45, 128, 27), state, 15, tone, Right, true);
                if (Hit(r)) selectedCommission = i;
            }
            Text(new Rect(171, 604, 334, 56), "任选三项完成后可进入下一轮。四项全清额外获得 60 积分。", 15, Muted, Left, false, true);
            bool advance = a.done.Count >= 3 && a.active == "";
            if (Btn(new Rect(168, 678, 340, 49), "进入下一轮   ·   " + a.done.Count + " / 4", advance, advance, 17,
                "换一组委托，逐轮提高要求与报酬。进阶前须先结束正在执行的委托。"))
            {
                Ask("进入下一轮", a.done.Count == 3 ? "剩余一项将被跳过，本轮全清奖励也会放弃。确定换一组委托？" : "本轮已全部完成，准备接取下一组委托？", () =>
                {
                    if (CommissionNotice(F.AdvanceCommissionRound(), "新一轮委托已送达")) selectedCommission = 0;
                });
            }
            CommissionDetail(F.Offer(selectedCommission));
        }

        bool CommissionNotice(string error, string message)
        {
            bool ok = string.IsNullOrEmpty(error);
            Toast(ok ? message : error, !ok); return ok;
        }
        void CommissionDetail(Commission c)
        {
            var a = F.commissions;
            bool active = a.active == c.id, done = a.done.Contains(c.id), available = a.active == "" && !done;
            bool timed = c.kind == CommissionKind.Throughput, grid = c.kind == CommissionKind.Grid;
            bool shipment = c.kind == CommissionKind.Shipment;
            Box(new Rect(530, 141, 742, 586), Panel);
            Text(new Rect(558, 157, 352, 39), c.name, 24, Ink, Left, true);
            Text(new Rect(914, 159, 330, 36), c.client + "    /    " + c.TypeName, 15, Muted, Right);
            Text(new Rect(558, 199, 686, 53), c.desc, 16, Muted, Left, false, true);
            string title = shipment ? "装箱清单" : grid ? "同一电网验收" : timed ? "机器产出" : "新工单入库";
            string detail = "";
            if (done) detail = "本轮已结算";
            else if (active && a.ready) detail = "已满足全部条件";
            else if (grid)
            {
                string net = a.grid > 0 ? "电网 #" + a.grid + (a.underpowered ? "  供电不足" : "") : "等待终端";
                detail = !active ? "持续 " + c.seconds + " 秒" : net + $"     {a.hold / 10f:0.0} / {c.seconds} 秒";
            }
            else if (timed) detail = active ? a.failed ? "超时，可免费重试" : $"剩余 {c.seconds - a.elapsed / 10} 秒" : "限时 " + c.seconds + " 秒";
            else detail = shipment ? "可用库存     /     装箱目标" : "只统计接取后新建的工单";
            Text(new Rect(558, 260, 238, 31), title, 17, Ink, Left, true);
            Text(new Rect(789, 260, 455, 31), detail, 15, active && (a.failed || a.underpowered) ? Red : active && a.ready ? Accent : Gold, Right);
            if (active && (grid || timed))
                Bar(new Rect(558, 296, 686, 4), a.ready ? 1 : grid ? a.hold / (c.seconds * 10f) : 1 - a.elapsed / (c.seconds * 10f), grid || a.ready ? Accent : Gold);
            else Box(new Rect(558, 296, 686, 1), Edge);
            for (int i = 0; i < c.goals.Length; i++)
            {
                var g = c.goals[i]; int current = done ? g.count : active ? F.CommissionProgress(g.id) : 0;
                float y = 313 + i * 57;
                Icon(new Rect(560, y + 6, 30, 30), c.MetricIcon(g.id));
                Text(new Rect(604, y, 243, 40), c.MetricName(g.id), 16, Ink, Left, true);
                int quantity = F.Count(g.id);
                if (shipment && !done) Text(new Rect(808, y, 127, 40), "库存 " + quantity.ToString("N0"), 14, Muted, Right);
                bool met = current >= g.count;
                Text(new Rect(938, y, 154, 40), $"{current:N0}  /  {g.count:N0}", 16, met ? Accent : Ink, Right, true);
                Bar(new Rect(604, y + 41, 488, 4), (float)current / g.count, met ? Accent : Blue);
                if (!grid && !done && !met)
                {
                    int needed = Math.Max(0, g.count - current - (shipment ? quantity : 0));
                    bool preview = needed > 0 && (active || shipment || timed);
                    if (Btn(new Rect(1110, y + 3, 134, 37), needed == 0 ? "物资充足" : "预填工单", false, preview, 15,
                        c.kind == CommissionKind.Fabrication && !active ? "先接取委托，再提交新工单。" : "在终端查看缺口、登记样板并确认生产。"))
                        panels.PrepareOrder(g.id, needed);
                }
                else if (met) Text(new Rect(1110, y, 134, 40), "已达标", 15, Accent, Right);
            }
            string guide = shipment ? "装箱只取可用库存，允许分批。结算时货物交付，放弃时原物退回。" :
                timed ? "只计时限内设备新产出的物品。手工制作不计，产品归你。暂停时计时也暂停。" :
                grid ? "自动追踪最接近目标的终端电网。满电且各项达标才开始计时，中断需重新保持。" :
                "按每张新工单完成时的成品数量验收。中间件和常驻生产不计，产品归你。";
            Text(new Rect(558, 486, 686, 53), guide, 15, Muted, Left, false, true);
            Box(new Rect(558, 550, 686, 76), Bg);
            Text(new Rect(575, 559, 181, 25), done ? "已交付" : "交付奖励", 14, Muted);
            int award = c.points + (!done && a.done.Count == 3 ? 60 : 0);
            Text(new Rect(575, 583, 184, 32), done ? "已领取" : "+" + award + " 积分", 18, Gold, Left, true);
            for (int i = 0; i < c.returns.Length; i++)
            {
                var item = c.returns[i]; int x = 768 + 226 * i;
                Icon(new Rect(x, 572, 32, 32), item.id);
                Text(new Rect(x + 44, 555, 166, 32), "回收物资", 14, Muted);
                Text(new Rect(x + 44, 583, 176, 28), Catalog.Name(item.id) + " × " + item.count, 16);
            }
            if (active && !a.ready)
            {
                if (Btn(new Rect(558, 656, 138, 47), "放弃委托"))
                    Ask("放弃委托", shipment ? "已装箱的物资会退回本世界库存，可以重新接取。" : "委托进度将清空。已生产的物品和当前工单都会保留。", () =>
                        CommissionNotice(F.DropCommission(), "已放弃委托"));
                if (Btn(new Rect(710, 656, 181, 47), grid ? "定位电网" : "合成终端", false, !grid || a.grid > 0))
                {
                    if (!grid) Open("terminal");
                    else foreach (var m in F.machines) if (m.grid == a.grid && m.id == "terminal") { Focus(m); break; }
                }
            }
            Rect action = new Rect(969, 656, 275, 47);
            if (done) Btn(action, "本轮已完成", false, false);
            else if (available)
            {
                if (Btn(action, timed ? "接取并开始计时" : "接取委托", true, true, 17))
                    CommissionNotice(F.AcceptCommission(selectedCommission), "已接取   ·   " + c.name);
            }
            else if (!active)
            {
                if (Btn(action, "查看进行中的委托"))
                    for (int i = 0; i < 4; i++) if (F.Offer(i).id == a.active) selectedCommission = i;
            }
            else if (a.ready)
            {
                if (Btn(action, shipment ? "交付货物并结算" : "结算并领取奖励", true, true, 17))
                {
                    if (CommissionNotice(F.ClaimCommission(), $"委托完成   ·   获得 {award} 积分和回收物资"))
                        sound.Play("notify", .5f);
                }
            }
            else if (a.failed)
            {
                if (Btn(action, "重新计时", true)) CommissionNotice(F.DropCommission() ?? F.AcceptCommission(selectedCommission), "已重新开始计时");
            }
            else if (shipment)
            {
                if (Btn(action, "装入现有物资", true, true, 17))
                    CommissionNotice(F.ShipCommission(), "物资已装箱");
            }
            else if (Btn(action, "返回生产现场", true)) Open("");
        }

        void CommissionStore()
        {
            var a = F.commissions;
            Text(new Rect(527, 143, 740, 38), "累计获得 " + a.earned.ToString("N0") + " 积分    /    已兑换 " + (a.earned - a.points).ToString("N0") + " 积分", 16, Muted, Right);
            Text(new Rect(168, 193, 1098, 47), "兑换后直接放入本世界共享仓库。积分和物资随存档保留，进入下一轮时不会清空。", 16, Muted);
            for (int i = 0; i < DispatchBoard.Offers.Length; i++)
            {
                var e = DispatchBoard.Offers[i];
                int x = 168 + i % 3 * 374, y = 247 + i / 3 * 246;
                Box(new Rect(x, y, 356, 232), Panel);
                Text(new Rect(x + 22, y + 10, 175, 40), e.name, 19, Ink, Left, true);
                Text(new Rect(x + 190, y + 10, 144, 40), e.cost + " 积分", 17, Gold, Right, true);
                Box(new Rect(x + 22, y + 54, 312, 1), Edge);
                for (int j = 0; j < e.items.Length; j++)
                {
                    var s = e.items[j]; int itemY = y + 65 + 33 * j;
                    Icon(new Rect(x + 22, itemY + 3, 24, 24), s.id);
                    Text(new Rect(x + 59, itemY, 190, 30), Catalog.Name(s.id));
                    Text(new Rect(x + 250, itemY, 84, 30), "× " + s.count, 16, Ink, Right);
                }
                bool enough = a.points >= e.cost;
                if (Btn(new Rect(x + 22, y + 174, 312, 41), enough ? "兑换物资" : "还差 " + (e.cost - a.points) + " 积分", false, enough))
                {
                    int choice = i;
                    Ask("确认兑换", $"使用 {e.cost} 积分兑换「{e.name}」？物资会直接送入共享仓库。", () =>
                        CommissionNotice(F.ExchangeCredits(choice), "已兑换   ·   " + e.name));
                }
            }
        }
    }
}
