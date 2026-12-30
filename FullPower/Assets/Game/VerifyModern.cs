using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FullPower {
    public sealed partial class GameApp {
        // Integration fixtures only. Saves live under Checks/<nonce>, never a player's library.
        IEnumerator VerifyModern() {
            var first=SaveGame.New("空包生存",1450,false,55,true);
            StartGame(first);
            Expect(F.classic&&F.ModernGeology&&F.stock.Count==0&&SafeClick,"empty inventory and safe input by default");
            yield return Shot("classic");
            Open("intro");yield return Shot("intro");
            Open("craft");yield return Shot("craft-2x2");
            Open("");
            F.Add("workbench",1);
            Expect(Put(new Vector3Int(0,65,0),"workbench",0,false),"bench placement");
            Open("machine",F.At(0,65,0));yield return Shot("craft-3x3");
            Open("");
            F.Add("tiles",100);
            siteFloor=0;siteY=67;siteMode=0;siteSelected=true;
            siteA=new Vector3Int(-2,64,-3);siteB=new Vector3Int(2,64,-1);
            Open("site");
            Expect(sitePreview!=null&&estimateFill==15&&siteError=="","small area pricing "+siteError);
            yield return Shot("earthworks");
            BeginWork();
            for(int j=0;j<2;j++){F.Tick();SiteTick();}
            Expect(first.earthworks.running&&first.earthworks.changed==6&&F.Count("tiles")==94,"pay per placed block");
            disk.Save(first);StartGame(disk.Load(first.key,out _));
            for(int j=0;j<10;j++){F.Tick();SiteTick();}
            Expect(!game.earthworks.running&&F.Count("tiles")==85&&view.Get(2,67,-1)=="tiles","site reload charged exactly once");
            var modern=SaveGame.New("天穹工业区",1450,false,52);
            StartGame(modern);
            var waiting=F.OreAt(-4,64,0);
            int left=waiting.left;
            Expect(F.ScanLevel==0&&view.Get(3,14,-3)=="stone","early geology masked");
            Expect(Put(new Vector3Int(-4,65,0),"miner",0,false)&&Put(new Vector3Int(-3,65,0),"generator",0,false),"real drill pad");
            for(int j=0;j<30;j++)F.Tick();
            Expect(F.Count("iron_ore")==1&&waiting.left==left-1,"modern ore debit");
            disk.Save(game);StartGame(disk.Load(modern.key,out _));
            Expect(F.At(-4,65,0)?.seam?.left==left-1,"real mine restored");
            foreach(var tech in Catalog.Techs)F.learned.Add(tech.id);
            F.ScanArea(0,0);
            Expect(view.Get(3,14,-3)=="diamond_ore","mapped diamond revealed");
            Open("map");OpenMineCards(F.OreAt(-4,64,0));yield return Shot("mine-cards");
            Expect(visibleCards.Count==F.mining.cards.Count&&currentCard?.ore=="iron_ore","mine cards populated even on first frame");
            Open("map");BeginSurvey();SelectSection(F.OreAt(3,14,-3));yield return Shot("survey-modern");
            Open("");scan=true;game.ceiling=15;yield return Shot("prospecting");Surface();
            // Set up a clean industrial yard. Every controller still goes through the
            // actual construction and material reservation paths.
            foreach(var def in Catalog.Items)F.Add(def.id,def.id.EndsWith("_ore")?68:390);
            for(int z=-10;z<=10;z++)for(int x=-16;x<=16;x++){
                for(int y=67;y<=Math.Max(72,view.Top(x,z,255));y++)view.Set(x,y,z,"air");
                view.Set(x,66,z,Math.Abs(z)==1||x%7==0?"grate":Math.Abs(z)==10||Math.Abs(x)==16?"steel_floor":"tiles");
            }
            Machine Set(string id,int x,int z,int rot=0){
                bool ok=Put(new Vector3Int(x,67,z),id,rot,false);
                Expect(ok,id+" placement "+x+" "+z);
                var m=F.At(x,67,z);
                if(Factory.Multi(id)){
                    var issue=F.AssembleStructure(m,BlockedCell,SolidGround);
                    Expect(issue==null,id+" shell placement "+issue);
                }
                return m;
            }
            var furnace=Set("high_furnace",-6,2);
            var boiler=Set("steam_boiler",-2,2);
            var reactor=Set("reactor",3,2);
            var fusion=Set("fusion_plant",10,2);
            var pump=Set("pump",-1,1);
            Set("pipe",-2,1);Set("turbine",-3,1);Set("condenser",-4,1);
            Set("pump",2,1);Set("pump",9,1);Set("electrolyzer",10,1);
            var port=Set("fluid_port",-1,0);
            var drive=Set("me_drive",-6,0);
            var bench=Set("assembler",-5,0);
            var term=Set("terminal",-4,0);
            Set("controller",-3,0);
            Set("cpu",-2,0);
            var press=Set("press",0,0);
            var chem=Set("chemical",1,0);
            var launch=Set("launchpad",-8,-2,2);
            var star=Set("dyson",4,-2,2);
            var lab=Set("scanner",2,-2);
            Set("replicator",1,-2);
            Set("uu_maker",0,-2);
            Set("exchange",-1,-2);
            var eng=Set("engineering",-2,-2);
            var line=Set("line_factory",-13,2);
            var sender=Set("flux_sender",-12,1);
            Set("energy_cell",-11,1);
            Set("coal_generator",-10,1);
            for(int x=-13;x<=11;x++)if(F.At(x,67,0)==null)Set("cable",x,0);
            for(int x=-9;x<=5;x++)if(F.At(x,67,-1)==null)Set("cable",x,-1);
            Set("cable",-6,1);Set("cable",3,1);Set("cable",-13,1);
            for(int x=6;x<14;x++)for(int z=-1;z>=-5;z--)Set("solar_panel",x,z);
            Expect(F.Upgrade(bench,9,4)==null&&F.SetRecipe(bench,"plate")==null,"nine stations");
            Expect(F.TogglePattern(bench,"plate")==null&&F.TogglePattern(bench,"wire")==null,"dual patterns");
            var net=F.Subnet(drive.uid);
            foreach(string key in Factory.CellIds)Expect(F.InstallCell(drive.uid,key)==null,key);
            Expect(F.RenameNet(drive.uid,"冶炼专线")==null,"name net");
            Expect(F.PutRule(drive.uid,"iron_ingot",false,50,120,16)==null&&F.PutRule(drive.uid,"coal",false,40,60,12)==null,"filter rules");
            Expect(F.SetCard(furnace.unit.input,drive.uid)==null,"insert card");
            Expect(F.FitCoils(furnace)==null&&F.SelectProcess(furnace,"steel_ingot",0)==null,"select steel");
            Expect(F.SelectProcess(press,"foil",0)==null&&F.SelectProcess(chem,"chip",0)==null,"other processes");
            Expect(F.ConfigurePort(port,"steam",true,15)==null,"port setup");
            Expect(F.BeginScan(lab,"diamond")==null,"scan sample");
            Expect(F.Launch(launch,0)==null,"satellite starts");
            Expect(F.TogglePattern(chem,"chip")==null,"chemical terminal port");
            hideUI=true;game.zoom=4.6f;game.x=-7.5f;game.z=-2.5f;game.pitch=39;focusHeight=69;
            for(int i=0;i<25;i++)F.Tick();
            yield return Shot("liftoff");
            for(int i=25;i<97;i++)F.Tick();
            game.zoom=9.9f;game.x=-.5f;game.z=1;game.pitch=43;focusHeight=68;
            yield return Shot("factory-wide");
            hideUI=false;game.zoom=8.6f;game.x=-1.5f;game.z=1;game.pitch=46;
            Expect(F.space.satellites==0&&launch.unit.mission>0&&launch.unit.mission<300,"rocket live");
            Expect(furnace.made>0&&F.sampleBook.Contains("diamond")&&net.Used>0,"industrial production");
            yield return Shot("industrial");
            game.x=6.5f;game.z=3;game.zoom=6.8f;yield return Shot("reactors");
            game.x=-5.5f;game.z=-2;game.zoom=6.4f;yield return Shot("rocket");
            game.x=-3;game.z=2;game.zoom=6.4f;yield return Shot("steam-power");
            game.pitch=60;game.zoom=9;
            Open("machine",bench);yield return Shot("parallel");
            OpenUpgrade(bench);yield return Shot("upgrades");
            Expect(F.ConfigureFlux(sender,"高炉专线")==null,"name transmitter");
            OpenUpgrade(furnace.unit.receiver,2);yield return Shot("wireless");
            if(!sandbox){
                var portIn=furnace.unit.receiver;
                Expect(Factory.Channel(portIn)==Factory.MainFlux&&portIn.fluxMode==2,"default receiver uses main radio");
                PanelClick(1045,577);PanelClick(1260,391);
                Expect(Factory.Channel(portIn)=="高炉专线"&&portIn.fluxMode==2,"radio channel selected and applied");
                PanelClick(988,444);
                Expect(portIn.fluxMode==0,"disconnect radio from panel");
                PanelClick(1045,535);PanelClick(1260,391);
                Expect(Factory.Channel(portIn)==Factory.MainFlux&&portIn.fluxMode==2,"reconnect default channel");
            }
            Expect(F.ConfigureFlux(sender,"")==null,"restore transmitter");
            Open("machine",term);yield return Shot("terminal-device");
            Open("terminal");yield return Shot("terminal-modern");
            panels.PrepareOrder("chip",5);yield return Shot("fluid-batches");
            if(!sandbox){
                PanelClick(1220,324);
                yield return Shot("fluid-requirements");
                PanelClick(1220,375);
                Expect(page=="plant"&&station==chem,"terminal fluid tab selects the chemical reactor via UI "+page+" #"+station?.uid);
                panels.PrepareOrder("chip",1);yield return null;
                int wafers=F.Count("wafer"),lapis=F.Count("lapis");
                PanelClick(1082,278);PanelClick(1116,693);
                Expect(F.orders.Count==1&&F.orders[0].id=="chip"&&F.orders[0].count==5&&F.Count("wafer")==wafers-8&&F.Count("lapis")==lapis-4,
                    "IMGUI quantity preset and material reservation");
                yield return Shot("queue-modern");
                PanelClick(649,699);Expect(F.orders.Count==1,"confirm required before cancellation");
                PanelClick(649,699);
                Expect(F.orders.Count==0&&F.Count("wafer")==wafers&&F.Count("lapis")==lapis,"cancel via UI returns exact stock");
            }
            panels.ResearchItem("full_recovery");yield return Shot("research-modern");
            Open("machine",line);yield return Shot("precision-line");
            Open("machine",press);yield return Shot("press");
            Open("machine",chem);yield return Shot("chemical");
            Open("machine",furnace);yield return Shot("high-furnace");
            facilityTab=1;yield return Shot("structure");
            facilityTab=2;yield return Shot("hatches");
            Open("machine",drive);yield return Shot("storage-network");
            if(!sandbox)PanelClick(832,273);else driveTab=1;
            Expect(driveTab==1,"transfer tab");yield return Shot("transfer");
            if(!sandbox)PanelClick(972,273);else driveTab=2;
            Expect(driveTab==2,"rules tab");yield return Shot("filter");
            if(!sandbox){
                PanelClick(1044,380);Expect(!net.rules[0].enabled&&net.rules[1].enabled,"pause one transfer rule only");
                PanelClick(1044,380);Expect(net.rules[0].enabled,"resume same rule");
                PanelClick(1191,271);
                yield return Shot("card-links");
                Expect(driveTab==3&&linkedCards.Count==1&&linkedCards[0]==furnace.unit.input,"ME card connections shown");
                PanelClick(1223,384);
                Expect(station==furnace&&facilityTab==2,"card link opens exact host and hatches");
                PanelClick(1157,386);
                Expect(station==drive&&page=="network","card binding links back to correct ME drive");
            }
            Open("machine",port);yield return Shot("fluids");
            Open("machine",boiler);yield return Shot("boiler");
            if(!sandbox){
                PanelClick(800,533);Expect(boiler.target==32,"set boiler reserve by click");
                PanelClick(511,533);Expect(boiler.target==0,"release boiler reserve");
            }
            Open("machine",reactor);yield return Shot("reactor-control");
            Open("machine",lab);samplePick="diamond";yield return Shot("scanner");
            Open("industry");plantTab=2;yield return Shot("trade");
            Open("machine",launch);yield return Shot("launchpad");
            Open("machine",star);yield return Shot("stellar-control");
            Open("road");routeIndex=11;yield return Shot("route");
            Open("");
            Expect(F.InstallPart(bench,"augment_speed")==null&&F.SetBayRecipe(bench,4,"wire")==null,"specialized bank");
            string planError=F.CaptureLayout(new List<Machine>{furnace.unit.input,drive,bench,term},-7,0,"独立冶炼单元",out Stamp stamp);
            Expect(planError==null&&stamp.tiles.Count>30,"include high furnace shell via hatch");
            game.stamps.Insert(0,stamp);Open("blueprint");yield return Shot("production-layout");
            Open("");
            SelectStation(eng);siteSelected=true;siteMode=0;siteFloor=2;siteY=76;
            siteA=new Vector3Int(-15,64,20);siteB=new Vector3Int(0,64,35);Open("site");
            Expect(siteSelected&&estimateFill==256&&siteError=="","engineering yard "+siteError);
            if(siteError==""){
                BeginWork();
                F.Toggle(eng);
                for(int j=0;j<10;j++){F.Tick();SiteTick();}
                Expect(game.earthworks.running&&game.earthworks.changed==0,"outage suspends construction");
                F.Toggle(eng);
                for(int j=0;j<3;j++){F.Tick();SiteTick();}
                Expect(game.earthworks.changed>0&&game.earthworks.running,"resumable station");
            }
            int steps=launch.unit.mission,used=net.Used,paid=game.earthworks.changed;
            int fu=furnace.uid,lu=launch.uid,du=drive.uid,su=star.uid;
            Expect(Save(false),"save live industrial complex");
            StartGame(disk.Load(modern.key,out _));
            var restored=F.IndustrialById(fu);
            Expect(restored!=null&&F.Formed(restored)&&F.InputNetwork(restored)==du&&F.Subnet(du).Used==used,"restore rotating shell cards and items");
            Expect(F.IndustrialById(lu).unit.mission==steps&&game.earthworks.changed==paid,"restore flight and site");
            if(!sandbox)new Storage(Path.Combine(disk.Root,"Modern")).Save(game);
            for(int j=0;j<400;j++){F.Tick();SiteTick();}
            Expect(F.space.satellites==1&&!game.earthworks.running&&view.Get(-15,76,20)=="steel_floor","complete after reloading saves");
            // Complete real flights in this fixture. CampaignTests additionally verifies
            // manufacturing the payloads from the industrial start with no seed resources.
            for(int k=1;k<=11;k++){
                int flight=k<4?k:4;
                var host=F.IndustrialById(flight==4?su:lu);
                string error=F.Launch(host,flight);
                Expect(error==null,"liftoff "+k+" "+error);
                int budget=Factory.TravelSeconds(flight)*20;
                while(host.unit.mission>0&&budget-->0){
                    F.Tick();if(budget%300==0)yield return null;
                }
                Expect(host.unit.mission==0,"land "+k+" "+host.status);
            }
            F.Tick();F.NoteProjects();
            Expect(F.space.complete&&F.space.segments==8&&F.space.returnTrips==3&&F.IndustrialById(su).capacity==100000,"stellar energy 100 MW");
            Open("victory");yield return Shot("helios");
            Open("");
            activeStamp=game.stamps[0];rotation=1;
            var pad=new Vector3Int(27,109,0);
            for(int i=0;i<9;i++)for(int j=-4;j<=1;j++)view.Set(pad.x+i,pad.y-1,pad.z+j,"tiles");
            int machines=F.machines.Count;
            string planIssue=CheckStamp(activeStamp,pad);
            Expect(planIssue=="","restored plan has resources and solid foundation "+planIssue);
            PasteStamp(pad);
            var high=F.At(29,109,-1);var bank=F.At(27,109,-2);
            var copied=F.Subnet(F.At(27,109,-1)?.uid??0);
            Expect(F.machines.Count==machines+activeStamp.tiles.Count&&high!=null&&F.Formed(high)&&
                high.rot==1&&high.unit.heat==3600&&bank?.Stations==9&&bank.BayRecipe(4)=="wire"&&bank.Installed("augment_speed")==1,
                "actual rotated nine-station blueprint placed with upgrades");
            Expect(copied!=null&&copied.Used==0&&copied.rules.Count==2&&!copied.rules[0].enabled&&F.InputNetwork(high)==copied.uid,
                "rotated layout creates isolated empty drive");
            ClearTool();
            if(!sandbox&&high!=null){
                int highId=high.uid;
                disk.Save(game);StartGame(disk.Load(game.key,out _));
                Expect(F.Formed(F.IndustrialById(highId))&&F.InputNetwork(F.IndustrialById(highId))==copied?.uid,
                    "pasted layout survives Unity serialization");
            }
            Open("");Menu();
            if(!sandbox)yield return VerifyShowcase();
        }

        IEnumerator VerifyShowcase(){
            NewGameForm(null);seedText="411";newName="海岸工业园";
            yield return null;
            PanelClick(975,306);PanelClick(980,365);
            Expect(creative&&startExample,"select demonstration mode by click");
            yield return Shot("create-showcase");
            PanelClick(800,698);
            Expect(inSession&&game?.showcase==true&&F.creative&&page=="tour","create and enter a demonstration factory");
            if(!inSession||game==null||!game.showcase){Menu();yield break;}
            Expect(F.machines.Count>300&&game.stamps.Count==2&&game.marks.Count==tour.Length,"tour buildings, blueprints and landmarks");
            yield return Shot("tour");
            PanelClick(309,287);
            Expect(tourStop==2,"choose ME drive stop");
            PanelClick(1114,684);
            Expect(page=="network"&&station==F.At(-9,65,5),"visit existing drive");
            Open("");
            yield return Shot("showcase");
            PanelClick(137,106);
            Expect(page=="tour","reopen tour from HUD");
            PanelClick(258,501);PanelClick(934,685);
            Expect(page==""&&Mathf.Abs(game.x-1.5f)<.01f&&Mathf.Abs(game.z-2.5f)<.01f,"jump to the radio transmitter");
            hideUI=true;game.x=-1.5f;game.z=3;game.zoom=11;game.pitch=48;
            yield return Shot("coast");
            game.x=-6;game.z=6;game.zoom=5.4f;game.pitch=41;
            yield return Shot("steelworks");
            game.x=4;game.z=6;game.zoom=6;game.pitch=40;
            yield return Shot("powerhouse");
            hideUI=false;
            for(int t=0;t<150;t++)F.Tick();
            Expect(F.At(-4,65,0).made>0&&F.At(4,65,0).made>0&&F.completed>0,"tour mineral and pattern factories");
            Expect(F.At(-9,65,6).made>0&&F.At(-5,65,4).made>0&&F.At(-14,65,6).made>0,"tour filters, steam and assembly");
            var turbine=F.At(-4,65,5);var steamUnit=F.At(-5,65,4);
            Debug.Log("QA_TOUR steel="+F.At(-9,65,6).made+" plates="+steamUnit.made+" circuits="+F.At(-14,65,6).made+" turbine="+turbine.capacity+" steam="+F.FluidAmount(turbine,"steam")+" "+steamUnit.status);
            Open("machine",turbine);yield return Shot("turbine");Open("");
            var landing=F.At(7,65,-5);
            Expect(landing.online&&landing.grid!=F.At(1,65,2).grid&&landing.gridIn>0,"powered through separate orbital radio channel");
            Expect(F.At(1,65,6).capacity>0&&F.At(8,65,6).capacity>0,"both showcase reactor types online");
            PanelClick(137,106);PanelClick(255,609);PanelClick(1120,681);
            Expect(station==landing&&facilityTab==0,"visit satellite launchpad");
            PanelClick(550,611);
            Expect(landing.unit.mission>0&&landing.unit.missionType==0,"tour satellite liftoff via UI");
            yield return VerifyPacks();
            disk.Save(game);StartGame(disk.Load(game.key,out _));
            for(int i=0;i<360;i++)F.Tick();
            Expect(game.showcase&&F.space.satellites==1&&F.subnets[0].rules.Count==2&&game.stamps.Count==2,
                "tour save reload and satellite delivery");
            foreach(int seed in new[]{0,1450,3377,20261229,177,-19}){
                var test=SaveGame.New("示范",seed,true,60);
                try{
                    PopulateShowcase(test);
                    for(int i=0;i<120;i++)test.factory.Tick();
                    Expect(test.factory.At(-9,65,6).made>0&&test.factory.At(8,65,6).capacity>0,"showcase generation seed "+seed);
                }catch(Exception ex){Expect(false,"showcase seed "+seed+" "+ex.Message);}
            }
            Menu();
        }
    }
}
