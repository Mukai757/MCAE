using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class GameApp
    {
        // Optional playable example in a new, independent creative save.
        // It uses the same topology, recipes, reactors and order queue as any factory.
        bool startExample;
        int tourStop;
        readonly struct Visit{
            public readonly string title,id,description,experiment;
            public readonly int x,z;
            public Visit(string title,string id,int x,int z,string description,string experiment){
                this.title=title;this.id=id;this.x=x;this.z=z;
                this.description=description;this.experiment=experiment;
            }
        }
        static readonly Visit[] tour={
            new Visit("从矿到工单","terminal",0,0,
                "两台采矿机向共享主仓供货。两座电炉分别炼铁和炼铜。装配机登记了铁板、铜线、驱动器和采矿机样板，终端已排入首批工单。",
                "打开合成终端，再下单 5 台采矿机。用「进行中」查看各工位接到的任务。"),
            new Visit("九工位装配","assembler",-2,0,
                "这台谐振装配机有九个工位。前几格分别做铁板、铜线和驱动器，其余只接工单。机器按正在加工的工位数取电。",
                "打开「工位派工」改变某一格的配方。再下工单，观察样板任务怎样穿插到常驻生产中。"),
            new Visit("隔离冶炼","me_drive",-9,5,
                "这台 ME 驱动器安装了 1K 和 4K 两枚存储元件。它从主仓调入铁锭和煤炭。旁边的电力高炉只从这个子网取料，钢锭经空卡输出仓进入主仓。",
                "在「输入输出规则」暂停煤炭调拨。子网余煤耗尽后高炉等待，恢复规则即可继续。"),
            new Visit("蒸汽与化学","steam_boiler",-5,6,
                "取水泵、锅炉、汽轮机和冷凝器组成一套热力回路。接在锅炉前方的化学反应器用高压蒸汽蚀刻基板。",
                "把锅炉的保留煤量改到 32。点一旁的化学反应器检查蒸汽，再从终端预览一批蚀刻电路板。"),
            new Visit("序列装配","line_factory",-14,6,
                "铜箔先压成覆铜基板，再送去蚀刻，最后由这座有序装配线将蚀刻板、电路和金锭组合成高级电路。",
                "查看配方链，再打开结构页逐层检查机壳和仓口。在蓝图里选中任一仓口，就能复制完整设备。"),
            new Visit("核能调峰","fusion_plant",8,6,
                "裂变堆使用燃料棒，聚变堆需要氢气和冷却水。第二套取水与电解管线给聚变堆供料。厂区的蓄电站可支撑启动峰值。",
                "切换 25% 和 100% 负载，观察输出和堆温。关掉取水泵后，缓存耗尽会安全停堆。"),
            new Visit("无线供电","flux_sender",1,2,
                "这个无线发射端使用「航天」频道。南边的发射场和恒星能源中枢没有跨区线缆，能源输入仓只接收同名频道的电。",
                "断开发射端，再检查发射场供电。把频道改回「航天」并接通。无线电力不传输合成指令。"),
            new Visit("限量复制","scanner",11,0,
                "这里有扫描仪、UU 物质制造机和复制机。扫描一个样品会留下图样，完成后就能取回实物。复制必须逐批批准。",
                "扫描一枚钻石，等进度结束，在复制机里批准两件。留意所需的 UU，比较一件铁板的成本。"),
            new Visit("发射与返航","launchpad",7,-5,
                "发射场已成型。先将卫星送入轨道，再选一条采矿航线。生存模式会按任务实际消耗火箭、钻头和推进剂。",
                "发射卫星后立即点「定位」看火箭升空。可以试跑三条采矿航线，也可以去西侧的恒星能源中枢建造恒星环。")
        };
        static void PopulateShowcase(SaveGame save){
            var f=save.factory;
            if(!f.creative||f.machines.Count!=0||save.showcase)throw new InvalidOperationException("示范工厂只在新建的创造世界中生成");
            var land=new VoxelTerrain(save.seed,save.edits,f);
            // Keep the natural ore surface under both drills. Leave planted strips
            // and the beach between the main yard and the separate launch facilities.
            void Floor(int x0,int z0,int x1,int z1,string baseTile){
                for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                    for(int y=land.Top(x,z,255);y>=65;y--)land.Set(x,y,z,"air");
                    if(Math.Abs(x)<=5&&z>=-1&&z<=1&&Catalog.IsOre(land.Get(x,64,z)))continue;
                    string tile=x==x0||x==x1||z==z0||z==z1?"steel_floor":
                        z==4||z==9||x%6==0?"grate":baseTile;
                    land.Set(x,64,z,tile);
                }
            }
            Floor(-17,3,13,12,"tiles");
            Floor(-6,-1,6,3,"concrete");
            Floor(-16,-7,-6,1,"tiles");
            Floor(10,-2,16,3,"tiles");
            Floor(4,-10,10,-4,"steel_floor");
            Floor(-5,-8,-1,-4,"tiles");
            void Check(string error){if(error!=null)throw new InvalidOperationException("示范区建造失败  "+error);}
            Machine Put(string id,int x,int z,int turns=0){
                Check(f.Place(id,x,65,z,turns,land.Get(x,64,z)));
                var m=f.At(x,65,z);
                if(Factory.Multi(id))Check(f.AssembleStructure(m,
                    (xx,yy,zz)=>land.Get(xx,yy,zz)=="air"?null:"地形未清空",
                    (xx,yy,zz)=>land.Get(xx,yy,zz)!="air"&&land.Get(xx,yy,zz)!="water"));
                return m;
            }
            void Wire(int x,int z){if(f.At(x,65,z)==null)Put("cable",x,z);}
            Machine bank,drive,high,launch;
            using(f.Batch()){
                foreach(int k in new[]{-1,1}){
                    var mine=Put("miner",k*4,0);
                    var rule=f.Dispatch(mine.ore);
                    rule.low=2050;rule.high=2176;rule.paused=false;
                    var smelter=Put("furnace",k*3,0);
                    string metal=k<0?"iron_ingot":"copper_ingot";
                    Check(f.SetRecipe(smelter,metal));Check(f.TogglePattern(smelter,metal));
                    Put("generator",k,0);Put("energy_cell",k,1);Put("cpu",k*2,1);
                }
                bank=Put("assembler",-2,0);Check(f.Upgrade(bank,9,4));
                Check(f.InstallPart(bank,"augment_efficiency"));Check(f.InstallPart(bank,"augment_speed"));
                foreach(string id in new[]{"plate","wire","motor","miner","generator","cable"})Check(f.TogglePattern(bank,id));
                for(int i=0;i<9;i++)Check(f.SetBayRecipe(bank,i,i==0?"plate":i==1?"wire":i==2?"motor":"-"));
                Put("assembler",2,0);Put("terminal",0,0);Put("controller",0,1);
                Put("engineering",-2,2);Put("exchange",-1,2);Put("flux_sender",0,2);
                Check(f.ConfigureFlux(Put("flux_sender",1,2),"航天"));
                Put("job_memory",2,2);Put("coprocessor",3,2);
                Put("energy_cell",0,3);Put("energy_cell",0,4);
                for(int x=-15;x<=-10;x++)for(int z=-6;z<=-2;z++)Put("solar_panel",x,z);
                for(int x=-15;x<=-10;x++)Put("coal_generator",x,-1);
                for(int x=-10;x<-4;x++)Wire(x,0);
                var line=Put("line_factory",-14,6);
                high=Put("high_furnace",-9,6);Check(f.FitCoils(high));Check(f.FitCoils(high));
                drive=Put("me_drive",-9,5);
                Check(f.RenameNet(drive.uid,"冶炼专线"));
                Check(f.InstallCell(drive.uid,"cell_1k"));Check(f.InstallCell(drive.uid,"cell_4k"));
                Check(f.PutRule(drive.uid,"iron_ingot",false,48,64,16));
                Check(f.PutRule(drive.uid,"coal",false,32,16,4));
                Check(f.SetCard(high.unit.input,drive.uid));Check(f.SelectProcess(high,"steel_ingot",1600));
                var boiler=Put("steam_boiler",-5,6);boiler.target=8;
                Put("pump",-6,5);Put("pipe",-5,5);Put("turbine",-4,5);Put("condenser",-3,5);
                var chem=Put("chemical",-5,4);var press=Put("press",-7,5);
                var foil=Put("press",-8,5);
                Check(f.SelectProcess(foil,"foil",1350));Check(f.SelectProcess(press,"substrate",1350));
                Check(f.SelectProcess(chem,"etched",1350));Check(f.SelectProcess(line,"advanced_circuit",1350));
                foreach(string id in new[]{"foil","substrate","wafer","chassis"})Check(f.TogglePattern(press,id));
                Check(f.TogglePattern(chem,"etched"));
                foreach(string id in new[]{"advanced_circuit","quantum","rocket","solar_sail","star_frame"})Check(f.TogglePattern(line,id));
                Put("reactor",1,6);Put("pump",0,5);
                Put("fusion_plant",8,6);Put("pump",6,5);Put("pipe",7,5);Put("electrolyzer",8,5);
                Put("electrolyzer",8,4);Put("pump",9,4);
                var oxygen=Put("chemical",9,5);Check(f.TogglePattern(oxygen,"chip"));Check(f.TogglePattern(oxygen,"propellant"));
                for(int x=-14;x<=10;x++)Wire(x,5);
                for(int x=-14;x<=10;x++)Wire(x,4);
                Put("flux_receiver",11,1);Put("scanner",11,0);
                var maker=Put("uu_maker",12,0);maker.target=1030;
                Put("replicator",13,0);Put("energy_cell",12,1);
                launch=Put("launchpad",7,-5,2);
                var star=Put("dyson",-3,-5,2);
                Check(f.ConfigureFlux(launch.unit.receiver,"航天"));
                Check(f.ConfigureFlux(star.unit.receiver,"航天"));
            }
            Check(f.Submit("miner",12));
            for(int tick=0;tick<35;++tick)f.Tick();
            Check(f.CaptureLayout(new List<Machine>{bank},bank.x,bank.z,"九工位装配",out Stamp work));
            Check(f.CaptureLayout(new List<Machine>{high,drive},-10,5,"独立冶炼单元",out Stamp steel));
            save.stamps.Add(work);save.stamps.Add(steel);
            foreach(var visit in tour)save.marks.Add(new Marker{x=visit.x,z=visit.z,name=visit.title});
            save.x=.5f;save.z=3.5f;save.showcase=true;
        }
        void TourPanel(){
            Window(150,65,1140,680,"示范工厂","创造模式    /    独立存档    ·    可任意改建");
            for(int i=0;i<tour.Length;i++){
                var stop=tour[i];var row=new Rect(176,153+54*i,320,48);
                Skin(row,tourStop==i?"active":Hover(row)?"button":"slot");
                Icon(new Rect(190,row.y+8,32,32),stop.id);
                Text(new Rect(234,row.y,244,48),(i+1).ToString("00")+"    "+stop.title,17,tourStop==i?Accent:Ink,Left,true);
                if(Hit(row))tourStop=i;
            }
            var item=tour[tourStop];var m=F.At(item.x,65,item.z);
            if(m?.id!=item.id)m=null;
            Skin(new Rect(515,153,748,481),"panel");
            Icon(new Rect(547,185,65,65),item.id);
            Text(new Rect(634,181,560,42),item.title,26,Ink,Left,true);
            Text(new Rect(634,226,580,31),Catalog.Name(item.id)+"    ·    X "+item.x+"    Y 65    Z "+item.z,16,Muted);
            Box(new Rect(543,278,686,1),Edge);
            Text(new Rect(546,302,676,98),item.description,18,Ink,Left,false,true);
            Text(new Rect(546,414,672,32),"可以试试",17,Gold,Left,true);
            Text(new Rect(546,452,676,84),item.experiment,17,Ink,Left,false,true);
            Skin(new Rect(542,548,691,58),"slot");
            Text(new Rect(557,553,660,47),m==null?"示范位置已改建，可回原址查看。":"设备 #"+m.uid+"    /    "+m.status+
                "    ·    "+(m.online?"已通电":"等待供电")+"    ·    产出 "+m.made.ToString("N0"),16,m!=null&&m.online?Accent:Gold);
            Text(new Rect(178,657,335,54),"随时点击左上方「示范导览」返回。",16,Muted);
            if(Btn(new Rect(516,658,149,49),"返回   Esc"))Open("");
            if(Btn(new Rect(676,658,149,49),"下一站    ›"))tourStop=(tourStop+1)%tour.Length;
            if(Btn(new Rect(837,658,193,49),"定位到现场")){
                Jump(item.x,item.z,65);game.zoom=7.2f;
            }
            if(Btn(new Rect(1042,658,220,49),"打开设备",true,m!=null)){
                if(item.id=="terminal")Open("terminal");
                else if(item.id=="flux_sender")OpenUpgrade(m,2);
                else Open("machine",m);
            }
        }
    }
}
