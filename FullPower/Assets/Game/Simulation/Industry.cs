using System;
using System.Collections.Generic;

namespace FullPower
{
    [Serializable]
    public sealed class IndustrialUnit
    {
        public int uid,parent,card,heat=1800;
        public int[] tanks = new int[5];
        public int port,flowRate=20,feed,control=100,temperature,runTicks,wait,mission,missionType;
        public bool exporting,ignited,repeat;
        public int copies;
        public string activeRecipe="",sample="";
        public float work;
        [NonSerialized] public Machine input,output,receiver;
        [NonSerialized] public bool formed;
        [NonSerialized] internal Loop loop;
        [NonSerialized] internal int powerOut;
        [NonSerialized] internal bool startRequest,hasWork;
        [NonSerialized] internal string message;
    }
    public sealed partial class Machine
    {
        [NonSerialized] public IndustrialUnit unit;
    }
    [Serializable]
    public sealed class SpaceState
    {
        public int satellites,returnTrips,segments,frames,sails,launches,missionSerial,starUid;
        public bool complete;
        public string report="";
    }
    internal sealed class Loop
    {
        internal List<Machine> stations=new List<Machine>();
        internal int pipes;
    }

    public sealed partial class Factory
    {
        public SpaceState space=new SpaceState();
        public List<IndustrialUnit> plantUnits=new List<IndustrialUnit>();
        public List<string> sampleBook=new List<string>();
        [NonSerialized] public string industryNotice="";
        [NonSerialized] readonly Dictionary<int,Machine> byIndustry=new Dictionary<int,Machine>();
        [NonSerialized] readonly List<Machine> facilities=new List<Machine>();
        [NonSerialized] bool pipesDirty=true;
        public IReadOnlyList<Machine> Facilities=>facilities;

        partial void IndustryAfterLoad(){
            space??=new SpaceState();sampleBook??=new List<string>();
            subnets??=new List<StorageNetwork>();
            plantUnits??=new List<IndustrialUnit>();
            RestoreMissions();
            byIndustry.Clear();facilities.Clear();plantClearance.Clear();pipesDirty=true;
            var map=new Dictionary<int,IndustrialUnit>();
            foreach(var state in plantUnits)if(state!=null)map[state.uid]=state;
            plantUnits.Clear();
            foreach(var net in subnets)net.drive=null;
            foreach(var m in machines){
                if(!Industrial(m.id))continue;
                if(!map.TryGetValue(m.uid,out var u))u=new IndustrialUnit{uid=m.uid};
                if(u.tanks==null||u.tanks.Length!=5)Array.Resize(ref u.tanks,5);
                if(u.heat<1800)u.heat=1800;
                u.sample??="";u.activeRecipe??="";u.loop=null;
                LinkUnit(m,u);
            }
            foreach(var m in facilities)if(Multi(m.id))BindShell(m,Shape(m));
        }
        void LinkUnit(Machine m,IndustrialUnit u){
            byIndustry[m.uid]=m;m.unit=u;facilities.Add(m);plantUnits.Add(u);
            if(m.id=="me_drive")BindDrive(m);
        }
        partial void IndustryPlaced(Machine m){
            if(!Industrial(m.id))return;
            LinkUnit(m,new IndustrialUnit{uid=m.uid});
            if(m.id=="uu_maker"){m.priority=-1;m.target=64;}
            if(m.id=="pump")m.priority=2;
            pipesDirty=true;
        }
        // Include every return in Grid.Remove's single overflow check before mutating anything.
        void AddPlantReturns(Machine m,List<Stack> returns){
            var u=m.unit;if(u==null)return;
            if(m.id=="scanner"&&!string.IsNullOrEmpty(u.sample))Change(returns,u.sample,1);
            if(m.id=="replicator"&&u.feed>0)Change(returns,"uu",u.feed);
            if(creative)return;
            if(m.id=="me_drive"&&Subnet(m.uid) is StorageNetwork net)
                foreach(var cell in net.cells)Change(returns,cell,1);
            if(u.card!=0)Change(returns,"ae_card",1);
            if(u.heat>=3600)Change(returns,"coil2",1);
            if(u.heat>=5400)Change(returns,"coil3",1);
            for(int k=0;k<FluidIds.Length;k++)if(u.tanks[k]>0)Change(returns,FluidIds[k],u.tanks[k]);
        }
        partial void IndustryRemove(Machine m,ref string error){
            var u=m.unit;
            if(u==null||error!=null)return;
            if(OwnerOf(m)!=null){error="先在控制器中拆解完整结构";return;}
            if(Multi(m.id)&&(u.formed||facilities.Exists(x=>x.unit.parent==m.uid))){error="请先在控制器回收结构";return;}
            if(u.mission!=0||u.copies>0||!string.IsNullOrEmpty(u.activeRecipe)){
                error="正在处理批次，请等待完成或停止任务";return;
            }
            if(m.id=="me_drive"){
                var net=Subnet(m.uid);
                if(net!=null){
                    if(net.Used>0){error="请先将子网物资转移至主仓";return;}
                    if(facilities.Exists(x=>x.unit.card==m.uid)){error="有设备仍绑定该子网，请先拔卡";return;}
                    subnets.Remove(net);
                }
            }
            if(space.starUid==m.uid)space.starUid=0;
            byIndustry.Remove(m.uid);facilities.Remove(m);plantUnits.Remove(u);
            pipesDirty=true;
        }
        public int InputNetwork(Machine host)=>host?.unit?.input?.unit?.card??host?.unit?.card??0;
        public int OutputNetwork(Machine host)=>host?.unit?.output?.unit?.card??host?.unit?.card??0;
        bool ReadyStructure(Machine m)=>!Multi(m.id)||m.unit.formed&&m.unit.input.enabled&&m.unit.output.enabled&&m.unit.receiver.enabled;
        partial void IndustryAccepts(Machine m,Recipe recipe,ref bool allowed){
            if(!ProcessHost(m.id))return;
            allowed&=m.unit!=null&&ReadyStructure(m)&&InputNetwork(m)==0&&OutputNetwork(m)==0&&
                RequiredHeat(recipe.id)<=m.unit.heat;
        }
        public string SelectProcess(Machine m,string id,int limit){
            if(!Valid(m)||!ProcessHost(m.id))return "请选择加工设备";
            if(id!=""&&Catalog.Recipe(id)?.machine!=m.id)return "配方不匹配";
            if(id!=""&&!Unlocked(id))return "尚未研究对应工艺";
            m.selected=id??"";m.target=Math.Max(0,Math.Min(limit,999999));return null;
        }
        public static string FluidFor(string id)=>id switch{
            "etched"=>"steam","chip"=>"oxygen","propellant"=>"hydrogen",_=>""
        };
        public static int FluidCost(string id)=>id=="propellant"?32:id=="chip"?12:id=="etched"?16:0;
        public string ProcessProblem(Machine m,Recipe r,bool checkItems=true){
            var u=m?.unit;
            if(u==null||r==null||m.id!=r.machine)return "请选择工艺";
            if(!Unlocked(r.id))return "研究 "+Catalog.Name(r.tech);
            if(!ReadyStructure(m))return "请检查结构与输入输出仓";
            if(u.heat<RequiredHeat(r.id))return "所需温度 "+RequiredHeat(r.id)+" K";
            int src=InputNetwork(m),dst=OutputNetwork(m);
            if(!CanReach(src)||!CanReach(dst))return "子网已离线";
            if(checkItems){
                if(m.target>0&&StockIn(dst,r.id)>=m.target)return "当前库存已达标";
                foreach(var item in r.cost)if(StockIn(src,item.id)<item.count)return "缺少 "+Catalog.Name(item.id);
            }
            if(FluidCost(r.id)>0){
                string fluid=FluidFor(r.id);
                int have=src==0?FluidAmount(m,fluid):StockIn(src,fluid);
                if(have<FluidCost(r.id))return "缺少 "+Catalog.Name(fluid)+" × "+(FluidCost(r.id)-have);
            }
            return null;
        }
        void TakeFluid(Machine m,Recipe r){
            int src=InputNetwork(m);int n=FluidCost(r.id);if(n==0)return;
            if(src!=0)StockChange(src,FluidFor(r.id),-n);
            else DrawFluid(m,FluidFor(r.id),n);
            Record(FluidFor(r.id),n,true);
        }
        bool AdvanceProcess(Machine m){
            var u=m.unit;
            if(m.product==""&&u.activeRecipe.Length==0){
                if(!Assign(m)){
                    var r=Catalog.Recipe(m.selected);
                    var issue=ProcessProblem(m,r);
                    if(issue!=null){m.status=issue;return false;}
                    foreach(var item in r.cost)StockChange(InputNetwork(m),item.id,-item.count);
                    TakeFluid(m,r);u.activeRecipe=r.id;
                    m.progress=0;
                }
            }
            bool job=m.job>0;
            var recipe=Catalog.Recipe(job?m.product:u.activeRecipe);
            if(recipe==null){m.status="等待工单";return false;}
            if(job){
                if(!m.connected||!HasSlot(m.job)){m.status=m.connected?"等待合成 CPU":"等待工单网络";return false;}
                if(m.progress<=0){
                    var issue=ProcessProblem(m,recipe,false);
                    if(issue!=null){m.status=issue;return false;}
                    TakeFluid(m,recipe);
                }
            }
            if(!CanReach(OutputNetwork(m))){m.status="输出子网离线";return false;}
            if(m.id=="high_furnace")u.ignited=true;
            m.status=job?"加工工单 #"+m.job:"生产 "+recipe.name;
            float scale=m.id=="line_factory"?3f:m.id=="high_furnace"?1+(u.heat-RequiredHeat(recipe.id))/3600f:1;
            m.progress=Math.Min(1,m.progress+.1f*m.rate*scale/recipe.seconds);
            if(m.progress<.99999f)return true;
            if(job){Produce(m,recipe,false);return true;}
            int dst=OutputNetwork(m);
            if(FreeIn(dst,recipe.id)<recipe.count){m.status="等待输出空间";return false;}
            StockChange(dst,recipe.id,recipe.count);
            foreach(var c in recipe.cost)Record(c.id,c.count,true);
            Record(recipe.id,recipe.count);OnFactoryOutput(recipe.id,recipe.count,0);
            m.made+=recipe.count;u.activeRecipe="";m.progress=0;return true;
        }
        public string AbortProcess(Machine m){
            if(!Valid(m)||!ProcessHost(m.id))return "请先选择生产线";
            var u=m.unit;
            if(m.job>0)return "请在终端撤销对应的工单";
            var r=Catalog.Recipe(u.activeRecipe);
            if(r!=null){
                int src=InputNetwork(m);
                long needed=0;foreach(var it in r.cost)needed+=it.count;
                if(src==0){var overflow=OverflowOnReturn(new List<Stack>(r.cost));if(overflow!=null)return overflow;}
                if(src!=0&&(!CanReach(src)||Subnet(src).Free<needed))return "原子网无法退料，请先腾出空间并接通电源";
                foreach(var it in r.cost)StockChange(src,it.id,it.count);
            }
            u.activeRecipe="";m.selected="";m.progress=0;m.active=false;return null;
        }
        // Reserve the actual process load before settling electricity. In particular a
        // registered pattern is not a heat request until a runnable CPU order arrives.
        bool HasPlantWork(Machine m){
            var u=m.unit;
            if(u.activeRecipe!="")return true;
            if(m.job!=0)return m.connected&&HasSlot(m.job);
            if(m.selected!=""&&ProcessProblem(m,Catalog.Recipe(m.selected))==null)return true;
            if(m.patterns.Count==0||orders.Count==0)return false;
            foreach(var o in orders){
                if(!o.allocated)continue;
                foreach(var step in o.steps){
                    if(!m.patterns.Contains(step.id))continue;
                    var r=Catalog.Recipe(step.id);
                    if(CanProcess(m,r)&&Prepared(o,r))return true;
                }
            }
            return false;
        }
        partial void IndustryPower(Machine m,ref int demandKW,ref int generationKW,ref int startupKW){
            var u=m.unit;if(u==null||!m.enabled)return;
            if(!ReadyStructure(m)){demandKW=0;generationKW=0;return;}
            generationKW=u.powerOut;
            if(ProcessHost(m.id)){
                u.hasWork=HasPlantWork(m);
                if(!u.hasWork){demandKW=0;return;}
            }
            demandKW=m.id switch{
                "engineering"=>u.work>0?48:2,"me_drive"=>12,"exchange"=>5,"press"=>38,"chemical"=>80,"line_factory"=>148,
                "high_furnace"=>u.heat/15,"pump"=>12,"condenser"=>10,"electrolyzer"=>80,"fluid_port"=>4,
                "steam_boiler"=>8,"reactor"=>u.startRequest?40:0,"fusion_plant"=>u.startRequest?120:0,
                "scanner"=>u.sample==""?1:40,"replicator"=>u.copies>0?180:1,
                "uu_maker"=>m.target==0||Count("uu")<m.target?1000:0,
                "launchpad"=>u.mission>0?320:8,"dyson"=>u.mission>0?480:0,_=>0};
            if(!u.ignited){
                if(m.id=="high_furnace"&&u.hasWork)startupKW=160;
                if(m.id=="reactor"&&u.startRequest)startupKW=180;
                if(m.id=="fusion_plant"&&u.startRequest)startupKW=2400;
            }
        }
        partial void IndustryBeforeTick(){
            if(facilities.Count==0)return;
            EnsurePipes();
            foreach(var m in facilities){
                var u=m.unit;
                u.powerOut=0;u.startRequest=false;
                if(!m.enabled||!ReadyStructure(m))continue;
                if(m.id=="dyson"&&space.starUid==m.uid)u.powerOut=OrbitPower;
                else if(m.id=="turbine"||m.id=="reactor"||m.id=="fusion_plant")PrepareGenerator(m);
            }
        }
        partial void IndustryTick(){
            AdvanceTrade();
            if(facilities.Count==0)return;
            TickRules();
            foreach(var m in facilities){
                var u=m.unit;
                m.active=false;
                if(!m.enabled){u.ignited=false;m.status="已关闭";continue;}
                if(m.id=="pipe"){m.status="流体连接";continue;}
                if(ShellPart(m.id)){m.status=u.parent>0?"已连接控制器":"未绑定结构";continue;}
                m.elapsedTicks++;
                if(!ReadyStructure(m)){m.status=u.formed?"仓口未启用":"等待建造结构";u.ignited=false;continue;}
                if(!m.startupOK){m.status="等待启动峰值";continue;}
                if((m.id=="reactor"||m.id=="fusion_plant"||m.id=="turbine")&&!u.startRequest&&u.powerOut==0&&u.message!=null){
                    m.status=u.message;m.progress=u.temperature/1000f;continue;
                }
                if(!m.online||m.rate<=0){u.ignited=false;m.status="等待供电";continue;}
                if(ProcessHost(m.id)){
                    if(!u.hasWork){
                        if(u.ignited&&++u.wait>=50)u.ignited=false;
                        m.status=m.job>0?"等待工单网络":m.selected==""?"等待工单":ProcessProblem(m,Catalog.Recipe(m.selected))??"准备开工";
                        continue;
                    }
                    u.wait=0;m.active=AdvanceProcess(m);
                }
                else if(FluidDevice(m.id))m.active=StepFluid(m);
                else m.active=StepSpecial(m);
                if(m.active)m.busyTicks++;
            }
        }
    }
}
