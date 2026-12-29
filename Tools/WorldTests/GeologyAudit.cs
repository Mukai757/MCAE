#if FULLPOWER_GEO_AUDIT
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace FullPower
{
    // A separate, opt-in experiment. No Unity scene or player save file is loaded.
    // Hard failures are accounting or replay violations. Observations report
    // behaviours for designer review without turning quirks into requirements.
    internal static class GeologyAudit
    {
        static int checks;
        static void Check(bool condition,string reason)
        {
            ++checks;
            if(!condition)throw new Exception("Geology audit failed: "+reason);
        }
        static void Ok(string issue)=>Check(issue==null,issue);
        static void Tick(Factory f,int n){for(int i=0;i<n;i++)f.Tick();}
        static readonly JsonSerializerOptions Storage=Options();
        static JsonSerializerOptions Options()
        {
            var metadata=new DefaultJsonTypeInfoResolver();
            metadata.Modifiers.Add(t=>
            {
                for(int i=t.Properties.Count-1;i>=0;i--)
                    if(!(t.Properties[i].AttributeProvider is FieldInfo f)||f.IsDefined(typeof(NonSerializedAttribute)))
                        t.Properties.RemoveAt(i);
            });
            return new JsonSerializerOptions{IncludeFields=true,TypeInfoResolver=metadata};
        }
        sealed class Map
        {
            internal int seed;
            internal Factory f;
            internal VoxelTerrain land;
            internal List<BlockEdit> changes;
            internal Map(int seed,bool modern=true)
            {
                this.seed=seed;
                f=new Factory();f.Initialize(false);f.modern=modern;
                if(modern)f.InitMining(seed);
                changes=new List<BlockEdit>();
                land=new VoxelTerrain(seed,changes,f);
            }
            internal void Reopen()
            {
                var inventory=JsonSerializer.SerializeToUtf8Bytes(f,Storage);
                var edits=JsonSerializer.SerializeToUtf8Bytes(changes,Storage);
                f=JsonSerializer.Deserialize<Factory>(inventory,Storage);
                f.AfterLoad();
                changes=JsonSerializer.Deserialize<List<BlockEdit>>(edits,Storage);
                land=new VoxelTerrain(seed,changes,f);
            }
            internal void Dig(int x,int y,int z)
            {
                Check(f.At(x,y,z)==null&&f.At(x,y+1,z)==null,"safe removal");
                var id=land.Get(x,y,z);
                Ok(f.Gather(id));land.Set(x,y,z,"air");
            }
            internal void Put(string id,int x,int y,int z)
            {
                Check(f.Count(id)>0&&land.Get(x,y,z)=="air"&&f.At(x,y,z)==null,"paid placement");
                f.Add(id,-1);land.Set(x,y,z,id);
            }
            internal void Install(string machine,int x,int y,int z)
            {
                Check(land.Get(x,y,z)=="air"&&land.Get(x,y-1,z)!="air","stable mounting");
                if(machine=="miner")Ok(f.CheckMine(x,y,z,out _));
                Ok(f.Place(machine,x,y,z,0,land.Get(x,y-1,z)));
            }
        }

        static void Refill()
        {
            var map=new Map(44);
            var body=map.f.OreAt(-4,64,0);
            int initial=body.left;
            map.Dig(-4,64,0);
            for(int i=0;i<300;i++)
            {
                int x=i%2==0?-4:0,z=i%2==0?0:2,y=i%2==0?64:65;
                map.Put("iron_ore",x,y,z);
                Check(map.f.CheckMine(x,y+1,z,out _)!=null,"replaced support accepted");
                Check(map.f.Place("miner",x,y+1,z,0,"iron_ore")!=null,"fake ore injected through Place");
                if(i%50==0)map.Reopen();
                map.Dig(x,y,z);
                Check(map.f.Count("iron_ore")==1&&map.f.Count("miner")==2,"placing/mining duplicates items");
                Check(map.f.OreAt(-4,64,0).left==initial-1,"placing/mining alters deposit");
            }
            foreach(var id in new[]{"stone","dirt","grass","tiles","grate","brick","glass","concrete","steel_floor","plank"})
            {
                map.f.Add(id,1);
                for(int i=0;i<20;i++)
                {
                    map.Put(id,0,170,0);
                    Check(map.f.CheckMine(0,171,0,out _)!=null,"high floating support finds deep ore");
                    map.Dig(0,170,0);
                    Check(map.f.Count(id)==1,"floor refund conservation "+id);
                }
            }
            Console.WriteLine("PASS | 300 paid ore cycles, 200 floor cycles, 6 round trips, no fresh reserve");
        }

        static void Platform()
        {
            var map=new Map(981);
            var body=map.f.OreAt(-4,64,0);
            int total=body.capacity;
            map.f.Add("tiles",3);
            map.Put("tiles",-4,67,0);
            Check(map.f.CheckMine(-4,68,0,out _)!=null,"fourth layer should be out of drill range");
            map.Dig(-4,67,0);
            map.Put("tiles",-4,66,0);map.Put("tiles",-3,66,0);
            bool overAir=map.f.CheckMine(-4,67,0,out _)==null;
            Console.WriteLine("OBSERVE | pad at Y66 over open Y65 and ore Y64 accepted = "+overAir);
            if(!overAir){map.Put("tiles",-4,65,0);map.f.Add("tiles",1);map.Put("tiles",-3,65,0);}
            map.Install("generator",-3,67,0);map.Install("miner",-4,67,0);
            var m=map.f.At(-4,67,0);
            Check(m.seam==body,"must reference underlying body");
            Check(map.land.CanExcavate(-4,66,0,true)!=null,"support excavation protected");
            m.dispatch.demand=false;
            Tick(map.f,60);map.Reopen();
            body=map.f.OreAt(-4,64,0);
            Tick(map.f,total*26);
            Check(map.f.Count("iron_ore")==total&&body.left==0,"platform cannot create ore");
            Ok(map.f.Remove(-4,67,0));
            Check(map.f.CheckMine(-4,67,0,out _)!=null,"depleted body cannot be reactivated");
            map.Reopen();Check(map.f.OreAt(-4,64,0).left==0,"depletion survives reload");
            Console.WriteLine($"PASS | platform production stops exactly at {total} iron");
        }

        static void Excavate()
        {
            var map=new Map(177);
            var b=map.f.OreAt(-4,64,0);
            int n=0;
            for(int x=b.x-b.rx;x<=b.x+b.rx;x++)
            for(int z=b.z-b.rz;z<=b.z+b.rz;z++)
            for(int y=b.y;y>b.y-b.depth;y--)
            {
                if(!b.Contains(x,y,z))continue;
                Ok(map.land.CanExcavate(x,y,z,true));
                map.Dig(x,y,z);++n;
            }
            Check(b.left==b.capacity-n&&map.f.Count(b.ore)==n,"complete hand excavation conservation");
            map.Reopen();b=map.f.OreAt(-4,64,0);
            int viable=0;
            for(int x=b.x-b.rx-1;x<=b.x+b.rx+1;x++)
            for(int z=b.z-b.rz-1;z<=b.z+b.rz+1;z++)
            for(int y=b.y-b.depth;y<=b.y+3;y++)
                if(map.f.CheckMine(x,y,z,out string ore)==null&&ore==b.ore)viable++;
            Check(viable==0,"drill starts without refilling the bare outcrop");
            Check(map.f.LocatePad(b,out int px,out int py,out int pz)==DrillAccess.Refill&&
                px==b.x&&py==b.y&&pz==b.z,"empty outcrop should lead back to its collar");
            map.Put("iron_ore",-4,64,0);
            Check(map.f.CheckMine(-4,65,0,out _)!=null,"replanted outcrop");
            Check(map.f.Count(b.ore)+b.left+1==b.capacity,"replanted inventory");
            map.Dig(-4,64,0);
            map.f.Add("stone",1);map.f.Add("tiles",2);
            map.Put("stone",-4,65,0);
            Check(map.f.CheckMine(-4,66,0,out _)!=null,"raised pad reopens a completely excavated outcrop");
            map.Dig(-4,65,0);
            map.Put("stone",-4,64,0);map.Put("tiles",-5,64,0);map.Put("tiles",-3,64,0);
            Check(map.f.LocatePad(b,out px,out py,out pz)==DrillAccess.Ready&&px==b.x&&py==b.y&&pz==b.z,"locator should find reclaimed pad");
            Ok(map.f.CheckMine(-4,65,0,out string seam));
            Check(seam==b.ore,"backfill must find the original reserve");
            map.Install("generator",-3,65,0);map.Install("miner",-4,65,0);
            Check(map.f.LocatePad(b,out px,out py,out pz)==DrillAccess.Ready&&px==-5&&py==64&&pz==0,"locator should avoid occupied generator and miner");
            map.Install("miner",-5,65,0);map.f.Dispatch(b.ore).demand=false;
            Check(map.f.LocatePad(b,out _,out _,out _)==DrillAccess.Full,"locator should flag occupied rig slots");
            Tick(map.f,33);
            map.Reopen();b=map.f.OreAt(-4,64,0);
            Check(b.drills==2&&b.left+n<b.capacity,"backfill accounting on reload");
            Check(map.f.Count(b.ore)+b.left==b.capacity,"backfill and two drills must share stock");
            Tick(map.f,b.capacity*26);
            Check(map.f.Count(b.ore)==b.capacity&&b.left==0,"drilling after hand mining cannot create material");
            Ok(map.f.Remove(-4,65,0));Ok(map.f.Remove(-5,65,0));
            map.Dig(-4,64,0);map.Put("stone",-4,64,0);
            Check(map.f.CheckMine(-4,65,0,out _)!=null,"exhausted refill reopens the reserve");
            Check(map.f.LocatePad(b,out _,out _,out _)==DrillAccess.Exhausted,"locator should flag exhausted seam");
            Console.WriteLine($"PASS | reclaimed outcrop, {n} hand units and {b.capacity-n} drilled units, no surplus");
        }

        static void PairAndRollback()
        {
            var map=new Map(6438);
            var f=map.f;
            map.Install("generator",-3,65,0);
            map.Install("miner",-4,65,0);
            var b=f.OreAt(-4,64,0);
            f.Dispatch(b.ore).demand=false;
            Check(f.CheckMine(-2,65,0,out _)==null&&f.CheckMine(-5,65,0,out _)==null,"two individually valid preview positions");
            f.Add("miner",1);
            int initial=f.Count("miner");
            using(f.Batch())
            {
                map.Install("miner",-2,65,0);
                Check(f.Place("miner",-5,65,0,0,b.ore)!=null,"concurrent overbooking");
                Ok(f.Remove(-2,65,0));
            }
            Check(b.drills==1&&f.Count("miner")==initial,"rollback returns slot and physical part");
            map.Install("miner",-2,65,0);
            f.learned.Add("extraction");
            for(int i=0;i<40;i++)
            {
                Tick(f,17);
                if(i%4==0)
                {
                    map.Reopen();f=map.f;b=f.OreAt(-4,64,0);
                    Check(b.drills==2,"paired reload slot count");
                }
                Check(f.Count(b.ore)+b.left==b.capacity,"pair conservation");
            }
            Tick(f,b.capacity*25);
            Check(b.left==0&&f.Count(b.ore)==b.capacity,"paired depletion");
            Console.WriteLine("PASS | two drills, blueprint rollback and 10 segmented reloads");
        }

        static void Legacy()
        {
            var map=new Map(42,false);
            var f=map.f;
            var land=map.land;
            map.Dig(4,64,0);map.Put("copper_ore",0,65,0);
            f.Add("stone",1);map.Put("stone",1,65,0);
            bool artificial=f.CheckMine(0,66,0,out _)==null;
            if(artificial)
            {
                map.Install("generator",1,66,0);map.Install("miner",0,66,0);
                Tick(f,50);map.Reopen();Tick(map.f,200);
                Check(!map.f.ModernGeology&&map.land.Get(0,65,0)=="copper_ore"&&map.land.Get(4,64,0)=="air","original generation and edits");
            }
            Console.WriteLine($"OBSERVE | legacy artificial ore accepted = {artificial}; output after 250 ticks = {map.f.Count("copper_ore")}");
            var reference=new VoxelTerrain(42,map.changes);
            for(int x=-46;x<=46;x+=3)for(int z=-46;z<=46;z+=5)
                for(int y=0;y<92;y++)Check(map.land.Get(x,y,z)==reference.Get(x,y,z),"legacy terrain mismatch");
        }

        static void Coverage()
        {
            int unexpected=0,basic=0,high=0,max=0,boundary=0,seen=0,missing=0;
            string example="none",elevated="none",edge="none";
            for(int seed=0;seed<48;seed++)
            {
                var map=new Map(seed);var f=map.f;var g=map.land;
                for(int i=0;i<18;i++)
                {
                    int x=(i-8)*256,z=seed*317+i*31;
                    f.ScanArea(x,z);
                }
                foreach(var b in f.mining.cards)
                    if(b.ore!="iron_ore"&&b.ore!="copper_ore"&&b.ore!="coal_ore")basic++;
                f.learned.Add("deep_survey");
                for(int i=0;i<9;i++)f.ScanArea((i-4)*256,seed*317+i*62);
                foreach(var b in f.mining.cards)
                {
                    seen++;
                    if(b.y>64)
                    {
                        high++;max=Math.Max(max,b.y);
                        if(elevated=="none")elevated=$"seed {seed}, {b.ore} at ({b.x},{b.y},{b.z})";
                        var status=f.LocatePad(b,out int px,out int py,out int pz);
                        var win=SurveyWindow.Focus(py);
                        Check(win.Contains(py)&&win.Contains(py+1)&&win.HeightAt(win.Row(py))==py,"highland pad outside survey window");
                        Check(status==DrillAccess.Ready||status==DrillAccess.Clear,"highland locator cannot find drill");
                        if(status==DrillAccess.Ready)
                        {
                            Ok(f.CheckMine(px,py+1,pz,out string identified));
                            Check(identified==b.ore,"highland preview points at wrong ore");
                        }
                    }
                    if(b.ore=="iridium_ore")
                    {
                        unexpected++;
                        if(example=="none")example=$"seed {seed}, {b.ore} at ({b.x},{b.y},{b.z}), surface {g.Land(b.x,b.z)}";
                    }
                    if(g.Get(b.x,b.y,b.z)!=b.ore)missing++;
                    for(int x=b.x-b.rx;x<=b.x+b.rx;x++)
                    for(int z=b.z-b.rz;z<=b.z+b.rz;z++)
                    {
                        int y=b.y-b.depth+1;
                        if(!b.Contains(x,y,z)||f.Surveyed(x,y,z))continue;
                        boundary++;
                        if(edge=="none")edge=$"seed {seed}, {b.ore} at ({x},{y},{z}), body centre ({b.x},{b.y},{b.z}), visible={g.Get(x,y,z)}, excavation={g.CanExcavate(x,y,z,true)}";
                    }
                }
            }
            Check(missing==0,"natural centre absent");
            Check(basic==0,"starter scan found advanced ore");
            Check(unexpected==0,"iridium before precision: "+example);
            Check(boundary==0,"charted outcrop unexcavatable: "+edge);
            Check(high>100,"too few elevated pads tested");
            Console.WriteLine($"PASS | {seen} cards, nonstarter rock types at level 0 = {basic}, iridium before precision = {unexpected}");
            Console.WriteLine($"PASS | {high} highland cards, maximum Y {max}, locator and section transform ({elevated})");
            Console.WriteLine($"PASS | visible bottom cells outside mapped depth = {boundary}");
        }

        static void Section()
        {
            for(int y=0;y<=255;y++)
            {
                var w=SurveyWindow.Focus(y);
                Check(w.Contains(y)&&w.low>=0&&w.high<=255,"auto focus "+y);
                Check(w.Shift(-999).low==0&&w.Shift(999).high==255,"scroll limits");
                for(int dy=-2;dy<=2;dy++)
                {
                    var p=w.Shift(dy*8);
                    for(int row=0;row<SurveyWindow.Height;row++)
                    {
                        int wy=p.HeightAt(row);
                        Check(p.Contains(wy)&&p.Row(wy)==row&&wy-p.low==SurveyWindow.Height-1-row,"section texture and mouse mismatch");
                    }
                }
            }
            Console.WriteLine("PASS | all 256 focus heights, scrolling, texture and pointer inversion");
        }

        static void Protected()
        {
            int early=0,masked=0,allowed=0;
            string firstEarly="",firstLeak="";
            for(int seed=0;seed<32;seed++)
            {
                var shallow=new Map(seed);var deep=new Map(seed);
                shallow.f.learned.Add("prospecting");deep.f.learned.Add("precision_survey");
                int x=seed*623-7777,z=seed*301-2000;
                shallow.f.ScanArea(x,z);deep.f.ScanArea(x,z);
                foreach(var b in shallow.f.mining.cards)
                {
                    if(b.ore!="diamond_ore"&&b.ore!="emerald_ore"&&b.ore!="osmium_ore"&&b.ore!="platinum_ore"&&
                       b.ore!="tungsten_ore"&&b.ore!="uranium_ore"&&b.ore!="iridium_ore")continue;
                    early++;if(firstEarly=="")firstEarly=$"seed {seed}, {b.ore} at {b.x},{b.y},{b.z}";
                }
                foreach(var b in deep.f.mining.cards)
                {
                    if(shallow.f.OreAt(b.x,b.y,b.z)!=null||b.y>51)continue;
                    for(int i=b.x-b.rx;i<=b.x+b.rx;i++)for(int j=b.z-b.rz;j<=b.z+b.rz;j++)
                    for(int h=b.y;h>b.y-b.depth;h--)
                    {
                        if(!b.Contains(i,h,j)||Math.Abs(i-x)>24||Math.Abs(j-z)>24)continue;
                        masked++;
                        if(shallow.land.CanExcavate(i,h,j,true)!=null)continue;
                        allowed++;
                        if(firstLeak=="")firstLeak=$"seed {seed}, scan ({x},{z}), {b.ore} at {i},{h},{j}, centre {b.x},{b.y},{b.z}";
                    }
                }
            }
            Check(allowed==0&&masked>10000,"bulk clearing can remove hidden reserves: "+firstLeak);
            Check(early==0,"early rare deposit: "+firstEarly);
            Console.WriteLine($"PASS | {masked} masked cells protected from bulk excavation");
        }

        static void Lowlands()
        {
            int tier0=0,tier1=0;
            string example0="",example1="";
            for(int seed=0;seed<48;seed++)
            {
                var map=new Map(seed);var f=map.f;
                for(int a=0;a<100;a++)
                {
                    int x=seed*801-35400,z=a*515-11711;
                    f.ScanArea(x,z);
                }
                foreach(var b in f.mining.cards)
                    if(b.ore!="iron_ore"&&b.ore!="copper_ore"&&b.ore!="coal_ore")
                    {
                        tier0++;if(example0=="")example0=$"{b.ore} seed {seed} at {b.x},{b.y},{b.z}";
                    }
                f.learned.Add("prospecting");
                for(int a=0;a<100;a++)f.ScanArea(seed*801-35400,a*515-11711);
                foreach(var b in f.mining.cards)
                    if(b.ore=="diamond_ore"||b.ore=="emerald_ore"||b.ore=="osmium_ore"||b.ore=="platinum_ore"||
                       b.ore=="tungsten_ore"||b.ore=="uranium_ore"||b.ore=="iridium_ore")
                    {
                        tier1++;if(example1=="")example1=$"{b.ore} seed {seed} at {b.x},{b.y},{b.z}";
                    }
            }
            Check(tier0==0,"lowland surface leak: "+example0);
            Check(tier1==0,"lowland short scan leak: "+example1);
            Console.WriteLine($"PASS | 4800 lowland samples: surface other ores={tier0}, short scan rare ores={tier1}");
        }

        static void Overlap()
        {
            var map=new Map(2697);var f=map.f;
            f.learned.Add("satellite_survey");f.space.satellites=1;
            var t=Stopwatch.StartNew();
            int events=0,initial=f.mining.cards.Count;
            f.OreChanged+=b=>{if(b!=null)events++;};
            for(int i=0;i<256;i++)
            {
                int x=-4080+32*i;
                f.ScanArea(x,2191);
                Check(f.Surveyed(x,1,2191),"current area missed on satellite path");
            }
            Check(events==f.mining.cards.Count-initial,"terrain notifications and cards diverged");
            int cards=f.mining.cards.Count,areas=f.mining.mapped.Count;
            for(int i=255;i>=0;i--)
            {
                int x=-4080+32*i;
                Check(f.ScanArea(x,2191)==0,"reverse route duplicate");
            }
            Check(f.mining.cards.Count==cards&&f.mining.mapped.Count==areas&&events==cards-initial,"return route duplicated data");
            var unique=new HashSet<(int,int,int)>();
            foreach(var b in f.mining.cards)Check(unique.Add((b.x,b.y,b.z)),"duplicate deposit after overlap");
            var local=new List<OreBody>();
            for(int i=0;i<25;i++)
            {
                int x=-4130+334*i,z=2189;
                f.LocalDeposits(x-128,x+128,z-92,z+92,local);
                var verify=new HashSet<OreBody>(local);
                Check(verify.Count==local.Count,"duplicate local marker");
                foreach(var b in f.mining.cards)
                {
                    if(Math.Abs(b.x-x)>128||Math.Abs(b.z-z)>92)continue;
                    Check(verify.Remove(b),"missing local marker");
                }
                Check(verify.Count==0,"out-of-bounds local marker");
            }
            Console.WriteLine($"PASS | 256 overlapping satellite moves and reverse route: {cards:N0} distinct deposits, {events:N0} notifications, local markers verified, {t.Elapsed.TotalMilliseconds:F1} ms");
            map.Reopen();f=map.f;
            Check(f.ScanArea(-4080,2191)==0&&f.Surveyed(-4080,1,2191)&&!f.Surveyed(-4080,1,2320),"survey index lost on round trip");
            Check(f.mining.cards.Count==cards,"new deposit after restoring route");
            map=new Map(484);f=map.f;
            map.Dig(-6,55,5);
            Check(f.Count("stone")==1&&f.Count("quartz_ore")==0,"hand dig leaked hidden ore");
            map.Put("stone",-6,55,5);
            f.learned.Add("prospecting");f.ScanArea(0,0);
            var quartz=f.OreAt(-6,55,5);
            Check(quartz.left==quartz.capacity-1,"modified hidden cell not accounted on first discovery");
            map.Reopen();f=map.f;
            f.learned.Add("precision_survey");f.ScanArea(0,0);
            quartz=f.OreAt(-6,55,5);
            Check(quartz.left==quartz.capacity-1&&f.mining.mapped.Count==1,"deeper resurvey changed reserve or duplicate areas");
            Check(f.Surveyed(-6,1,5)&&!f.Surveyed(-65,1,5),"removed rectangle remains visible");
        }

        static void SurveySteps()
        {
            var map=new Map(3);var f=map.f;
            const int x=-514,y=5,z=1039;
            f.learned.Add("deep_survey");f.ScanArea(-512,1075);
            Check(f.OreAt(x,y,z)==null&&map.land.Get(x,y,z)=="stone","lowland iridium hidden");
            Check(map.land.CanExcavate(x,y,z,true)!=null,"deep chart cannot strip protected iridium");
            map.Reopen();f=map.f;
            Check(f.ScanArea(-512,1075)==0&&f.OreAt(x,y,z)==null,"reloading bypassed precision");
            f.learned.Add("precision_survey");f.ScanArea(-512,1075);
            Check(f.OreAt(x,y,z)?.ore=="iridium_ore"&&map.land.Get(x,y,z)=="iridium_ore","iridium visible after precision");
            Check(map.land.CanExcavate(x,y,z,false)!=null,"ore recovery requires consent");
            Ok(map.land.CanExcavate(x,y,z,true));
            // Simulate a V2 ledger from before the tier fix. Do not evict an
            // already commissioned station or grant another copy on upgrade.
            map.Dig(x,y+1,z);map.Dig(x+1,y+1,z);
            map.Install("generator",x+1,y+1,z);map.Install("miner",x,y+1,z);
            var old=f.OreAt(x,y,z);int oldStock=old.left;
            f.learned.Remove("precision_survey");
            var area=f.mining.mapped.Find(a=>a.x==-512&&a.z==1075);
            area.depth=58;area.radius=40;
            map.Reopen();f=map.f;Tick(f,26);
            var kept=f.OreAt(x,y,z);
            Check(f.ScanLevel==2&&kept!=null&&kept.drills==1&&kept.left==oldStock-2&&f.Count(kept.ore)==2,"retained V2 rig stopped");
            f.learned.Add("precision_survey");f.ScanArea(-512,1075);
            Check(f.OreAt(x,y,z)==kept&&kept.left+f.Count(kept.ore)==oldStock,"existing V2 station recharted or replenished");
            map=new Map(0);f=map.f;
            f.learned.Add("deep_survey");f.ScanArea(-768,62);
            Check(map.land.Get(-770,11,29)=="uranium_ore"&&f.Surveyed(-770,11,29),"charted uranium toe");
            Ok(map.land.CanExcavate(-770,11,29,true));
            Check(map.land.CanExcavate(-770,11,29,false)!=null,"charted edge ore requires consent");
            Check(!f.Surveyed(-770,10,29)&&map.land.CanExcavate(-770,10,29,true)!=null,"adjacent uncharted rock protected");
            map.Reopen();Ok(map.land.CanExcavate(-770,11,29,true));
            Console.WriteLine("PASS | precision-gated iridium, retained earlier V2 rig, full uranium body surveyed, adjacent rock protected");
        }

        static void Stress(int areas)
        {
            var map=new Map(88371);
            var f=map.f;var g=map.land;
            f.learned.Add("satellite_survey");f.space.satellites=1;
            int targetX=-99900,targetZ=99800;
            int rev=f.RevisionMining;
            long memoryBefore=GC.GetTotalMemory(true);
            var clock=Stopwatch.StartNew();
            for(int i=0;i<areas;i++)
            {
                targetX=-99100+304*(i%64);targetZ=99600-304*(i/64);
                int n=f.ScanArea(targetX,targetZ);
                Check(n>0&&f.RevisionMining>rev,"new remote map needs a revision");
                rev=f.RevisionMining;
                Check(f.ScanArea(targetX,targetZ)==0&&f.RevisionMining==rev,"duplicate scan must be idempotent");
            }
            double elapsed=clock.Elapsed.TotalMilliseconds;
            long memory=GC.GetTotalMemory(true)-memoryBefore;
            Console.WriteLine($"STRESS | {areas} remote scans x 2, areas={f.mining.mapped.Count:N0}, cards={f.mining.cards.Count:N0}, scan={elapsed:F1} ms, managed growth={memory/1048576.0:F1} MiB");
            int before=f.mining.cards.Count;
            clock.Restart();
            for(int i=0;i<2000;i++)f.ScanArea(targetX,targetZ);
            Check(f.mining.cards.Count==before&&f.RevisionMining==rev,"repeated remote scans duplicated cards");
            Console.WriteLine($"STRESS | 2000 identical re-scans {clock.Elapsed.TotalMilliseconds:F1} ms");
            int count=0;
            clock.Restart();
            for(int j=-92;j<=92;j++)for(int i=-128;i<=128;i++)
            {
                int x=targetX+i,z=targetZ+j;
                string id=g.Get(x,g.Top(x,z,255),z);
                if(Catalog.IsOre(id))count++;
            }
            Console.WriteLine($"STRESS | 257 x 185 surface raster calls {clock.Elapsed.TotalMilliseconds:F1} ms, ore samples={count}");
            clock.Restart();
            int probed=0;
            for(int dz=-3;dz<3;dz++)for(int y=1;y<=64;y++)for(int dx=-41;dx<41;dx++)
                if(f.Surveyed(targetX+dx,y,targetZ+dz))probed++;
            Check(probed==6*64*82,"remote survey missing cells");
            Console.WriteLine($"STRESS | six 82 x 64 section coverage passes {clock.Elapsed.TotalMilliseconds:F1} ms");
            clock.Restart();
            long nearest=0;
            foreach(string kind in Catalog.OreKinds)
            {
                long best=long.MaxValue;
                foreach(var b in f.mining.cards)
                {
                    if(b.ore!=kind||b.left<=0)continue;
                    long dx=b.x-targetX,dz=b.z-targetZ;
                    best=Math.Min(best,dx*dx+dz*dz);
                }
                if(best<long.MaxValue)nearest+=best;
            }
            Console.WriteLine($"STRESS | 19 unindexed nearest-kind passes {clock.Elapsed.TotalMilliseconds:F1} ms, checksum={nearest}");
            clock.Restart();
            long indexed=0;
            foreach(string kind in Catalog.OreKinds)
            {
                long best=long.MaxValue;
                foreach(var b in f.Deposits(kind))
                {
                    if(b.left<=0)continue;
                    long dx=b.x-targetX,dz=b.z-targetZ;
                    best=Math.Min(best,dx*dx+dz*dz);
                }
                if(best<long.MaxValue)indexed+=best;
            }
            Check(indexed==nearest,"indexed nearest target diverges");
            Console.WriteLine($"STRESS | 19 indexed nearest-kind passes {clock.Elapsed.TotalMilliseconds:F1} ms");
            clock.Restart();
            var local=new List<OreBody>();
            for(int i=0;i<100;i++)f.LocalDeposits(targetX-128,targetX+128,targetZ-92,targetZ+92,local);
            Console.WriteLine($"STRESS | 100 remote marker queries {clock.Elapsed.TotalMilliseconds:F1} ms, markers={local.Count}");
            foreach(string ore in Catalog.OreKinds)f.Dispatch(ore);
            clock.Restart();Tick(f,100);
            Console.WriteLine($"STRESS | 100 ticks with 19 dispatch rules {clock.Elapsed.TotalMilliseconds:F1} ms");
            clock.Restart();var json=JsonSerializer.SerializeToUtf8Bytes(f,Storage);
            double saveTime=clock.Elapsed.TotalMilliseconds;
            clock.Restart();var back=JsonSerializer.Deserialize<Factory>(json,Storage);back.AfterLoad();
            var after=new VoxelTerrain(map.seed,new List<BlockEdit>(),back);
            double reloadTime=clock.Elapsed.TotalMilliseconds;
            Check(back.mining.cards.Count==before&&back.ScanArea(targetX,targetZ)==0,"far map changed across reload");
            for(int i=0;i<before;i+=113)
            {
                var b=f.mining.cards[i];var c=back.OreAt(b.x,b.y,b.z);
                Check(c!=null&&c.ore==b.ore&&b.left==c.left&&after.Get(b.x,b.y,b.z)==b.ore,"indexed remote mineral mismatch");
            }
            Console.WriteLine($"STRESS | public-field JSON {json.Length/1048576.0:F1} MiB, serialize {saveTime:F1} ms, restore and reindex {reloadTime:F1} ms");
        }
        static void Main(string[] args)
        {
            Refill();Platform();SurveySteps();Excavate();PairAndRollback();Legacy();Coverage();Section();Protected();Lowlands();Overlap();
            Stress(Array.IndexOf(args,"--large")>=0?256:64);
            Console.WriteLine($"PASS | {checks:N0} audit checks. OBSERVE lines are diagnostics, not acceptance criteria.");
        }
    }
}
#endif
