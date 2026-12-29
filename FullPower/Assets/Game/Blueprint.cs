using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;
namespace FullPower {
    public sealed partial class GameApp {
        Stamp activeStamp;
        int pickBlueprint,bpIndex,bpScroll;
        Vector3Int firstPoint;
        string bpName="";
        readonly List<Vector3Int> projections=new List<Vector3Int>();
        readonly List<int> turns=new List<int>();
        readonly List<string> projectedIds=new List<string>();
        readonly Dictionary<string,int> needs=new Dictionary<string,int>();
        void OpenBlueprint(){
            ClearTool();needPage=linkPage=0;bpIndex=Mathf.Clamp(bpIndex,0,Math.Max(0,game.stamps.Count-1));
            bpScroll=Math.Max(0,bpIndex-6);
            bpName=bpIndex>=0&&bpIndex<game.stamps.Count?game.stamps[bpIndex].name:"";
        }
        void CapturePoint(Vector3Int point){
            if(pickBlueprint==1){firstPoint=point;pickBlueprint=2;return;}
            var a=Vector3Int.Min(point,firstPoint);
            var b=Vector3Int.Max(point,firstPoint);
            List<Machine> candidates=F.machines.FindAll(m=>m.x>=a.x&&m.x<=b.x&&m.z>=a.z&&m.z<=b.z&&
                (side?(m.y>=a.y&&m.y<=b.y):m.y<=game.ceiling));
            string issue=F.CaptureLayout(candidates,a.x,a.z,"生产线 "+(game.stamps.Count+1).ToString("00"),out var s);
            if(issue!=null){Toast(issue,true);return;}
            game.stamps.Insert(0,s);bpIndex=0;
            Open("blueprint");
            Toast("已记录 "+s.tiles.Count+" 格设备，包含工位、扩展和完整结构");
        }
        void CalculateNeeds(Stamp s)=>F.LayoutCost(s,needs);
        string CheckStamp(Stamp s,Vector3Int anchor){
            projections.Clear();turns.Clear();projectedIds.Clear();plannedCells.Clear();
            string issue=F.LayoutSupply(s,needs);
            foreach(var t in s.tiles){
                var c=t.Position(anchor.x,anchor.y,anchor.z,rotation);
                var pos=new Vector3Int(c.x,c.y,c.z);
                if(issue==null){
                    var error=Validate(pos,t.id);
                    bool part=s.revision>=2&&t.parent!=0;
                    if(error=="请先铺设地基"&&(part||plannedCells.ContainsKey(pos+Vector3Int.down)))error=null;
                    if(part&&error==null){
                        var parent=s.tiles.Find(v=>v.source==t.parent);
                        if(parent!=null&&t.dy==parent.dy&&!SolidGround(c.x,c.y-1,c.z)&&
                           (!plannedCells.TryGetValue(pos+Vector3Int.down,out var under)||under=="cable"||under=="pipe"))
                            error="请先铺设完整地基";
                    }
                    if(t.formed&&error==null){
                        var host=new Machine{id=t.id,rot=(t.rot+rotation)&3,x=c.x,y=c.y,z=c.z};
                        foreach(var cell in Factory.Shape(host).clearance){
                            if(F.At(cell.x,cell.y,cell.z)!=null||F.ReservedCell(cell.x,cell.y,cell.z)||view.Get(cell.x,cell.y,cell.z)!="air"){
                                error="内部净空被占用";break;
                            }
                        }
                    }
                    if(error!=null)issue=Catalog.Name(t.id)+"   /   "+error;
                }
                plannedCells[pos]=t.id;
                projections.Add(pos);
                turns.Add((t.rot+rotation)&3);projectedIds.Add(t.id);
            }
            return issue??"";
        }
        void PreviewStamp(Vector3Int p){
            reject=CheckStamp(activeStamp,p);
            view.PreviewBatch(projections,projectedIds,turns,string.IsNullOrEmpty(reject));
        }
        void PasteStamp(Vector3Int anchor){
            string err=CheckStamp(activeStamp,anchor);
            if(!string.IsNullOrEmpty(err)){Toast(err,true);return;}
            err=F.BuildLayout(activeStamp,anchor.x,anchor.y,anchor.z,rotation,view.Get,SolidGround);
            if(err!=null){Toast(err,true);return;}
            if(!side)foreach(var p in projections)game.ceiling=Math.Max(game.ceiling,p.y);
            sound.Play("place",.6f);mapTextureDirty=true;
            Toast("已建成 "+activeStamp.name+"   /   "+projections.Count+" 格"+
                (activeStamp.tiles.Exists(t=>t.id=="me_drive")?"    新子网规则已暂停，请核对后启用":""));
        }
        readonly Dictionary<Vector3Int,string> plannedCells=new Dictionary<Vector3Int,string>();
        readonly List<int> groupLinks=new List<int>();
        int needPage,linkPage;
        void LinkSettings(Stamp stamp){
            groupLinks.Clear();
            foreach(var t in stamp.tiles)if(t.link>0&&!groupLinks.Contains(t.link))groupLinks.Add(t.link);
            if(groupLinks.Count==0){
                Text(new Rect(558,556,400,40),stamp.tiles.Exists(a=>a.id=="me_drive")?"新驱动器单独建网，调拨规则默认暂停。":"不复制在制品、物资、能量或运行进度。",14,Muted);
                return;
            }
            linkPage%=groupLinks.Count;
            int key=groupLinks[linkPage],bound=stamp.tiles.Find(t=>t.link==key).card;
            if(Btn(new Rect(557,558,128,35),"外部卡 "+(linkPage+1)+"/"+groupLinks.Count+"  ›",false,groupLinks.Count>1,14))
                linkPage=(linkPage+1)%groupLinks.Count;
            bool missing=bound>0&&F.Subnet(bound)==null;
            if(Btn(new Rect(693,558,264,35),(missing?"已拆除 #"+bound:F.NetName(bound))+"    切换 ›",missing,true,14,
                "更改这一组身份卡在下次放置时使用的子网。选择主仓会拔卡，不影响已经建成的机器。")){
                int i=F.subnets.FindIndex(n=>n.uid==bound)+1;
                int next=i<F.subnets.Count?F.subnets[i].uid:0;
                foreach(var t in stamp.tiles)if(t.link==key)t.card=next;
            }
        }
        void Blueprints(){
            Window(156,68,1128,674,"生产线蓝图","本世界   ·   "+game.stamps.Count+" 张蓝图");
            if(Btn(new Rect(184,156,340,48),"＋    框选新的生产线",true)){
                Open("");ClearTool();pickBlueprint=1;return;
            }
            var list=new Rect(184,221,340,453);Box(list,Panel);
            if(Hover(list)&&Event.current.type==EventType.ScrollWheel){
                bpScroll=Mathf.Clamp(bpScroll+Math.Sign(Event.current.delta.y),0,Math.Max(0,game.stamps.Count-7));Event.current.Use();
            }
            for(int i=bpScroll;i<Math.Min(bpScroll+7,game.stamps.Count);i++){
                var s=game.stamps[i];
                Rect r=new Rect(191,228+(i-bpScroll)*63,326,58);
                if(bpIndex==i||Hover(r))Box(r,Raised);
                if(i==bpIndex)Border(r,Accent);
                Icon(new Rect(205,r.y+12,34,34),s.tiles[0].id);
                Text(new Rect(252,r.y+6,246,24),s.name,16,Ink,Left,true);
                Text(new Rect(252,r.y+31,244,22),s.tiles.Count+" 格设备",14,Muted);
                if(Hit(r)){bpIndex=i;bpName=s.name;needPage=linkPage=0;}
            }
            if(game.stamps.Count==0){
                Icon(new Rect(862,294,80,80),"paper");
                Text(new Rect(554,396,689,44),"把一条产线变成可重复使用的蓝图",22,Ink,Mid,true);
                Text(new Rect(640,462,510,80),"点击左上角的框选按钮，依次点选两个对角。选中结构的任何一格都会记录整台设备。保留工位、扩展、配方、样板与仓口配置。",16,Muted,Mid,false,true);
            }else{
                Stamp s=game.stamps[bpIndex];
                bpName=UI.Input(new Rect(546,156,427,48),bpName,"蓝图名称",20);
                if(Btn(new Rect(987,156,124,48),"重命名",false,!string.IsNullOrWhiteSpace(bpName)))s.name=bpName.Trim();
                if(Btn(new Rect(1121,156,132,48),"删除"))Ask("删除蓝图","删除「"+s.name+"」？已建造的机器不会受到影响。",()=>{
                    game.stamps.Remove(s);bpIndex=0;OpenBlueprint();
                });
                var area=new Rect(546,221,422,383);
                Box(area,Panel);
                int maxX=1,maxZ=1;
                foreach(var t in s.tiles){maxX=Math.Max(maxX,t.dx+1);maxZ=Math.Max(maxZ,t.dz+1);}
                float cell=Mathf.Min(64,Mathf.Min(388f/maxX,269f/maxZ));
                foreach(var t in s.tiles){
                    var r=new Rect(area.center.x+cell*(t.dx-maxX*.5f),area.center.y-18+cell*(maxZ*.5f-1-t.dz),cell,cell);
                    if(cell>9){Box(r,Raised);Icon(new Rect(r.x+1,r.y+1,cell-2,cell-2),t.id);Border(r,Bg);}
                    else Box(r,Accent);
                    if(Hover(r))Tip(Catalog.Name(t.id)+"   /   相对高度 +"+t.dy+(t.size>1?"   ·   "+t.size+" 工位":""));
                }
                Text(new Rect(560,226,390,31),$"俯视预览    {maxX} × {maxZ} 格    ·    {s.tiles.Count} 个方块",14,Muted);
                LinkSettings(s);
                CalculateNeeds(s);
                Text(new Rect(991,223,261,34),"建造材料    /    需要量与持有量",16,Ink,Left,true);
                int y=265,k=0;
                needPage=Mathf.Clamp(needPage,0,Math.Max(0,(needs.Count-1)/8));
                foreach(var n in needs){
                    if(k++<needPage*8)continue;
                    if(k>needPage*8+8)break;
                    int count=F.Count(n.Key);var row=new Rect(987,y,265,34);
                    if(Hover(row)){
                        Box(row,Raised);
                        Tip(Catalog.Name(n.Key)+"   ·   "+(count<n.Value&&!F.creative?"打开工单预览，补齐所缺数量":"查看配方"));
                    }
                    Icon(new Rect(992,y+4,25,25),n.Key);
                    Text(new Rect(1022,y,128,34),Catalog.Name(n.Key),14,Ink);
                    Text(new Rect(1141,y,109,34),n.Value+" / "+(F.creative?"∞":Brief(count)),14,F.creative||count>=n.Value?Accent:Red,Right);
                    if(Hit(row)){
                        if(!F.creative&&count<n.Value&&Catalog.Recipe(n.Key)!=null)panels.PrepareOrder(n.Key,n.Value-count);
                        else panels.BrowseRecipe(n.Key);
                        return;
                    }
                    y+=36;
                }
                Pager(1040,565,needs.Count,8,ref needPage);
                if(Btn(new Rect(546,625,707,49),"放置蓝图    /    "+keys[10]+" 旋转",true)){
                    ClearTool();activeStamp=s;Open("");
                }
            }
            Text(new Rect(184,686,868,35),"放置前会检查整组设备的地基、矿种和物资。红色轮廓说明当前无法放置。",15,Muted);
            if(Btn(new Rect(1087,686,166,37),"关闭   Esc"))Open("");
        }
    }
}
