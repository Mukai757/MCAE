using System;
using System.Linq;
using FullPower;

internal static partial class Program {
    static void Steam(){
        var f=New();var boiler=Plant(f,"steam_boiler");
        Power(f,0,-1);
        var side=Install(f,"pipe",-2,1);
        var tank=Install(f,"pump",-3,1);Power(f,-3,0,1);
        Tick(f,20);Assert(f.FluidAmount(boiler,"coolant")==0,"no crossfeed through casing");
        var link=Install(f,"pipe",-2,0);
        Assert(f.PipeCount(tank)==2&&f.FluidAmount(boiler,"coolant")==240,"hatch joins loop");
        Ok(f.Toggle(link));Assert(f.FluidAmount(boiler,"coolant")==0,"valve closes");
        Ok(f.Toggle(link));
        Ok(f.Toggle(boiler.unit.input));Assert(f.FluidAmount(boiler,"coolant")==0,"disabled hatch");Ok(f.Toggle(boiler.unit.input));
        f.Add("coal",1);Tick(f,40);
        Assert(f.Count("coal")==0&&f.FluidAmount(boiler,"steam")==320,"one coal batch");
        var turbine=Install(f,"turbine",2,0);
        var condenser=Install(f,"condenser",3,0);
        Tick(f,50);
        Assert(turbine.capacity==640&&turbine.active&&condenser.made>0,"steam -> turbine -> recovery");
        int before=f.FluidAmount(turbine,"coolant");
        Ok(f.Remove(link.x,link.y,link.z));
        Assert(f.FluidAmount(tank,"coolant")+f.FluidAmount(turbine,"coolant")==before,"pipe split conserves fluids");
        f=Disk(f);boiler=f.IndustrialById(boiler.uid);tank=f.IndustrialById(tank.uid);
        Assert(f.PipeCount(tank)==1&&f.PipeCount(boiler)==0,"pipe topology restored");
        var port=Install(f,"fluid_port",-4,1);
        var net=Drive(f);f.Add("ae_card",1);Ok(f.SetCard(port,net.uid));
        Ok(f.ConfigurePort(port,"coolant",true,37));Tick(f,30);
        Assert(net.Count("coolant")==111,"port export exact units/s");
        Ok(f.ConfigurePort(port,"coolant",false,37));Tick(f,10);
        Assert(net.Count("coolant")==74&&port.unit.tanks[0]==37,"port import");
        Ok(f.Toggle(net.drive));Tick(f,10);
        Assert(net.Count("coolant")==74,"no port fallback");
        var electro=Install(f,"electrolyzer",-5,1);Tick(f,5);
        Assert(f.FluidAmount(electro,"oxygen")==5&&f.FluidAmount(electro,"hydrogen")==10,"electrolysis");
        var chem=Install(f,"chemical",-6,1);
        f.Add("wafer",4);f.Add("lapis",2);Ok(f.SelectProcess(chem,"chip",4));
        Tick(f,100);
        Assert(f.Count("chip")==4&&f.Used("oxygen")==12,"actual liquid in manufacturing");
        // Keep the boiler online while protecting the last piece for propellant.
        boiler.target=1;
        f.Add("aluminum_ingot",1);f.Add("coal",1);Ok(f.SelectProcess(chem,"propellant",4));
        Tick(f,100);
        Assert(f.Count("propellant")==4&&f.Used("hydrogen")==32,$"fuel production status={chem.status} output={f.Count("propellant")} used={f.Used("hydrogen")} stock={f.Count("coal")} progress={chem.progress}");
        f.Add("coal",1);Tick(f,50);
        Assert(f.Count("coal")==1&&boiler.status.Contains("保留"),"minimum coal reserve");
        var steam=New();var boil=Plant(steam,"steam_boiler");Power(steam,0,-1);
        var motor=Install(steam,"turbine",2);Install(steam,"pump",-2);
        var etcher=Install(steam,"chemical",-3);
        steam.Add("coal",2);steam.Add("substrate",16);steam.Add("redstone",8);
        Assert(steam.TurbineReserve(motor)==0,"pure power generation needs no reserve");
        Ok(steam.SelectProcess(etcher,"etched",16));Tick(steam,150);
        Assert(steam.TurbineReserve(motor)==16&&etcher.made==16&&motor.active&&steam.FluidAmount(boil,"steam")>=16,
            "etcher and turbine on one boiler, no starvation");
        motor.target=64;Tick(steam,20);
        Assert(steam.FluidAmount(motor,"steam")>=64&&motor.active,"configurable steam reserve");
        var c=New();var b=Plant(c,"steam_boiler");Power(c,0,-1);
        var src=Drive(c);var dst=Drive(c,50);c.Add("ae_card",2);
        Ok(c.SetCard(b.unit.input,src.uid));Ok(c.SetCard(b.unit.output,dst.uid));
        c.Add("coal",2);c.Add("coolant",80);Ok(c.Transfer(src.uid,"coolant",false,80));Tick(c,15);
        Assert(src.Count("coolant")==80&&c.Count("coal")==2&&dst.Used==0,"destination cannot bypass input filter");
        Ok(c.Transfer(src.uid,"coal",false,1));Tick(c,10);
        Assert(src.Used==0&&dst.Count("steam")==80&&c.FluidAmount(b,"steam")==0,"subnet to subnet steam");
    }
    static void Reactors(){
        var f=New();var r=Plant(f,"reactor");Power(f,0,-1);
        f.Add("fuel_rod",2);Tick(f,60);
        Assert(f.consumedKW==0&&f.Count("fuel_rod")==2&&r.capacity==0,"missing water prevents fuel/power drain");
        var pump=Install(f,"pump",-1,-1);Tick(f,55);
        Assert(r.unit.ignited&&r.capacity==3600&&f.Count("fuel_rod")==1&&r.unit.feed>0,"fission warmup");
        Ok(f.Toggle(pump));Tick(f);
        Assert(r.capacity==0&&!r.unit.ignited&&r.unit.wait>0,"coolant trip");
        int left=r.unit.feed;
        f=Disk(f);r=f.IndustrialById(r.uid);pump=f.IndustrialById(pump.uid);
        Ok(f.Toggle(pump));Tick(f,20);
        Assert(r.unit.feed==left&&r.capacity==0,"interlock across saves");
        Ok(f.ReactorSetting(r,50));Tick(f,100);
        Assert(r.capacity==1800&&r.unit.feed<left&&f.Count("fuel_rod")==1,"controlled restart");
        Ok(f.ReactorSetting(r,0));Tick(f,30);Assert(!r.unit.ignited&&r.capacity==0,"shutdown");
        var net=Drive(f,40);Ok(f.InstallCellForTest(net,"cell_4k"));
        f.Add("ae_card",1);Ok(f.SetCard(r.unit.input,net.uid));
        r.unit.feed=0;f.Add("coolant",2048);Ok(f.Transfer(net.uid,"coolant",false,2048));Ok(f.ReactorSetting(r,100));
        Tick(f,40);Assert(f.Count("fuel_rod")==1&&r.capacity==0&&net.Used==2048,"fuel isolated");
        Ok(f.Transfer(net.uid,"fuel_rod",false,1));Tick(f,40);
        Assert(r.capacity>0&&net.Count("fuel_rod")==0&&net.Count("coolant")<2048,"fuel and water from input subnet");
        var g=New();var fusion=Plant(g,"fusion_plant");Install(g,"pump",-1,-1);Install(g,"electrolyzer",-2,-1);
        Power(g,0,-1,2);Tick(g,60);
        Assert(!fusion.startupOK&&fusion.capacity==0&&g.FluidAmount(fusion,"hydrogen")>0,"fusion peak");
        Power(g,0,-3,18);Tick(g,80);
        Assert(fusion.capacity==18000&&fusion.startupKW==0,"fusion running");
        Tick(g,1200);Assert(fusion.unit.temperature<=925&&fusion.unit.temperature>=890&&fusion.capacity>0,"passive control protects high-temperature plant");
        Ok(g.Toggle(g.At(-2,65,-1)));Tick(g,300);
        Assert(!fusion.unit.ignited&&fusion.capacity==0,"hydrogen loss");
    }
    static string InstallCellForTest(this Factory f,StorageNetwork net,string cell){
        f.Add(cell,1);return f.InstallCell(net.uid,cell);
    }
    static void Economy(){
        var f=New();var m=Install(f,"exchange",0);
        f.Add("motor",128);Reject(f.SellProduct(0));Power(f,0,-1,1);
        for(int i=0;i<8;i++)Ok(f.SellProduct(0));
        Tick(f,10);
        Assert(f.trade.shipments==8&&f.trade.credits==160&&f.trade.remaining==3,"trade settlement");
        int offer=f.trade.offer;
        int basePrice=f.ImportPrice(offer);
        for(int i=0;i<3;i++)Ok(f.BuySupply(offer));
        Assert(f.ImportPrice(offer)>basePrice&&f.trade.remaining==0,"three limited offers");
        f=Disk(f);Assert(f.trade.imported==3&&f.trade.offer==offer,"trade restoration");
        while(f.trade.stock>0)Ok(f.BuySupply(3));
        Reject(f.BuySupply(3));Tick(f,100);
        Assert(f.trade.stock==0,"idle time does not restock emergency supplies");
        for(int i=0;i<8;i++)Ok(f.SellProduct(0));
        Tick(f,10);Assert(f.trade.stock==8&&f.trade.remaining==3,"new shipment");
        Ok(f.Toggle(f.IndustrialById(m.uid)));Reject(f.BuySupply(1));
    }
    static void Matter(){
        var f=New();var m=Install(f,"scanner",0);Power(f,0,-1,12);
        f.Add("diamond",1);f.Add("plate",1);
        Reject(f.BeginScan(m,"core"));Ok(f.BeginScan(m,"diamond"));Tick(f,5);
        Assert(f.Count("diamond")==0,"sample reserved");
        Ok(f.Remove(m.x,m.y,m.z));Assert(f.Count("diamond")==1&&f.sampleBook.Count==0,"scanner teardown returns sample");
        m=Install(f,"scanner",0);Ok(f.BeginScan(m,"plate"));Tick(f,9);
        f=Disk(f);m=f.IndustrialById(m.uid);Tick(f,21);Assert(f.Count("plate")==1&&f.sampleBook.Contains("plate"),"sample exactly once");
        var maker=Install(f,"uu_maker",1);maker.target=2;
        var copy=Install(f,"replicator",2);Install(f,"cable",1,-1);Install(f,"cable",2,-1);Reject(f.BeginCopies(copy,"diamond",1));Reject(f.BeginCopies(copy,"plate",17));
        Tick(f,299);Assert(f.Count("uu")==0,"no early UU");
        Tick(f,301);Assert(f.Count("uu")==2,"UU cost 30MJ");
        Tick(f,1);Assert(maker.power==0,"target stops draw");Ok(f.Toggle(maker));
        Ok(f.BeginCopies(copy,"plate",2));Tick(f,23);
        Assert(f.Count("plate")==2&&copy.unit.feed==1,"one completed one in progress");
        f=Disk(f);copy=f.IndustrialById(copy.uid);Ok(f.StopCopies(copy));
        Assert(f.Count("uu")==1&&f.Count("plate")==2&&copy.unit.copies==0,"partial refund");
        Tick(f,240);Assert(f.Count("plate")==2,"no autonomous duplication");
        Ok(f.BeginCopies(copy,"plate",1));f.Add("plate",int.MaxValue);Tick(f,44);
        Assert(copy.unit.copies==1&&copy.unit.feed==1,"full output prevents UU loss");
        f.Add("plate",-1);Tick(f,23);Assert(f.Count("plate")==int.MaxValue&&copy.unit.copies==0,"output resumes");
    }
    static void Flight(){
        var f=New();var pad=Plant(f,"launchpad");Power(f,0,-1);
        var station=Plant(f,"dyson",12);Power(f,12,-1);
        void Stock(int type){foreach(var c in Factory.Payload(type,f.space.segments))f.Add(c.id,c.count);}
        Reject(f.Launch(station,4));Reject(f.Launch(pad,1));Reject(f.Launch(pad,0));
        Stock(0);Ok(f.Launch(pad,0));Reject(f.UnbuildStructure(pad));Tick(f,95);
        f=Disk(f);pad=f.IndustrialById(pad.uid);station=f.IndustrialById(station.uid);
        Tick(f,204);Assert(f.space.satellites==0,"time before satellite");Tick(f);
        Assert(f.space.satellites==1&&f.ScanLevel==4,"satellite opens full survey");
        var net=Drive(f);f.Add("ae_card",1);f.Add("iron_ore",800);Ok(f.Transfer(net.uid,"iron_ore",false,800));Ok(f.SetCard(pad.unit.output,net.uid));
        Stock(1);Ok(f.Launch(pad,1));Tick(f,100);
        Reject(f.SetCard(pad.unit.output,0));Reject(f.ChangeLanding(pad,0));
        Tick(f,450);Assert(pad.unit.mission==1&&f.space.returnTrips==0&&net.Used==800,"no partial unload");
        f=Disk(f);pad=f.IndustrialById(pad.uid);station=f.IndustrialById(station.uid);
        Ok(f.ChangeLanding(pad,0));Tick(f,40);
        Assert(f.space.returnTrips==1&&f.Count("iron_ore")==256&&f.Count("ae_card")==1,"safe rerouting");
        Stock(2);Stock(2);pad.unit.missionType=2;pad.unit.repeat=true;Tick(f,1900);
        Assert(f.space.returnTrips==3&&f.Count("diamond_ore")==32,"exactly two automatic repeat flights");
        pad.unit.repeat=false;
        for(int i=0;i<8;i++){
            Stock(4);Ok(f.Launch(station,4));Reject(f.Launch(station,4));
            Tick(f,751);
            Assert(f.space.segments==i+1&&f.OrbitPower==station.capacity,"one segment, one source");
        }
        Assert(f.space.complete&&f.OrbitPower==100000&&f.space.sails==288&&f.space.frames==40,"closed sphere");
        Reject(f.Launch(station,4));
        var second=Plant(f,"dyson",24);Ok(f.ClaimStarPower(second));Tick(f);
        Assert(station.capacity==0&&second.capacity==100000,"power ownership is exclusive");
        Ok(f.UnbuildStructure(second));Ok(f.Remove(second.x,second.y,second.z));Ok(f.ClaimStarPower(station));Tick(f);
        Assert(station.capacity==100000&&f.space.starUid==station.uid,"recover orbital power after teardown");
    }
    static void DrivesUnderLoad(){
        var f=New();var net=Drive(f);var rng=new Random(900);
        string[] resources={"wire","steam","iron_ingot","plate","coolant","redstone"};
        foreach(var k in resources)f.Add(k,1000);
        for(int i=0;i<2500;i++){
            int j=rng.Next(resources.Length);bool export=rng.Next(2)>0;
            var id=resources[j];
            f.Transfer(net.uid,id,export,rng.Next(1,201));
            if(i%53==0)Ok(f.Toggle(net.drive));
            if(i%241==0){f=Disk(f);net=f.Subnet(net.uid);}
            if(i%83==0)f.PutRule(net.uid,id,export,90,320,32);
            if(i%102==0&&net.rules.Count>0)net.rules.RemoveAt(0);
            Tick(f);
            Assert(net.Used>=0&&net.Used<=net.Capacity,"physical capacity invariant");
            foreach(var key in resources)Assert(f.Count(key)+net.Count(key)==1000,"conservation of "+key);
        }
    }
}
