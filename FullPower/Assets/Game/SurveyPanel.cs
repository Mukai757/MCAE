using System;
using UnityEngine;
using static FullPower.UI;

namespace FullPower {
    public sealed partial class GameApp {
        const int Sw=82,Sh=65,Cell=9;
        static readonly Rect CrossSection=new Rect(177,146,Sw*Cell,Sh*Cell);
        Texture2D strata;
        bool surveyOpen,strataDirty,beaconOn;
        int sectionCenter,sectionZ,sampleX,sampleY;
        string oreFilter="";
        Vector3Int beacon;
        void BeginSurvey(){
            ProbeMap();
            surveyOpen=true;strataDirty=true;
            sectionCenter=sampleX=selectedX;sectionZ=selectedZ;
            sampleY=32;oreFilter="";
            if(F.ModernGeology){
                var b=Nearest("");
                if(b!=null&&b.x==selectedX&&b.z==selectedZ)SelectSection(b);
            }
        }
        void SelectSection(OreBody b){
            oreFilter=b.ore;sectionCenter=sampleX=b.x;sampleY=b.y;sectionZ=b.z;
            int best=int.MaxValue;
            for(int dx=-b.rx;dx<=b.rx;dx++)for(int dz=-b.rz;dz<=b.rz;dz++)
            for(int dy=0;dy<b.depth;dy++){
                int x=b.x+dx,y=b.y-dy,z=b.z+dz,d=dx*dx+dz*dz+dy*dy;
                if(d>=best||!b.Contains(x,y,z)||!F.ground.Untouched(x,y,z)||view.Get(x,y,z)!=b.ore)continue;
                if(F.At(x,y+1,z)!=null||F.At(x,y+2,z)!=null||Catalog.IsOre(view.Get(x,y+1,z)))continue;
                best=d;sectionCenter=sampleX=x;sampleY=y;sectionZ=z;
            }
            strataDirty=true;
        }
        bool FindOre(string kind){
            if(F.ModernGeology){
                ProbeMap();
                var b=Nearest(kind,true);
                if(b==null)return false;
                SelectSection(b);
                return true;
            }
            int best=int.MaxValue;
            Vector3Int site=default;
            // Chebyshev rings allow early exit once the next ring cannot improve the nearest site.
            int ox=selectedX,oz=selectedZ;
            for(int radius=0;radius<=40&&radius*radius<=best;radius++)
            for(int dx=-radius;dx<=radius;dx++)
            for(int dz=-radius;dz<=radius;dz++){
                if(Math.Abs(dx)!=radius&&Math.Abs(dz)!=radius)continue;
                int distance=dx*dx+dz*dz;
                if(distance>=best)continue;
                int x=ox+dx,z=oz+dz;
                for(int y=32;y>=1;y--){
                    if(view.Get(x,y,z)!=kind||!view.Rich(x,y,z)||F.At(x,y+1,z)!=null)continue;
                    if(Catalog.IsOre(view.Get(x,y+1,z)))continue;
                    best=distance;site=new Vector3Int(x,y,z);break;
                }
            }
            if(best==int.MaxValue)return false;
            oreFilter=kind;sectionCenter=sampleX=site.x;sampleY=site.y;sectionZ=site.z;
            strataDirty=true;return true;
        }
        void DrawStrata(){
            if(strata==null)strata=new Texture2D(Sw,Sh,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var data=new Color32[Sw*Sh];
            for(int y=0;y<Sh;y++)for(int i=0;i<Sw;i++){
                int x=sectionCenter-Sw/2+i;
                string id=view.Get(x,y,sectionZ);
                bool ore=Catalog.IsOre(id);
                Color color;
                if(ore){
                    color=WorldSurface.OreTint(id);
                    if(oreFilter!=""&&id!=oreFilter)color=Color.Lerp(Raised,color,.26f);
                    else if(!view.Rich(x,y,sectionZ))color=Color.Lerp(Raised,color,.56f);
                }else{
                    color=id=="air"?Bg:id=="water"?Sea:id=="sand"?Beach:id=="grass"?Field:id=="bedrock"?Color.black:
                          id=="dirt"?Hex("76513f"):y>32?Hex("283846"):Hex("182532");
                    if(F.ModernGeology&&id=="stone"&&!F.Surveyed(x,y,sectionZ))
                        color=((x+y)&7)==0?Hex("162431"):Hex("0b131b");
                    if((y&3)==0)color=Color.Lerp(color,Edge,.15f);
                }
                data[i+Sw*y]=color;
            }
            strata.SetPixels32(data);strata.Apply(false);strataDirty=false;
        }
        Rect MineralRect(int x,int y)=>new Rect(CrossSection.x+(x-sectionCenter+Sw/2)*Cell,CrossSection.y+(Sh-1-y)*Cell,Cell,Cell);
        void MoveStrata(int dx,int dz){
            sectionCenter+=dx;sectionZ+=dz;
            sampleX=Mathf.Clamp(sampleX,sectionCenter-Sw/2,sectionCenter+Sw/2-1);
            strataDirty=true;
        }
        void VisitSample(){
            beacon=new Vector3Int(sampleX,sampleY,sectionZ);beaconOn=Catalog.IsOre(Block(beacon));
            Jump(sampleX,sectionZ,sampleY);
            side=true;slice=sectionZ;game.ceiling=sampleY;game.zoom=Mathf.Min(game.zoom,8);
            scan=false;verticalPan=0;
            if(beaconOn)Toast(view.Get(sampleX,sampleY+1,sectionZ)=="air"?
                "在金框正上方的空格放置采矿机，再从侧边接电。":"挖开金框正上方和相邻一格，分别安装采矿机与发电机。");
        }
        void MarkDeposit(){
            if(!beaconOn||!side||slice!=beacon.z||!Catalog.IsOre(Block(beacon))||F.At(beacon.x,beacon.y+1,slice)!=null)return;
            Vector2 p=Project(beacon.x+.5f,beacon.y+.5f,slice+.5f);
            if(p.x<50||p.x>1390||p.y<130||p.y>650)return;
            float unit=Screen.height/Scale/(2*game.zoom);
            Border(new Rect(p.x-unit/2,p.y-unit/2,unit,unit),Gold,2);
            var label=new Rect(p.x-66,p.y+unit*.5f+8,132,26);
            Box(label,A(Bg,.94f));Text(label,Catalog.Name(Block(beacon))+"   Y "+beacon.y,14,Gold,Mid,true);
        }
        void SurveyPanel(){
            Window(126,48,1188,714,"深层勘探",F.ModernGeology?
                ScanNames[F.ScanLevel]+"    /    半径 "+F.ScanRadius+" 格    ·    "+DepthNote():"同一世界的开采记录会跨矿区累计");
            if(Btn(new Rect(320,62,145,36),"返回地表图")){surveyOpen=false;return;}
            if(F.ModernGeology&&Btn(new Rect(476,62,157,36),"矿区卡与调度")){
                var b=F.OreAt(sampleX,sampleY,sectionZ);
                OpenMineCards(b,b?.ore??"");return;
            }
            if(Btn(new Rect(1180,119,110,36),"关闭   Esc")){Open("");return;}
            var e=Event.current;
            bool hover=Hover(CrossSection);
            int hx=sectionCenter-Sw/2+Mathf.FloorToInt((e.mousePosition.x-CrossSection.x)/Cell);
            int hy=Sh-1-Mathf.FloorToInt((e.mousePosition.y-CrossSection.y)/Cell);
            if(hover&&e.type==EventType.ScrollWheel){
                MoveStrata(0,-Math.Sign(e.delta.y));e.Use();
            }
            if(hover&&e.type==EventType.MouseDown&&e.button==0){
                sampleX=hx;sampleY=hy;
                bool twice=e.clickCount>=2;e.Use();
                if(twice){VisitSample();return;}
            }
            Text(new Rect(151,113,295,32),$"东西剖面    Z  {sectionZ}     /     中心 X  {sectionCenter}",15,Ink,Left,true);
            if(Btn(new Rect(451,113,78,30),"X −16",false,true,14))MoveStrata(-16,0);
            if(Btn(new Rect(534,113,78,30),"X +16",false,true,14))MoveStrata(16,0);
            if(Btn(new Rect(617,113,70,30),"Z −1",false,true,14))MoveStrata(0,-1);
            if(Btn(new Rect(692,113,70,30),"Z +1",false,true,14))MoveStrata(0,1);
            if(Btn(new Rect(767,113,148,30),oreFilter==""?"全部矿脉":"清除矿种筛选",false,true,14)){oreFilter="";strataDirty=true;}
            if(strataDirty||!strata)DrawStrata();
            GUI.DrawTexture(CrossSection,strata,ScaleMode.StretchToFill);
            Border(CrossSection,Edge);
            for(int y=0;y<=64;y+=8){
                float h=CrossSection.yMax-y*Cell;
                Text(new Rect(137,h-13,34,26),y.ToString(),13,y==32?Gold:Muted,Right);
                if(y==32)Box(new Rect(CrossSection.x,h-Cell,Sw*Cell,1),A(Gold,.9f));
            }
            foreach(var m in F.machines){
                if(m.z!=sectionZ||m.y>64)continue;
                var box=MineralRect(m.x,m.y);if(!CrossSection.Contains(box.center))continue;
                Box(box,m.online?Accent:Red);Border(box,Bg);
            }
            var loc=MineralRect(sampleX,sampleY);
            Box(new Rect(loc.center.x-1,CrossSection.y,2,Sh*Cell),A(Gold,.3f));
            Box(new Rect(CrossSection.x,loc.center.y-1,Sw*Cell,2),A(Gold,.3f));
            Border(new Rect(loc.x-4,loc.y-4,17,17),Gold,2);
            if(hover){
                Border(MineralRect(hx,hy),Ink,2);
                string id=view.Get(hx,hy,sectionZ);
                Tip("X "+hx+"    Y "+hy+"    "+Catalog.Name(id)+(view.Rich(hx,hy,sectionZ)?"   ·   富矿":
                    F.ModernGeology&&id=="stone"&&!F.Surveyed(hx,hy,sectionZ)?"   ·   尚未测绘":""));
            }
            Text(new Rect(177,731,760,28),"滚轮切换 Z 切片     /     单击选点，双击前往     /     金线以下的原生矿每批多产 1 份",14,Muted);
            Text(new Rect(942,114,225,44),"勘探记录    "+F.SurveyCount+" / "+(F.ModernGeology?Catalog.OreKinds.Length:10),19,Ink,Left,true);
            if(F.ModernGeology){
                Text(new Rect(942,157,239,28),"定位已发现的矿体，富矿优先",14,Muted);
                if(Btn(new Rect(1180,157,110,28),surveyOrePage==0?"更多矿种  〉":"〈  常用矿种",false,true,14))surveyOrePage=1-surveyOrePage;
            }
            else Text(new Rect(942,157,350,28),"点击矿种定位附近的富矿，每种采满 64 份。",15,Muted);
            var kinds=F.ModernGeology?Catalog.OreKinds:OreIds;
            int offsetOre=F.ModernGeology?surveyOrePage*10:0;
            for(int i=0;i<10&&i+offsetOre<kinds.Length;i++){
                string id=kinds[i+offsetOre];int made=F.DeepMade(id);
                var r=new Rect(943+i%2*178,192+i/2*52,171,46);
                Box(r,oreFilter==id||Hover(r)?Raised:Panel);
                if(oreFilter==id)Border(r,Accent);
                Icon(new Rect(r.x+8,r.y+8,28,28),id);
                Text(new Rect(r.x+41,r.y+4,72,30),Catalog.Name(id),15,Ink);
                Text(new Rect(r.x+103,r.y+4,59,30),made>=64?"完成":made+"/64",14,made>=64?Accent:Muted,Right);
                Bar(new Rect(r.x+42,r.y+36,119,4),made/64f,WorldSurface.OreTint(id));
                if(Hit(r)&&!FindOre(id))Toast(F.ModernGeology?"尚无记录。研究更深的探测技术或移动到其他矿带。":"附近未找到未开采的矿脉，请更换地表选点",true);
            }
            var reward=new Rect(942,456,350,104);Box(reward,Panel);
            int level=F.surveyTier;
            if(level<Factory.SurveyTargets.Length){
                int n=Factory.SurveyTargets[level];
                Text(new Rect(953,463,186,32),"完成 "+n+" 种矿物记录",16,Gold,Left,true);
                if(Btn(new Rect(1155,465,125,32),"领取奖励",true,F.SurveyCount>=n,14)){
                    string issue=F.ClaimSurvey();Toast(issue??"勘探物资已入库",issue!=null);
                }
                int offset=0;
                foreach(var gift in Factory.SurveyRewards[level]){
                    Rect box=new Rect(954+offset*82,510,31,31);
                    Icon(box,gift.id);
                    if(Hover(box))Tip(Catalog.Name(gift.id));
                    Text(new Rect(box.x+34,box.y,48,31),"×"+gift.count,14,Ink);offset++;
                }
            }else Text(reward,"全部勘探奖励已领取",18,Gold,Mid,true);
            string ore=view.Get(sampleX,sampleY,sectionZ);
            Text(new Rect(943,568,352,33),$"X  {sampleX}      Y  {sampleY}      Z  {sectionZ}",16,Muted);
            Icon(new Rect(944,609,32,32),ore=="air"?"iron_pickaxe":ore);
            bool rich=view.Rich(sampleX,sampleY,sectionZ);
            Text(new Rect(990,606,290,37),Catalog.Name(ore)+(rich?"    /    原生富矿":""),18,rich?Gold:Ink,Left,true);
            string note=F.ModernGeology?
                F.ScanLevel==0?"短程探矿只需 2 铁锭和 2 铜线，可发现锡、镍、石英与红石。":
                "挖开矿石上方一格放矿机，从侧面接电。手挖扣减储量，放回矿石不会恢复。":
                "保留原生矿石，挖开上方一格放矿机，再从侧面接电。重新铺设的矿石按普通矿结算。";
            Text(new Rect(943,649,350,45),note,14,Muted,Left,false,true);
            if(Btn(new Rect(942,701,350,44),"前往选中剖面",true))VisitSample();
        }
    }
}
