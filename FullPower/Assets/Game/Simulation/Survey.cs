namespace FullPower {
    public sealed partial class Factory {
        public static readonly int[] SurveyTargets={3,6,10};
        public static readonly Stack[][] SurveyRewards={
            new[]{new Stack("generator",1),new Stack("cable",64)},
            new[]{new Stack("miner",2),new Stack("furnace",2),new Stack("cable",96)},
            new[]{new Stack("generator",3),new Stack("miner",4),new Stack("pattern",32),new Stack("platinum_ingot",12)}
        };
        public int DeepMade(string id)=>statistics.TryGetValue(id,out var f)?f.deep:0;
        public int SurveyCount {
            get {int count=0;foreach(var f in flows)if(f.deep>=64&&Catalog.IsOre(f.id))count++;return count;}
        }
        public string ClaimSurvey(){
            if(surveyTier>=SurveyTargets.Length)return "全部勘探奖励已领取";
            if(SurveyCount<SurveyTargets[surveyTier])return "还需完成更多矿种的开采记录";
            foreach(var item in SurveyRewards[surveyTier])Add(item.id,item.count);
            surveyTier++;return null;
        }
    }
}
namespace FullPower
{
    using System;
    using System.Collections.Generic;

    public sealed partial class Factory
    {
        // Fixed landing outcrops keep the opening solvable on every seed. The
        // second iron and copper lenses give the player immediate room to expand.
        static readonly (int x,int y,int z,string ore)[] StarterSeams = {
            (-4,64,0,"iron_ore"),(4,64,0,"copper_ore"),(-1,64,5,"coal_ore"),
            (-13,64,3,"iron_ore"),(13,64,3,"copper_ore"),(3,64,-12,"coal_ore"),
            (-6,55,5,"quartz_ore"),(6,54,5,"redstone_ore"),(-6,53,-5,"tin_ore"),
            (5,46,-5,"gold_ore"),(12,45,-3,"silver_ore"),(-12,44,4,"nickel_ore"),
            (-2,40,-11,"lead_ore"),(12,50,11,"aluminum_ore"),(-12,43,-11,"lapis_ore"),
            (3,14,-3,"diamond_ore")
        };
        static readonly string[][] ShallowBelts={
            new[]{"coal_ore","iron_ore","iron_ore","tin_ore","lead_ore"},
            new[]{"copper_ore","copper_ore","quartz_ore","redstone_ore","aluminum_ore"},
            new[]{"iron_ore","nickel_ore","silver_ore","lead_ore","gold_ore"},
            new[]{"aluminum_ore","lapis_ore","redstone_ore","tin_ore","quartz_ore"}
        };
        static readonly string[][] LowerBelts={
            new[]{"iron_ore","coal_ore","lead_ore","diamond_ore","tungsten_ore","osmium_ore"},
            new[]{"copper_ore","gold_ore","emerald_ore","silver_ore","platinum_ore","iridium_ore"},
            new[]{"nickel_ore","lead_ore","osmium_ore","platinum_ore","uranium_ore","tungsten_ore"},
            new[]{"redstone_ore","quartz_ore","diamond_ore","lapis_ore","emerald_ore","uranium_ore"}
        };
        static readonly string[] BeltNames={"煤铁沉积带","铜金热液带","镍铂岩浆带","晶体变质带"};

        uint GeoHash(int x,int z,int layer)
        {
            unchecked
            {
                uint h=(uint)(x*259873+z*7919+mining.seed*137+layer*765671);
                h^=h>>16; h*=0x85ebca6b; h^=h>>13; h*=0xc2b2ae35; h^=h>>16;
                return h;
            }
        }
        int Belt(int x,int z)
        {
            // Stagger diagonal boundaries; neighbouring 16x16 chunks have
            // correlated mineral families, but never identical deposits.
            int band=(x+(z>>1)+(int)(GeoHash(x>>5,z>>5,43)&15))>>6;
            return (band+(int)(GeoHash(0,0,72)&3))&3;
        }
        public string GeologyAt(int x,int z)=>!ModernGeology?"旧世界":
            Math.Abs(x)<16&&Math.Abs(z)<16?"出生台地":BeltNames[Belt(x,z)];

        // Altitude can still delay discovery, but a valley cannot bypass
        // the research tier promised by the map.
        internal static int MinimumScan(string ore)=>ore switch
        {
            "iron_ore" or "copper_ore" or "coal_ore"=>0,
            "emerald_ore" or "diamond_ore" or "platinum_ore" or "osmium_ore" or "uranium_ore" or "tungsten_ore"=>2,
            "iridium_ore"=>3,
            _=>1
        };

        static int BaseStock(string ore)
        {
            switch(ore)
            {
                case "iron_ore":case "copper_ore":return 1120;
                case "coal_ore":case "quartz_ore":case "redstone_ore":return 830;
                case "tin_ore":case "aluminum_ore":return 655;
                case "diamond_ore":case "uranium_ore":case "lapis_ore":return 175;
                case "platinum_ore":case "osmium_ore":case "tungsten_ore":return 228;
                case "iridium_ore":return 120;
                default:return 455;
            }
        }
        void Discover((int x,int y,int z,string ore) v)
        {
            bool starter=v.y==64&&Math.Abs(v.x)<=15&&Math.Abs(v.z)<=15;
            uint h=GeoHash(v.x,v.z,v.y);
            int rx=starter?2:2+(int)(h&1), rz=starter?2:2+(int)((h>>1)&1);
            int depth=starter?4:3+(int)(h>>2&1);
            // Deliberately small surface lenses cover the learning curve. A surveyed
            // second site outlasts it. Rich seams have both faster yields and more stock.
            int total=starter?(v.ore=="coal_ore"?640:Math.Abs(v.x)<8?512:800):
                BaseStock(v.ore)*((v.y<=32?120:85)+(int)(h%31))/100;
            var body=new OreBody{
                x=v.x,y=v.y,z=v.z,rx=rx,rz=rz,depth=depth,ore=v.ore,shape=unchecked((int)h),
                capacity=total,left=total,slots=starter?2:2+(int)((h>>4)%3),starter=starter
            };
            // Hand-dug cells in previously unsurveyed rock were received as
            // stone. Debit them once on discovery without awarding any ore.
            if(ground!=null)
            {
                for(int x=v.x-rx;x<=v.x+rx;x++)for(int z=v.z-rz;z<=v.z+rz;z++)
                for(int y=v.y;y>v.y-depth;y--)
                    if(body.Contains(x,y,z)&&!ground.Untouched(x,y,z))body.left=Math.Max(0,body.left-1);
            }
            IndexBody(body);
            mining.cards.Add(body);
            ChangeOre(body);
        }
        bool Covers(SurveyArea a,int x,int z,int radius,int depth)=>
            a.depth>=depth && Math.Abs(a.x-x)+radius<=a.radius && Math.Abs(a.z-z)+radius<=a.radius;
        // A moving satellite continuously overlaps previous scans. Keep a
        // sparse index of the persisted rectangles, not a per-voxel bitmap.
        void IndexArea(SurveyArea area,bool add)
        {
            for(int ix=(area.x-area.radius)>>7;ix<=(area.x+area.radius)>>7;ix++)
            for(int iz=(area.z-area.radius)>>7;iz<=(area.z+area.radius)>>7;iz++)
            {
                var key=(ix,iz);
                if(!surveyIndex.TryGetValue(key,out var list))
                {
                    if(!add)continue;
                    surveyIndex[key]=list=new List<SurveyArea>();
                }
                if(add)list.Add(area);
                else
                {
                    list.Remove(area);
                    if(list.Count==0)surveyIndex.Remove(key);
                }
            }
        }
        bool Covered(int x,int z,int r,int depth)
        {
            if(!surveyIndex.TryGetValue((x>>7,z>>7),out var local))return false;
            for(int i=local.Count-1;i>=0;i--)if(Covers(local[i],x,z,r,depth))return true;
            return false;
        }
        public bool Surveyed(int x,int y,int z)
        {
            if(!ModernGeology||ground==null)return true;
            int depth=ground.Land(x,z)-y;
            if(depth<=3)return true;
            // Do not reveal a locked iridium vein by marking just its outline.
            // Low terrain must not make the basal five levels surveyable early.
            if(Covered(x,z,0,y<=5?255:depth))return true;
            // Survey depth is measured at the top centre. A hillside may be
            // higher over a shoulder. The card surveys that entire body only.
            return OreAt(x,y,z)!=null;
        }
        // Both survey discovery and earthworks use the same deterministic
        // district layout. Looking ahead must never issue a card or a reward.
        struct District
        {
            public int x,z,upper,lower;
            public string shallow,rich,surface;
        }
        District DistrictAt(int tx,int tz)
        {
            uint h=GeoHash(tx,tz,204);
            var d=new District{x=tx*16-3+(int)(h%7),z=tz*16-3+(int)((h>>6)%7)};
            int belt=Belt(d.x,d.z);
            if(Math.Abs(tx)>1||Math.Abs(tz)>1)
            {
                d.shallow=ShallowBelts[belt][(h>>18)%5];
                d.upper=d.shallow=="nickel_ore"||d.shallow=="lead_ore"||d.shallow=="gold_ore"?35+(int)(h%9):41+(int)(h%11);
                if((h&3)==0)d.surface=belt==1?"copper_ore":belt==3?"coal_ore":"iron_ore";
            }
            // A complete sample district around the landing area prevents
            // bad seeds from blocking any technology.
            int slot=(tx+2)*5+tz+2;
            d.rich=Math.Abs(tx)<=2&&Math.Abs(tz)<=2&&slot<Catalog.OreKinds.Length?
                Catalog.OreKinds[slot]:LowerBelts[belt][(h>>11)%6];
            d.lower=d.rich=="iridium_ore"?5:d.rich=="diamond_ore"?13+(int)(h%4):
                d.rich=="platinum_ore"||d.rich=="uranium_ore"||d.rich=="tungsten_ore"?10+(int)(h%11):
                18+(int)(h%13);
            return d;
        }
        int OutcropTop(int x,int z)
        {
            int cap=ground.Land(x,z);
            for(int dx=-3;dx<=3&&cap>=63;dx++)
            for(int dz=-3;dz<=3;dz++)cap=Math.Min(cap,ground.Land(x+dx,z+dz));
            return cap;
        }
        // A measured column can overlap a lens whose centre is still outside
        // the measured rectangle/depth. Protect the whole potential pocket
        // from bulk work without disclosing its material or exact silhouette.
        internal bool UnchartedPocket(int x,int y,int z)
        {
            if(y>96||OreAt(x,y,z)!=null)return false;
            bool Unknown(int px,int py,int pz)=>py>=y&&py-y<4&&Math.Abs(px-x)<=3&&Math.Abs(pz-z)<=3&&
                !cardIndex.ContainsKey((px,py,pz));
            if(Math.Abs(x)<=16&&Math.Abs(z)<=16)
                foreach(var v in StarterSeams)if(Unknown(v.x,v.y,v.z))return true;
            // Offset and radius are both at most three, so neighbouring
            // districts cannot overlap this coordinate.
            var d=DistrictAt((x+8)>>4,(z+8)>>4);
            if(Math.Abs(d.x-x)>3||Math.Abs(d.z-z)>3)return false;
            if(Unknown(d.x,d.lower,d.z)||d.shallow!=null&&Unknown(d.x,d.upper,d.z))return true;
            if(d.surface==null||y<60)return false;
            int cap=OutcropTop(d.x,d.z);
            return cap>=63&&Unknown(d.x,cap,d.z);
        }
        public int ScanArea(int x,int z)
        {
            if(!ModernGeology||ground==null)return 0;
            int level=ScanLevel,depth=ScanDepth,r=ScanRadius;
            if(Covered(x,z,r,depth))return 0;
            var rect=new SurveyArea{x=x,z=z,radius=r,depth=depth};
            for(int i=mining.mapped.Count-1;i>=0;i--)
            {
                var a=mining.mapped[i];
                if(!Covers(rect,a.x,a.z,a.radius,a.depth))continue;
                IndexArea(a,false);mining.mapped.RemoveAt(i);
            }
            mining.mapped.Add(rect);
            IndexArea(rect,true);
            int before=mining.cards.Count;
            void Probe((int x,int y,int z,string ore) v)
            {
                if(level<MinimumScan(v.ore)||level==0&&v.y<63)return;
                int margin=v.y==64&&Math.Abs(v.x)<=15&&Math.Abs(v.z)<=15?2:3;
                if(Math.Abs(v.x-x)+margin>r||Math.Abs(v.z-z)+margin>r||cardIndex.ContainsKey((v.x,v.y,v.z)))return;
                if(ground.Land(v.x,v.z)-v.y+3>depth)return;
                Discover(v);
            }
            foreach(var v in StarterSeams)Probe(v);
            for(int tx=(x-r-3+8)>>4;tx<=(x+r+3+8)>>4;tx++)
            for(int tz=(z-r-3+8)>>4;tz<=(z+r+3+8)>>4;tz++)
            {
                var d=DistrictAt(tx,tz);
                if(d.shallow!=null)Probe((d.x,d.upper,d.z,d.shallow));
                if(d.surface!=null&&Math.Abs(d.x-x)+3<=r&&Math.Abs(d.z-z)+3<=r)
                {
                    int cap=OutcropTop(d.x,d.z);
                    if(cap>=63)Probe((d.x,cap,d.z,d.surface));
                }
                Probe((d.x,d.lower,d.z,d.rich));
            }
            return mining.cards.Count-before;
        }

        public float OreRate(OreBody body)
        {
            if(body==null||body.left==0||body.standby||body.drills==0)return 0;
            float rate=0;
            foreach(var m in body.rigs)if(m.online&&m.enabled&&!m.mineIdle)
                rate+=24*BatchUnits(m)*m.rate*m.miningSpeed*ModuleSpeed(m);
            return rate;
        }
        public int StockedOre(string ore)
        {
            int n=Count(ore);
            if(!ModernGeology)return n;
            foreach(var b in activeDeposits)
            {
                if(b.ore!=ore||b.drills==0||b.standby)continue;
                foreach(var m in b.rigs)
                    if(m.enabled&&m.online&&m.rate>0){n=Clamp((long)n+b.left);break;}
            }
            return n;
        }
        public string ToggleStandby(OreBody b)
        {
            if(!ModernGeology||b==null||b.left==0||b.drills==0)return "请先在该矿区安装采矿机";
            b.standby=!b.standby;
            var r=Dispatch(b.ore);
            if(b.standby)
            {
                r.preferred=true;r.preferredX=b.x;r.preferredY=b.y;r.preferredZ=b.z;
            }
            else if(IsPreferred(r,b))r.preferred=false;
            return null;
        }
        public bool IsPreferred(MineDispatch r,OreBody b)=>r.preferred&&r.preferredX==b.x&&r.preferredY==b.y&&r.preferredZ==b.z;
        public string HoldKit(MineDispatch r,bool withdraw)
        {
            if(!ModernGeology||ScanLevel<3||r==null)return "需要精密探地技术";
            if(withdraw&&r.kits==0)return "没有预存套件";
            if(withdraw&&!creative&&(Count("miner")==int.MaxValue||Count("generator")==int.MaxValue))return "设备仓库已满";
            if(!withdraw&&!creative&&(Count("miner")<1||Count("generator")<1))return "套件需要采矿机、发电机各 1 台";
            int add=withdraw?1:-1;
            if(!creative){Add("miner",add); Add("generator",add);}
            r.kits-=add;
            return null;
        }
        static readonly int[] PadX={1,-1,0,0}, PadZ={0,0,1,-1};
        bool TryBuildReserve(MineDispatch r,OreBody body)
        {
            if(ground==null||body.left==0||body.drills!=0||body.standby||
                !creative&&(Count("miner")==int.MaxValue||Count("generator")==int.MaxValue))return false;
            int y=body.y+1;
            bool Clear(int x,int z)=>ground.Get(x,y,z)=="air"&&At(x,y,z)==null&&At(x,y-1,z)==null
                &&ground.Get(x,y-1,z)!="air"&&ground.Get(x,y-1,z)!="water";
            for(int i=0;i<=2;i++)for(int dx=-1;dx<=1;dx++)for(int dz=-1;dz<=1;dz++)
            {
                if(dx*dx+dz*dz!=i)continue;
                int x=body.x+dx,z=body.z+dz;
                if(!Clear(x,z)||CheckMine(x,y,z,out _)!=null||Bore(x,y,z)!=body)continue;
                for(int a=0;a<4;a++)
                {
                    int gx=x+PadX[a],gz=z+PadZ[a];
                    if(!Clear(gx,gz))continue;
                    using(Batch())
                    {
                        // Kits are set aside before automation is enabled. Return
                        // both to the reserve if either placement is rejected.
                        if(!creative){Add("miner",1);Add("generator",1);}
                        string error=Place("miner",x,y,z,0,body.ore);
                        if(error==null)
                        {
                            error=Place("generator",gx,y,gz,0,"");
                            if(error==null){r.kits--;return true;}
                            Remove(x,y,z);
                        }
                        if(!creative){Add("miner",-1);Add("generator",-1);}
                        return false;
                    }
                }
            }
            return false;
        }
        void UpdateDispatches()
        {
            foreach(var r in mining.rules)
            {
                int left=0,onlineStock=0;
                bool assigned=false,liveDrill=false;
                float rate=0;
                OreBody spare=null,chosen=null;
                foreach(var b in activeDeposits)
                {
                    if(b.ore!=r.ore||b.drills==0)continue;
                    if(b.standby)
                    {
                        if(b.left<=0)continue;
                        foreach(var m in b.rigs)
                            if(m.enabled&&m.online&&m.rate>0)
                            {
                                if(IsPreferred(r,b))chosen=b;
                                else if(spare==null||spare.left<b.left)spare=b;
                                break;
                            }
                    }
                    else
                    {
                        assigned=true;
                        left=Clamp((long)left+b.left);
                        rate+=OreRate(b);
                        foreach(var m in b.rigs)
                        {
                            if(!m.enabled||b.left==0)continue;
                            liveDrill=true;
                            if(!m.online||m.rate<=0)continue;
                            onlineStock=Clamp((long)onlineStock+b.left);
                            break;
                        }
                    }
                }
                if(!assigned) { r.alert=0;r.secondsOffline=0;r.message="等待主站";continue; }
                r.secondsOffline=liveDrill&&onlineStock==0&&!r.paused?Math.Min(15,r.secondsOffline+1):0;
                bool blackout=r.secondsOffline>=15;
                if(onlineStock>0)left=onlineStock;
                int alert=left==0?3:left<=Math.Max(64,rate*3)?2:left<=Math.Max(128,rate*10)?1:0;
                if(blackout)alert=2;
                if(alert==0){r.alert=0;r.message="";continue;}
                string notice=blackout?"主站持续断电":alert==3?"矿脉已枯竭":alert==2?"余量告急":"储量偏低，准备备用站";
                if(ScanLevel>=2&&alert>=2&&!r.paused&&(r.preferred||r.autoSwitch))
                {
                    chosen??=r.autoSwitch?spare:null;
                    if(chosen==null&&r.autoSwitch&&r.autoBuild&&r.kits>0&&ScanLevel>=3&&oreByKind.TryGetValue(r.ore,out var sites))
                        foreach(var b in sites)if(TryBuildReserve(r,b)){chosen=b;break;}
                    if(chosen!=null)
                    {
                        chosen.standby=false;
                        if(IsPreferred(r,chosen))r.preferred=false;
                        notice="接管成功  X "+chosen.x+"  Z "+chosen.z;
                        MineNotice=Catalog.Name(r.ore)+" · "+notice;
                    }
                    else notice+=r.autoBuild&&r.kits<=0?"，缺备用套件":"，请检查备用站供电或空地";
                }
                r.message=notice;
                if(r.alert<alert) MineNotice=Catalog.Name(r.ore)+" · "+notice;
                r.alert=alert;
            }
        }
    }
}
