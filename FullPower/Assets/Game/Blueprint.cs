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
            ClearTool();bpIndex=Mathf.Clamp(bpIndex,0,game.stamps.Count-1);
            bpScroll=Math.Max(0,bpIndex-6);
            bpName=bpIndex>=0&&bpIndex<game.stamps.Count?game.stamps[bpIndex].name:"";
        }
        void CapturePoint(Vector3Int point){
            if(pickBlueprint==1){firstPoint=point;pickBlueprint=2;return;}
            var a=Vector3Int.Min(point,firstPoint);
            var b=Vector3Int.Max(point,firstPoint);
            List<Machine> candidates=F.machines.FindAll(m=>m.x>=a.x&&m.x<=b.x&&m.z>=a.z&&m.z<=b.z&&
                (side?(m.y>=a.y&&m.y<=b.y):m.y<=game.ceiling));
            if(candidates.Count==0){Toast("范围内没有设备，请重新选择对角",true);return;}
            if(candidates.Count>256){Toast("每张蓝图最多包含 256 台设备",true);return;}
            candidates.Sort((left,right)=>left.y.CompareTo(right.y));
            var s=new Stamp{name="生产线 "+(game.stamps.Count+1).ToString("00")};
            foreach(var m in candidates){
                s.tiles.Add(new PlanTile {dx=m.x-a.x,dy=m.y-candidates[0].y,dz=m.z-a.z,rot=m.rot,id=m.id,recipe=m.selected,target=m.target,patterns=new List<string>(m.patterns)});
            }
            game.stamps.Insert(0,s);bpIndex=0;
            Open("blueprint");
            Toast("已记录 "+s.tiles.Count+" 台设备的布局与配方");
        }
        void CalculateNeeds(Stamp s){
            needs.Clear();
            foreach(var t in s.tiles){
                needs.TryGetValue(t.id,out int count);needs[t.id]=count+1;
                if(t.patterns.Count>0){needs.TryGetValue("pattern",out int n);needs["pattern"]=n+t.patterns.Count;}
            }
        }
        string CheckStamp(Stamp s,Vector3Int anchor){
            projections.Clear();turns.Clear();projectedIds.Clear();
            string issue="";
            foreach(var t in s.tiles){
                int x=t.dx,z=t.dz;
                for(int i=0;i<rotation;i++){int old=x;x=z;z=-old;}
                Vector3Int pos=anchor+new Vector3Int(x,t.dy,z);
                if(string.IsNullOrEmpty(issue)){
                    var error=Validate(pos,t.id);
                    if(error!=null && !(error=="请先铺设地基"&&projections.Contains(pos+Vector3Int.down)))
                        issue=Catalog.Name(t.id)+"   /   "+error;
                }
                projections.Add(pos);
                turns.Add((t.rot+rotation)&3);projectedIds.Add(t.id);
            }
            if(!F.creative){
                foreach(var kv in needs)if(F.Count(kv.Key)<kv.Value)return "缺少 "+Catalog.Name(kv.Key)+" × "+(kv.Value-F.Count(kv.Key));
            }
            return issue;
        }
        void PreviewStamp(Vector3Int p){
            reject=CheckStamp(activeStamp,p);
            view.PreviewBatch(projections,projectedIds,turns,string.IsNullOrEmpty(reject));
        }
        void PasteStamp(Vector3Int anchor){
            string err=CheckStamp(activeStamp,anchor);
            if(!string.IsNullOrEmpty(err)){Toast(err,true);return;}
            using(var batch=F.Batch()){
            int placed=0;
            for(int i=0;i<activeStamp.tiles.Count;i++){
                var t=activeStamp.tiles[i];var p=projections[i];
                err=F.Place(t.id,p.x,p.y,p.z,turns[i],Block(p+Vector3Int.down));
                if(!string.IsNullOrEmpty(err))break;
                placed++;
                var machine=At(p);
                if(machine.id=="miner"&&!F.ModernGeology)machine.deepSeam=view.Rich(p.x,p.y-1,p.z);
                if(machine.id=="furnace"||machine.id=="assembler"){
                    err=F.SetRecipe(machine,t.recipe);
                    if(!string.IsNullOrEmpty(err))break;
                    foreach(string id in t.patterns){
                        err=F.TogglePattern(machine,id);
                        if(!string.IsNullOrEmpty(err))break;
                    }
                    if(!string.IsNullOrEmpty(err))break;
                }
                machine.target=t.target;
            }
            if(!string.IsNullOrEmpty(err)){
                for(int i=placed-1;i>=0;i--){var p=projections[i];F.Remove(p.x,p.y,p.z);}
                Toast(err,true);return;
            }
            if(!side)foreach(var p in projections)game.ceiling=Math.Max(game.ceiling,p.y);
            sound.Play("place",.6f);Toast("已建成   "+activeStamp.name+"   /   "+placed+" 台设备");mapTextureDirty=true;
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
                Text(new Rect(252,r.y+31,244,22),s.tiles.Count+" 台设备",14,Muted);
                if(Hit(r)){bpIndex=i;bpName=s.name;}
            }
            if(game.stamps.Count==0){
                Icon(new Rect(862,294,80,80),"paper");
                Text(new Rect(554,396,689,44),"把一条产线变成可重复使用的蓝图",22,Ink,Mid,true);
                Text(new Rect(640,462,510,80),"点击左上角的框选按钮，依次点选两个对角。记录范围内的设备、朝向、配方、补货目标和样板，库存与工单保持独立。",16,Muted,Mid,false,true);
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
                float cell=Mathf.Min(64,Mathf.Min(388f/maxX,330f/maxZ));
                foreach(var t in s.tiles){
                    var r=new Rect(area.center.x+cell*(t.dx-maxX*.5f),area.center.y+cell*(maxZ*.5f-1-t.dz),cell,cell);
                    if(cell>9){Box(r,Raised);Icon(new Rect(r.x+1,r.y+1,cell-2,cell-2),t.id);Border(r,Bg);}
                    else Box(r,Accent);
                    if(Hover(r))Tip(Catalog.Name(t.id)+"   /   相对高度 +"+t.dy);
                }
                Text(new Rect(560,561,380,31),$"俯视预览    {maxX} × {maxZ} 格",14,Muted);
                CalculateNeeds(s);
                Text(new Rect(998,223,220,34),"建造材料    /    持有",17,Ink,Left,true);
                int y=265;
                foreach(var n in needs){
                    int count=F.Count(n.Key);
                    Icon(new Rect(999,y+4,25,25),n.Key);
                    Text(new Rect(1034,y,136,34),Catalog.Name(n.Key),15,Ink);
                    Text(new Rect(1157,y,94,34),n.Value+" / "+(F.creative?"∞":Brief(count)),15,F.creative||count>=n.Value?Accent:Red,Right);
                    y+=36;
                }
                if(Btn(new Rect(546,625,707,49),"放置蓝图    /    "+keys[10]+" 旋转",true)){
                    ClearTool();activeStamp=s;Open("");
                }
            }
            Text(new Rect(184,686,868,35),"放置前会检查整组设备的地基、矿种和物资。红色轮廓说明当前无法放置。",15,Muted);
            if(Btn(new Rect(1087,686,166,37),"关闭   Esc"))Open("");
        }
    }
}
