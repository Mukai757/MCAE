using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace FullPower
{
    internal static class BeneficiationChecks
    {
        static void Check(bool ok,string why)
        {
            if(!ok)throw new InvalidOperationException("Ore module regression: "+why);
        }
        static void Ok(string issue)=>Check(issue==null,issue);
        static void Tick(Factory f,int n){for(int i=0;i<n;i++)f.Tick();}
        static Factory Reload(Factory f)
        {
            var fields=new DefaultJsonTypeInfoResolver();
            fields.Modifiers.Add(type=>
            {
                for(int i=type.Properties.Count-1;i>=0;i--)
                    if(!(type.Properties[i].AttributeProvider is FieldInfo field)||field.IsDefined(typeof(NonSerializedAttribute)))
                        type.Properties.RemoveAt(i);
            });
            var json=new JsonSerializerOptions{IncludeFields=true,TypeInfoResolver=fields};
            var copy=JsonSerializer.Deserialize<Factory>(JsonSerializer.Serialize(f,json),json);
            copy.AfterLoad();
            return copy;
        }
        static Factory Start(int grade,out Machine m,string ore="iron_ore")
        {
            var f=new Factory();f.Initialize(false);f.modern=true;f.InitMining(409);
            var g=new VoxelTerrain(409,new List<BlockEdit>(),f);
            foreach(string t in new[]{"prospecting","packs","frame2","frame3","frame4","beneficiation","ore_recovery"})
                f.learned.Add(t);
            f.ScanArea(0,0);
            var b=f.mining.cards.Find(v=>v.ore==ore);
            int x=b.x,y=b.y+1,z=b.z;
            g.Set(x,y,z,"air");g.Set(x+1,y,z,"air");
            Ok(f.Place("generator",x+1,y,z,0,""));Ok(f.Place("miner",x,y,z,0,""));
            m=f.At(x,y,z);
            Check(m.ore==ore,"drilling target");
            m.dispatch.demand=false;
            for(int i=1;i<=grade;i++)f.Add(Factory.Kits[i],1);
            Ok(f.Upgrade(m,1,grade));
            f.Add(Factory.Separator,1);f.Add(Factory.Recovery,1);
            return f;
        }
        static void Standard()
        {
            var f=Start(2,out var m);
            int initial=m.seam.left;
            Check(f.ModulePower(m,12,0)==12,"base power");
            Ok(f.InstallPart(m,Factory.Separator));
            Check(f.ModulePower(m,12,0)==18&&f.InstallPart(m,Factory.Separator)!=null,"separator power and singleton");
            Ok(f.InstallPart(m,Factory.Recovery));
            Check(f.ModulePower(m,12,0)==36&&f.Count(Factory.Recovery)==0&&f.Count(Factory.Separator)==0,"recovery power and cost");
            Tick(f,175);
            Check(m.separatorProgress==7&&m.recoveryHalves==1&&m.recoveryMade==3,"seven raw units");
            Ok(f.RemovePart(m,0));
            Check(!f.QuoteUpgrade(m,1,1).ready,"cannot downgrade recovery rig");
            Tick(f,25);
            Check(m.separatorProgress==7&&f.Count("nickel_ingot")==0,"unplug freezes separation");
            Ok(f.InstallPart(m,Factory.Separator));
            Tick(f,12);
            f=Reload(f);m=f.At(m.x,m.y,m.z);
            Tick(f,13);
            Check(f.Count("iron_ore")==9&&m.seam.left==initial-9&&f.Count("iron_ingot")==4&&f.Count("nickel_ingot")==1,"reload mid-batch, conservation");
            Check(m.separatorProgress==0&&m.recoveryHalves==1&&m.separatorMade==1,"fractional accounting");
            Ok(f.Remove(m.x,m.y,m.z));
            Check(f.Count(Factory.Separator)==1&&f.Count(Factory.Recovery)==1,"parts recoverable exactly once");
            var red=Start(2,out var r,"redstone_ore");
            Ok(red.InstallPart(r,Factory.Separator));Ok(red.InstallPart(r,Factory.Recovery));
            Tick(red,200);
            Check(red.Count("redstone_ore")==8&&red.Count("redstone")==12&&red.Count("quartz")==1,"1.5x equivalent for three dust per ore");
        }
        static void Boundary()
        {
            var f=Start(4,out var m);
            f.learned.Add("full_recovery");
            Ok(f.InstallPart(m,Factory.Recovery));Ok(f.InstallPart(m,Factory.Separator));
            Check(f.ModulePower(m,12,0)==45&&f.RecoveryFactor(m)==2,"resonant power");
            var rule=m.dispatch;
            rule.demand=rule.includeRefined=true;rule.low=0;rule.high=1;
            m.seam.left=1;
            Tick(f,75);
            Check(f.Count("iron_ore")==1&&f.MiningLevel(rule)==1&&f.RecoveryWaiting("iron_ore")==1&&m.seam.left==0,"single-unit cap");
            Ok(f.Remove(m.x,m.y,m.z));
            f=Reload(f);Tick(f,20);
            Check(f.Count("iron_ingot")==0&&f.RecoveryWaiting("iron_ore")==1,"reserve survives removal and reload");
            f.Add("iron_ore",-1);Tick(f,20);
            Check(f.Count("iron_ingot")==1&&f.Made("iron_ingot")==1&&f.RecoveryWaiting("iron_ore")==0,"last unit credited once");
            f=Start(4,out m);
            f.learned.Add("full_recovery");f.learned.Add("extraction");
            Ok(f.InstallPart(m,Factory.Recovery));Ok(f.InstallPart(m,Factory.Separator));
            int total=m.seam.left;
            f.Add("iron_ingot",int.MaxValue);
            Tick(f,60);
            Check(f.Count("iron_ore")==0&&m.seam.left==total&&m.separatorProgress==0,"full refined output is atomic");
            f.Add("iron_ingot",-int.MaxValue);Tick(f,15);
            Check(f.Count("iron_ore")==2&&f.Count("iron_ingot")==2&&m.seam.left==total-2,"warehouse recovery");
            f.Add("nickel_ingot",int.MaxValue);Tick(f,75);
            Check(f.Count("iron_ore")==6&&f.Count("iron_ingot")==6&&m.seam.left==total-6&&m.separatorProgress==6,"companion overflow rollback");
            f.Add("nickel_ingot",-1);Tick(f,25);
            Check(f.Count("iron_ore")==8&&m.seam.left==total-8&&m.separatorProgress==0&&m.separatorMade==1,"resumed award once");
        }
        static void Restrictions()
        {
            var legacy=new Factory();legacy.Initialize(true);
            Ok(legacy.Place("miner",0,64,0,0,"iron_ore"));
            var old=legacy.At(0,64,0);
            Ok(legacy.Upgrade(old,1,4));
            Check(legacy.InstallPart(old,Factory.Separator)!=null&&legacy.InstallPart(old,Factory.Recovery)!=null,"legacy disabled");
            var f=Start(1,out var m);
            Check(f.InstallPart(m,Factory.Recovery)!=null,"minimum grade");
            Check(!Factory.AllowedPart(new Machine{id="furnace"},Factory.Recovery)&&!Factory.AllowedPart(new Machine{id="assembler"},Factory.Separator),"machine type");
            var common=new HashSet<string>{"iron_ingot","copper_ingot","nickel_ingot","gold_ingot","silver_ingot","tin_ingot","lead_ingot","quartz","redstone","lapis"};
            foreach(string ore in Catalog.OreKinds)
                Check(common.Contains(Factory.Companion(ore))&&Factory.Companion(ore)!=Factory.OreProduct(ore),"companion eligibility for "+ore);
        }
        internal static void Run()
        {
            Standard();Boundary();Restrictions();
            Console.WriteLine("PASS | separator, 1.5x / 2x recovery, slots, power, split-stack limits, deferred final award, legacy gate");
        }
    }
}
