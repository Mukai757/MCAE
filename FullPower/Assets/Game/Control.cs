using System;
using System.IO;
using UnityEngine;
using static FullPower.UI;
using K=UnityEngine.Input;
using Keys=UnityEngine.KeyCode;

namespace FullPower {
    public sealed partial class GameApp {
        string tool="",hoverId="",reject="";
        Vector3Int pointed,place,dragFrom;
        bool picked,dragging,pan;
        bool BuildingTool=>tool!=""&&tool!="remove"&&tool!="harvest"&&tool!="site"&&tool!="wrench";
        bool SafeClick=>tool==""&&pickBlueprint==0&&activeStamp==null;
        void ChooseTool(string id){bool off=tool==id; ClearTool();if(!off)tool=id;}
        void Inspect(Machine device){
            if(device==null)return;
            if(device.id=="workbench"||device.id=="kiln"){Open("craft",device);return;}
            if(device.id=="terminal"&&SafeClick){Open("terminal");return;}
            if(device.id=="engineering"){SelectStation(device);Open("site");return;}
            if(device.id=="me_drive"){Open("network",device);return;}
            if(device.id=="exchange"){Open("industry",device);return;}
            if(Factory.Industrial(device.id)){Open("plant",device);return;}
            if(device.id=="flux_receiver"||device.id=="flux_sender"||device.id=="energy_cell"||device.id=="coal_generator"||device.id=="solar_panel"){OpenUpgrade(device,2);return;}
            Open("machine",device);
        }
        Vector2 lastPan;
        float verticalPan;
        float focusHeight=65;
        Machine hovered;
        static bool Shift => K.GetKey(Keys.LeftShift)||K.GetKey(Keys.RightShift);
        static bool Ctrl => K.GetKey(Keys.LeftControl)||K.GetKey(Keys.RightControl);
        bool OverUI()=>OverUI(Mouse);
        bool OverUI(Vector2 p){
            if(hideUI)return false;
            // Update runs before IMGUI. A card on the previous frame may
            // just have completed, but it is still what the player clicked.
            if(hudHitFrame>=Time.frameCount-1)
                foreach(var r in hudHitAreas)if(r.Contains(p))return true;
            if(F.orders.Count>0&&OrderCard.Contains(p))return true;
            if(tool=="site"&&new Rect(537,101,366,38).Contains(p))return true;
            return p.x>=10&&p.x<=1430&&(p.y>=10&&p.y<78 || p.y>=697&&p.y<801 ||
                p.x<=305&&p.y>=78&&p.y<(F.CommissionsOpen?352:276) || p.x>=1138&&p.y>=78&&p.y<(side?322:279) ||
                p.x>=1344&&p.y>=340&&p.y<584 || p.x<304&&p.y>538&&p.y<654 ||
                p.x<302&&p.y>=354&&p.y<(game.earthworks.running?490:406));
        }
        void ClearTool(){
            EndRoute();
            tool="";Slot=-1;dragging=false;activeStamp=null;pickBlueprint=0;rotation=0;
        }
        void SetSlot(int i){
            if(!F.Unlocked(Hotbar[i])){Open("research");return;}
            if(Slot==i){ClearTool();return;}
            Select(Hotbar[i]);Slot=i;
        }
        void TogglePause(){if(speed==0)speed=pauseSpeed;else{pauseSpeed=speed;speed=0;}}
        void ToggleSide(){
            EndRoute();
            if(!side){
                slice=Mathf.FloorToInt(game.z);side=true;
                if(game.ceiling==255)game.ceiling=64;
            }else{
                side=false;game.z=slice+.5f;
                focusHeight=game.ceiling+1;
                if(game.ceiling>=64 && game.ceiling<75){game.ceiling=255;focusHeight=65;}
            }
            dragging=false;verticalPan=0;
        }
        void Layer(int delta){
            if(!side)EndRoute();
            int at=game.ceiling;
            if(at==255&&delta<0&&!side)at=Mathf.Max(65,view.Top(Mathf.FloorToInt(game.x),Mathf.FloorToInt(game.z),255)+1);
            game.ceiling=Mathf.Clamp(at+delta,0,255);
            focusHeight=game.ceiling==255?65:game.ceiling+1;
        }
        void Surface(){
            EndRoute();game.ceiling=255;focusHeight=65;side=false;scan=false;dragging=false;
        }
        void Controls(){
            for(int i=0;i<Pages.Length;i++)if(K.GetKeyDown(keys[i])&&!(side&&Shift&&keys[i]==Keys.E)){
                Open(Pages[i]);sound.Play("tap",.35f);return;
            }
            if(K.GetKeyDown(Keys.F5))Save();
            if(K.GetKeyDown(Keys.Alpha0))ClearTool();
            if(K.GetKeyDown(Keys.Z))ChooseTool("harvest");
            if(K.GetKeyDown(Keys.J)){Open("site");return;}
            if(K.GetKeyDown(Keys.I)){Open("industry");return;}
            if(K.GetKeyDown(Keys.F1))hideUI=!hideUI;
            if(K.GetKeyDown(Keys.F2)){
                string path=Path.Combine(disk.Root,"Screenshots");
                Directory.CreateDirectory(path);
                ScreenCapture.CaptureScreenshot(Path.Combine(path,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".png"));
                Toast("截图保存至存档目录的 Screenshots");
            }
            if(K.GetKeyDown(keys[19]))TogglePause();
            if(K.GetKeyDown(keys[14])){Jump(0,0);game.zoom=9.5f;Surface();}
            if(K.GetKeyDown(keys[10]))rotation=(rotation+1)%4;
            if(K.GetKeyDown(keys[11]))ToggleSide();
            if(K.GetKeyDown(keys[12])){bool unset=tool=="remove";ClearTool();if(!unset)tool="remove";}
            if(K.GetKeyDown(keys[13]))scan=!scan;
            if(K.GetKeyDown(keys[15]))opt.grid=!opt.grid;
            if(K.GetKeyDown(keys[16]))Layer(Shift?8:1);
            if(K.GetKeyDown(keys[17]))Layer(Shift?-8:-1);
            if(K.GetKeyDown(keys[18]))Surface();
            for(int i=0;i<9;i++)if(K.GetKeyDown((Keys)((int)Keys.Alpha1+i))){SetSlot(i);sound.Play("tap",.3f);}
            if(K.GetMouseButtonDown(1)&&(tool!=""||activeStamp!=null||pickBlueprint>0)){ClearTool();cancelFrame=Time.frameCount;return;}
            float scale=Time.unscaledDeltaTime*Mathf.Max(6f,game.zoom*1.45f)*(Shift?2.7f:1f);
            var dir=new Vector2((K.GetKey(Keys.D)||K.GetKey(Keys.RightArrow)?1:0)-(K.GetKey(Keys.A)||K.GetKey(Keys.LeftArrow)?1:0),
                (K.GetKey(Keys.W)||K.GetKey(Keys.UpArrow)?1:0)-(K.GetKey(Keys.S)||K.GetKey(Keys.DownArrow)?1:0));
            Vector2 delta=Vector2.ClampMagnitude(dir,1)*scale;
            if(K.GetMouseButtonDown(2)&&!OverUI()){pan=true;lastPan=Mouse;}
            if(!K.GetMouseButton(2))pan=false;
            if(pan) {
                Vector2 diff=Mouse-lastPan;lastPan=Mouse;
                delta+=new Vector2(-diff.x,diff.y)*game.zoom*2f/Full.height;
            }
            game.x=Mathf.Clamp(game.x+delta.x,-99999,99999);
            if(side){
                verticalPan+=delta.y;
                if(Mathf.Abs(verticalPan)>=1){
                    int dy=(int)verticalPan;Layer(dy);verticalPan-=dy;
                }
                if(K.GetKeyDown(Keys.Q))slice-=Shift?8:1;
                if(K.GetKeyDown(Keys.E)&&Shift)slice+=8;
                game.z=slice+.5f;
            }else game.z=Mathf.Clamp(game.z+delta.y/Mathf.Sin(game.pitch*Mathf.Deg2Rad),-99999,99999);
            if(K.GetKeyDown(Keys.LeftBracket))game.pitch=Mathf.Max(35,game.pitch-5);
            if(K.GetKeyDown(Keys.RightBracket))game.pitch=Mathf.Min(90,game.pitch+5);
            if(OverUI())return;
            int scroll=Math.Sign(K.mouseScrollDelta.y);
            if(scroll==0)return;
            if(Ctrl&&side){slice+=scroll;game.z=slice+.5f;}
            else if(Shift)Layer(scroll);
            else if(Ctrl)game.pitch=Mathf.Clamp(game.pitch+scroll*5,35,90);
            else{
                float prior=game.zoom;
                game.zoom=Mathf.Clamp(prior*Mathf.Pow(.88f,scroll),4,30);
                float actual=(prior-game.zoom)*2f/Full.height;
                game.x+=(Mouse.x-W*.5f)*actual;
                if(!side)game.z+=(H*.5f-Mouse.y)*actual/Mathf.Sin(game.pitch*Mathf.Deg2Rad);
            }
        }
        void UpdateWorld(){
            camX=game.x;camZ=game.z;
            if(Playing)MiningFrame();
            view.FocusY=focusHeight;
            view.TimeScale=Playing?speed:0;view.Grid=opt.grid;view.OreScan=scan;
            view.Frame(camX,camZ,game.zoom,game.pitch,game.ceiling,side,slice);
            if(!K.GetMouseButton(0))dragging=false;
            if(qa||!Free||OverUI()||pan){dragging=false;picked=false;view.Preview(default,"hide",0,false);return;}
            picked=PointAt(K.mousePosition,out pointed);
            if(!picked){view.Preview(default,"hide",0,false);return;}
            hovered=At(pointed);
            hoverId=hovered!=null?hovered.id:Block(pointed);
            bool remove=tool=="remove";
            bool building=BuildingTool||activeStamp!=null;
            if(tool=="site"){SitePick();return;}
            place=pointed;
            if(building&&!side&&(hovered==null||Shift))place.y++;
            string ghost=activeStamp!=null?activeStamp.tiles[0].id:building?tool:"";
            reject=building?Validate(place,ghost):remove&&pointed.y==0?"基岩不可拆除":null;
            if(tool=="cable"&&!Ctrl){
                if(side&&routing&&slice!=wireStart.z)EndRoute();
                if(routing)PreviewRoute(place);
                else if(hovered!=null&&!Shift){
                    reject=CablePath.ContactIssue(hovered);view.Preview(pointed,"",0,reject==null);
                }else view.Preview(place,tool,rotation,string.IsNullOrEmpty(reject));
                return;
            }
            if(activeStamp!=null)PreviewStamp(place);
            else if(building&&Factory.Multi(ghost)&&!side&&!Ctrl)PreviewPlant(place,ghost);
            else view.Preview(building?place:pointed,ghost,rotation,!remove&&string.IsNullOrEmpty(reject));
            if(K.GetMouseButtonDown(1)&&cancelFrame!=Time.frameCount){Inspect(hovered);return;}
            if(K.GetMouseButtonDown(0)){
                if(pickBlueprint!=0){CapturePoint(pointed);return;}
                if(activeStamp!=null){PasteStamp(place);return;}
                // The pointer is deliberately fail-closed, even with Ctrl/Shift held.
                if(SafeClick){Inspect(hovered);return;}
                if(tool=="harvest"){
                    if(hovered!=null)Inspect(hovered);else Break(pointed);
                    return;
                }
                if(tool=="wrench"){
                    if(hovered!=null){
                        if(Shift)Inspect(hovered);
                        else if(hovered.unit?.formed==true||F.OwnerOf(hovered)!=null)Toast("请先拆解大型结构",true);
                        else {F.Rotate(hovered);sound.Play("wrench",.38f);}
                    }
                    return;
                }
                if(remove||Ctrl&&BuildingTool){Break(pointed);dragFrom=pointed;dragging=remove;return;}
                if(hovered!=null&&!Shift&&!side){Inspect(hovered);return;}
                if(building){
                    if(Put(place,tool,rotation,true)){
                        dragFrom=place;dragging=!Catalog.IsMachine(tool)||tool=="pipe";
                        if(!F.creative&&F.Count(tool)==0&&!dragging)ClearTool();
                    }
                } else if(hovered!=null)Inspect(hovered);
            } else if(dragging&&K.GetMouseButton(0)){
                var goal=remove?pointed:place;
                if(!side)goal.y=dragFrom.y;
                if(goal==dragFrom)return;
                int count=0;
                while(dragFrom!=goal && count++<64){
                    var d=goal-dragFrom;
                    if(Mathf.Abs(d.x)>=Mathf.Abs(d.z)&&Mathf.Abs(d.x)>=Mathf.Abs(d.y))dragFrom.x+=Math.Sign(d.x);
                    else if(Mathf.Abs(d.z)>=Mathf.Abs(d.y))dragFrom.z+=Math.Sign(d.z);
                    else dragFrom.y+=Math.Sign(d.y);
                    if(remove)Break(dragFrom,true);
                    else if(At(dragFrom)==null)Put(dragFrom,tool,rotation,false);
                }
            }
        }
        Machine ghostHost;
        StructurePlan ghostShape;
        void PreviewPlant(Vector3Int at,string id){
            if(ghostHost==null||ghostHost.id!=id||ghostHost.rot!=rotation||ghostHost.x!=at.x||ghostHost.y!=at.y||ghostHost.z!=at.z){
                ghostHost=new Machine{x=at.x,y=at.y,z=at.z,id=id,rot=rotation};
                ghostShape=Factory.Shape(ghostHost);
            }
            projections.Clear();projectedIds.Clear();turns.Clear();
            projections.Add(at);projectedIds.Add(id);turns.Add(rotation);
            bool level=true,clear=true;
            foreach(var c in ghostShape.cells){
                var t=F.At(c.x,c.y,c.z);
                if(c.layer==0&&!SolidGround(c.x,c.y-1,c.z))level=false;
                if(t!=null&&t.id==c.id&&t.unit.parent==0)continue;
                if(c.y>255||t!=null||F.ReservedCell(c.x,c.y,c.z)||BlockedCell(c.x,c.y,c.z)!=null)clear=false;
                projections.Add(new Vector3Int(c.x,c.y,c.z));projectedIds.Add(c.id);turns.Add(rotation);
            }
            foreach(var c in ghostShape.clearance)
                if(F.At(c.x,c.y,c.z)!=null||F.ReservedCell(c.x,c.y,c.z)||BlockedCell(c.x,c.y,c.z)!=null)clear=false;
            if(string.IsNullOrEmpty(reject)&&(!level||!clear))
                reject=(!level?"地基有缺口":"结构位置受阻")+"    ·    可先放控制器，再用「准备工地」";
            view.PreviewBatch(projections,projectedIds,turns,string.IsNullOrEmpty(reject));
        }
        string Block(Vector3Int p)=>view.Get(p.x,p.y,p.z);
        Machine At(Vector3Int p)=>F.At(p.x,p.y,p.z);
        string Validate(Vector3Int p,string id){
            if(p.y<1||p.y>255)return "超出世界边界";
            if(At(p)!=null||Block(p)!="air")return "位置已占用";
            if(F.ReservedCell(p.x,p.y,p.z))return "大型设备需要保留内部空间";
            if(!F.Unlocked(id))return "需要研究   "+Catalog.Name(Catalog.Item(id)?.tech);
            if(!F.creative&&F.Count(id)<=0)return Catalog.Name(id)+" 库存不足";
            string support=Block(p+Vector3Int.down);
            if(id=="miner"){
                if(F.ModernGeology){var why=F.CheckMine(p.x,p.y,p.z,out var ore);if(why!=null)return why;}
                else if(!Catalog.IsOre(support))return "采矿机应放在矿石上方";
            }
            if(id!="cable"&&id!="pipe"&&Catalog.IsMachine(id)&&(support=="air"||support=="water")&&At(p+Vector3Int.down)==null)return "请先铺设地基";
            return null;
        }
        bool Put(Vector3Int p,string id,int rot,bool feedback){
            string error=Validate(p,id);
            if(string.IsNullOrEmpty(error)){
                if(Catalog.IsMachine(id)){
                    error=F.Place(id,p.x,p.y,p.z,rot,Block(p+Vector3Int.down));
                    if(error==null&&id=="miner"&&!F.ModernGeology)At(p).deepSeam=view.Rich(p.x,p.y-1,p.z);
                }else{
                    if(!F.creative)F.Add(id,-1);
                    view.Set(p.x,p.y,p.z,id);
                }
            }
            if(!string.IsNullOrEmpty(error)){if(feedback)Toast(error,true);return false;}
            if(!side&&game.ceiling<p.y)game.ceiling=p.y;
            if(feedback)sound.Play(id=="cable"?"switch":"place",.36f);
            mapTextureDirty=true;return true;
        }
        void Break(Vector3Int p,bool quiet=false){
            if(p.y<=0||p.y>255){if(!quiet)Toast("基岩不可拆除",true);return;}
            var m=At(p);
            if(At(p+Vector3Int.up) is Machine support&&support.id!="cable"&&support.id!="pipe"){
                if(!quiet)Toast("上方有设备，请先拆除 "+Catalog.Name(support.id),true);
                return;
            }
            if(m!=null){
                var err=F.Remove(p.x,p.y,p.z);
                if(err!=null){Toast(err,true);return;}
                if(!quiet)sound.Play("wrench",.36f);
            }else{
                string id=Block(p);
                if(id=="air")return;
                if(!F.creative){
                    var error=F.Gather(id);
                    if(error!=null){if(!quiet)Toast(error,true);return;}
                }
                view.Set(p.x,p.y,p.z,"air");
                if(!quiet)sound.Play("drill",.24f);
            }
            mapTextureDirty=true;
        }
    }
}
