using System;
using System.Collections.Generic;

namespace FullPower
{
    [Serializable]
    public sealed class ExchangeState
    {
        public int credits, shipments, lastMilestone, offer, remaining=3;
        public int stock=12, imported;
        public bool balanced=true;
    }
    public sealed partial class Factory
    {
        public ExchangeState trade = new ExchangeState();
        public static readonly string[] Exports={"motor","circuit","processor","alloy","advanced_circuit","steel_ingot","emerald"};
        public static readonly int[] Prices={5,4,18,7,30,5,6};
        public static readonly string[] Imports={"tin_ingot","nickel_ingot","silver_ingot","redstone","quartz","lead_ingot","gold_ingot","diamond","aluminum_ingot","lapis","emerald","platinum_ingot","osmium_ingot","tungsten_ingot","uranium_ingot","iridium_ingot"};
        static readonly int[] Tariff={4,6,8,3,3,5,9,25,5,6,18,18,18,14,35,55};
        public static readonly string[] Voyages={"部署遥测卫星","近地金属矿带","深空冰岩带","铱质小行星","组装恒星环"};
        public const int StarGoal=8;
        public int OrbitPower => space.complete?100000:space.segments*2400;
        public bool TradeActive=>facilities.Exists(m=>m.id=="exchange"&&m.enabled&&m.online&&m.rate>=.999f);
        public int ImportPrice(int index)=>trade.remaining>0&&trade.offer==index?Math.Max(1,Tariff[index]/2):Tariff[index];
        public string ImportTech(int index)=>!ModernGeology?"trade":index<5?"trade":index<8?"prospecting":index<12?"deep_survey":"precision_survey";
        void RestoreMissions(){
            trade??=new ExchangeState();trade.offer=Math.Max(0,Math.Min(Imports.Length-1,trade.offer));
            if(!trade.balanced){trade.balanced=true;trade.stock=12;}
            space.report??="";
        }
        void AdvanceTrade(){
            if(ticks%10!=0||!TradeActive)return;
            int score=completed/8+learned.Count/3+space.returnTrips+trade.shipments/8;
            if(score<=trade.lastMilestone)return;
            trade.stock=Math.Min(36,trade.stock+Math.Min(4,score-trade.lastMilestone)*8);
            trade.lastMilestone=score;
            trade.offer=(int)((uint)(score*15485863+space.launches*17+trade.shipments*11)%Imports.Length);
            trade.remaining=3;
            if(!HasTech(ImportTech(trade.offer)))trade.offer%=5;
            industryNotice="矿业来函 · "+Catalog.Name(Imports[trade.offer])+" 限量折扣";
        }
        public string SellProduct(int index){
            if(!TradeActive)return "需要通电的贸易信标";
            if(index<0||index>=Exports.Length)return "未找到供货单";
            if(trade.credits>int.MaxValue-Prices[index]*4)return "工业券余额已满";
            string id=Exports[index];if(Count(id)<4)return "每批需要 4 份 "+Catalog.Name(id);
            Add(id,-4);Record(id,4,true);trade.credits=Clamp((long)trade.credits+Prices[index]*4);
            trade.shipments++;return null;
        }
        public string BuySupply(int index){
            if(!TradeActive)return "需要通电的贸易信标";
            if(index<0||index>=Imports.Length)return "未找到货物";
            if(!HasTech(ImportTech(index)))return "先完成 "+Catalog.Name(ImportTech(index));
            int price=ImportPrice(index);
            if(trade.credits<price)return "工业券不足，请先供货";
            if(trade.stock<=0&&ModernGeology)return "本批补给已售罄，完成工单、研究或供货以接收新一批";
            if(Count(Imports[index])==int.MaxValue)return "库存已满";
            trade.credits-=price;trade.imported++;
            if(ModernGeology)trade.stock--;
            if(trade.offer==index&&trade.remaining>0)trade.remaining--;
            Add(Imports[index],1);return null;
        }

        // One-off copies only. A scanned pattern is deliberately not a crafting recipe.
        public static int UUCost(string item)=>item switch {
            "plate" or "wire" or "cable" or "stone" or "glass" or "stick"=>1,
            "iron_ingot" or "copper_ingot" or "quartz" or "coal" or "redstone"=>2,
            "tin_ingot" or "silver_ingot" or "nickel_ingot" or "circuit" or "motor" or "lead_ingot" or "foil"=>5,
            "tungsten_ingot" or "osmium_ingot" or "aluminum_ingot" or "gold_ingot" or "lapis"=>10,
            "diamond" or "emerald" or "platinum_ingot" or "processor"=>20,
            "iridium_ingot" or "uranium_ingot"=>40,
            "advanced_circuit" or "wafer"=>80,
            _=>0
        };
        public string BeginScan(Machine m,string item){
            if(!Valid(m)||m.id!="scanner"||!m.online)return "需要通电的物质扫描仪";
            if(UUCost(item)==0)return "该物品无法重构";
            if(m.unit.sample!="")return "扫描仪忙碌中";
            if(sampleBook.Contains(item))return "已有该物品图样";
            if(Count(item)<1)return "请先取得实物样品";
            Add(item,-1);m.unit.sample=item;m.progress=0;return null;
        }
        public string BeginCopies(Machine m,string item,int count){
            if(!Valid(m)||m.id!="replicator"||!m.online)return "需要通电的复制机";
            if(m.unit.copies>0)return "复制机正在补件";
            if(!sampleBook.Contains(item)||UUCost(item)==0)return "请先扫描实物";
            if(count<=0||count>16)return "一次可批准 1 到 16 件";
            int cost=UUCost(item)*count;
            if(Count("uu")<cost)return "还需 "+(cost-Count("uu"))+" 单位 UU";
            Add("uu",-cost);m.unit.feed=cost;m.unit.copies=count;m.unit.sample=item;m.progress=0;return null;
        }
        public string StopCopies(Machine m){
            if(!Valid(m)||(m.id!="replicator"&&m.id!="scanner"))return "设备无效";
            var u=m.unit;
            if(m.id=="scanner"&&u.sample!=""&&Count(u.sample)==int.MaxValue)return "请为样品腾出空间";
            if(m.id=="replicator"&&u.feed>0&&Count("uu")>int.MaxValue-u.feed)return "请为 UU 腾出空间";
            if(m.id=="scanner"&&u.sample!="")Add(u.sample,1);
            if(m.id=="replicator"&&u.feed>0)Add("uu",u.feed);
            m.progress=0;u.feed=u.copies=0;u.sample="";return null;
        }
        public static int TravelSeconds(int type)=>type switch{0=>30,1=>50,2=>90,3=>150,4=>75,_=>0};
        public static Stack[] Payload(int type,int segments){
            Stack P(string id,int n=1)=>new Stack(id,n);
            if(type==0)return new[]{P("satellite"),P("rocket"),P("propellant",2)};
            if(type==4)return new[]{P("solar_sail",8*(1+segments)),P("star_frame",2*(1+segments/2)),P("core",1+segments/3),P("rocket"),P("propellant",4)};
            return new[]{P("rocket"),P("drill",type),P("propellant",type*4)};
        }
        public static Stack[] Cargo(int type)=>type switch {
            1=>new[]{new Stack("iron_ore",256),new Stack("copper_ore",192),new Stack("tin_ore",96),new Stack("aluminum_ore",80)},
            2=>new[]{new Stack("quartz_ore",112),new Stack("diamond_ore",16),new Stack("tungsten_ore",32),new Stack("osmium_ore",24)},
            3=>new[]{new Stack("iridium_ore",12),new Stack("platinum_ore",36),new Stack("uranium_ore",8)},
            _=>Array.Empty<Stack>()
        };
        // Cancelling after liftoff must not create duplicate rockets. A full return
        // bay can instead be redirected explicitly, retaining the completed cargo.
        public string ChangeLanding(Machine m,int to){
            if(!Valid(m)||m.id!="launchpad"||m.unit.mission!=1||m.unit.missionType<1||m.unit.missionType>3)
                return "只能更改正在等待卸货的返航任务";
            return BindCard(m.unit.output,to,true);
        }
        public string ClaimStarPower(Machine m){
            if(!Valid(m)||m.id!="dyson"||!ReadyStructure(m)||space.segments==0)return "需要已完成的恒星环扇区";
            var prior=IndustrialById(space.starUid);
            if(prior!=null&&prior!=m&&prior.unit.mission!=0)return "请等待原中枢完成当前任务";
            if(prior!=null)prior.unit.powerOut=0;
            space.starUid=m.uid;m.unit.powerOut=OrbitPower;Rewire();
            return null;
        }
        public string Launch(Machine m,int type){
            if(!Valid(m)||type<0||type>=Voyages.Length||m.id!=(type==4?"dyson":"launchpad"))return "请选择正确的发射设施";
            if(!ReadyStructure(m)||!m.online)return "发射设施未成型或未通电";
            var u=m.unit;
            if(u.mission>0)return "已有任务执行中";
            if(type>0&&space.satellites==0)return "请先发射一颗遥测卫星";
            if(type==4){
                if(space.complete)return "恒星环已完工";
                if(space.starUid!=0&&space.starUid!=m.uid)return "当前世界已有恒星能源中枢";
                if(!facilities.Exists(a=>a.id=="launchpad"&&ReadyStructure(a)&&a.online))return "需要已通电的轨道发射场";
            }
            var needs=Payload(type,space.segments);
            int src=InputNetwork(m);
            if(!CanReach(src)||!CanReach(OutputNetwork(m)))return "子网离线";
            if(!creative){
                foreach(var it in needs)if(StockIn(src,it.id)<it.count)return "还需 "+(it.count-StockIn(src,it.id))+" × "+Catalog.Name(it.id);
                foreach(var it in needs){StockChange(src,it.id,-it.count);Record(it.id,it.count,true);}
            }
            if(type==4)space.starUid=m.uid;
            u.work=0;u.mission=TravelSeconds(type)*10;u.missionType=type;m.progress=0;
            space.launches++;return null;
        }
        bool Flight(Machine m){
            var u=m.unit;
            if(u.mission==0){
                if(u.repeat&&u.missionType>0&&u.missionType<4&&ticks%20==0){
                    var error=Launch(m,u.missionType);
                    if(error!=null){m.status=error;return false;}
                }else{m.status=m.id=="dyson"?"轨道供电 "+u.powerOut+" kW":"等待发射";return false;}
            }
            int type=u.missionType;
            u.work=Math.Min(2,u.work+m.rate);
            if(u.work>=.99999f&&u.mission>1){u.mission--;u.work=Math.Max(0,u.work-1);}
            m.progress=1-u.mission/(float)(TravelSeconds(type)*10);m.status=Voyages[type];
            if(u.mission>1||u.work<.99999f)return true;
            if(type==0){space.satellites++;space.report="遥测卫星入轨 · 深空目标已开放";}
            else if(type==4){
                space.sails+=8*(1+space.segments);space.frames+=2*(1+space.segments/2);
                space.segments++;space.complete=space.segments>=StarGoal;
                space.report=space.complete?"恒星环闭合 · 能量全满！":"恒星环完成 "+space.segments+" / "+StarGoal;
            }else{
                int dst=OutputNetwork(m);var cargo=Cargo(type);int sum=0;
                foreach(var it in cargo)sum+=it.count;
                bool room=CanReach(dst)&&(dst==0||Subnet(dst).Free>=sum);
                if(dst==0)foreach(var c in cargo)if(FreeIn(dst,c.id)<c.count)room=false;
                if(!room){
                    m.status="返航 · 等待卸货空间";u.work=1;return false;
                }
                foreach(var c in cargo){StockChange(dst,c.id,c.count);Record(c.id,c.count);}
                space.returnTrips++;space.report=Voyages[type]+" · 返航带回 "+sum+" 份资源";
            }
            u.work=0;u.mission=0;m.made++;m.progress=0;industryNotice=space.report;return false;
        }
        bool StepSpecial(Machine m){
            var u=m.unit;
            switch(m.id){
                case "me_drive":m.status=Subnet(m.uid)?.Online==true?"子网在线":"等待稳定供电";return true;
                case "engineering":m.status=u.work>0?"施工中":"等待施工";return u.work>0;
                case "exchange":m.status="信标在线";return true;
                case "scanner":
                    if(u.sample==""){m.status="等待样品";return false;}
                    if(Count(u.sample)==int.MaxValue){m.status="等待样品归还空间";return false;}
                    m.status="扫描 "+Catalog.Name(u.sample);
                    if((m.progress+=m.rate/30f)>=.99999f){
                        if(!sampleBook.Contains(u.sample))sampleBook.Add(u.sample);
                        Add(u.sample,1);u.sample="";m.progress=0;m.made++;industryNotice="扫描完成 · 已归还样品";
                    }
                    return true;
                case "uu_maker":
                    if(Count("uu")==int.MaxValue||m.target>0&&Count("uu")>=m.target){m.status="UU 储备已满足";return false;}
                    m.status="合成 UU 物质";
                    if((m.progress+=m.rate/300f)>=.99999f){m.progress=0;Add("uu",1);Record("uu",1);m.made++;}
                    return true;
                case "replicator":
                    if(u.copies==0){m.status="等待补件许可";return false;}
                    if(Count(u.sample)==int.MaxValue){m.status="等待入库空间";return false;}
                    m.status="复制 "+Catalog.Name(u.sample);
                    if((m.progress+=m.rate/(20+UUCost(u.sample)*2))>=.99999f){
                        int cost=UUCost(u.sample);Record("uu",cost,true);u.feed-=cost;m.progress=0;
                        Add(u.sample,1);Record(u.sample,1);m.made++;
                        if(--u.copies==0){u.sample="";industryNotice="临时补件已入库";}
                    }
                    return true;
                case "launchpad":case "dyson":return Flight(m);
                default:return false;
            }
        }
    }
}
