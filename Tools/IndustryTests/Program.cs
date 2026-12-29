using System;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using FullPower;

// Component tests seed materials explicitly. CampaignTests separately plays the full economy.
internal static partial class Program {
    static int checks;
    static void Assert(bool ok, string label) {
        ++checks;
        if(!ok)throw new InvalidOperationException(label);
    }
    static void Ok(string issue)=>Assert(issue==null,issue??"");
    static void Reject(string issue)=>Assert(!string.IsNullOrEmpty(issue),"expected command rejection");
    static Factory New() {
        var f=new Factory {modern=true}; f.Initialize(false); f.modern=true;
        f.learned.AddRange(Catalog.Techs.Select(t=>t.id));
        f.InitMining(418);
        return f;
    }
    static readonly JsonSerializerOptions fields=Serializer();
    static JsonSerializerOptions Serializer(){
        var r=new DefaultJsonTypeInfoResolver();
        r.Modifiers.Add(t=>{
            for(int i=t.Properties.Count-1;i>=0;i--)
                if(t.Properties[i].AttributeProvider is not FieldInfo f||f.IsDefined(typeof(NonSerializedAttribute)))
                    t.Properties.RemoveAt(i);
        });
        return new JsonSerializerOptions { IncludeFields=true,TypeInfoResolver=r };
    }
    static Factory Disk(Factory f){
        string json=JsonSerializer.Serialize(f,fields);
        var clone=JsonSerializer.Deserialize<Factory>(json,fields);
        clone.AfterLoad();
        Assert(clone.machines.Count==f.machines.Count,"restored device count");
        Assert(clone.plantUnits.Count==f.plantUnits.Count&&clone.plantUnits.All(u=>clone.IndustrialById(u.uid)?.unit==u),"rebuilt industrial index");
        Assert(clone.subnets.All(n=>n.drive?.uid==n.uid),"rebuilt drive index");
        return clone;
    }
    static Machine Install(Factory f,string id,int x,int z=0,int y=65,int rot=0){
        f.Add(id,1);Ok(f.Place(id,x,y,z,rot,""));return f.At(x,y,z);
    }
    static Machine Plant(Factory f,string id,int x=0,int z=0,int rot=0){
        var m=Install(f,id,x,z,65,rot);
        foreach(var c in f.PlanStructure(m).cost)f.Add(c.id,c.count);
        Ok(f.AssembleStructure(m));
        Assert(f.Formed(m),id+" should be formed");
        return m;
    }
    static void Power(Factory f,int x,int z,int count=4){
        using(f.Batch())for(int i=0;i<count;i++)Install(f,"generator",x,z-i);
    }
    static StorageNetwork Drive(Factory f,int x=40){
        var m=Install(f,"me_drive",x);
        Power(f,x,-1,1);
        f.Add("cell_1k",1);Ok(f.InstallCell(m.uid,"cell_1k"));
        var subnet=f.Subnet(m.uid);
        Assert(subnet.Online&&subnet.Free==1024,"1K drive");
        return subnet;
    }
    static void Tick(Factory f,int steps=1){while(steps-->0)f.Tick();}
    static void Shell(){
        foreach(var id in Catalog.Items.Where(a=>Factory.Multi(a.id)).Select(a=>a.id))for(int rotation=0;rotation<4;rotation++){
            var f=New();
            var m=Install(f,id,0,0,65,rotation);
            var plan=f.PlanStructure(m);
            Assert(plan.cost.Count>=4&&!plan.ready,"missing shell");
            foreach(var c in plan.cost)f.Add(c.id,c.count);
            Assert(!f.PlanStructure(m,null,(x,y,z)=>z!=0).ready,"unsupported base");
            var empty=plan.clearance.First();
            Assert(!f.PlanStructure(m,(x,y,z)=>x==empty.x&&y==empty.y&&z==empty.z?"blocked":null).ready,"internal clearance");
            var pillar=Install(f,"cable",empty.x,empty.z,empty.y);
            Reject(f.AssembleStructure(m));
            Assert(f.machines.Count==2,"assembly must not partially spend");
            Ok(f.Remove(pillar.x,pillar.y,pillar.z));
            var free=plan.missing[1];
            Ok(f.Place(free.id,free.x,free.y,free.z,0,""));
            Ok(f.AssembleStructure(m));
            Assert(f.machines.Count==plan.cells.Count+1&&plan.cost.All(s=>f.Count(s.id)==0),"adopt shell");
            Assert(f.ReservedCell(empty.x,empty.y,empty.z),"assembly reserves interior");
            Reject(f.Place("cable",empty.x,empty.y,empty.z,0,""));
            Reject(f.Rotate(m));Reject(f.Remove(m.x,m.y,m.z));
            Reject(f.Remove(free.x,free.y,free.z));
            Assert(Factory.Channel(m.unit.receiver)==Factory.MainFlux,"default energy channel");
            int uid=m.uid;
            f=Disk(f);m=f.IndustrialById(uid);
            Assert(f.Formed(m)&&f.OwnerOf(m.unit.input)==m&&f.OwnerOf(m.unit.output)==m,"structure restore");
            f.Add("casing",int.MaxValue);
            Reject(f.UnbuildStructure(m));
            Assert(f.Formed(m)&&f.machines.Count==plan.cells.Count+1,"failed return is atomic");
            f.Add("casing",-int.MaxValue);
            Ok(f.UnbuildStructure(m));
            Assert(!f.ReservedCell(empty.x,empty.y,empty.z)&&f.machines.Count==1&&plan.cost.All(s=>f.Count(s.id)==s.count),"reclaim all parts");
            Ok(f.Rotate(m));Ok(f.Remove(0,65,0));
        }
        var high=New();var pad=Install(high,"reactor",0,0,254);
        Assert(high.PlanStructure(pad).conflicts>0,"world height");
    }
    static void Networks(){
        var f=New();var a=Drive(f);var b=Drive(f,45);
        Ok(f.RenameNet(a.uid,"熔炼"));Reject(f.RenameNet(b.uid," 熔炼 "));Reject(f.RenameNet(a.uid,"主仓"));
        Assert(a.name=="熔炼","subnet identity");
        foreach(var cell in Factory.CellIds){
            int expected=a.Capacity+Factory.CellCapacity(cell);
            f.Add(cell,1);Ok(f.InstallCell(a.uid,cell));Assert(a.Capacity==expected,"cell multiplier");
        }
        Assert(a.Capacity==1024+1024+4096+16384+65536,"all four capacities");
        while(a.cells.Count<10){f.Add("cell_1k",1);Ok(f.InstallCell(a.uid,"cell_1k"));}
        f.Add("cell_1k",1);Reject(f.InstallCell(a.uid,"cell_1k"));
        while(a.cells.Count>1)Ok(f.EjectCell(a.uid,1));
        f.Add("steel_ingot",1100);f.Add("steam",300);
        Ok(f.Transfer(a.uid,"steam",false,300));Ok(f.Transfer(a.uid,"steel_ingot",false,724));
        Reject(f.Transfer(a.uid,"steel_ingot",false,1));Reject(f.EjectCell(a.uid,0));
        Assert(a.Free==0&&a.Used==1024&&f.Count("steel_ingot")==376&&b.Used==0,"shared fluid item budget");
        Reject(f.Remove(a.drive.x,a.drive.y,a.drive.z));
        Ok(f.Transfer(a.uid,"steel_ingot",true,724));Ok(f.Transfer(a.uid,"steam",true,300));
        Ok(f.PutRule(a.uid,"steel_ingot",false,1010,115,32));
        Reject(f.PutRule(a.uid,"steel_ingot",true,0,120,20));
        Tick(f,9);Assert(a.Used==0,"transfer cadence");
        Tick(f);Assert(a.Used==32,"rate per second");
        Tick(f,30);Assert(f.Count("steel_ingot")==1010&&a.Used==90,"keep at origin");
        f.Add("steel_ingot",500);Tick(f,10);
        Assert(a.Used==115,"ceiling at destination");
        Ok(f.PutRule(b.uid,"steam",false,100,200,50));Tick(f,10);Assert(b.Count("steam")==50,"fluid transfer");
        Ok(f.Toggle(b.drive));Reject(f.Transfer(b.uid,"steam",true,1));Tick(f,50);
        Assert(b.Used==50&&f.Count("steam")==250,"isolated offline fluids");
        f=Disk(f);b=f.Subnet(b.uid);a=f.Subnet(a.uid);Ok(f.Toggle(b.drive));Tick(f,50);
        Assert(b.Used==200&&b.rules.Count==1&&a.Used==115&&a.name=="熔炼","storage restart");
        f.Initialize(false);
        Assert(!f.subnets.Any()&&!f.plantUnits.Any()&&!f.Facilities.Any()&&f.space.segments==0,"world reset");
    }
    static void Furnace(){
        var f=New();var m=Plant(f,"high_furnace");
        Power(f,0,-1,6);
        var input=Drive(f);var output=Drive(f,50);
        f.Add("iron_ingot",16);f.Add("coal",5);f.Add("ae_card",2);
        Ok(f.SetCard(m.unit.input,input.uid));Ok(f.SetCard(m.unit.output,output.uid));
        Assert(f.Count("ae_card")==0,"two physical cards");
        Reject(f.Remove(output.drive.x,65,0));
        Ok(f.SelectProcess(m,"steel_ingot",8));Tick(f,50);
        Assert(m.made==0&&f.Count("iron_ingot")==16&&m.power==0,"no fallback to global");
        Ok(f.Transfer(input.uid,"iron_ingot",false,16));
        Ok(f.Transfer(input.uid,"coal",false,4));
        Tick(f,12);Assert(m.progress>0&&m.progress<1&&input.Used==10,"reserve local batch");
        Reject(f.SetCard(m.unit.output,0));Reject(f.UnbuildStructure(m));
        Ok(f.Toggle(output.drive));float progress=m.progress;Tick(f,7);
        Assert(m.progress==progress,"pause on offline destination");
        f=Disk(f);m=f.IndustrialById(m.uid);input=f.Subnet(input.uid);output=f.Subnet(output.uid);
        Ok(f.Toggle(output.drive));Tick(f,70);
        Assert(output.Count("steel_ingot")==8&&f.Count("steel_ingot")==0&&input.Used==10,"exactly one batch");
        Ok(f.Transfer(output.uid,"steel_ingot",true,8));Tick(f,5);
        Assert(input.Used==0&&m.progress>0,"second batch");
        Ok(f.Toggle(input.drive));Reject(f.AbortProcess(m));Ok(f.Toggle(input.drive));Ok(f.AbortProcess(m));
        Assert(input.Used==10&&m.progress==0&&m.selected=="","return to original subnet");
        Ok(f.SetCard(m.unit.input,0));Ok(f.SetCard(m.unit.output,0));
        f.Add("pattern",1);Ok(f.TogglePattern(m,"steel_ingot"));Tick(f,80);
        Assert(m.startupKW==0&&m.power==0,"idle pattern has no heat cost");
        Assert(f.ProcessProblem(m,Catalog.Recipe("heat_alloy"))!=null,"temperature gate");
        f.Add("coil2",1);f.Add("coil3",1);Ok(f.FitCoils(m));Ok(f.FitCoils(m));
        Reject(f.FitCoils(m));Assert(m.unit.heat==5400,"coil levels");
        Ok(f.UnbuildStructure(m));Ok(f.Remove(0,65,0));
        Assert(f.Count("coil2")==1&&f.Count("coil3")==1&&f.Count("ae_card")==2,"upgrades fully recoverable");
    }
    static void FluidPlans(){
        var f=New();var a=Install(f,"chemical",0);var b=Install(f,"chemical",1);
        Power(f,0,-1);Install(f,"terminal",-1);f.Add("pattern",3);
        Ok(f.TogglePattern(a,"chip"));Ok(f.TogglePattern(b,"chip"));
        var x=Install(f,"chemical",8);Install(f,"terminal",9);Power(f,8,-1,1);Ok(f.TogglePattern(x,"chip"));Tick(f);
        a.unit.tanks[4]=2;b.unit.tanks[4]=3;x.unit.tanks[4]=17;
        var p=f.Preview("chip",5);
        Assert(p.fluids.Count==1&&p.fluids[0].id=="oxygen"&&p.fluids[0].count==24,"fluid batches round up");
        int stock=f.OrderFluid(p,"oxygen",out var focus,out int loops,out int hosts);
        Assert(stock==22&&loops==2&&hosts==3&&focus==x,$"unique circuits, best supply {stock}/{loops}/{hosts}");
        Ok(f.Toggle(x));
        Assert(f.OrderFluid(p,"oxygen",out _,out loops,out hosts)==5&&loops==1&&hosts==2,"offline supply ignored");
        var plan=f.Preview("quantum",5);
        Assert(plan.fluids.Exists(z=>z.id=="steam"&&z.count==32)&&plan.fluids.Exists(z=>z.id=="oxygen"&&z.count==24),
            "nested fluid chain, integer batches");
        f.Add("chip",6);plan=f.Preview("quantum",5);
        Assert(plan.fluids.Count==1&&plan.fluids[0].id=="steam"&&plan.reserve.Exists(z=>z.id=="chip"),"stock skips fluid stage");
        Assert(f.FluidAmount(a,"oxygen")==5&&f.Used("oxygen")==0,"preview does not consume");
        f.Add("chip",5);Ok(f.SelectProcess(a,"etched",4));f.Add("wafer",4);f.Add("lapis",2);
        Assert(f.ProcessProblem(a,Catalog.Recipe("chip")).Contains("氧气"),"limit is per selected recipe");
    }
    static void Main(){
        foreach(var test in new Action[]{Shell,Networks,Furnace,Steam,FluidPlans,Layouts,Reactors,Economy,Matter,Flight,DrivesUnderLoad}){
            test(); Console.WriteLine("PASS "+test.Method.Name);
        }
        Console.WriteLine("PASS "+checks+" industrial checks");
    }
}
