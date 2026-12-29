using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;
using K=UnityEngine.Input;

namespace FullPower
{
    [Serializable]
    public sealed class SitePlan
    {
        public int mode,x0,z0,x1,z1,top,bottom,target,station,cursor,changed,skipped;
        public string floor="tiles",issue="";
        public bool reclaim,discard,running,paused;
        public float allowance;
        public int Width=>x1-x0+1;
        public int Depth=>z1-z0+1;
        public int Area=>Width*Depth;
        public int Total=>Area*(top-bottom+1);
        public Vector3Int Point(int i)=>new Vector3Int(x0+i%Width,top-i/Area,z0+i/Width%Depth);
    }
    public sealed partial class GameApp
    {
        static readonly string[] FloorTiles={"tiles","concrete","steel_floor","grate","glass","brick","plank","grass","stone","dirt","sand"};
        static readonly string[] SiteModes={"铺设地板","削平与回填","清空区域"};
        int siteMode,siteFloor,siteY=65,siteTop=72,siteLow=64,siteStage,stationId;
        bool siteChunk,siteOre,siteDiscard,siteSelected,manualSite;
        Vector3Int siteA,siteB;
        SitePlan sitePreview;
        int estimateFill,estimateDig,estimateProtect;
        string siteError="";
        string SiteHint=>siteChunk?"选择一个 16 × 16 区块   ·   右键取消":
            siteStage==1?"点选区域第一角    ·    右键取消":"点选对角确认范围    ·    右键取消";
        Machine SiteStation=>F.IndustrialById(stationId);
        bool HasEngineering=>F.creative||SiteStation?.id=="engineering"&&F.HasTech("earthmoving");
        int SiteLimit=>HasEngineering?64:siteMode==0?16:F.PickTier>=4?12:F.PickTier>=3?9:5;
        void SelectStation(Machine m){stationId=m?.uid??0;manualSite=m==null;}
        void InitSitePanel(){
            if(game.earthworks.running)stationId=game.earthworks.station;
            else if(SiteStation==null&&!manualSite){
                var best=F.machines.Find(m=>m.id=="engineering"&&m.online)??F.machines.Find(m=>m.id=="engineering"&&m.enabled);
                if(best!=null)SelectStation(best);
            }
            if(tool=="site")ClearTool();
            UpdateEstimate();
        }
        void StartPicking(){
            ClearTool();Open("");tool="site";siteStage=1;siteSelected=false;
        }
        void SitePick(){
            reject="";
            if(siteChunk){
                siteA=new Vector3Int((pointed.x>>4)*16,pointed.y,(pointed.z>>4)*16);
                siteB=siteA+new Vector3Int(15,0,15);
            }else{
                if(siteStage==1)siteA=pointed;
                siteB=pointed;
            }
            int w=Math.Abs(siteA.x-siteB.x)+1,d=Math.Abs(siteA.z-siteB.z)+1;
            if(w>SiteLimit||d>SiteLimit)reject="当前单边上限 "+SiteLimit+" 格";
            if(siteStage==1)siteY=Mathf.Clamp(siteA.y+(siteMode==0?1:0),1,255);
            projections.Clear();projectedIds.Clear();turns.Clear();
            if(w<=64&&d<=64)for(int z=Math.Min(siteA.z,siteB.z);z<=Math.Max(siteA.z,siteB.z);z++)
            for(int x=Math.Min(siteA.x,siteB.x);x<=Math.Max(siteA.x,siteB.x);x++){
                if(w*d>196&&x!=siteA.x&&x!=siteB.x&&z!=siteA.z&&z!=siteB.z)continue;
                projections.Add(new Vector3Int(x,siteMode==2?pointed.y:siteY,z));projectedIds.Add(FloorTiles[siteFloor]);turns.Add(0);
            }
            view.PreviewBatch(projections,projectedIds,turns,reject==""&&siteMode!=2);
            if(!K.GetMouseButtonDown(0))return;
            if(!siteChunk&&siteStage==1){siteStage=2;return;}
            if(reject!=""){Toast(reject,true);return;}
            if(siteMode==2){
                siteTop=Mathf.Clamp(Math.Max(siteA.y,siteB.y),1,255);
                siteLow=Math.Max(1,siteTop-(HasEngineering?15:2));
            }
            siteStage=0;siteSelected=true;Open("site");
        }
        void SiteOverlay(){
            if(tool=="site"&&picked){
                var r=new Rect(537,101,366,38);Tile(r);
                Text(r,SiteModes[siteMode]+"     "+(Math.Abs(siteA.x-siteB.x)+1)+" × "+(Math.Abs(siteA.z-siteB.z)+1)+"    Y "+siteY,16,Gold,Mid,true);
            }
            var p=game.earthworks;
            if(!p.running)return;
            var b=new Rect(18,414,280,70);Tile(b,Hover(b));
            Text(new Rect(31,418,250,25),SiteModes[p.mode]+"    "+(p.paused?"暂停":p.issue!=""?p.issue:(p.cursor/(float)p.Total).ToString("P0")),15,p.issue!=""?Gold:Ink);
            Bar(new Rect(31,453,250,6),p.cursor/(float)p.Total);
            if(Hit(b))Open("site");
        }
        string SiteObstruction(Vector3Int p,bool ore){
            if(At(p)!=null||At(p+Vector3Int.up)!=null)return "设备或地基受保护";
            return view.CanExcavate(p.x,p.y,p.z,ore);
        }
        string SiteAction(SitePlan p,Vector3Int cell,out int action){
            action=0;
            string old=Block(cell);
            if(At(cell)!=null||F.ReservedCell(cell.x,cell.y,cell.z))return "保护设备";
            bool floor=p.mode==0||p.mode==1&&cell.y==p.target;
            if(floor&&old==p.floor)return null;
            if(p.mode==0&&old!="air"&&old!="water")return "位置已被占用";
            if(old!="air"&&old!="water"){
                if(p.mode==1&&cell.y<p.target)return null;
                string reason=SiteObstruction(cell,p.reclaim);
                if(reason!=null)return reason;
                reason=F.CanDig(old);
                if(reason!=null&&!F.creative)return reason;
                action|=1;
            }else if(!floor&&p.mode==2&&old=="water"){
                if(!HasStation(p))return "需要工程站排水";
                action|=1;
            }
            if(floor || p.mode==1&&cell.y<p.target&&(old=="air"||old=="water"))action|=2;
            return null;
        }
        bool HasStation(SitePlan p)=>F.creative||p.station>0;
        void UpdateEstimate(){
            estimateFill=estimateDig=estimateProtect=0;
            siteError="";sitePreview=null;
            if(!siteSelected||game.earthworks.running)return;
            var p=sitePreview=new SitePlan{
                x0=Math.Min(siteA.x,siteB.x),x1=Math.Max(siteA.x,siteB.x),
                z0=Math.Min(siteA.z,siteB.z),z1=Math.Max(siteA.z,siteB.z),
                mode=siteMode,target=siteY,top=siteY,bottom=siteY,
                floor=FloorTiles[siteFloor],station=SiteStation?.uid??0,
                discard=siteMode==2&&HasEngineering&&siteDiscard,reclaim=siteMode==2&&HasEngineering&&siteOre};
            if(p.Width>SiteLimit||p.Depth>SiteLimit){siteError="范围超过当前工具上限";return;}
            if(siteMode==1){
                int hi=siteY,lo=siteY;
                for(int z=p.z0;z<=p.z1;z++)for(int x=p.x0;x<=p.x1;x++){
                    int y=view.Top(x,z,255);
                    hi=Math.Max(y,hi);lo=Math.Min(Math.Min(y+1,siteY),lo);
                }
                if(!HasEngineering&&(hi-siteY>8||siteY-lo>4)){siteError="高差过大，请先分段施工或接入工程站";return;}
                p.top=hi;p.bottom=Math.Max(1,lo);
            }else if(siteMode==2){
                p.top=siteTop;p.bottom=siteLow;
                if(siteTop<siteLow){siteError="顶部高度低于底部";return;}
                if(!HasEngineering&&(siteTop-siteLow+1>(F.PickTier>=3?6:3)||siteLow<Math.Max(1,Math.Min(siteA.y,siteB.y)-5))){
                    siteError="手工清理仅限地表附近的小范围空间";return;
                }
            }
            if(p.Total>262144){siteError="单次施工上限 262,144 格，请分层进行";return;}
            for(int i=0;i<p.Total;i++){
                string reason=SiteAction(p,p.Point(i),out int action);
                if(reason!=null){estimateProtect++;continue;}
                if((action&1)!=0)estimateDig++;
                if((action&2)!=0)estimateFill++;
            }
            if(estimateDig+estimateFill==0)siteError=estimateProtect>0?"区域被占用或尚未勘探":"已符合目标";
            if(estimateProtect>0&&siteMode==0)siteError="有被占用的位置，升高目标 Y 或切换整平";
            if(!F.creative&&estimateFill>F.Count(p.floor))siteError="缺少 "+Catalog.Name(p.floor)+" × "+(estimateFill-F.Count(p.floor));
            if(!F.creative&&siteMode==1&&F.PickTier<3&&!HasEngineering)siteError="整地需要铁镐或工程站";
            if(!F.creative&&siteMode==0&&F.NeedsBench&&F.Built("workbench")==0)siteError="请先放置工作台";
        }
        void BeginWork(){
            UpdateEstimate();
            if(siteError!=""||sitePreview==null){Toast(siteError!=""?siteError:"请先框选区域",true);return;}
            game.earthworks=sitePreview;sitePreview.running=true;
            if(SiteStation!=null)SiteStation.unit.work=1;
            sitePreview=null;Open("");ClearTool();Toast("施工开始   ·   J 查看进度");
        }
        void EndWork(bool cancel){
            var p=game.earthworks;
            var station=F.IndustrialById(p.station);
            if(station!=null)station.unit.work=0;
            p.running=p.paused=false;siteSelected=false;
            Toast((cancel?"施工停止":"施工完成")+"   ·   已处理 "+p.changed+" 格，保护 "+p.skipped+" 格");
        }
        void SiteTick(){
            var p=game.earthworks;
            if(!p.running||p.paused)return;
            var m=F.IndustrialById(p.station);
            p.issue="";
            if(p.station!=0&&(m==null||!m.enabled||!m.online||m.rate<=0)){p.issue="工程站离线";return;}
            if(p.Total<=0||p.bottom<1||p.top>255||p.cursor<0||p.Width>64||p.Depth>64){EndWork(true);return;}
            float v=F.creative?512:m!=null?(F.HasTech("precision_survey")?256:64)*m.rate:
                p.mode==0?32:Mathf.Max(2,F.PickTier*2);
            p.allowance=Math.Min(64,p.allowance+v*.1f);
            for(int skip=0;skip<1024&&p.allowance>=1&&p.cursor<p.Total;skip++){
                var c=p.Point(p.cursor);
                string reason=SiteAction(p,c,out int action);
                if(reason!=null||action==0){p.cursor++;if(reason!=null)p.skipped++;continue;}
                if((action&2)!=0&&!F.creative&&F.Count(p.floor)<=0){p.issue="缺少 "+Catalog.Name(p.floor);return;}
                var old=Block(c);
                if(!F.creative&&(action&1)!=0&&old!="water"&&!(p.discard&&(old=="stone"||old=="dirt"||old=="grass"))){
                    string error=F.Gather(old);
                    if(error!=null){p.issue=error;return;}
                }
                if(!F.creative&&(action&2)!=0)F.Add(p.floor,-1);
                view.Set(c.x,c.y,c.z,(action&2)!=0?p.floor:"air");
                mapTextureDirty=true;p.cursor++;p.changed++;p.allowance-=1;
            }
            if(p.cursor>=p.Total)EndWork(false);
        }
        void SitePanel(){
            Window(138,65,1164,680,"工程施工","J    /    选区、地基与地表改造");
            if(Btn(new Rect(166,665,160,49),"返回地图")){Open("");return;}
            var p=game.earthworks;
            if(p.running){
                Text(new Rect(180,166,950,45),SiteModes[p.mode]+"    "+p.Width+" × "+p.Depth+"    Y "+p.bottom+" – "+p.top,24,Ink,Left,true);
                Text(new Rect(178,239,980,48),p.station==0?"手动施工":"工程站 #"+p.station,18,Muted);
                Bar(new Rect(180,317,1050,12),p.cursor/(float)p.Total);
                Text(new Rect(180,344,950,50),$"已检查 {p.cursor:N0} / {p.Total:N0} 格    已施工 {p.changed:N0} 格    保护 {p.skipped:N0} 格",20,Ink);
                Text(new Rect(180,403,950,42),p.paused?"暂停施工":p.issue==""?"施工中，关闭界面后仍会继续。":p.issue,18,Gold);
                if(Btn(new Rect(180,478,192,46),p.paused?"继续施工":"暂停施工",true)){
                    p.paused=!p.paused;var e=F.IndustrialById(p.station);if(e!=null)e.unit.work=p.paused?0:1;
                }
                if(Btn(new Rect(388,478,192,46),"定位工地"))Jump(p.x0,p.z0);
                if(p.station>0&&Btn(new Rect(816,478,192,46),"更换工程站",false,F.Built("engineering")>0)){
                    var allStations=F.machines.FindAll(t=>t.id=="engineering");
                    var oldStation=F.IndustrialById(p.station);
                    int idx=allStations.IndexOf(oldStation);
                    if(oldStation!=null)oldStation.unit.work=0;
                    var nextStation=allStations[(idx+1)%allStations.Count];
                    SelectStation(nextStation);p.station=stationId;nextStation.unit.work=p.paused?0:1;
                    p.issue="";
                }
                if(Btn(new Rect(602,478,192,46),"终止施工"))Ask("终止施工","保留已完成的部分，其余材料不会扣除。",()=>EndWork(true));
                return;
            }
            bool changed=false;
            for(int i=0;i<SiteModes.Length;i++)
                if(Btn(new Rect(166+i*204,157,194,44),SiteModes[i],siteMode==i)){siteMode=i;changed=true;}
            Box(new Rect(166,219,606,408),Panel);Box(new Rect(790,157,482,470),Panel);
            Text(new Rect(188,234,540,32),siteMode==2?"清空高度区间":"选择地板   /   "+Catalog.Name(FloorTiles[siteFloor]),17,Ink,Left,true);
            if(siteMode!=2){
                for(int i=0;i<FloorTiles.Length;i++){
                    string id=FloorTiles[i];float x=188+i%6*93,y=279+i/6*82;
                    var r=new Rect(x,y,84,72);
                    Box(r,Bg);Border(r,siteFloor==i?Accent:Hover(r)?Gold:Edge);
                    Icon(new Rect(x+24,y+6,36,36),id);
                    Text(new Rect(x,y+44,84,24),F.creative?"∞":Brief(F.Count(id)),14,Ink,Mid);
                    if(Hover(r))Tip(Catalog.Name(id)+"    可用 "+F.Count(id));
                    if(Hit(r)){siteFloor=i;changed=true;}
                }
                changed|=YControl(188,455,"目标高度",ref siteY);
                Text(new Rect(188,514,550,87),siteMode==0?"只铺一层地板，允许架空。优先覆盖空格和水面，遇到实体会拒绝施工。":"削去地面以上的障碍，用选定材料填平低洼。矿石与已有建筑默认保留。",16,Muted,Left,false,true);
            }else{
                changed|=YControl(188,291,"顶部 Y",ref siteTop);
                changed|=YControl(188,350,"底部 Y",ref siteLow);
                if(Btn(new Rect(188,433,248,42),siteOre?"允许回收已探明矿石":"保护所有矿石",siteOre,HasEngineering)){siteOre=!siteOre;changed=true;}
                if(Btn(new Rect(450,433,284,42),siteDiscard?"销毁挖出的普通土石":"回收普通土石",siteDiscard,HasEngineering)){siteDiscard=!siteDiscard;changed=true;}
                Text(new Rect(188,493,547,96),"点选区域后可改高度。工程站可清空整区。未勘探深层、基岩及设备地基始终受到保护。",16,Muted,Left,false,true);
            }
            int px=816;
            Text(new Rect(px,177,430,34),SiteStation!=null?"工程站 #"+stationId+(SiteStation.online?"   在线":"   离线"):F.creative?"创造施工":"手工施工 · "+F.PickName,19,Ink,Left,true);
            Text(new Rect(px,221,420,33),"当前选区上限   "+SiteLimit+" × "+SiteLimit+" 格",16,Muted);
            if(Btn(new Rect(px,263,201,43),"框选两个角",!siteChunk)){siteChunk=false;StartPicking();return;}
            if(Btn(new Rect(px+214,263,213,43),"选择完整区块",siteChunk,SiteLimit>=16)){siteChunk=true;StartPicking();return;}
            if(changed)UpdateEstimate();
            if(sitePreview!=null){
                Text(new Rect(px,323,428,33),$"选区   {sitePreview.Width} × {sitePreview.Depth}    Y {sitePreview.bottom} – {sitePreview.top}",18,Accent,Left,true);
                Text(new Rect(px,367,428,33),$"拆除 {estimateDig:N0}    铺设 {estimateFill:N0}    保护 {estimateProtect:N0}",16,Ink);
                Text(new Rect(px,405,428,72),siteError==""?"施工逐格扣除材料，可暂停或终止。":siteError,16,siteError==""?Muted:Gold,Left,false,true);
            }else Text(new Rect(px,334,422,128),"先选择区域，再调整 Y 高度与材料。\n初期可清理小片空地，铁镐能削平坡面。研究工程施工后，放置工程站并供电可扩大范围。",16,Muted,Left,false,true);
            if(Btn(new Rect(px,507,428,44),"重新核算",false,siteSelected))UpdateEstimate();
            if(Btn(new Rect(px,562,428,48),"确认施工",true,siteSelected&&siteError=="")){
                if(sitePreview.discard||siteMode==2||sitePreview.reclaim)Ask("确认施工","完成后地形会改变。设备和未探明矿层受保护。"+(sitePreview.discard?" 普通土石将销毁。":""),BeginWork);
                else BeginWork();
            }
            if(Btn(new Rect(341,665,176,49),"选择工程站",false,F.Built("engineering")>0)){
                var all=F.machines.FindAll(m=>m.id=="engineering");
                int at=all.IndexOf(SiteStation);
                SelectStation(all[(at+1)%all.Count]);UpdateEstimate();
            }
            if(Btn(new Rect(530,665,176,49),"手工施工",false,SiteStation!=null)){SelectStation(null);UpdateEstimate();}
            if(Btn(new Rect(1075,665,197,49),"建造与配方"))Open("build");
        }
        bool YControl(float x,float y,string label,ref int val){
            Text(new Rect(x,y,150,41),label,17,Ink);
            int old=val;
            int[] delta={-8,-1,1,8};
            for(int i=0;i<4;i++){
                int d=delta[i];float a=x+141+i*78+(i>=2?102:0);
                if(Btn(new Rect(a,y,72,41),(d>0?"+":"")+d))val=Mathf.Clamp(val+d,1,255);
            }
            Text(new Rect(x+291,y,98,41),val.ToString(),19,Accent,Mid,true);return old!=val;
        }
    }
}
