using System;
using System.Collections.Generic;

namespace FullPower
{
    public static partial class Catalog
    {
        public static readonly string[] OreKinds = {
            "iron_ore","copper_ore","coal_ore","tin_ore","quartz_ore","redstone_ore",
            "nickel_ore","gold_ore","silver_ore","lead_ore","aluminum_ore","lapis_ore",
            "emerald_ore","diamond_ore","platinum_ore","osmium_ore","uranium_ore","tungsten_ore","iridium_ore"
        };

        static void RegisterMining()
        {
            string[] ores = { "diamond", "lapis", "emerald", "lead", "aluminum", "osmium", "uranium", "tungsten", "iridium" };
            string[] names = { "钻石", "青金石", "绿宝石", "铅", "铝", "锇", "铀", "钨", "铱" };
            string[] use = { "精密工具", "光学与电路", "贸易", "屏蔽与储能", "轻型结构", "强化机架", "裂变燃料", "高温部件", "航天工业" };
            for (int i=0; i<ores.Length; i++)
            {
                string ore=ores[i]+"_ore", id=i<3?ores[i]:ores[i]+"_ingot";
                string name=i==4?"铝土矿":names[i]+"矿石";
                I(ore,name,"矿物","在地质剖面查找矿脉，开采后送入电炉。可用于"+use[i]+"。");
                I(id,names[i]+(i<3?"":"锭"),"材料","由"+name+"提炼，可用于"+use[i]+"。");
                R(id,i==1?3:1,i>=5?3.6f:2.4f,false,S(ore));
            }
            items["miner"].desc="在已探明的原生矿附近起钻。多台矿机共享储量，M 查看矿区卡并安排备用站。";
            foreach(var id in OreKinds)
                if(items[id].desc.StartsWith("采矿机",StringComparison.Ordinal))
                    items[id].desc="可在已探明的矿体上设置采矿机。手挖和机器开采共用储量，重新铺设不会恢复。";
            T("prospecting","短程探矿","quartz_ore","半径 24 格，探深 32 格。M 打开矿图，定位石英、红石、锡和镍。",9,"",S("iron_ingot",2),S("wire",2));
            T("deep_survey","深井测绘","diamond_ore","半径 40 格，探深 58 格。记录深层富矿，支持储量预警和自动接管备用站。",20,"prospecting automation",S("circuit",2),S("tin_ingot",2));
            T("precision_survey","精密探地","lapis","半径 64 格，测至基岩。发现铱矿，精确测量余量，允许用预存套件自动建站。",32,"deep_survey parallel metallurgy",S("processor",2),S("alloy",4),S("diamond"));
            T("satellite_survey","卫星勘探","iridium_ingot","部署测绘卫星后生效。半径 128 格，移动时持续刷新全深地质图，建立远程矿区卡。",55,"precision_survey orbit",S("controller"),S("aluminum_ingot",12),S("iridium_ingot",2));
        }
    }

    // Scene-independent bridge. The same natural ledger backs dig, build, drill and scan.
    internal interface IMineGround
    {
        int Land(int x,int z);
        string Get(int x,int y,int z);
        bool Untouched(int x,int y,int z);
    }

    [Serializable] public sealed class OreBody
    {
        public int x,y,z,rx,rz,depth,capacity,left,slots,shape;
        public string ore;
        public bool starter,standby;
        [NonSerialized] internal List<Machine> rigs;
        public int drills=>rigs?.Count??0;
        public bool Rich => y<=32;

        // The centre at (x,y,z) is the top of the deposit. The ellipsoidal
        // shoulders are chipped differently on each stratum, but never the core.
        public bool Contains(int px,int py,int pz)
        {
            int dy=y-py;
            if (dy<0||dy>=depth) return false;
            int dx=px-x,dz=pz-z;
            if (dx < -rx || dx>rx || dz < -rz || dz>rz) return false;
            int a=dx*dx*rz*rz + dz*dz*rx*rx, b=rx*rx*rz*rz;
            if (starter && dy<2)
            {
                // Leave both east-west drill pads intact. Break the silhouette
                // on the other shoulders, keeping at least twelve exposed cells.
                if(dy==0)
                {
                    int side=(shape&1)==0?-1:1, tilt=(shape&2)==0?-1:1;
                    if(dz==side*rz&&dx==0)return false;
                    if(dx==tilt*rx&&dz==side)return true;
                    if((shape&4)!=0&&dz==-side*rz&&dx==-tilt)return true;
                }
                return a<=b;
            }
            if (a==0) return true;
            int chip=unchecked((px*66191 ^ pz*7867 ^ py*39373 ^ shape)*89713 >> 12)&31;
            return a*100<=b*(107-chip-27*dy*dy/(depth*depth));
        }
    }

    [Serializable] public sealed class MineDispatch
    {
        public string ore;
        public int low,high,preferredX,preferredY,preferredZ,kits,secondsOffline;
        public bool demand,paused,autoSwitch,autoBuild,preferred,includeRefined;
        [NonSerialized] internal int incoming;
        [NonSerialized] public string message;
        [NonSerialized] internal int alert;
    }

    [Serializable] public sealed class SurveyArea
    {
        public int x,z,radius,depth;
    }

    [Serializable] public sealed class MiningLedger
    {
        public int version,seed;
        public List<OreBody> cards=new List<OreBody>();
        public List<MineDispatch> rules=new List<MineDispatch>();
        public List<SurveyArea> mapped=new List<SurveyArea>();
    }

    internal enum DrillAccess { Ready, Clear, Refill, Full, Exhausted, Blocked }

    public sealed partial class Machine
    {
        public int seamX,seamY,seamZ;
        [NonSerialized] public OreBody seam;
        [NonSerialized] internal MineDispatch dispatch;
        [NonSerialized] internal bool mineIdle;
    }

    public sealed partial class Factory
    {
        public MiningLedger mining;
        [NonSerialized] internal IMineGround ground;
        [NonSerialized] public int RevisionMining;
        [field:NonSerialized] internal event Action<OreBody> OreChanged;
        [NonSerialized] public string MineNotice;
        [NonSerialized] private Dictionary<(int,int),List<OreBody>> oreIndex;
        [NonSerialized] private Dictionary<(int,int,int),OreBody> cardIndex;
        [NonSerialized] private Dictionary<string,List<OreBody>> oreByKind;
        [NonSerialized] private Dictionary<(int,int),List<SurveyArea>> surveyIndex;
        [NonSerialized] private List<OreBody> activeDeposits;
        [NonSerialized] private Dictionary<string,MineDispatch> dispatches;
        [NonSerialized] private List<Machine> drillList;
        public bool ModernGeology => mining!=null && mining.version>=2;
        public int ScanLevel => !ModernGeology?3:creative||HasTech("satellite_survey")&&space!=null&&space.satellites>0?4:HasTech("precision_survey")?3:
            HasTech("deep_survey")?2:HasTech("prospecting")?1:0;
        public int ScanDepth => ScanLevel>=3?255:ScanLevel==2?58:ScanLevel==1?32:8;
        public int ScanRadius => ScanLevel==4?128:ScanLevel==3?64:ScanLevel==2?40:ScanLevel==1?24:16;

        public void InitMining(int seed)
        {
            ground=null;
            mining=new MiningLedger{version=2,seed=seed};
            MiningAfterLoad();
            Discover(StarterSeams[0]); Discover(StarterSeams[1]); Discover(StarterSeams[2]);
        }
        internal void BindMining(IMineGround value)
        {
            ground=value;
            if (!ModernGeology || ground==null) return;
            if (cardIndex==null) MiningAfterLoad();
            if (mining.mapped.Count==0) ScanArea(0,0);
        }
        partial void MiningAfterLoad()
        {
            MineNotice=null;
            ChangeOre(null);
            if (!ModernGeology)
            {
                oreIndex=null;cardIndex=null;surveyIndex=null;oreByKind=null;
                activeDeposits=null;dispatches=null;drillList=null;
                return;
            }
            oreIndex=new Dictionary<(int,int),List<OreBody>>();
            cardIndex=new Dictionary<(int,int,int),OreBody>();
            surveyIndex=new Dictionary<(int,int),List<SurveyArea>>();
            oreByKind=new Dictionary<string,List<OreBody>>();
            activeDeposits=new List<OreBody>();
            dispatches=new Dictionary<string,MineDispatch>();
            drillList=new List<Machine>();
            mining.cards??=new List<OreBody>();
            mining.rules??=new List<MineDispatch>();
            mining.mapped??=new List<SurveyArea>();
            foreach(var area in mining.mapped)IndexArea(area,true);
            foreach(var rule in mining.rules)
            {
                rule.incoming=rule.alert=0;
                dispatches[rule.ore]=rule;
            }
            foreach(var card in mining.cards)
            {
                card.left=Math.Min(card.capacity,Math.Max(0,card.left));
                card.rigs=null;
                IndexBody(card);
            }
            foreach(var m in machines)
            {
                if (m.id!="miner") continue;
                drillList.Add(m);
                cardIndex.TryGetValue((m.seamX,m.seamY,m.seamZ),out m.seam);
                if(m.seam!=null && m.seam.ore==m.ore)
                {
                    if(m.seam.drills==0)activeDeposits.Add(m.seam);
                    (m.seam.rigs??=new List<Machine>(m.seam.slots)).Add(m);
                    m.deepSeam=m.seam.Rich;
                    m.dispatch=Dispatch(m.ore);
                }
                else m.seam=null;
            }
        }
        void IndexBody(OreBody card)
        {
            cardIndex[(card.x,card.y,card.z)]=card;
            if(!oreByKind.TryGetValue(card.ore,out var sameOre))
                oreByKind[card.ore]=sameOre=new List<OreBody>();
            sameOre.Add(card);
            for(int i=(card.x-card.rx)>>4;i<=(card.x+card.rx)>>4;i++)
            for(int j=(card.z-card.rz)>>4;j<=(card.z+card.rz)>>4;j++)
            {
                if (!oreIndex.TryGetValue((i,j),out var rows))
                    oreIndex[(i,j)]=rows=new List<OreBody>();
                rows.Add(card);
            }
        }
        internal IReadOnlyList<OreBody> Deposits(string kind)
        {
            if(!ModernGeology)return Array.Empty<OreBody>();
            if(string.IsNullOrEmpty(kind))return mining.cards;
            if(oreByKind.TryGetValue(kind,out var group))return group;
            return Array.Empty<OreBody>();
        }
        // Map markers and scanner tags need one point per lens. The underlying
        // spatial index also includes the shoulders in neighbouring chunks.
        internal void LocalDeposits(int x0,int x1,int z0,int z1,List<OreBody> result)
        {
            result.Clear();
            if(!ModernGeology)return;
            for(int cx=x0>>4;cx<=x1>>4;cx++)for(int cz=z0>>4;cz<=z1>>4;cz++)
            {
                if(!oreIndex.TryGetValue((cx,cz),out var group))continue;
                foreach(var b in group)
                    if((b.x>>4)==cx&&(b.z>>4)==cz&&b.x>=x0&&b.x<=x1&&b.z>=z0&&b.z<=z1)
                        result.Add(b);
            }
        }
        void ChangeOre(OreBody body)
        {
            ++RevisionMining;
            OreChanged?.Invoke(body);
        }
        internal OreBody OreAt(int x,int y,int z)
        {
            if (oreIndex==null||y>96||!oreIndex.TryGetValue((x>>4,z>>4),out var rows)) return null;
            foreach(var body in rows) if (body.Contains(x,y,z)) return body;
            return null;
        }
        internal void SpendBlock(int x,int y,int z)
        {
            var body=OreAt(x,y,z);
            if (body!=null&&body.left>0&&--body.left==0) ChangeOre(body);
        }
        public static string OreProduct(string ore)=>ore switch {
            "iron_ore"=>"iron_ingot","copper_ore"=>"copper_ingot","tin_ore"=>"tin_ingot",
            "gold_ore"=>"gold_ingot","silver_ore"=>"silver_ingot","platinum_ore"=>"platinum_ingot",
            "coal_ore"=>"coal","quartz_ore"=>"quartz","redstone_ore"=>"redstone",
            "diamond_ore"=>"diamond","emerald_ore"=>"emerald","lapis_ore"=>"lapis",
            "aluminum_ore"=>"aluminum_ingot","nickel_ore"=>"nickel_ingot","lead_ore"=>"lead_ingot",
            "osmium_ore"=>"osmium_ingot","iridium_ore"=>"iridium_ingot",
            "tungsten_ore"=>"tungsten_ingot","uranium_ore"=>"uranium_ingot",_=>""
        };
        // A rotating furnace should not drain an entire vein while the player is
        // experimenting with another machine. Only unreserved, accessible stock counts.
        public int MiningLevel(MineDispatch rule){
            int raw=Count(rule.ore);
            if(!rule.includeRefined)return raw;
            string refined=OreProduct(rule.ore);
            return Clamp((long)raw+Count(refined)/Math.Max(1,Catalog.Recipe(refined)?.count??1));
        }
        public MineDispatch Dispatch(string ore)
        {
            if(!ModernGeology||!Catalog.IsOre(ore))return null;
            if(dispatches.TryGetValue(ore,out var rule))return rule;
            int target=ore=="iron_ore"||ore=="copper_ore"?160:
                ore=="diamond_ore"||ore=="iridium_ore"||ore=="uranium_ore"||ore=="lapis_ore"?32:
                ore=="quartz_ore"||ore=="redstone_ore"||ore=="tin_ore"||ore=="coal_ore"||ore=="aluminum_ore"?96:64;
            rule=new MineDispatch{ore=ore,low=target/3,high=target,demand=true,includeRefined=true};
            dispatches.Add(ore,rule);
            mining.rules.Add(rule);
            return rule;
        }
        // A charted collar survives removal of the visible ore cubes. Reopen
        // it only at its original height on a real paid foundation, never on
        // a replaced ore block or an unrelated platform above the deposit.
        static bool InCollar(OreBody body,int x,int y,int z)=>
            body!=null&&body.left>0&&y==body.y&&Math.Abs(body.x-x)<=1&&Math.Abs(body.z-z)<=1&&body.Contains(x,y,z);
        static bool DrillFloor(string id)=>id=="stone"||id=="dirt"||id=="sand"||id=="grass"||
            id=="plank"||id=="concrete"||id=="tiles"||id=="grate"||id=="brick"||id=="glass"||id=="steel_floor";
        OreBody Bore(int x,int y,int z)
        {
            if(ground==null||y<=1)return null;
            var collar=OreAt(x,y-1,z);
            if(InCollar(collar,x,y-1,z)&&!ground.Untouched(x,y-1,z)&&DrillFloor(ground.Get(x,y-1,z)))return collar;
            // A three by three drill shoe seeks the nearest known cap. It may
            // enter up to three layers of loose overburden; deeper seams need a shaft.
            for(int dy=1;dy<=3;dy++)
            for(int r=0;r<=2;r++)
            for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)
            {
                if(i*i+j*j!=r)continue;
                var body=OreAt(x+i,y-dy,z+j);
                if(body!=null&&body.left>0&&ground.Untouched(x+i,y-dy,z+j)&&ground.Get(x+i,y-dy,z+j)==body.ore)return body;
            }
            return null;
        }
        // Coordinates refer to the pad, one below the machine. Use the same
        // seam test as construction, even for the second rig.
        internal DrillAccess InspectPad(OreBody body,int x,int y,int z)
        {
            if(body==null||ground==null)return DrillAccess.Blocked;
            if(body.left<=0)return DrillAccess.Exhausted;
            if(body.drills>=body.slots)return DrillAccess.Full;
            if(!body.Contains(x,y,z)||At(x,y,z)!=null||At(x,y+1,z)!=null||
                ReservedCell(x,y,z)||ReservedCell(x,y+1,z))return DrillAccess.Blocked;
            string cap=ground.Get(x,y,z),above=ground.Get(x,y+1,z);
            if(above!="air"&&(Catalog.IsOre(above)||At(x,y+2,z)!=null))return DrillAccess.Blocked;
            if((cap==body.ore&&ground.Untouched(x,y,z)||DrillFloor(cap))&&Bore(x,y+1,z)==body)
                return above=="air"?DrillAccess.Ready:DrillAccess.Clear;
            return InCollar(body,x,y,z)?DrillAccess.Refill:DrillAccess.Blocked;
        }
        internal DrillAccess LocatePad(OreBody body,out int px,out int py,out int pz)
        {
            px=body.x;py=body.y;pz=body.z;
            if(body.left<=0)return DrillAccess.Exhausted;
            if(body.drills>=body.slots)return DrillAccess.Full;
            if(ground==null)return DrillAccess.Blocked;
            int best=int.MaxValue;
            DrillAccess result=DrillAccess.Blocked;
            for(int dy=0;dy<body.depth;dy++)
            for(int dx=-body.rx;dx<=body.rx;dx++)for(int dz=-body.rz;dz<=body.rz;dz++)
            {
                int x=body.x+dx,y=body.y-dy,z=body.z+dz;
                var state=InspectPad(body,x,y,z);
                if(state==DrillAccess.Blocked)continue;
                int score=(int)state*100+dx*dx+dz*dz+dy*dy;
                if(score>=best)continue;
                best=score;result=state;px=x;py=y;pz=z;
            }
            return result;
        }
        public string CheckMine(int x,int y,int z,out string ore)
        {
            ore="";
            if(ground==null)return "等待地形载入";
            var foot=ground.Get(x,y-1,z);
            if(!ModernGeology)
            {
                ore=foot;
                return Catalog.IsOre(ore)?null:"采矿机必须放在矿石正上方";
            }
            if(ground.Get(x,y,z)!="air"||At(x,y,z)!=null)return "请先清空采矿机所在格";
            if(ReservedCell(x,y,z))return "请为大型设备预留内部空间";
            if(InCollar(OreAt(x,y-1,z),x,y-1,z)&&(foot=="air"||foot=="water"))
                return "此矿区仍有深层储量，请在下方回填石头或地板";
            if(foot=="air"||foot=="water")return "请先铺设稳固地基";
            if(Catalog.IsOre(foot)&&!ground.Untouched(x,y-1,z))return "重新铺设的矿石没有可钻探的矿脉";
            var body=Bore(x,y,z);
            if(body==null)return "下方 3×3、深 3 格内没有已探明的原生矿，按 M 勘探";
            ore=body.ore;
            if(body.drills>=body.slots)return Catalog.Name(ore)+"的 "+body.slots+" 个钻位已满，请另选矿区";
            return null;
        }
        partial void MiningValidate(int x,int y,int z,ref string ore,ref string error)
        {
            if(ModernGeology)error=CheckMine(x,y,z,out ore);
        }
        partial void MiningPlaced(Machine m)
        {
            if(!ModernGeology)
            {
                m.deepSeam=ground!=null&&m.y<=33&&ground.Untouched(m.x,m.y-1,m.z);
                return;
            }
            var body=Bore(m.x,m.y,m.z);
            m.seam=body;m.seamX=body.x;m.seamY=body.y;m.seamZ=body.z;
            m.deepSeam=body.Rich;
            m.dispatch=Dispatch(m.ore);
            if(body.drills==0)activeDeposits.Add(body);
            (body.rigs??=new List<Machine>(body.slots)).Add(m);
            drillList.Add(m);
        }
        partial void MiningRemove(Machine m)
        {
            if(!ModernGeology)return;
            if(m.seam!=null)
            {
                m.seam.rigs.Remove(m);
                if(m.seam.drills==0)
                {
                    activeDeposits.Remove(m.seam);
                    m.seam.standby=false;
                    if(IsPreferred(m.dispatch,m.seam))m.dispatch.preferred=false;
                }
            }
            drillList.Remove(m);
        }
        int BatchUnits(Machine m)=>(m.deepSeam?2:1)+(HasTech("extraction")?1:0);
        partial void MiningBeforeTick()
        {
            if(!ModernGeology)return;
            foreach(var r in mining.rules)
            {
                FlushRecovery(r);
                r.incoming=0;
                if(!r.demand) r.paused=false;
                else if(MiningLevel(r)<=r.low)r.paused=false;
                else if(MiningLevel(r)>=r.high)r.paused=true;
            }
            if(ticks%10==1)UpdateDispatches();
            foreach(var m in drillList)
            {
                if(m.product!=""&&m.dispatch!=null&&m.enabled&&m.online&&m.rate>0&&m.seam!=null&&!m.seam.standby)
                    m.dispatch.incoming+=BatchUnits(m);
            }
            foreach(var m in drillList)
            {
                var r=m.dispatch;
                bool unavailable=m.seam==null||m.seam.left<=0||m.seam.standby;
                if(unavailable&&m.product!="") ResetBatch(m);
                m.mineIdle=unavailable||m.product==""&&
                    (r.paused||m.target>0&&Count(m.ore)>=m.target);
            }
        }
        partial void MiningPower(Machine m,ref int demandKW)
        {
            if(ModernGeology&&m.mineIdle)demandKW=m.seam==null||m.seam.left<=0?0:1;
        }
        partial void MiningCheck(Machine m,ref string reason)
        {
            if(!ModernGeology)return;
            var r=m.dispatch;
            if(m.seam==null||m.seam.left<=0)reason="矿脉已枯竭";
            else if(m.seam.standby)reason="备用矿站";
            else if(r.demand&&(r.paused||(long)MiningLevel(r)+r.incoming>=r.high))reason="按需停机";
            else r.incoming+=BatchUnits(m);
            m.mineIdle=reason!=null;
        }
        partial void MiningYield(Machine m,ref int units)
        {
            if(!ModernGeology)return;
            if(m.seam==null||m.seam.standby){units=0;return;}
            if(m.dispatch.demand)units=Math.Min(units,Math.Max(0,m.dispatch.high-MiningLevel(m.dispatch)));
            units=Math.Min(units,m.seam.left);
            if(!AwardRecovery(m,ref units)){units=0;m.status="副产物库存已满";return;}
            m.seam.left-=units;
            m.dispatch.incoming=Math.Max(0,m.dispatch.incoming-BatchUnits(m));
            if(m.seam.left==0&&units>0)
            {
                m.mineIdle=true;
                ChangeOre(m.seam);
                MineNotice=Catalog.Name(m.ore)+"枯竭，按 M 查看矿区卡";
            }
        }
    }
}
