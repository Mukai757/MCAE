using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;
namespace FullPower
{
    public sealed partial class GameApp
    {
        string samplePick="",sampleQuery="",copyNumber="1";
        int samplePage;
        readonly List<string> sampleOptions=new List<string>();
        void ProcessPanel(Machine m){
            var u=m.unit;
            float y=Factory.Multi(m.id)?317:264;
            string running=m.job>0?m.product:u.activeRecipe;
            string runLabel=running!=""?Catalog.Name(running)+(m.job==0?"":"   #"+m.job):"等待开工";
            Text(new Rect(436,y,448,30),runLabel+"    ·    已产出 "+m.made+"    "+m.progress.ToString("P0"),16,Ink,Left,true);
            Bar(new Rect(438,y+35,414,6),m.progress,Accent);
            Text(new Rect(878,y,154,36),"补货目标",15,Muted);
            processLimit=UI.Number(new Rect(968,y,87,35),processLimit,"0",6);
            if(Btn(new Rect(1062,y,82,35),"生效",false,true,14,"0 表示不限量"))Report(F.SelectProcess(m,m.selected,IntBox(processLimit,0,999999)),"已更新");
            if(Btn(new Rect(1152,y,152,35),"停产并退料",false,true,15,"流体消耗不返还。终端工单需在终端撤销。"))Report(F.AbortProcess(m),"已停止常驻生产");
            y+=56;
            foreach(var r in Catalog.Recipes){
                if(r.machine!=m.id)continue;
                Skin(new Rect(434,y,873,48),m.selected==r.id?"active":"slot");
                LayoutName(444,y+9,181,r.id," ×"+r.count,15);
                int heat=Factory.RequiredHeat(r.id);string fluid=Factory.FluidFor(r.id);
                var problem=F.ProcessProblem(m,r);
                var details=heat>0?heat+" K":fluid!=""?Catalog.Name(fluid)+" ×"+Factory.FluidCost(r.id):r.seconds.ToString("0.#")+" 秒";
                var detailRect=new Rect(626,y+7,131,33);
                Text(detailRect,details,14,Muted);
                string mat="";
                foreach(var c in r.cost)mat+=(mat==""?"":"  ")+Catalog.Name(c.id)+" ×"+c.count;
                if(Hover(new Rect(436,y,520,48)))Tip(mat+"\n"+(problem??"可开工"));
                Text(new Rect(753,y+7,193,33),problem??"材料齐备",14,problem==null?Accent:Gold);
                if(Btn(new Rect(945,y+7,100,34),m.selected==r.id?"取消常驻":"常驻",m.selected==r.id,F.Unlocked(r.id),14))
                    Report(F.SelectProcess(m,m.selected==r.id?"":r.id,IntBox(processLimit,0,999999)),"常驻工艺已更新");
                bool pattern=m.patterns.Contains(r.id);
                if(Btn(new Rect(1051,y+7,140,34),pattern?"已登记样板":"＋ 登记样板",pattern,true,14,"终端下单需保持主仓接入"))
                    Report(F.TogglePattern(m,r.id),pattern?"已返还样板":"已登记样板");
                if(Btn(new Rect(1198,y+7,99,34),"配方",false,true,14)){panels.BrowseRecipe(r.id);return;}
                y+=53;
            }
            if(m.id=="high_furnace"){
                Text(new Rect(435,545,433,37),$"最高炉温    {u.heat:N0} K      ·      余温可缩短低温配方工时",16,Gold);
                if(u.heat<5400){
                    string part=u.heat==1800?"coil2":"coil3";
                    if(Btn(new Rect(890,544,217,40),"换装"+Catalog.Name(part),true))Report(F.FitCoils(m),"线圈组已更新");
                    if(Btn(new Rect(1118,544,186,40),"组装线圈"))panels.OrderItem(part);
                }
                Text(new Rect(435,593,844,47),"高炉需要额外的启动功率。可给电网安装蓄电站，在「仓口与供能」中设置无线供电。",15,Muted,Left,false,true);
            }else if(m.id=="line_factory"){
                Text(new Rect(435,635,853,24),"有序装配    ·    常驻生产保持供货。给各工序登记样板后可从终端下单。",14,Muted);
            }else{
                if(m.id=="chemical"){
                    Text(new Rect(437,493,868,31),InputLabel(m)+"    蒸汽 "+F.FluidStock(m,"steam")+"    氧气 "+F.FluidStock(m,"oxygen")+"    氢气 "+F.FluidStock(m,"hydrogen")+" mB",15,Blue);
                }
                Text(new Rect(437,528,720,29),"单机网络卡    /    进出同仓。插卡后连同流体从子网取用。",14,Muted);
                Pager(1135,526,F.subnets.Count,4,ref shellNetPage);
                PortSet(m,567,true);
            }
        }
        string InputLabel(Machine m){
            int uid=F.InputNetwork(m);
            if(uid==0)return "局部管网";
            return "输入  "+F.NetName(uid)+(F.Subnet(uid)?.Online==true?"":"（离线）");
        }
        static readonly int[] boilerReserve={0,8,32,128},turbineLevels={0,16,64,256};
        void PipePanel(Machine m){
            var u=m.unit;float y=Factory.Multi(m.id)?319:269;
            bool isolated=Factory.Multi(m.id)&&F.InputNetwork(m)!=0;
            string banner=isolated?InputLabel(m)+"    ·    仅显示可取用物资      输出  "+(F.OutputNetwork(m)==0?"本地管网":F.NetName(F.OutputNetwork(m))):
                "本地管网    "+F.PipeStations(m)+" 座设施  /  "+F.PipeCount(m)+" 段管道    ·    六面连接，无需物品传送带";
            Text(new Rect(436,y,870,36),banner,16,Ink,Left,true);
            int i=0;
            foreach(var id in Factory.FluidIds){
                float x=434+i*176;
                Skin(new Rect(x,y+49,167,89),"slot");
                LayoutName(x+12,y+59,145,id,"",15);
                Text(new Rect(x+12,y+96,144,30),(isolated?F.FluidStock(m,id):F.FluidAmount(m,id)).ToString("N0")+" mB",16,Blue,Mid,true);
                if(Hover(new Rect(x,y+49,167,89)))Tip("本机缓存 "+u.tanks[i]+" / "+Factory.TankSize+" mB  ·  "+Catalog.Item(id).desc+
                    (isolated?"\n输入仓已插卡，外部管网的 "+F.FluidAmount(m,id)+" mB 不参与供给。":""));
                i++;
            }
            if(m.id=="fluid_port"){
                Text(new Rect(435,421,236,35),"接口    "+Catalog.Name(Factory.FluidIds[u.port]),16,Ink,Left,true);
                if(Btn(new Rect(665,421,141,35),"切换流体",false,true,15))
                    F.ConfigurePort(m,Factory.FluidIds[(u.port+1)%5],u.exporting,u.flowRate);
                if(Btn(new Rect(815,421,250,35),u.exporting?"管网 → 存储":"存储 → 管网",true))
                    F.ConfigurePort(m,Factory.FluidIds[u.port],!u.exporting,u.flowRate);
                if(Btn(new Rect(1074,421,226,35),u.flowRate+" mB / 秒  ›"))
                    F.ConfigurePort(m,Factory.FluidIds[u.port],u.exporting,u.flowRate==20?100:u.flowRate==100?500:20);
                Text(new Rect(437,484,660,30),"默认使用主仓。插卡后仅向指定的网络调拨流体。",15,Muted);
                Pager(1135,483,F.subnets.Count,4,ref shellNetPage);
                PortSet(m,545,!u.exporting);
            }else if(m.id=="turbine"){
                Text(new Rect(435,426,867,33),"保留工艺蒸汽 "+F.TurbineReserve(m)+" mB     ·     当前输出 "+u.powerOut+" kW",17,Ink,Left,true);
                for(int j=0;j<turbineLevels.Length;j++){
                    int reserve=turbineLevels[j];
                    if(Btn(new Rect(435+j*165,470,155,39),reserve==0?"自动":reserve+" mB",m.target==reserve))m.target=reserve;
                }
                if(Btn(new Rect(1096,470,200,39),"铺设管道",false,F.Unlocked("pipe")))Select("pipe");
                Text(new Rect(435,526,850,94),"自动模式为管网上每台有蚀刻配方或样板的反应器保留一批蒸汽，最多留 256 mB。只发电的管网默认不保留。余汽驱动涡轮，乏汽送入冷凝器回收。",16,Muted,Left,false,true);
            }else if(m.id=="steam_boiler"){
                Text(new Rect(435,470,867,33),"保留煤炭    ·    "+F.NetName(F.InputNetwork(m))+" 现有 "+F.StockIn(F.InputNetwork(m),"coal")+" 份    ·    炉内燃料 "+(u.feed/10f).ToString("0.#")+" 秒",17,Ink,Left,true);
                for(int j=0;j<boilerReserve.Length;j++){
                    int reserve=boilerReserve[j];
                    if(Btn(new Rect(435+j*165,516,155,39),reserve==0?"不保留":"留 "+reserve+" 份",m.target==reserve))m.target=reserve;
                }
                if(Btn(new Rect(1096,516,200,39),"铺设管道",false,F.Unlocked("pipe")))Select("pipe");
                Text(new Rect(435,568,851,77),"每份煤满载供热 20 秒。烧完后，只有输入仓的煤炭多于保留量才添煤。把泵站接到锅炉，再连接汽轮机和冷凝器。",15,Muted,Left,false,true);
            }else if(m.id=="reactor"||m.id=="fusion_plant"){
                Text(new Rect(435,472,867,31),$"堆温 {u.temperature} K     输出 {u.powerOut:N0} kW     负载设定 {u.control}%     "+(m.id=="reactor"?"燃料余量 "+Mathf.CeilToInt(u.feed/1800f)+"%":"氢气供应 "+F.FluidStock(m,"hydrogen")+" mB"),17,Gold,Left,true);
                Bar(new Rect(436,512,858,7),m.progress,m.progress>.9f?Red:Gold);
                for(int j=0;j<5;j++)if(Btn(new Rect(434+j*175,533,167,38),j==0?"停堆":j*25+"%",u.control==j*25))F.ReactorSetting(m,j*25);
                Text(new Rect(436,582,867,65),m.id=="reactor"?"向输入仓供应燃料棒并接入冷却水。接近高温阈值自动降载，缺水后将安全停机。":"接入氢气与冷却水。点火需 2,520 kW，可由外部电网或充足的蓄电容量提供。",16,Muted,Left,false,true);
            }else{
                Text(new Rect(435,y+164,858,56),Catalog.Item(m.id)?.desc,17,Ink,Left,false,true);
                Text(new Rect(435,y+224,854,72),"将泵站接入锅炉，再连接汽轮机和冷凝器。管道彼此共用多条流体通道。多方块控制器及其物品仓口均可接管。",15,Muted,Left,false,true);
                if(Btn(new Rect(437,y+303,181,36),"铺设管道",true,F.Unlocked("pipe")))Select("pipe");
                if(Btn(new Rect(629,y+303,168,36),"制作管道"))panels.OrderItem("pipe");
                if(Btn(new Rect(807,y+303,187,36),"建造流体接口"))panels.BrowseBuild("fluid_port");
            }
        }
        void TradePanel(){
            var t=F.trade;
            Text(new Rect(435,198,570,35),F.TradeActive?"工业基地交易站":"请建造贸易信标并接通电源",20,F.TradeActive?Ink:Gold,Left,true);
            Text(new Rect(941,198,363,35),$"工业券 {t.credits:N0}    ·    已交付 {t.shipments} 批",17,Gold,Right,true);
            Text(new Rect(435,239,873,37),(F.ModernGeology?"本批补给 "+t.stock+" 份   ·   ":"")+Catalog.Name(Factory.Imports[t.offer])+" 折扣余 "+t.remaining+" 份    ·    研究、供货、工单与远征推动新报价",15,Muted);
            for(int i=0;i<Factory.Exports.Length;i++){
                string id=Factory.Exports[i];int n=F.Count(id);float y=286+50*i;
                Skin(new Rect(433,y,335,46),"slot");
                LayoutName(440,y+8,172,id," ×"+Brief(n),14);
                if(Btn(new Rect(612,y+5,150,36),"交付 4 件  ＋"+(Factory.Prices[i]*4),false,F.TradeActive&&n>=4,14))
                    Report(F.SellProduct(i),"供货结算完成");
            }
            for(int i=0;i<Factory.Imports.Length;i++){
                string id=Factory.Imports[i];float y=286+44*(i%8),x=i<8?781:1049;
                bool unlocked=F.HasTech(F.ImportTech(i));
                Skin(new Rect(x,y,257,40),i==t.offer&&t.remaining>0?"active":"slot");
                LayoutName(x+8,y+5,140,id,"",14);
                int price=F.ImportPrice(i);
                if(Btn(new Rect(x+141,y+4,110,32),unlocked?"买入  −"+price:"待勘探",false,F.TradeActive&&unlocked&&t.credits>=price&&(!F.ModernGeology||t.stock>0),14,unlocked?"买入一件，库存 "+F.Count(id):"先研究"+Catalog.Name(F.ImportTech(i))))
                    Report(F.BuySupply(i),Catalog.Name(id)+" 已入库");
            }
            if(Btn(new Rect(432,666,181,44),"贸易信标配方"))panels.BrowseRecipe("exchange");
            if(Btn(new Rect(623,666,180,44),"工业通信研究"))panels.ResearchItem("trade");
            if(station!=null&&Btn(new Rect(814,666,125,44),station.enabled?"关闭信标":"开启信标"))F.Toggle(station);
            if(station!=null&&Btn(new Rect(949,666,123,44),"定位"))Focus(station);
        }
        void MatterPanel(Machine m){
            var u=m.unit;
            Text(new Rect(437,275,866,33),"储备 "+F.Count("uu")+" UU     /     图样库 "+F.sampleBook.Count+" 种     /     已完成 "+m.made,17,Accent,Left,true);
            Bar(new Rect(438,321,855,8),m.progress);
            if(m.id=="uu_maker"){
                SubTitle(439,360,854,"物质制造机","额定功率 1 MW，满载 30 秒产生一单位 UU。默认用低优先级供电，普通生产线和保底设备会先获得电力。");
                Text(new Rect(437,462,222,37),"储备上限    /    0 不限",16,Muted);
                processLimit=UI.Number(new Rect(658,461,145,39),processLimit,"64",6);
                if(Btn(new Rect(820,461,181,39),"应用",true)){m.target=IntBox(processLimit,0,999999,64);Toast("新目标 "+m.target);}
                return;
            }
            bool scanUnit=m.id=="scanner";
            var q=UI.Input(new Rect(436,352,309,38),sampleQuery,"搜索物质图样",20);
            if(sampleQuery!=q){sampleQuery=q;samplePage=0;}
            sampleOptions.Clear();
            foreach(var def in Catalog.Items)if(Factory.UUCost(def.id)>0&&(scanUnit||F.sampleBook.Contains(def.id))&&
                (q==""||def.name.Contains(q)||def.id.Contains(q)))sampleOptions.Add(def.id);
            Pager(748,354,sampleOptions.Count,24,ref samplePage);
            for(int i=0;i<24&&i+samplePage*24<sampleOptions.Count;i++){
                string id=sampleOptions[i+samplePage*24];float x=436+i%8*60,y=410+i/8*67;var r=new Rect(x,y,56,62);
                Skin(r,samplePick==id?"active":"slot");
                Icon(new Rect(x+11,y+4,34,34),id);
                Text(new Rect(x,y+39,56,20),scanUnit&&F.sampleBook.Contains(id)?"已存":Brief(F.Count(id)),14,F.sampleBook.Contains(id)?Accent:Muted,Mid);
                if(Hover(r))Tip(Catalog.Name(id)+"    每件 "+Factory.UUCost(id)+" UU");
                if(Hit(r))samplePick=id;
            }
            bool busy=u.sample!="";
            string pick=busy?u.sample:samplePick;
            if(pick==""){SubTitle(956,362,338,"选择样品",scanUnit?"放入实物，扫描完成归还原物。":"先由扫描仪记录样品，之后即可临时补件。");return;}
            LayoutName(955,359,349,pick);
            Text(new Rect(955,408,348,34),"库存 "+F.Count(pick)+"    ·    每件 "+Factory.UUCost(pick)+" UU",16,Muted);
            if(busy){
                Text(new Rect(955,451,348,44),scanUnit?"正在扫描实物":"剩余 "+u.copies+" 件    已预留 "+u.feed+" UU",16,Ink);
                if(Btn(new Rect(954,514,336,44),"停止并退还未使用材料"))Report(F.StopCopies(m),"已停止");
            }else if(scanUnit){
                if(Btn(new Rect(955,479,336,44),"记录实物样品",true))Report(F.BeginScan(m,pick),"正在扫描样品");
            }else{
                copyNumber=UI.Number(new Rect(955,457,121,38),copyNumber,"1 至 16",2);
                int n=IntBox(copyNumber,1,16);
                Text(new Rect(1088,457,205,38),"合计 "+n*Factory.UUCost(pick)+" UU",16,Gold);
                if(Btn(new Rect(955,511,336,43),"批准本批复制",true,n>0))Report(F.BeginCopies(m,pick,n),"已提交临时补件");
            }
        }
        public void PreviewCopies(Machine m,string id,int count){
            Open("machine",m);
            sampleQuery=Catalog.Name(id);samplePage=0;samplePick=id;
            copyNumber=Mathf.Clamp(count,1,16).ToString();
        }
        void FlightPanel(Machine m){
            var s=F.space;var u=m.unit;
            bool star=m.id=="dyson";
            int type=star?4:u.mission>0?u.missionType:Mathf.Clamp(cargoTab,0,3);
            Text(new Rect(433,317,870,32),$"在轨卫星 {s.satellites}     采矿返航 {s.returnTrips}     恒星环 {s.segments} / {Factory.StarGoal}     发电 {F.OrbitPower:N0} kW",17,Accent,Left,true);
            if(!star){
                for(int i=0;i<4;i++)if(Btn(new Rect(434+219*i,358,210,36),Factory.Voyages[i],type==i,u.mission==0,15))cargoTab=i;
            }else{
                Text(new Rect(434,355,862,38),s.complete?"恒星环已闭合，轨道供电已接入。":$"已部署 {s.sails} 面太阳帆、{s.frames} 段框架。每次发射闭合一个扇区。",16,Muted);
            }
            if(star&&s.segments>0&&s.starUid!=m.uid){
                SubTitle(436,412,862,"本机尚未接管轨道电能","恒星环的发电只能接到一个中枢。切换后，旧中枢的接入会立即断开。");
                if(Btn(new Rect(434,565,327,44),"将轨道能源接入本机",true))
                    Ask("迁移供电端","旧中枢所在的电网可能停电。",()=>Report(F.ClaimStarPower(m),"轨道能源已转接"));
                return;
            }
            if(star&&s.complete){
                SubTitle(436,406,862,"恒星能源工程完工",$"轨道中枢 #{m.uid} 正在向所处电网输送电力。可通过通量发送器供应同一世界的远方工厂。");
                if(Btn(new Rect(434,563,281,44),"查看工程纪念页",true))Open("victory");
                if(Btn(new Rect(729,563,281,44),"通量发送器配方"))panels.BrowseRecipe("flux_sender");
                return;
            }
            var payload=Factory.Payload(type,s.segments);int src=F.InputNetwork(m);
            for(int i=0;i<payload.Length;i++){
                var c=payload[i];float x=434+219*i;int n=F.StockIn(src,c.id);
                var rect=new Rect(x,407,210,72);Skin(rect,"slot");LayoutName(x+11,414,187,c.id,"",14);
                Text(new Rect(x+48,447,152,27),n+" / "+c.count,15,n<c.count?Gold:Accent);
                if(Hover(rect))Tip("来源 "+F.NetName(src)+"   点击查看工艺");
                if(Hit(rect))panels.BrowseRecipe(c.id);
            }
            string cargo=type==0?"部署后可开展轨道采矿":star?"接收端供电随工程扩建自动上升":"预计运回";
            foreach(var c in Factory.Cargo(type))cargo+="    "+Catalog.Name(c.id)+" ×"+c.count;
            Text(new Rect(434,489,870,36),cargo,15,Ink);
            Bar(new Rect(434,533,867,7),u.mission>0?m.progress:star?s.segments/(float)Factory.StarGoal:0,Gold);
            Text(new Rect(434,546,870,34),u.mission>0?"任务剩余 "+Mathf.CeilToInt(u.mission/10f)+" 游戏秒    "+m.status:s.report!=""?s.report:"准备好载荷后即可发射。",15,Muted);
            if(!star&&type>0&&u.mission==1&&F.OutputNetwork(m)!=0){
                if(Btn(new Rect(434,591,325,43),"改送主仓并退回身份卡",true))
                    Ask("改送主仓","本批货物和今后的返航物资均会进入主仓。",()=>Report(F.ChangeLanding(m,0),"返航目标已切换"));
            }else if(Btn(new Rect(434,591,325,43),Factory.Voyages[type]+" · "+Factory.TravelSeconds(type)+" 秒",true,u.mission==0&&! (star&&s.complete)))
                Report(F.Launch(m,type),"载荷已送入轨道任务");
            if(!star&&type>0&&Btn(new Rect(773,591,220,43),u.repeat?"自动复飞 · 开":"自动复飞 · 关",u.repeat)){
                if(!u.repeat&&u.mission==0)u.missionType=type;
                u.repeat=!u.repeat;
            }
            if(Btn(new Rect(1010,591,293,43),star?"查看发射场":"查看恒星工程"))panels.BrowseBuild(star?"launchpad":"dyson");
        }
    }
}
