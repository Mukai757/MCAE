using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using FullPower;

internal static partial class Program {
    static string Flat(int x,int y,int z)=>y==64?"stone":"air";
    static bool Pad(int x,int y,int z)=>y==64;

    static void Layouts(){
        var f=New();
        var host=Plant(f,"high_furnace");
        var bench=Install(f,"assembler",3);
        var src=Drive(f,5);
        var pipe=Install(f,"fluid_port",7);
        foreach(var def in Catalog.Items)f.Add(def.id,350);
        Ok(f.FitCoils(host));Ok(f.FitCoils(host));
        Ok(f.TogglePattern(host,"steel_ingot"));Ok(f.SetCard(host.unit.input,src.uid));
        Ok(f.SetCard(pipe,src.uid));Ok(f.ConfigurePort(pipe,"steam",true,37));
        Ok(f.ConfigureFlux(host.unit.receiver,"火线"));
        Ok(f.SelectProcess(host,"steel_ingot",37));
        Ok(f.InstallCell(src.uid,"cell_4k"));
        Ok(f.PutRule(src.uid,"coal",false,9,45,3));Ok(f.Transfer(src.uid,"iron_ingot",false,15));
        Ok(f.Upgrade(bench,9,4));Ok(f.InstallPart(bench,"augment_speed"));
        Ok(f.InstallPart(bench,"augment_parallel"));
        Ok(f.SetPowerPriority(bench,2));Ok(f.SetPatternPriority(bench,2));
        Ok(f.TogglePattern(bench,"plate"));Ok(f.PreferPattern(bench,"plate"));
        Ok(f.SetBayRecipe(bench,0,"wire"));Ok(f.SetBayRecipe(bench,6,"plate"));Ok(f.SetBayRecipe(bench,8,"-"));
        Ok(f.Toggle(bench));bench.progress=.7f;
        Ok(f.CaptureLayout(new List<Machine>{host.unit.input,bench,pipe,src.drive},-1,0,"test",out var plan));
        Assert(plan.tiles.Count==Factory.Shape(host).cells.Count+4,"selecting only hatch includes entire host");
        var budget=new Dictionary<string,int>();
        f.LayoutCost(plan,budget);
        Assert(budget["assembler"]==9&&budget["frame_hardened"]==9&&budget["ae_card"]==2&&
            budget["rack_chip"]==f.ControlCost(9)&&budget["augment_speed"]==9&&budget["augment_parallel"]==1&&budget["pattern"]==2,
            "blueprint includes physical parts and current control prices");
        var contents=JsonSerializer.Serialize(plan,fields);
        plan=JsonSerializer.Deserialize<Stamp>(contents,fields);
        for(int rot=0;rot<4;rot++){
            int start=80+rot*15;
            foreach(var p in budget)f.Add(p.Key,p.Value);
            var before=Catalog.Items.ToDictionary(it=>it.id,it=>f.Count(it.id));
            Ok(f.BuildLayout(plan,start,65,0,rot,Flat,Pad));
            foreach(var pair in before){
                budget.TryGetValue(pair.Key,out int cost);
                Assert(f.Count(pair.Key)==pair.Value-cost,"layout charge "+pair.Key);
            }
            Machine Find(string id){
                var pos=plan.tiles.First(c=>c.id==id).Position(start,65,0,rot);
                return f.At(pos.x,pos.y,pos.z);
            }
            var h=Find("high_furnace");var b=Find("assembler");var p2=Find("fluid_port");
            var target=f.Subnet(Find("me_drive").uid);
            Assert(h.unit.formed&&h.unit.heat==5400&&h.unit.input.unit.card==target.uid&&h.unit.output.unit.card==0&&
                Factory.Channel(h.unit.receiver)=="火线"&&h.target==37&&h.patterns.Contains("steel_ingot"),"multiblock and cards");
            Assert(b.grade==4&&b.Stations==9&&b.bays.Count==8&&b.priority==2&&b.BayRecipe(0)=="wire"&&
                b.BayRecipe(6)=="plate"&&b.BayRecipe(8)=="-"&&b.patternPriority==2&&b.preferredPattern=="plate"&&
                b.progress==0&&!b.enabled&&b.made==0,"nine independent bays, no progress copied");
            Assert(target!=src&&target.Used==0&&target.Capacity==5120&&target.rules.Count==1&&
                !target.rules[0].enabled&&src.rules[0].enabled&&src.Used==15&&p2.unit.card==target.uid&&
                p2.unit.exporting&&p2.unit.flowRate==37&&p2.unit.port==1,"fresh drive with local references");
        }
        var total=f.machines.Count;var uid=f.nextUid;var drives=f.subnets.Count;
        var stocks=Catalog.Items.ToDictionary(it=>it.id,it=>f.Count(it.id));
        void Unchanged(){
            Assert(total==f.machines.Count&&f.nextUid==uid&&f.subnets.Count==drives&&f.subnets.All(n=>n.drive!=null),"transaction rollback");
            foreach(var p in stocks)Assert(f.Count(p.Key)==p.Value,"failed blueprint stock "+p.Key);
        }
        Reject(f.BuildLayout(plan,150,65,0,0,(x,y,z)=>x==151&&y==66&&z==1?"leaves":Flat(x,y,z),Pad));
        Unchanged();
        var faulty=JsonSerializer.Deserialize<Stamp>(contents,fields);
        faulty.tiles.First(t=>t.id=="assembler").preferred="wire";
        Reject(f.BuildLayout(faulty,150,65,0,0,Flat,Pad));Unchanged();
        Assert(!f.ReservedCell(151,66,1)&&f.At(151,65,0)==null,"no ghost clearance");
        var incomplete=JsonSerializer.Deserialize<Stamp>(contents,fields);
        incomplete.tiles.Remove(incomplete.tiles.First(t=>t.id=="casing"));
        Reject(f.BuildLayout(incomplete,150,65,0,0,Flat,Pad));Unchanged();
        Ok(f.CaptureLayout(new List<Machine>{pipe},7,0,"port",out var portPlan));
        Assert(portPlan.tiles.Single().link==src.uid,"external reference marked");
        Ok(f.BuildLayout(portPlan,187,65,0,0,Flat,Pad));
        Assert(f.At(187,65,0).unit.card==src.uid,"existing network remains isolated");
        portPlan.tiles[0].card=9999999;
        Reject(f.BuildLayout(portPlan,188,65,0,0,Flat,Pad));
        Assert(f.At(188,65,0)==null,"no fallback to main if referenced network missing");
        var legacy=new Stamp{tiles=new List<PlanTile>{new PlanTile{id="assembler",recipe="plate",target=61,patterns=new List<string>{"plate"}}}};
        Ok(f.BuildLayout(legacy,220,65,0,0,Flat,Pad));
        Assert(f.At(220,65,0).selected=="plate"&&f.At(220,65,0).target==61&&f.At(220,65,0).patterns.Count==1,"legacy plan defaults");
        var clone=Disk(f);Assert(clone.subnets.Count==drives&&clone.Formed(clone.IndustrialById(host.uid)),"rebuilt after plans");
    }
}
