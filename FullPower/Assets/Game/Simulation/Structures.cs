using System;
using System.Collections.Generic;

namespace FullPower
{
    public readonly struct ShellCell
    {
        public readonly int x,y,z,layer;
        public readonly string id;
        public ShellCell(int x,int y,int z,int layer,string id){this.x=x;this.y=y;this.z=z;this.layer=layer;this.id=id;}
    }
    public sealed class StructurePlan
    {
        public readonly List<ShellCell> cells=new List<ShellCell>(), missing=new List<ShellCell>(), clearance=new List<ShellCell>();
        public readonly List<Stack> cost=new List<Stack>();
        public int width,height,depth,conflicts;
        public string problem;
        public bool ready=>problem==null&&conflicts==0;
        public string Size=>width+" × "+depth+" × "+height;
    }
    public sealed partial class Factory
    {
        [NonSerialized] readonly HashSet<(int,int,int)> plantClearance=new HashSet<(int,int,int)>();
        public bool ReservedCell(int x,int y,int z)=>plantClearance.Contains((x,y,z));
        public static bool ShellPart(string id)=>id=="input_hatch"||id=="output_hatch"||id=="energy_hatch"||id=="casing"||id=="coil";
        public static bool Multi(string id)=>id=="high_furnace"||id=="steam_boiler"||id=="reactor"||id=="fusion_plant"||id=="line_factory"||id=="launchpad"||id=="dyson";
        public static bool ProcessHost(string id)=>id=="high_furnace"||id=="line_factory"||id=="press"||id=="chemical";
        public static bool Industrial(string id)=>Multi(id)||ShellPart(id)||ProcessHost(id)||FluidDevice(id)||id=="me_drive"||id=="engineering"||id=="exchange"||id=="scanner"||id=="replicator"||id=="uu_maker";
        public static int RequiredHeat(string id)=>id=="superalloy"?5400:id=="heat_alloy"?3600:id=="steel_ingot"?1800:0;
        public Machine OwnerOf(Machine m)=>m?.unit!=null&&m.unit.parent>0?IndustrialById(m.unit.parent):null;
        public Machine IndustrialById(int uid)=>byIndustry.TryGetValue(uid,out var node)?node:null;
        public bool Formed(Machine host)=>Valid(host)&&host.unit!=null&&(!Multi(host.id)||host.unit.formed);
        public static string Footprint(string id){
            return id switch { "high_furnace"=>"3×3×4","line_factory"=>"3×6×3","steam_boiler"=>"3×3×3",
                "reactor"=>"5×5×4","fusion_plant"=>"5×5×5","launchpad"=>"5×5×2","dyson"=>"3×3×5",_=>"单方块"};
        }
        public static StructurePlan Shape(Machine m){
            var plan=new StructurePlan();
            if(m==null||!Multi(m.id)){plan.problem="请选择大型设备控制器";return plan;}
            int w=plan.width=m.id=="reactor"||m.id=="fusion_plant"||m.id=="launchpad"?5:3;
            int d=plan.depth=m.id=="line_factory"?6:w;
            int h=plan.height=m.id switch {"high_furnace"=>4,"line_factory"=>3,"reactor"=>4,"fusion_plant"=>5,"launchpad"=>2,"dyson"=>5,_=>3};
            for(int y=0;y<h;y++)for(int z=0;z<d;z++)for(int x=-w/2;x<=w/2;x++){
                string id="casing";
                if(y==0&&z==0&&x==0)continue;
                int dx=x,dz=z;
                for(int a=0;a<(m.rot&3);a++){int old=dx;dx=dz;dz=-old;}
                void Clearance()=>plan.clearance.Add(new ShellCell(m.x+dx,m.y+y,m.z+dz,y,"air"));
                bool edge=Math.Abs(x)==w/2||z==0||z==d-1;
                if(y==0){
                    if(z==0&&x==-1)id="input_hatch";
                    else if(z==0&&x==1)id="output_hatch";
                    else if(z==d-1&&x==0)id="energy_hatch";
                }else if(m.id=="launchpad"){
                    if(!(Math.Abs(x)==w/2&&z==d-1)){Clearance();continue;}
                }else if(!edge&&y<h-1){Clearance();continue;}
                else if((m.id=="high_furnace"||m.id=="fusion_plant"||m.id=="reactor"||m.id=="steam_boiler")&&y==1)id="coil";
                else if(m.id=="dyson"&&y>1&&y<h-1&&Math.Abs(x)+z!=1){Clearance();continue;}
                else if(m.id=="line_factory"&&y==1&&x==0)id="coil";
                plan.cells.Add(new ShellCell(m.x+dx,m.y+y,m.z+dz,y,id));
            }
            return plan;
        }
        public StructurePlan PlanStructure(Machine m,Func<int,int,int,string> obstruction=null,Func<int,int,int,bool> supports=null){
            var p=Shape(m);if(p.problem!=null)return p;
            if(!Valid(m)){p.problem="控制器已拆除";return p;}
            foreach(var c in p.cells){
                Machine there=At(c.x,c.y,c.z);
                if(c.layer==0&&supports!=null&&!supports(c.x,c.y-1,c.z)){
                    ++p.conflicts;p.problem??="缺地基 ("+c.x+", "+(c.y-1)+", "+c.z+")";continue;
                }
                if(there!=null&&there.id==c.id&&(there.unit?.parent==0||there.unit?.parent==m.uid))continue;
                string conflict=c.y>255?"超出高度限制":ReservedCell(c.x,c.y,c.z)?"结构内部预留":there!=null?"设备占用":obstruction?.Invoke(c.x,c.y,c.z);
                if(conflict!=null){
                    ++p.conflicts;p.problem??=conflict+" ("+c.x+", "+c.y+", "+c.z+")";continue;
                }
                p.missing.Add(c);
                Change(p.cost,c.id,1);
            }
            foreach(var c in p.clearance){
                if(At(c.x,c.y,c.z)!=null||!m.unit.formed&&ReservedCell(c.x,c.y,c.z)||obstruction?.Invoke(c.x,c.y,c.z)!=null){
                    ++p.conflicts;p.problem??="内部受阻 ("+c.x+", "+c.y+", "+c.z+")";
                }
            }
            if(!creative)foreach(var s in p.cost)if(Count(s.id)<s.count)p.problem??="缺少 "+Catalog.Name(s.id)+" × "+(s.count-Count(s.id));
            return p;
        }

        void BindShell(Machine m,StructurePlan p){
            var u=m.unit;u.input=u.output=u.receiver=null;u.formed=true;
            foreach(var c in p.cells){
                var part=At(c.x,c.y,c.z);
                if(part?.unit==null||part.id!=c.id||part.unit.parent!=m.uid){u.formed=false;continue;}
                switch(c.id){
                    case "input_hatch":u.input=part;break;
                    case "output_hatch":u.output=part;break;
                    case "energy_hatch":u.receiver=part;break;
                }
            }
            u.formed&=u.input!=null&&u.output!=null&&u.receiver!=null;
            if(u.formed)foreach(var c in p.clearance)plantClearance.Add((c.x,c.y,c.z));
        }
        public string AssembleStructure(Machine m,Func<int,int,int,string> obstruction=null,Func<int,int,int,bool> supports=null){
            var p=PlanStructure(m,obstruction,supports);if(!p.ready)return p.problem;
            if(!HasTech("plant"))return "请先研究大型设备";
            if(!Unlocked(m.id))return "尚未解锁控制器";
            using(Batch()){
                int done=0;
                foreach(var c in p.missing){
                    var error=Place(c.id,c.x,c.y,c.z,m.rot,"");
                    if(error!=null){
                        for(int i=done-1;i>=0;i--){
                            var back=p.missing[i];Remove(back.x,back.y,back.z);
                        }
                        return error;
                    }
                    done++;
                }
                foreach(var c in p.cells)At(c.x,c.y,c.z).unit.parent=m.uid;
                BindShell(m,p);
                pipesDirty=true;
                Rewire();
            }
            return m.unit.formed?null:"结构未完整连接";
        }
        public string UnbuildStructure(Machine m){
            if(!Valid(m)||!Multi(m.id))return "控制器已拆除";
            var u=m.unit;
            if(!string.IsNullOrEmpty(m.product)||!string.IsNullOrEmpty(u.activeRecipe)||u.mission>0)return "请完成本批生产或取消工单";
            var p=Shape(m);
            var ids=new HashSet<int>();
            var refunds=new List<Stack>();
            foreach(var c in p.cells){
                var part=At(c.x,c.y,c.z);
                if(part?.unit?.parent==m.uid){
                    ids.Add(part.uid);
                    foreach(var s in PhysicalParts(part))Change(refunds,s.id,s.count);
                    AddPlantReturns(part,refunds);
                }
            }
            foreach(var c in p.cells){
                var part=At(c.x,c.y,c.z);
                if(part==null||!ids.Contains(part.uid))continue;
                var top=At(c.x,c.y+1,c.z);
                if(top!=null&&!ids.Contains(top.uid)&&top.id!="cable"&&top.id!="pipe")return "结构上方还有其他设备";
            }
            var errorOnReturn=OverflowOnReturn(refunds);
            if(errorOnReturn!=null)return errorOnReturn;
            using(Batch()){
                for(int i=p.cells.Count-1;i>=0;i--){
                    var c=p.cells[i];var part=At(c.x,c.y,c.z);
                    if(part?.unit?.parent!=m.uid)continue;
                    part.unit.parent=0;
                    string error=Remove(c.x,c.y,c.z);
                    if(error!=null)return error;
                }
                foreach(var c in p.clearance)plantClearance.Remove((c.x,c.y,c.z));
                u.formed=false;u.input=u.output=u.receiver=null;
                u.ignited=false;
                pipesDirty=true;
                Rewire();
            }
            return null;
        }
        public string FitCoils(Machine m){
            if(!Valid(m)||m.id!="high_furnace"||!Formed(m))return "请先完成高炉结构";
            var u=m.unit;
            if(u.heat>=5400)return "已安装最高级线圈";
            string part=u.heat<3600?"coil2":"coil3";
            if(!creative&&Count(part)==0)return "缺少 "+Catalog.Name(part);
            if(!creative)Add(part,-1);
            u.heat+=1800;Rewire();return null;
        }
    }
}
