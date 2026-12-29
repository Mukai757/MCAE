using System;
using System.Collections.Generic;

namespace FullPower
{
    public sealed partial class Factory
    {
        public static readonly string[] FluidIds={"coolant","steam","exhaust","hydrogen","oxygen"};
        public const int TankSize=2000;
        public static string FluidName(string id)=>id switch{
            "coolant"=>"冷却水","steam"=>"高压蒸汽","exhaust"=>"乏汽","hydrogen"=>"氢气","oxygen"=>"氧气",_=>"未知流体"};
        public static bool FluidDevice(string id)=>id=="pump"||id=="pipe"||id=="electrolyzer"||id=="condenser"||id=="turbine"||
            id=="reactor"||id=="fusion_plant"||id=="steam_boiler"||id=="fluid_port";
        public static bool FluidHost(Machine m)=>m!=null&&(FluidDevice(m.id)||m.id=="chemical");
        // Only the front controller and its two material hatches are pipe sockets.
        // A shell wall or a power hatch must never join two otherwise separate loops.
        Machine PipeOwner(Machine m){
            if(m==null||!m.enabled)return null;
            if(m.id=="input_hatch"||m.id=="output_hatch")m=OwnerOf(m);
            return FluidHost(m)&&m.enabled&&ReadyStructure(m)?m:null;
        }
        public bool PipeNode(Machine m)=>PipeOwner(m)!=null;
        public int PipeCount(Machine m){EnsurePipes();return m?.unit?.loop?.pipes??0;}
        public int PipeStations(Machine m){EnsurePipes();return m?.unit?.loop?.stations.Count??0;}
        void EnsurePipes(){
            if(!pipesDirty)return;
            pipesDirty=false;
            foreach(var m in facilities)m.unit.loop=null;
            var todo=new Queue<Machine>();
            // Every producer keeps its own buffer. Joining or splitting pipe sections
            // changes access only, so stock cannot be duplicated by editing the pipe.
            foreach(var m in facilities){
                if(!FluidHost(m)||!PipeNode(m)||m.unit.loop!=null)continue;
                var net=new Loop();
                void Visit(Machine a){
                    a=PipeOwner(a);
                    if(a==null||a.unit.loop!=null)return;
                    a.unit.loop=net;
                    todo.Enqueue(a);
                }
                void Around(Machine a){
                    Visit(At(a.x-1,a.y,a.z));Visit(At(a.x+1,a.y,a.z));
                    Visit(At(a.x,a.y-1,a.z));Visit(At(a.x,a.y+1,a.z));
                    Visit(At(a.x,a.y,a.z-1));Visit(At(a.x,a.y,a.z+1));
                }
                Visit(m);
                while(todo.Count>0){
                    var a=todo.Dequeue();
                    if(a.id=="pipe")net.pipes++;else net.stations.Add(a);
                    Around(a);
                    if(a.unit.input!=null)Around(a.unit.input);
                    if(a.unit.output!=null)Around(a.unit.output);
                }
            }
        }
        public int FluidAmount(Machine m,string id){
            EnsurePipes();
            var net=m?.unit?.loop;
            int n=0,k=Array.IndexOf(FluidIds,id);
            if(net==null||k<0)return 0;
            foreach(var a in net.stations)if(a.enabled)n+=a.unit.tanks[k];
            return n;
        }
        bool DrawFluid(Machine m,string id,int amount){
            if(amount<=0)return true;
            if(FluidAmount(m,id)<amount)return false;
            int k=Array.IndexOf(FluidIds,id);
            foreach(var a in m.unit.loop.stations){
                if(!a.enabled)continue;
                var t=a.unit.tanks;
                int take=Math.Min(amount,t[k]);t[k]-=take;amount-=take;
                if(amount==0)return true;
            }
            return false;
        }
        // Count a connected pipe circuit only once, even with several chemical
        // reactors on that circuit. A disconnected or card-bound reactor cannot
        // do work for the main terminal. Stock in a ME drive isn't pipe stock.
        public int OrderFluid(Plan plan,string id,out Machine focus,out int circuits,out int hosts){
            focus=null;circuits=hosts=0;
            if(plan==null||string.IsNullOrEmpty(id))return 0;
            EnsurePipes();
            var seen=new HashSet<Loop>();
            int total=0,best=-1;
            foreach(var m in facilities){
                if(!m.enabled||!m.online||!m.connected||m.unit.loop==null||m.patterns.Count==0)continue;
                foreach(var s in plan.steps){
                    if(FluidFor(s.id)!=id||!m.patterns.Contains(s.id)||!CanProcess(m,Catalog.Recipe(s.id)))continue;
                    hosts++;
                    if(seen.Add(m.unit.loop)){
                        int stock=FluidAmount(m,id);
                        total=Clamp((long)total+stock);
                        if(stock>best){focus=m;best=stock;}
                    }
                    break;
                }
            }
            circuits=seen.Count;
            return total;
        }
        public int FluidStock(Machine m,string id){
            int src=InputNetwork(m);
            return src==0?FluidAmount(m,id):CanReach(src)?StockIn(src,id):0;
        }
        bool ConsumeFluid(Machine m,string id,int amount){
            int src=InputNetwork(m);
            if(src==0){
                if(!DrawFluid(m,id,amount))return false;
            }else{
                if(!CanReach(src)||StockIn(src,id)<amount)return false;
                StockChange(src,id,-amount);
            }
            Record(id,amount,true);return true;
        }
        int FluidRoom(Machine m,string id){
            int dst=OutputNetwork(m);
            return dst==0?TankSize-m.unit.tanks[Array.IndexOf(FluidIds,id)]:CanReach(dst)?FreeIn(dst,id):0;
        }
        bool Source(Machine m,string id,int n){
            if(n<=0)return false;
            int d=Math.Min(n,FluidRoom(m,id));
            if(d<=0)return false;
            int dst=OutputNetwork(m);
            if(dst!=0)StockChange(dst,id,d);
            else m.unit.tanks[Array.IndexOf(FluidIds,id)]+=d;
            Record(id,d);m.made=Clamp((long)m.made+d);return true;
        }
        public string ConfigurePort(Machine m,string id,bool export,int units){
            if(!Valid(m)||m.id!="fluid_port")return "请选择流体接口";
            int i=Array.IndexOf(FluidIds,id);if(i<0)return "流体无效";
            m.unit.port=i;m.unit.exporting=export;m.unit.flowRate=Math.Max(1,Math.Min(500,units));return null;
        }
        public string ReactorSetting(Machine m,int percent){
            if(!Valid(m)||(m.id!="reactor"&&m.id!="fusion_plant"))return "请选择反应堆";
            m.unit.control=Math.Max(0,Math.Min(100,percent));
            if(m.unit.control==0){m.unit.ignited=false;m.unit.powerOut=0;}
            Rewire();return null;
        }
        public int TurbineReserve(Machine m){
            if(m?.unit==null||m.id!="turbine")return 0;
            if(m.target>0)return m.target;
            EnsurePipes();
            int reserve=0;
            // Do not take a whole boiler tick before the chemical plant can
            // collect its two-tick batch. Card-bound plants have a private supply.
            if(m.unit.loop!=null)foreach(var a in m.unit.loop.stations){
                if(a.id!="chemical"||!a.enabled||InputNetwork(a)!=0)continue;
                if(a.selected=="etched"||a.product=="etched"||a.patterns.Contains("etched"))
                    reserve+=FluidCost("etched");
            }
            return Math.Min(256,reserve);
        }
        void PrepareGenerator(Machine m){
            var u=m.unit;
            if(m.id=="turbine"){
                int steam=FluidAmount(m,"steam");
                int n=Math.Min(8,Math.Max(0,steam-TurbineReserve(m)));
                if(n>0&&DrawFluid(m,"steam",n)){
                    u.powerOut=n*80;
                    Source(m,"exhaust",n);
                    Record("steam",n,true);
                }
                u.message=n==0?(steam>0?"保留工艺蒸汽":"等待蒸汽"):(u.tanks[2]>=TankSize?"排汽放空 · ":"汽轮发电 · ")+u.powerOut+" kW";
                return;
            }
            bool fusion=m.id=="fusion_plant";
            int draw=Math.Max(1,(fusion?6:3)*u.control/100);
            if(u.control==0||u.wait>0){
                if(u.wait>0)u.wait--;
                u.temperature=Math.Max(20,u.temperature-5);u.message=u.control==0?"手动停堆":"冷却恢复 "+(u.wait/10+1)+" 秒";
                u.ignited=false;return;
            }
            int src=InputNetwork(m);
            if(!CanReach(src)){u.ignited=false;u.message="输入子网离线";return;}
            if(FluidStock(m,"coolant")<draw){
                if(u.ignited){u.wait=50;u.ignited=false;}
                u.temperature=Math.Max(20,u.temperature-2);u.message="冷却水不足 · 安全停堆";return;
            }
            if(fusion&&FluidStock(m,"hydrogen")<2){
                u.message="需要电解氢气";u.ignited=false;return;
            }
            if(!fusion&&!creative&&u.feed<=0&&StockIn(src,"fuel_rod")<=0){
                u.message="等待燃料棒";u.ignited=false;return;
            }
            if(!u.ignited){u.startRequest=true;u.message="升温启动";return;}
            int effective=u.control;
            if(u.temperature>=900)effective=Math.Min(40,effective);
            if(u.temperature>=980){u.wait=100;u.ignited=false;u.message="高温停堆";return;}
            if(!fusion&&u.feed<=0){
                if(!creative){StockChange(src,"fuel_rod",-1);Record("fuel_rod",1,true);}
                u.feed+=180000;
            }
            ConsumeFluid(m,"coolant",draw);
            if(fusion)ConsumeFluid(m,"hydrogen",2);else u.feed-=effective;
            u.powerOut=(fusion?180:36)*effective;
            if(fusion)fusionOnline=true;else fissionOnline=true;
            int goal=225+effective*7;
            u.temperature+=Math.Sign(goal-u.temperature);
            bool vent=FluidRoom(m,"steam")<draw;
            Source(m,"steam",draw);
            u.message=(effective<u.control?"高温限功率 · ":vent?"余汽放空 · ":"运行 · ")+u.powerOut+" kW";
        }
        bool StepFluid(Machine m){
            var u=m.unit;
            if(m.id=="turbine"){m.status=u.message??"启动中";return u.powerOut>0;}
            if(m.id=="reactor"||m.id=="fusion_plant"){
                if(!u.ignited&&u.startRequest&&m.startupOK){
                    u.temperature+=(int)Math.Ceiling(m.rate*12);
                    if(u.temperature>=240)u.ignited=true;
                }
                m.status=u.message??"准备启动";m.progress=u.temperature/1000f;return u.powerOut>0;
            }
            u.work+=m.rate;
            if(u.work<.999f)return false;
            u.work-=1;
            switch(m.id){
                case "pump":
                    if(u.tanks[0]>=TankSize){m.status="水箱已满";return false;}
                    m.status="抽取冷却水";return Source(m,"coolant",12);
                case "steam_boiler":
                    if(!CanReach(InputNetwork(m))||!CanReach(OutputNetwork(m))){m.status="子网离线";return false;}
                    if(FluidRoom(m,"steam")<8){m.status="蒸汽输出已满";return false;}
                    if(FluidStock(m,"coolant")<8){m.status="需要冷却水";return false;}
                    if(u.feed<=0){
                        int src=InputNetwork(m);
                        if(!CanReach(src)||StockIn(src,"coal")<=m.target){
                            m.status=m.target>0?"保留煤炭 × "+m.target:"等待煤炭";return false;
                        }
                        StockChange(src,"coal",-1);Record("coal",1,true);u.feed=200;
                    }
                    ConsumeFluid(m,"coolant",8);u.feed--;
                    m.status="产生高压蒸汽";return Source(m,"steam",8);
                case "electrolyzer":
                    if(u.tanks[3]>TankSize-2&&u.tanks[4]==TankSize){m.status="储罐已满";return false;}
                    if(!ConsumeFluid(m,"coolant",3)){m.status="等待冷却水";return false;}
                    Source(m,"hydrogen",2);Source(m,"oxygen",1);m.status="电解中";return true;
                case "condenser":
                    int n=Math.Min(TankSize-u.tanks[0],Math.Min(8,FluidAmount(m,"exhaust")));
                    if(n<=0){m.status=u.tanks[0]==TankSize?"冷凝水箱已满":"等待乏汽";return false;}
                    ConsumeFluid(m,"exhaust",n);m.status="冷凝回水";return Source(m,"coolant",n);
                case "fluid_port":
                    int card=u.card;
                    if(!CanReach(card)){m.status="子网离线";return false;}
                    if(++u.runTicks<10)return false;
                    u.runTicks=0;
                    string id=FluidIds[u.port];
                    int move=u.exporting?Math.Min(FluidAmount(m,id),FreeIn(card,id)):Math.Min(StockIn(card,id),TankSize-u.tanks[u.port]);
                    move=Math.Min(move,u.flowRate);
                    if(move<=0){m.status="等待流体或空间";return false;}
                    if(u.exporting){DrawFluid(m,id,move);StockChange(card,id,move);}
                    else{StockChange(card,id,-move);u.tanks[u.port]+=move;}
                    m.status=(u.exporting?"管网 → ":"管网 ← ")+NetName(card);return true;
                default:return false;
            }
        }
    }
}
