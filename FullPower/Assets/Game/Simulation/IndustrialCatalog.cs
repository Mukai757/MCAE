using System;
using System.Collections.Generic;

namespace FullPower
{
    /// <summary>Machine-specific processes still have real recipes, so order previews see the full chain.</summary>
    public static partial class Catalog
    {
        static void RegisterIndustry()
        {
            void Floor(string id,string name,int n,params Stack[] inputs){
                I(id,name,"地形","可单独放置，也可在施工台上拖框铺设。");
                R(id,n,0.8f,true,inputs);
            }
            void MachinePart(string id,string name,string desc,string tech,params Stack[] inputs){
                I(id,name,"设备",desc,tech);
                R(id,1,3f,false,inputs);
            }
            void Component(string id,string name,string desc,string tech,int count,params Stack[] inputs){
                I(id,name,"零件",desc,tech);
                R(id,count,1.8f,false,inputs);
            }
            void Process(string id,string name,string tech,string station,int n,float seconds,params Stack[] inputs){
                I(id,name,"材料","需在"+Name(station)+"加工。打开设备可查看工艺条件。",tech);
                R(id,n,seconds,false,inputs);
                Recipe(id).machine=station;
            }

            Floor("tiles","工业地板",4,S("stone"));
            Floor("concrete","混凝土",8,S("stone",2),S("sand"));
            Floor("steel_floor","钢制地板",8,S("plate"));
            Floor("glass","玻璃",2,S("sand"));
            Floor("brick","砖块",4,S("dirt",2));
            Floor("grate","散热格栅",8,S("plate"),S("wire"));
            T("earthmoving","工程施工","engineering","施工站获得大范围整地、整区清空、分层开挖及自动回收能力。",18,"automation",S("motor",2),S("iron_ingot",6));
            MachinePart("engineering","工程站","建好后通电。在施工面板选择施工站并框选范围。","earthmoving",S("plate",8),S("motor",3),S("circuit",2));
            T("trade","工业通信","exchange","向外部工业基地交付物资，以工业券换取临时紧缺的原料。",12,"automation",S("circuit",2),S("wire",4));
            MachinePart("exchange","贸易信标","启用贸易和工业事件。打开信标或工业总览查看。","trade",S("circuit",2),S("wire",6),S("plate",2));

            T("subnets","独立存储网络","me_drive","主仓照常使用。给驱动器安装存储元件，按库存规则隔离物资。",24,"channels",S("processor",1),S("redstone",4),S("quartz",4));
            MachinePart("me_drive","ME 驱动器","一台驱动器建立一个独立子网，容纳物品和流体。可装 10 枚存储元件。","subnets",S("circuit",4),S("plate",6),S("quartz",2));
            Component("ae_card","网络身份卡","插入输入仓或输出仓，绑定子网。空槽默认使用主仓。","subnets",2,S("circuit"),S("quartz"),S("redstone"));
            Component("cell_1k","1K 存储元件","子网容量增加 1,024 单位。","subnets",1,S("quartz",2),S("redstone",2),S("wire",3));
            Component("cell_4k","4K 存储元件","子网容量增加 4,096 单位。","subnets",1,S("cell_1k",3),S("circuit",2));
            Component("cell_16k","16K 存储元件","子网容量增加 16,384 单位。","subnets",1,S("cell_4k",3),S("processor"));
            Component("cell_64k","64K 存储元件","子网容量增加 65,536 单位。","subnets",1,S("cell_16k",3),S("processor",2),S("diamond"));

            T("plant","大型设备","high_furnace","布置控制器后点击设备，预览结构并领用材料。高炉接入电力后能冶炼钢。",25,"metallurgy",S("alloy",4),S("motor",2),S("circuit",2));
            MachinePart("casing","工业机壳","大型机器的结构方块。由控制器按图建造。","plant",S("plate"),S("stone",2));
            Recipe("casing").count=4;
            MachinePart("coil","加热线圈","白铜线圈。控制器可整体更换线圈组以提升温度。","plant",S("wire",4),S("nickel_ingot"));
            Recipe("coil").count=4;
            MachinePart("input_hatch","输入仓","为结构接入主仓或子网，可插入网络身份卡。","plant",S("plate",2),S("circuit"));
            MachinePart("output_hatch","输出仓","接收成品。空槽回主仓，插卡后按指定子网结算。","plant",S("plate",2),S("circuit"));
            MachinePart("energy_hatch","能源输入仓","本地供电或无线接收。默认匹配主网频道。","plant",S("plate",2),S("wire",4),S("redstone"));
            MachinePart("high_furnace","电力高炉","3×3×4 多方块。白铜线圈可冶炼钢，升级后解锁更高温工艺。","plant",S("furnace",2),S("alloy",2),S("circuit",2));
            MachinePart("press","精密冲压机","单方块，生产铜箔、薄板、晶圆与航天构件。","plant",S("motor",2),S("diamond"),S("plate",4));
            Process("steel_ingot","钢锭","plant","high_furnace",8,4,S("iron_ingot",8),S("coal",2));
            Process("foil","铜箔","plant","press",4,1.5f,S("copper_ingot",2));
            Process("chassis","精密机架","plant","press",2,2,S("steel_ingot",2),S("aluminum_ingot",2));
            Component("coil2","镍铬线圈组","用于高炉升级，最高工艺温度 3,600 K。","plant",1,S("steel_ingot",6),S("nickel_ingot",4),S("coil",4));
            Process("heat_alloy","钨钢","plant","high_furnace",4,5,S("steel_ingot",3),S("tungsten_ingot",2));
            Component("coil3","钨钢线圈组","用于高炉升级，最高工艺温度 5,400 K。","plant",1,S("heat_alloy",6),S("platinum_ingot",2),S("coil2"));
            Process("superalloy","超耐热合金","plant","high_furnace",4,7,S("heat_alloy",3),S("osmium_ingot",2),S("iridium_ingot"));
            T("fluids","热力与管道","steam_boiler","将泵站、锅炉、汽轮机和冷凝器以相邻管道连接。物品仍通过共享库存流动。",20,"powergrid metallurgy",S("alloy",3),S("wire",8),S("motor",2));
            foreach(string fluid in Factory.FluidIds)
                I(fluid,Factory.FluidName(fluid),"流体","由本地管网输送。可用流体接口在管网与存储之间定量交换。","fluids");
            MachinePart("pipe","工业管道","连接相邻流体设施。不同流体使用独立通道，不与电网连通。","fluids",S("copper_ingot",2),S("iron_ingot"));
            Recipe("pipe").count=12;
            MachinePart("pump","取水泵","在地表抽取地下水。邻接管道可向锅炉与反应堆供水。","fluids",S("motor"),S("wire",4),S("plate",2));
            MachinePart("fluid_port","流体接口","将所选流体从共享库存或子网导入管网，也可反向导出。","fluids",S("circuit"),S("pipe",2),S("motor"));
            MachinePart("steam_boiler","工业锅炉","多方块。消耗煤和水，在局部管网中产生高压蒸汽。","fluids",S("alloy",4),S("furnace"),S("pipe",2));
            MachinePart("turbine","蒸汽轮机","将蒸汽转化为电力。冷凝器可回收排出的乏汽。","fluids",S("motor",3),S("pipe",2),S("alloy",4));
            MachinePart("condenser","冷凝器","回收乏汽，循环供水。","fluids",S("wire",4),S("pipe",2),S("plate",2));
            T("precision","精密制造","line_factory","多工序生产精密电路。供水电解可获得氢气和氧气。",32,"plant fluids parallel",S("steel_ingot",4),S("processor",2),S("diamond"));
            MachinePart("electrolyzer","电解机","从水中分离氢气与氧气，供应化工和聚变。","precision",S("chassis"),S("circuit",3),S("pipe"));
            MachinePart("chemical","化学反应器","连接管网并提供流体，生产蚀刻材料和航天推进剂。","precision",S("chassis",2),S("circuit",4),S("pipe",4));
            MachinePart("line_factory","有序装配线","多方块。大批量封装电路、芯片和高级组件，支持样板。","precision",S("chassis",3),S("assembler",2),S("processor",2));
            Process("substrate","覆铜基板","precision","press",4,2,S("glass",2),S("foil",4));
            Process("etched","蚀刻电路板","precision","chemical",4,3,S("substrate",4),S("redstone",2));
            Process("advanced_circuit","高级电路","precision","line_factory",4,3,S("etched",4),S("circuit",4),S("gold_ingot"));
            Process("wafer","石英晶圆","precision","press",4,2,S("quartz",4),S("diamond"));
            Process("chip","光刻芯片","precision","chemical",4,3,S("wafer",4),S("lapis",2));
            Process("quantum","量子处理器","precision","line_factory",2,5,S("chip",2),S("advanced_circuit",2),S("processor",2),S("platinum_ingot"));
            Component("drill","金刚石钻头","用于深层工程和小行星开采。","precision",1,S("chassis"),S("diamond",2),S("motor"));

            T("nuclear","受控裂变","reactor","接入水和裂变燃料。反应堆自动控温，可利用蒸汽二次发电。",42,"precision storage",S("advanced_circuit",4),S("lead_ingot",6),S("uranium_ingot",2));
            MachinePart("reactor","裂变反应堆","大型反应堆。设置负载，连接冷却水，投放燃料棒。","nuclear",S("chassis",4),S("lead_ingot",8),S("advanced_circuit",4));
            Component("fuel_rod","裂变燃料棒","在反应堆内释放能量。","nuclear",2,S("uranium_ingot",2),S("lead_ingot"),S("steel_ingot"));
            T("plasma","聚变供电","fusion_plant","先由储能提供启动峰值，再以氢气和冷却水维持反应。",50,"nuclear fusion",S("quantum",2),S("superalloy",4),S("core"));
            MachinePart("fusion_plant","聚变反应堆","大型聚变环。高峰值点火，冷却不足时安全停堆。","plasma",S("quantum",4),S("superalloy",8),S("core",2));
            T("replication","物质重构","replicator","扫描实物，消耗富余电力合成 UU。复制机只按明确指令补缺。",35,"precision storage",S("advanced_circuit",3),S("battery",3),S("iridium_ingot"));
            I("uu","UU 物质","材料","一台满载物质制造机每 30 秒产出一单位。可用扫描仪记录样品。","replication");
            MachinePart("scanner","物质扫描仪","存储首次取得的实物图样，显示复制耗量。","replication",S("advanced_circuit",2),S("chassis"),S("quartz",4));
            MachinePart("uu_maker","物质制造机","使用低优先级电能制备 UU 物质，达到储备上限后自动停止。","replication",S("advanced_circuit",4),S("battery",4),S("chassis",2));
            MachinePart("replicator","物质复制机","手动批准少量缺件，消耗已储备的 UU 和电能。","replication",S("quantum"),S("advanced_circuit",4),S("chassis",2));

            T("orbit","轨道工程","rocket","建设发射场，部署卫星，派出采矿火箭。",48,"precision fusion",S("core"),S("quantum"),S("aluminum_ingot",8));
            Process("propellant","低温推进剂","orbit","chemical",4,3,S("aluminum_ingot"),S("coal"));
            Process("rocket","运载火箭","orbit","line_factory",1,6,S("chassis",3),S("motor",4),S("advanced_circuit",2),S("heat_alloy",2));
            Component("satellite","测绘卫星","部署至轨道，解锁小行星和深空遥测。","orbit",1,S("processor",3),S("quantum"),S("chassis",2));
            MachinePart("launchpad","轨道发射场","安装火箭，选择任务和返航目标。控制器负责调度。","orbit",S("heat_alloy",6),S("advanced_circuit",4),S("chassis",4));
            T("helios","恒星能源工程","dyson","将太阳帆、框架和聚能核心部署至轨道。逐步点亮恒星环。",60,"orbit plasma",S("core",2),S("quantum",4),S("superalloy",6));
            Process("solar_sail","薄膜太阳帆","helios","line_factory",8,4,S("foil",8),S("wafer",4),S("aluminum_ingot",4));
            Process("star_frame","恒星框架","helios","line_factory",2,5,S("superalloy",4),S("chassis",4),S("advanced_circuit",2));
            MachinePart("dyson","恒星能源中枢","组织恒星工程发射，建成后将轨道能量接入所处电网。","helios",S("quantum",4),S("core",2),S("superalloy",8));
        }
    }
}
