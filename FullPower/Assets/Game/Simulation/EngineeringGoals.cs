using System;
using System.Collections.Generic;

namespace FullPower
{
    /// <summary>Persistent field notes for the industrial campaign. No rewards or hidden gates.</summary>
    public sealed class EngineeringGoal
    {
        public readonly string name,icon,tech,product,how;
        public readonly int target;
        public readonly Func<Factory,int> measure;
        public EngineeringGoal(string title,string art,string technology,string recipe,int count,string detail,Func<Factory,int> progress){
            name=title;icon=art;tech=technology;product=recipe;how=detail;target=count;measure=progress;
        }
    }

    public sealed partial class Factory
    {
        public static readonly string[] ChapterNames={"从矿脉到样板","冶金与热力","精密制造","高功率电网","轨道与恒星"};
        public static readonly string[] ChapterBadges={"badge_ore","badge_factory","advanced_circuit","badge_atom","badge_orbit"};
        public const int GoalsPerChapter=4;
        public static readonly EngineeringGoal[] Projects={
            new EngineeringGoal("第一批金属","iron_ingot","","iron_ingot",3,
                "空包开局先做工作台和石炉。工业开局把矿机放在原生铁矿旁，和发电机、电炉接到同一片电网。",f=>f.Made("iron_ingot")),
            new EngineeringGoal("递归派工","pattern","automation","miner",1,
                "用空白样板登记铁板、铜线、驱动器和采矿机。接通终端，在工单页下单一台采矿机。",f=>f.orderedMiners),
            new EngineeringGoal("深入矿带","diamond","deep_survey","diamond",1,
                "完成深井测绘后按 M 探测钻石，定位钻位。挖出矿层上方两格相邻空间，接好采矿机与供电，再交给电炉。",f=>f.Made("diamond")),
            new EngineeringGoal("第一枚聚能核心","core","fusion","core",1,
                "准备铂锭、储能元件、处理器和驱动器。终端预览可逐项补齐样板，完成核心工单会开放工业委托。",f=>f.orderedCores),
            new EngineeringGoal("准备新厂区","engineering","earthmoving","engineering",1,
                "制造一座工程站。按 J 选择地板或清空区域。控制器放置后也可以从结构页自动选中工地。",f=>f.Made("engineering")),
            new EngineeringGoal("高炉出钢","steel_ingot","plant","high_furnace",8,
                "按 R 旋转控制器的结构投影。补齐机壳、线圈和仓口后自动建造。准备铁锭和煤，接入能承担启动峰值的电源。",f=>f.Made("steel_ingot")),
            new EngineeringGoal("蒸汽回路","steam_boiler","fluids","steam_boiler",160,
                "将水泵接到锅炉正面或物料仓，保证有煤和启动电力。管道可把高压蒸汽送往汽轮机或化学反应器。",f=>f.Made("steam")),
            new EngineeringGoal("耐热冶金","heat_alloy","plant","coil2",4,
                "用第一批钢锭制作镍铬线圈组，在高炉更换线圈，达到 3,600 K。精密探地可找到钨矿。",f=>f.Made("heat_alloy")),
            new EngineeringGoal("蚀刻电路","etched","precision","etched",4,
                "冲压铜箔，配合玻璃制成覆铜基板。化学反应器每批消耗 16 单位蒸汽，接到锅炉或用子网卡供料。",f=>f.Made("etched")),
            new EngineeringGoal("自动封装","advanced_circuit","precision","line_factory",4,
                "为有序装配线留出 3 × 6 的地面。把蚀刻板、电路和金锭送去封装，可以指定常驻工艺或登记样板。",f=>f.Made("advanced_circuit")),
            new EngineeringGoal("光刻芯片","chip","precision","chip",4,
                "把电解机接入水路。冲压石英晶圆后，用青金石和 12 单位氧气在化学反应器里完成光刻。",f=>f.Made("chip")),
            new EngineeringGoal("量子处理器","quantum","precision","quantum",2,
                "在有序装配线合并芯片、高级电路、处理器和铂锭。可给这条线单独分配 ME 子网，保留生产物资。",f=>f.Made("quantum")),
            new EngineeringGoal("裂变并网","reactor","nuclear","reactor",1,
                "为反应堆提供燃料棒和冷却水，保持启动电源接通。把余汽分给汽轮机，可以回收额外电力。",f=>f.fissionOnline?1:0),
            new EngineeringGoal("极限炉温","superalloy","plant","coil3",4,
                "安装钨钢线圈组，达到 5,400 K。把钨钢、锇锭和铱锭冶炼为超耐热合金。",f=>f.Made("superalloy")),
            new EngineeringGoal("聚变点火","fusion_plant","plasma","fusion_plant",1,
                "先用裂变电源或蓄电站准备 2,520 kW 点火功率。持续供水和氢气，检查反应堆温度与出力。",f=>f.fusionOnline?1:0),
            new EngineeringGoal("整装待发","rocket","orbit","rocket",1,
                "在有序装配线生产运载火箭。发射卫星前用化学反应器把氢气制成推进剂。",f=>f.Made("rocket")),
            new EngineeringGoal("第一颗卫星","satellite","orbit","launchpad",1,
                "在 5 × 5 的空地安装发射场，装入火箭、卫星和推进剂。完成遥测后可以研究卫星勘探。",f=>f.space.satellites),
            new EngineeringGoal("获得天外资源","drill","orbit","drill",1,
                "选择一条采矿航线并准备钻头。返航前为输出仓留出空间。需要连续航行时，可以启用自动复飞。",f=>f.space.returnTrips),
            new EngineeringGoal("首个恒星扇区","solar_sail","helios","dyson",1,
                "发射场保持在线，另建恒星能源中枢。首个扇区需要 8 张太阳帆、2 个框架、1 枚核心、1 枚火箭与 4 份推进剂。",f=>f.space.segments),
            new EngineeringGoal("能量全满！","badge_sun","helios","star_frame",StarGoal,
                "每个扇区都会提高发电量。后续扇区逐步增加用料，检查终端预留和量产速度。闭合恒星环后可接入 100 MW 的电源。",f=>f.space.segments)
        };
        public int[] projectTicks;
        public bool fissionOnline,fusionOnline;
        public int ProjectProgress(int i){
            var goal=Projects[i];
            if(ProjectComplete(i))return goal.target;
            return Math.Min(goal.target,Math.Max(0,goal.measure(this)));
        }
        public bool ProjectComplete(int i)=>i>=0&&projectTicks!=null&&i<projectTicks.Length&&projectTicks[i]>0;
        public int CompletedProjects{get{
            int n=0;for(int i=0;i<Projects.Length;i++)if(ProjectComplete(i))n++;
            return n;
        }}
        public int NextProject(){
            for(int i=0;i<Projects.Length;i++)if(!ProjectComplete(i))return i;
            return Projects.Length-1;
        }
        public void NoteProjects(){
            if(projectTicks==null||projectTicks.Length<Projects.Length)Array.Resize(ref projectTicks,Projects.Length);
            for(int i=0;i<Projects.Length;i++){
                if(projectTicks[i]==0&&Projects[i].measure(this)>=Projects[i].target)projectTicks[i]=Math.Max(1,ticks);
            }
        }
    }
}
