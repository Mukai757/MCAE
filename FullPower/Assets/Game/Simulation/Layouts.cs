using System;
using System.Collections.Generic;

namespace FullPower
{
    // The original fields keep 0.9 layouts loadable. Revision 2 records settings,
    // never inventory, stored power, heat, mining reserves or work in progress.
    [Serializable]
    public sealed class PlanTile
    {
        public int dx,dy,dz,rot,target;
        public string id,recipe;
        public List<string> patterns=new List<string>();
        public int source,parent,card,link,size,grade,priority,patternPriority,fluxMode,coilTier;
        public int port,flow,control;
        public bool formed,disabled,exporting;
        public string channel,preferred;
        public List<string> parts=new List<string>(),bays=new List<string>(),cells=new List<string>();
        public List<TransferRule> filters=new List<TransferRule>();

        public (int x,int y,int z) Position(int x,int y,int z,int turns){
            int u=dx,v=dz;
            for(int i=0;i<(turns&3);i++){int old=u;u=v;v=-old;}
            return (x+u,y+dy,z+v);
        }
    }

    [Serializable]
    public sealed class Stamp
    {
        public string name;
        public int revision;
        public List<PlanTile> tiles=new List<PlanTile>();
    }

    public sealed partial class Factory
    {
        public const int LayoutLimit=256;
        public string CaptureLayout(List<Machine> selected,int startX,int startZ,string name,out Stamp stamp){
            stamp=null;
            if(selected==null||selected.Count==0)return "范围内没有设备，请重新选择对角";
            var picked=new HashSet<Machine>();
            foreach(var item in selected){
                if(!Valid(item))return "选区内设备已变动";
                var root=OwnerOf(item)??item;
                if(!picked.Add(root))continue;
                if(!Multi(root.id))continue;
                if(!Formed(root)){
                    if(root!=item||root.unit.heat>1800||root.patterns.Count!=0)return "请先完成"+Catalog.Name(root.id)+"的结构";
                    continue;
                }
                // A single selected hatch is enough. A partial copy of a functional
                // structure would masquerade as a usable set of machines.
                foreach(var cell in Shape(root).cells){
                    var part=At(cell.x,cell.y,cell.z);
                    if(part==null||part.unit?.parent!=root.uid)return "框选的结构已变动";
                    picked.Add(part);
                }
            }
            if(picked.Count>LayoutLimit)return "完整结构合计 "+picked.Count+" 格，每张蓝图最多 "+LayoutLimit+" 格";
            var machinesByHeight=new List<Machine>(picked);
            machinesByHeight.Sort((a,b)=>a.y==b.y?a.uid.CompareTo(b.uid):a.y.CompareTo(b.y));
            foreach(var m in machinesByHeight){startX=Math.Min(startX,m.x);startZ=Math.Min(startZ,m.z);}
            stamp=new Stamp{name=name,revision=2};
            foreach(var m in machinesByHeight){
                var unit=m.unit;
                var t=new PlanTile{
                    dx=m.x-startX,dy=m.y-machinesByHeight[0].y,dz=m.z-startZ,rot=m.rot,id=m.id,
                    recipe=m.selected,target=m.target,patterns=new List<string>(m.patterns),
                    source=m.uid,parent=unit?.parent??0,card=unit?.card??0,formed=Multi(m.id)&&Formed(m),
                    disabled=!m.enabled,size=m.Stations,grade=m.grade,priority=m.priority,patternPriority=m.patternPriority,
                    preferred=m.preferredPattern,channel=HasFluxPort(m)?Channel(m):"",fluxMode=m.fluxMode,
                    coilTier=m.id=="high_furnace"?unit.heat/1800:0,
                    port=unit?.port??0,flow=unit?.flowRate??0,exporting=unit?.exporting??false,control=unit?.control??0
                };
                if(m.augments!=null)t.parts.AddRange(m.augments);
                if(CanExpand(m))for(int i=0;i<m.Stations;i++)t.bays.Add(m.BayRecipe(i));
                if(m.id=="me_drive"&&Subnet(m.uid) is StorageNetwork net){
                    t.cells.AddRange(net.cells);
                    foreach(var r in net.rules)t.filters.Add(new TransferRule{
                        item=r.item,export=r.export,keep=r.keep,ceiling=r.ceiling,batch=r.batch,enabled=false});
                }
                stamp.tiles.Add(t);
            }
            foreach(var t in stamp.tiles)
                if(t.card!=0&&!stamp.tiles.Exists(a=>a.id=="me_drive"&&a.source==t.card))t.link=t.card;
            return null;
        }

        // A newly manufactured parallel bank pays today's researched control
        // cost. A previous machine's historical refund price cannot be duplicated.
        public void LayoutCost(Stamp stamp,Dictionary<string,int> needs){
            needs.Clear();
            void Need(string id,int n=1){
                if(n<=0||string.IsNullOrEmpty(id))return;
                needs.TryGetValue(id,out int count);needs[id]=count+n;
            }
            foreach(var t in stamp.tiles){
                int size=stamp.revision<2?1:Math.Max(1,Math.Min(9,t.size));
                Need(t.id,size);
                Need("pattern",t.patterns?.Count??0);
                if(stamp.revision<2)continue;
                Need("rack_chip",ControlCost(size));
                for(int i=1;i<=Math.Min(4,t.grade);i++)Need(Kits[i],size);
                foreach(var part in t.parts)Need(part,PartCount(part,size));
                foreach(var cell in t.cells)Need(cell);
                if(t.coilTier>=2)Need("coil2");
                if(t.coilTier>=3)Need("coil3");
                if(t.card!=0)Need("ae_card");
            }
        }

        public string LayoutSupply(Stamp stamp,Dictionary<string,int> needs){
            if(stamp==null||stamp.tiles.Count<1||stamp.tiles.Count>LayoutLimit)return "蓝图规模无效";
            LayoutCost(stamp,needs);
            if(!creative)foreach(var n in needs)
                if(Count(n.Key)<n.Value)return "缺少 "+Catalog.Name(n.Key)+" × "+(n.Value-Count(n.Key));
            if(stamp.revision>=2)foreach(var t in stamp.tiles)
                if(t.card>0&&Subnet(t.card)==null&&!stamp.tiles.Exists(v=>v.source==t.card&&v.id=="me_drive"))
                    return "原子网 #"+t.card+" 已拆除，请在蓝图里重新指定子网";
            return null;
        }

        string ApplyLayoutSettings(Machine m,PlanTile t,bool modern){
            string err;
            if(modern){
                if(t.size>1||t.grade>0){
                    err=Upgrade(m,t.size,t.grade);
                    if(err!=null)return err;
                }
                foreach(var part in t.parts)if((err=InstallPart(m,part))!=null)return err;
                if(m.id=="high_furnace")for(int k=1;k<t.coilTier;k++)if((err=FitCoils(m))!=null)return err;
                if(m.id=="me_drive"){
                    foreach(var cell in t.cells)if((err=InstallCell(m.uid,cell))!=null)return err;
                    foreach(var r in t.filters){
                        err=PutRule(m.uid,r.item,r.export,r.keep,r.ceiling,r.batch);
                        if(err!=null)return err;
                    }
                    foreach(var r in Subnet(m.uid).rules)r.enabled=false;
                }
                if(m.id=="fluid_port"){
                    if(t.port<0||t.port>=FluidIds.Length)return "无效流体端口";
                    if((err=ConfigurePort(m,FluidIds[t.port],t.exporting,t.flow))!=null)return err;
                }
                if(m.id=="reactor"||m.id=="fusion_plant")
                    if((err=ReactorSetting(m,t.control))!=null)return err;
                if(HasFluxPort(m)&&(Channel(m)!=t.channel||m.fluxMode!=t.fluxMode))
                    if((err=ConfigureFlux(m,t.channel,t.fluxMode!=0))!=null)return err;
                if(m.priority!=t.priority&&(err=SetPowerPriority(m,t.priority))!=null)return err;
            }
            if(CanExpand(m)){
                if((err=SetRecipe(m,t.recipe))!=null)return err;
                if(modern)for(int i=0;i<t.bays.Count;i++)
                    if((err=SetBayRecipe(m,i,t.bays[i]))!=null)return err;
            }
            if(ProcessHost(m.id)&&(err=SelectProcess(m,t.recipe??"",t.target))!=null)return err;
            m.target=t.target;
            if(t.patterns!=null)foreach(var id in t.patterns)
                if((err=TogglePattern(m,id))!=null)return err;
            if(modern){
                if((err=SetPatternPriority(m,t.patternPriority))!=null)return err;
                if((err=PreferPattern(m,t.preferred))!=null)return err;
            }
            return null;
        }

        // Called once on confirmation. No tick, item transfer or dispatch is
        // allowed between placing the first part and committing the whole batch.
        public string BuildLayout(Stamp stamp,int x,int y,int z,int rotation,
            Func<int,int,int,string> block,Func<int,int,int,bool> supports){
            string err=LayoutSupply(stamp,new Dictionary<string,int>());
            if(err!=null)return err;
            var born=new List<Machine>();
            var mapped=new Dictionary<int,Machine>();
            int firstUid=nextUid;
            bool oldGrid=upgradedGrid;
            bool modern=stamp.revision>=2;
            string Rollback(string failure){
                foreach(var m in born){
                    var u=m.unit;
                    if(u==null)continue;
                    if(u.card!=0){if(!creative)Add("ae_card",1);u.card=0;}
                    u.parent=0;
                    if(!Multi(m.id)||!u.formed)continue;
                    foreach(var c in Shape(m).clearance)plantClearance.Remove((c.x,c.y,c.z));
                    u.formed=false;u.input=u.output=u.receiver=null;
                }
                for(int i=born.Count-1;i>=0;i--){
                    var m=born[i];
                    string issue=Remove(m.x,m.y,m.z);
                    if(issue!=null)throw new InvalidOperationException("无法回退新建蓝图  "+issue);
                }
                nextUid=firstUid;upgradedGrid=oldGrid;
                return failure;
            }
            using(Batch()){
                foreach(var t in stamp.tiles){
                    var p=t.Position(x,y,z,rotation);
                    if(p.y<1||p.y>255||block(p.x,p.y,p.z)!="air")return Rollback("地形占用或超出世界高度");
                    bool floating=t.id=="pipe"||t.id=="cable"||modern&&t.parent!=0;
                    if(!floating&&!supports(p.x,p.y-1,p.z)&&At(p.x,p.y-1,p.z)==null)return Rollback("请先铺设地基");
                    err=Place(t.id,p.x,p.y,p.z,(t.rot+rotation)&3,block(p.x,p.y-1,p.z));
                    if(err!=null)return Rollback(err);
                    var m=At(p.x,p.y,p.z);
                    born.Add(m);
                    if(modern){
                        if(t.source<=0||mapped.ContainsKey(t.source))return Rollback("蓝图设备编号重复");
                        mapped.Add(t.source,m);
                    }
                }
                // Link only new shell parts, never adopt or remove a neighbouring
                // pre-existing machine during a failed build.
                if(modern)foreach(var t in stamp.tiles)if(t.formed){
                    var m=mapped[t.source];
                    var p=PlanStructure(m,(xx,yy,zz)=>block(xx,yy,zz)=="air"?null:"结构内部有地形",supports);
                    if(!p.ready||p.missing.Count>0)return Rollback(p.problem??"蓝图缺少结构部件");
                    foreach(var c in p.cells){
                        var part=At(c.x,c.y,c.z);
                        if(part.uid<firstUid||part.unit.parent!=0)return Rollback("不能借用蓝图外的结构部件");
                    }
                    if((err=AssembleStructure(m))!=null)return Rollback(err);
                }
                for(int i=0;i<born.Count;i++){
                    var m=born[i];var t=stamp.tiles[i];
                    if(modern&&t.parent>0&&(!mapped.TryGetValue(t.parent,out var parent)||OwnerOf(m)!=parent))
                        return Rollback("结构部件与控制器不一致");
                    if((err=ApplyLayoutSettings(m,t,modern))!=null)return Rollback(Catalog.Name(t.id)+" · "+err);
                }
                if(modern)foreach(var t in stamp.tiles){
                    var m=mapped[t.source];
                    if(t.card!=0){
                        int to=mapped.TryGetValue(t.card,out var copy)?copy.uid:t.card;
                        if((err=SetCard(m,to))!=null)return Rollback(err);
                    }
                    if(t.disabled&&(err=Toggle(m))!=null)return Rollback(err);
                }
            }
            return null;
        }
    }
}
