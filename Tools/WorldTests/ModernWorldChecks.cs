using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace FullPower
{
    internal static class ModernWorldChecks
    {
        static void Require(bool ok,string message)
        {
            if(!ok) throw new InvalidOperationException("V2 world regression: "+message);
        }
        static void Ok(string issue) => Require(issue==null,issue);
        static void Tick(Factory f,int count)
        {
            for(int i=0;i<count;i++)f.Tick();
        }
        static JsonSerializerOptions Fields()
        {
            var resolver=new DefaultJsonTypeInfoResolver();
            resolver.Modifiers.Add(type=>{
                for(int i=type.Properties.Count-1;i>=0;i--)
                    if(!(type.Properties[i].AttributeProvider is FieldInfo field)||field.IsDefined(typeof(NonSerializedAttribute)))
                        type.Properties.RemoveAt(i);
            });
            return new JsonSerializerOptions{IncludeFields=true,TypeInfoResolver=resolver};
        }
        static readonly JsonSerializerOptions Save=Fields();
        static Factory Load(Factory f)
        {
            var bytes=JsonSerializer.SerializeToUtf8Bytes(f,Save);
            var copy=JsonSerializer.Deserialize<Factory>(bytes,Save);
            copy.AfterLoad();
            return copy;
        }
        static Factory New(int seed,out VoxelTerrain ground,List<BlockEdit> edits=null,bool classic=false)
        {
            var f=new Factory();
            f.Initialize(false,classic);
            f.modern=true;
            f.InitMining(seed);
            ground=new VoxelTerrain(seed,edits??new List<BlockEdit>(),f);
            return f;
        }
        static void Generation()
        {
            var varied=new HashSet<int>();
            for(int i=0;i<128;i++)
            {
                int seed=i==0?0:i==1?int.MaxValue:i==2?int.MinValue:unchecked(i*780239);
                var f=New(seed,out var g,null,true);
                Require(f.ModernGeology&&f.ScanLevel==0&&f.ScanDepth==8&&f.ScanRadius==16,"new ledger");
                Require(g.Get(-4,64,0)=="iron_ore"&&g.Get(4,64,0)=="copper_ore"&&g.Get(-1,64,5)=="coal_ore","surface ore access");
                Require(g.Get(-5,64,-4)=="stone"&&g.Get(-7,65,-5)=="log","tool route");
                Require(g.Get(-12,44,4)=="stone"&&g.Get(-6,55,5)=="stone","unscanned stone mask");
                Require(f.CheckMine(-12,45,4,out _)!=null&&g.CanExcavate(-12,44,4,true)==g.CanExcavate(-13,44,4,true),"no leak through preview");
                int raw=0,iron=0,copper=0,stone=0,coal=0;
                for(int x=-8;x<=8;x++)for(int z=-7;z<=7;z++)
                {
                    if(Math.Abs(x)<=2&&Math.Abs(z)<=2)Require(g.Top(x,z,255)==64,"clear centre");
                    for(int y=65;y<72;y++)if(g.Get(x,y,z)=="log")raw++;
                    string block=g.Get(x,64,z);
                    if(g.Top(x,z,255)!=64)continue;
                    if(block=="iron_ore")iron++;
                    if(block=="copper_ore")copper++;
                    if(block=="coal_ore")coal++;
                    if(block=="stone")stone++;
                }
                Require(raw>=9&&stone>=16&&iron>=12&&copper>=12&&coal>=10,$"spawn {raw}, {stone}, {iron}, {copper}, {coal}");
                f.learned.Add("prospecting");f.ScanArea(0,0);
                Require(f.ScanLevel==1&&f.ScanRadius==24&&f.ScanDepth==32,"level 1");
                foreach(var ore in new[]{"tin_ore","quartz_ore","redstone_ore","nickel_ore","gold_ore","silver_ore"})
                    Require(f.mining.cards.Exists(b=>b.ore==ore),"first scan "+ore);
                Require(g.Get(-12,44,4)=="nickel_ore"&&g.Get(-6,55,5)=="quartz_ore","exposed scan");
                foreach(var b in f.mining.cards)
                {
                    Require(Math.Abs(b.x)+b.rx<=24&&Math.Abs(b.z)+b.rz<=24,"horizontal sensor bounds");
                    Require(g.Land(b.x,b.z)-b.y+b.depth-1<=32,"depth sensor bounds");
                }
                f.learned.Add("deep_survey");f.ScanArea(0,0);
                Require(f.ScanLevel==2&&f.mining.cards.Exists(b=>b.ore=="diamond_ore"),"diamond reachable before precision "+seed);
                f.learned.Add("precision_survey");f.ScanArea(0,0);
                Require(f.ScanLevel==3&&f.ScanDepth==255,"precision survey");
                var kinds=new HashSet<string>();
                var tiles=new HashSet<(int,int,int)>();
                int fingerprint=0;
                foreach(var b in f.mining.cards)
                {
                    Require(g.Get(b.x,b.y,b.z)==b.ore,"registered centre");
                    Require(b.slots>=2&&b.slots<=4&&b.capacity==b.left,"fresh reserve");
                    if(b.Rich)kinds.Add(b.ore);
                    for(int x=b.x-b.rx;x<=b.x+b.rx;x++)
                    for(int y=b.y;y>b.y-b.depth;y--)
                    for(int z=b.z-b.rz;z<=b.z+b.rz;z++)if(b.Contains(x,y,z))
                        Require(tiles.Add((x,y,z))&&g.Get(x,y,z)==b.ore,"nonoverlap "+seed);
                    fingerprint=unchecked(fingerprint*31+b.y+(b.x^b.z)+b.capacity);
                }
                Require(kinds.Count==19,"all rich seams");
                varied.Add(fingerprint);
                f.learned.Add("satellite_survey");
                Require(f.ScanLevel==3,"satellite required");
                f.space.satellites=1;Require(f.ScanLevel==4&&f.ScanRadius==128,"satellite access");
                Require(f.ScanArea(0,0)>0&&f.ScanArea(0,0)==0,"discover once");
            }
            Require(varied.Count==128,"seed variation");
            var legacy=new Factory();legacy.Initialize(false);
            legacy=Load(legacy);
            var old=new VoxelTerrain(3377,new List<BlockEdit>(),legacy);
            Require(!legacy.ModernGeology&&old.Get(9,64,-12)=="platinum_ore","legacy map retained");
            Ok(legacy.Place("miner",9,65,-12,0,"platinum_ore"));
        }
        static void Extraction()
        {
            var edits=new List<BlockEdit>();
            var f=New(411,out var g,edits);
            var iron=f.OreAt(-4,64,0);
            int total=iron.left;
            Require(g.Get(-1,64,0)=="grass"&&f.CheckMine(-1,65,0,out string adjacent)==null&&adjacent=="iron_ore","off-axis 3x3 start");
            Ok(f.Gather(g.Get(-4,64,0)));
            g.Set(-4,64,0,"air");
            Require(iron.left==total-1,"hand mining debits ore");
            f.Add("iron_ore",-1);g.Set(-4,64,0,"iron_ore");
            Require(iron.left==total-1&&f.CheckMine(-4,65,0,out _)!=null,"replaced ore cannot act as seam");
            g.Set(-4,64,0,"air");g.Set(-4,64,0,"stone");
            Require(iron.left==total-1,"no second deduction");
            Ok(f.Place("generator",-3,65,0,0,""));
            Ok(f.Place("miner",-4,65,0,0,"iridium_ore"));
            Ok(f.Place("miner",-2,65,0,0,""));
            Require(f.At(-4,65,0).ore=="iron_ore"&&f.At(-2,65,0).seam==iron&&iron.drills==2,"real 3x3 lock");
            Require(f.CheckMine(-5,65,0,out _)!=null,"drill slots");
            Tick(f,11);
            var restored=Load(f);
            var replay=new VoxelTerrain(411,edits,restored);
            Tick(f,43);Tick(restored,43);
            Require(f.Count("iron_ore")==4&&restored.Count("iron_ore")==4,"paired drill + mid-cycle load");
            Require(restored.OreAt(-4,64,0).left==total-5&&restored.OreAt(-4,64,0).drills==2,"shared balance after load");
            Require(replay.Get(-4,64,0)=="stone","sparse edits reload");
            iron.left=3;f.learned.Add("extraction");Tick(f,100);
            Require(f.Count("iron_ore")==7&&iron.left==0&&g.Get(-5,64,0)=="stone","last three units exactly once");
            Ok(f.Remove(-2,65,0));
            Require(f.Place("miner",-2,65,0,0,"iron_ore")!=null,"exhaustion survives rebuild");
            var other=New(411,out var independent);
            Require(independent.Get(-5,64,0)=="iron_ore"&&other.OreAt(-4,64,0).left==total,"world isolation");
            g.Set(-12,44,4,"air");
            f.learned.Add("prospecting");f.ScanArea(0,0);
            var nickel=f.OreAt(-12,44,4);
            Require(nickel.left==nickel.capacity-1&&g.Get(-12,44,4)=="air","pre-discovery excavation debited once");
            f.ScanArea(0,0);
            Require(nickel.left==nickel.capacity-1,"no repeat debit");
        }
        static void Shaft()
        {
            var f=New(1450,out var ground);
            Require(ground.Get(3,14,-3)=="stone","ore hidden in section");
            ground.Set(3,15,-3,"air");
            Require(f.CheckMine(3,15,-3,out _ )!=null,"construction does not reveal ore");
            Require(ground.CanExcavate(3,14,-3,true)!=null,"excavation protected");
            f.learned.Add("deep_survey");f.ScanArea(0,0);
            var diamond=f.OreAt(3,14,-3);
            Require(diamond!=null&&diamond.ore=="diamond_ore"&&ground.Get(3,14,-3)==diamond.ore,"deep reveal");
            Require(ground.CanExcavate(3,14,-3,false)!=null,"known ore protected by default");
            Ok(ground.CanExcavate(3,14,-3,true));
            ground.Set(4,15,-3,"air");
            Ok(f.Place("miner",3,15,-3,0,""));
            Ok(f.Place("generator",4,15,-3,0,""));
            Tick(f,26);
            Require(f.DeepMade("diamond_ore")==2&&diamond.left==diamond.capacity-2,"rich production accounts for bonus");
            // The hard inventory cap must still protect a mine in continuous mode.
            var rule=f.Dispatch("diamond_ore");
            Require(rule.demand&&rule.includeRefined&&rule.high==32,"finite defaults");
            f.Add("diamond",30);
            Tick(f,35);
            Require(rule.paused&&f.MiningLevel(rule)==32&&diamond.left==diamond.capacity-2,"refined stock stops drilling");
            rule.includeRefined=false;
            Require(f.MiningLevel(rule)==2,"raw-only filter excludes finished stock");
            rule.demand=false;
            f.Add("diamond_ore",int.MaxValue);
            Tick(f,35);
            Require(diamond.left==diamond.capacity-2,"full warehouse cannot consume ore");
            f.Add("diamond_ore",-2);Tick(f,3);
            Require(diamond.left==diamond.capacity-4,"full warehouse recovery");
        }
        static void Handover()
        {
            var f=New(512,out var terrain);
            f.learned.Add("deep_survey");
            Ok(f.Place("miner",-4,65,0,0,""));
            Ok(f.Place("generator",-3,65,0,0,""));
            Ok(f.Place("miner",-13,65,3,0,""));
            var rule=f.Dispatch("iron_ore");
            var a=f.OreAt(-4,64,0);var b=f.OreAt(-13,64,3);
            Ok(f.ToggleStandby(b));
            a.left=4;Tick(f,12);
            Require(b.standby&&rule.preferred&&b.left==b.capacity,"unpowered reserve held");
            f.Add("generator",1);Ok(f.Place("generator",-12,65,3,0,""));
            Tick(f,65);
            Require(!b.standby&&!rule.preferred&&b.left<b.capacity,"powered takeover");
            rule.low=2;rule.high=7;rule.demand=true;
            f.learned.Add("extraction");Tick(f,175);
            Require(f.Count("iron_ore")==7&&rule.paused,"demand high watermark");
            f.Add("iron_ore",-2); Tick(f,60);
            Require(f.Count("iron_ore")==5,"hysteresis");
            f.Add("iron_ore",-3); Tick(f,125);
            Require(f.Count("iron_ore")==7,"demand restart");
            var spare=New(980,out var site);
            spare.learned.Add("precision_survey");
            Ok(spare.Place("miner",-4,65,0,0,""));
            Ok(spare.Place("generator",-3,65,0,0,""));
            var policy=spare.Dispatch("iron_ore");
            policy.autoBuild=policy.autoSwitch=true;
            spare.Add("generator",1);Ok(spare.HoldKit(policy,false));
            Require(spare.Count("generator")==0&&spare.Count("miner")==0&&policy.kits==1,"kit reservation");
            spare.OreAt(-4,64,0).left=1;
            Tick(spare,60);
            Require(policy.kits==0&&spare.Built("miner")==2&&spare.Built("generator")==2,"auto deployment");
            Require(spare.OreAt(-13,64,3).left<spare.OreAt(-13,64,3).capacity,"fresh station producing");
            Require(spare.Count("miner")==0&&spare.Count("generator")==0,"kit charged exactly");
            var outage=New(307,out var deposit);
            outage.learned.Add("deep_survey");
            Ok(outage.Place("miner",-4,65,0,0,""));
            Ok(outage.Place("miner",-13,65,3,0,""));
            Ok(outage.Place("generator",-12,65,3,0,""));
            var waiting=outage.OreAt(-13,64,3);
            Ok(outage.ToggleStandby(waiting));
            Tick(outage,80);
            Require(waiting.standby,"brief brownouts do not move a station");
            var load=Load(outage);
            var fresh=new VoxelTerrain(307,new List<BlockEdit>(),load);
            Tick(load,110);
            Require(!load.OreAt(-13,64,3).standby&&load.Count("iron_ore")>0,"sustained blackout switches to standby across reload");
            var blocked=New(741,out var terrain2);
            blocked.learned.Add("precision_survey");
            Ok(blocked.Place("miner",-4,65,0,0,""));
            Ok(blocked.Place("generator",-3,65,0,0,""));
            blocked.Add("generator",1);
            var rule2=blocked.Dispatch("iron_ore");
            rule2.autoBuild=rule2.autoSwitch=true;
            Ok(blocked.HoldKit(rule2,false));
            for(int i=-2;i<=2;i++)for(int j=-2;j<=2;j++)terrain2.Set(-13+i,65,3+j,"stone");
            blocked.OreAt(-4,64,0).left=1;
            Tick(blocked,75);
            Require(blocked.Built("miner")==1&&rule2.kits==1,"obstructed site keeps kit");
            Ok(blocked.HoldKit(rule2,true));
            Require(blocked.Count("miner")==1&&blocked.Count("generator")==1,"refund exactly once");
        }
        static void ResearchRoute()
        {
            // No stock injection or research bypass here. Install the industrial
            // starter bundle, then obtain every survey cost from the actual terrain.
            var f=New(46034101,out var g);
            void Install(string id,int x,int z)
            {
                Require(g.Get(x,65,z)=="air"&&g.Get(x,64,z)!="air","clear start");
                Ok(f.Place(id,x,65,z,0,g.Get(x,64,z)));
            }
            void Collect(string ore,int amount)
            {
                var b=f.mining.cards.Find(v=>v.ore==ore);
                Require(b!=null,"accessible before research "+ore);
                int original=b.left;
                int need=amount;
                for(int y=b.y;y>b.y-b.depth&&need>0;y--)
                for(int x=b.x-b.rx;x<=b.x+b.rx&&need>0;x++)
                for(int z=b.z-b.rz;z<=b.z+b.rz&&need>0;z++)
                {
                    if(!b.Contains(x,y,z)||g.Get(x,y,z)!=ore)continue;
                    Ok(f.Gather(ore));
                    g.Set(x,y,z,"air");
                    need--;
                }
                Require(need==0&&b.left==original-amount,"manual debit "+ore);
            }
            void Research(string name)
            {
                Ok(f.StartResearch(name)); Tick(f,Catalog.Tech(name).seconds*10+2);
                Require(f.HasTech(name),"research "+name);
            }
            Install("generator",0,0);
            Install("miner",-4,0);Install("miner",4,0);
            for(int x=-3;x<=3;x++)if(x!=0)Install("cable",x,0);
            Tick(f,350);
            Ok(f.Hand("iron_ingot",12)); Ok(f.Hand("copper_ingot",10));
            Ok(f.Hand("wire",6));
            Research("prospecting"); f.ScanArea(0,0);
            Collect("tin_ore",9);Collect("nickel_ore",4);Collect("quartz_ore",6);
            Collect("redstone_ore",3);Collect("coal_ore",2);Collect("gold_ore",2);
            Ok(f.Hand("tin_ingot",9)); Ok(f.Hand("nickel_ingot",4)); Ok(f.Hand("quartz",6));
            Ok(f.Hand("redstone",3)); Ok(f.Hand("coal",2)); Ok(f.Hand("gold_ingot",2));
            Ok(f.Hand("plate"));Ok(f.Hand("motor"));Research("automation");
            Ok(f.Hand("circuit",4));Research("parallel");Research("metallurgy");
            Research("deep_survey");f.ScanArea(0,0);
            Collect("diamond_ore",1);
            Install("furnace",1,1);
            Ok(f.SetRecipe(f.At(1,65,1),"diamond"));
            Ok(f.Hand("assembler"));Install("assembler",0,1);
            var line=f.At(0,65,1);
            Ok(f.SetRecipe(line,"alloy"));Tick(f,62);
            Ok(f.SetRecipe(line,"processor"));Tick(f,60);
            Research("precision_survey");f.ScanArea(0,0);
            Require(f.ScanLevel==3&&f.mining.cards.Exists(b=>b.ore=="iridium_ore"),"starter to iridium");
            Require(f.CanResearch("satellite_survey")!=null,"satellites require actual deployment");
            Console.WriteLine("PASS | industrial starter to precision survey without free inventory or technologies | "+f.ticks+" ticks");
        }
        internal static void Run()
        {
            Generation();Extraction();Shaft();Handover();ResearchRoute();
            Console.WriteLine("PASS | V2 128 seeds | 19 ores | height and fog | hand and paired drills | reload | depletion | dispatch and kits");
        }
    }
}
