using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;
namespace FullPower {
    public sealed partial class GameApp {
        Texture2D mapTex;
        bool mapTextureDirty,dragMap,markerTab;
        int mapHalf=32,mapX,mapZ,selectedX,selectedZ,markScroll;
        Vector2 mapGrab;
        int startX,startZ;
        string markName;
        static readonly Rect Atlas=new Rect(154,146,768,552);
        static readonly Color BaseForest=Hex("2b6b50"),Beach=Hex("ccad6c"),Rock=Hex("93918d");
        static Color Forest=>Art.Current==Art.FactoryPack?BaseForest:Art.Current.leaves*.8f;
        static Color Field=>Art.Current.grass;
        static Color Sea=>Art.Current.water;
        int Depth=>mapHalf*23/32;
        void OpenMap(){
            surveyOpen=showCards=false;
            mapX=selectedX=Mathf.FloorToInt(game.x);mapZ=selectedZ=Mathf.FloorToInt(game.z);
            mapTextureDirty=true;dragMap=false;markScroll=0;markName="";
            ProbeMap();
        }
        Vector2 OnMap(int x,int z){
            return new Vector2(Atlas.center.x+(x-mapX)*384f/mapHalf,Atlas.center.y-(z-mapZ)*276f/Depth);
        }
        void Raster(){
            int w=mapHalf*2+1,h=Depth*2+1;
            if(!mapTex||mapTex.width!=w){
                if(mapTex)Destroy(mapTex);
                mapTex=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            }
            var pixels=new Color32[w*h];
            for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                int x=mapX+i-mapHalf,z=mapZ+j-Depth,y=view.Top(x,z,255);
                string block=view.Get(x,y,z);
                Color color=block=="grass"?Field:block=="leaves"||block=="log"?Forest:block=="sand"?Beach:block=="water"?Sea:
                    Catalog.IsOre(block)?WorldSurface.OreTint(block):Rock;
                color*=Mathf.Clamp(.88f+(y-65)*.018f,.43f,1.14f);color.a=1;
                pixels[i+j*w]=color;
            }
            mapTex.SetPixels32(pixels);mapTex.Apply(false);
            mapTextureDirty=false;
        }
        void Mark(int x,int z,Color color,float size,string text=""){
            var pt=OnMap(x,z);
            if(!Atlas.Contains(pt))return;
            var r=new Rect(pt.x-size/2,pt.y-size/2,size,size);
            Box(r,color);Border(r,Bg);
            if(text!=""&&pt.y>Atlas.y+34){
                float width=Mathf.Min(178,Style(14).CalcSize(new GUIContent(text)).x+16);
                Rect label=new Rect(Mathf.Clamp(pt.x-width/2,Atlas.x,Atlas.xMax-width),pt.y-34,width,24);
                Box(label,A(Bg,.84f));Text(label,text,14,Ink,Mid);
            }
        }
        void MapPanel(){
            if(showCards&&F.ModernGeology){MineCardPanel();return;}
            if(surveyOpen){SurveyPanel();return;}
            Window(126,48,1188,714,"大地图","地表勘探   /   "+game.name);
            if(Btn(new Rect(154,114,208,30),"深层勘探   /   地下剖面",true,true,15)){BeginSurvey();return;}
            if(F.ModernGeology){
                if(Btn(new Rect(371,114,142,30),"矿区卡与调度",false,true,15)){OpenMineCards();return;}
                Text(new Rect(525,114,397,30),ScanNames[F.ScanLevel]+"   /   半径 "+F.ScanRadius+" 格   ·   "+DepthNote(),15,Muted,Right);
            }
            if(Btn(new Rect(1190,118,98,38),"关闭   Esc")){Open("");return;}
            Vector2 local=Event.current.mousePosition-Atlas.center;
            int x=mapX+Mathf.RoundToInt(local.x*mapHalf/384f),z=mapZ-Mathf.RoundToInt(local.y*Depth/276f);
            var e=Event.current;
            if(Hover(Atlas)){
                if(e.type==EventType.ScrollWheel){
                    mapHalf=Mathf.Clamp(e.delta.y>0?mapHalf*2:mapHalf/2,16,128);
                    mapTextureDirty=true;e.Use();
                }
                if(e.type==EventType.MouseDown&&e.button==0){
                    mapGrab=e.mousePosition;dragMap=true;startX=mapX;startZ=mapZ;
                    if(e.clickCount==2){Jump(x,z);e.Use();return;}
                    e.Use();
                }
                if(e.type==EventType.MouseDrag&&dragMap){
                    Vector2 d=e.mousePosition-mapGrab;
                    int nx=startX-Mathf.RoundToInt(d.x*mapHalf/384f),nz=startZ+Mathf.RoundToInt(d.y*Depth/276f);
                    if(nx!=mapX||nz!=mapZ){mapX=nx;mapZ=nz;mapTextureDirty=true;}e.Use();
                }
            }
            if(e.type==EventType.MouseUp&&dragMap){
                dragMap=false;
                if(Hover(Atlas)&&Vector2.Distance(e.mousePosition,mapGrab)<5){
                    SelectMapPoint(x,z,false);
                }
                e.Use();
            }
            if(mapTextureDirty)Raster();
            GUI.DrawTexture(Atlas,mapTex,ScaleMode.StretchToFill);Border(Atlas,Edge);
            if(F.ModernGeology)MapCoverage();
            if(F.ModernGeology&&showStrataOnMap){
                F.LocalDeposits(mapX-mapHalf,mapX+mapHalf,mapZ-Depth,mapZ+Depth,localCards);
                foreach(var b in localCards){
                    if(b.left==0||b.y>=F.ground.Land(b.x,b.z))continue;
                    Mark(b.x,b.z,WorldSurface.OreTint(b.ore),10);
                    if(Vector2.Distance(OnMap(b.x,b.z),e.mousePosition)<8&&Hover(Atlas))
                        Tip(Catalog.Name(b.ore)+"    "+CardLocation(b)+"   ·   "+ReserveText(b)+" 份");
                }
            }
            foreach(var m in F.machines)Mark(m.x,m.z,m.online?Accent:Red,Mathf.Max(4,350f/mapHalf));
            foreach(var m in game.marks)Mark(m.x,m.z,Gold,11,m.name);
            Mark(Mathf.FloorToInt(game.x),Mathf.FloorToInt(game.z),Ink,10);
            var p=OnMap(selectedX,selectedZ);
            if(Atlas.Contains(p)){
                Border(new Rect(p.x-11,p.y-11,22,22),Bg,3);
                Border(new Rect(p.x-10,p.y-10,20,20),Gold,2);
            }
            Text(new Rect(154,707,760,33),"拖动平移   /   滚轮缩放   /   单击选择   /   双击跳转",15,Muted);
            Text(new Rect(610,707,312,33),$"视图宽度  {mapHalf*2+1} 格    ·    北 ↑",15,Muted,Right);
            Text(new Rect(947,114,235,44),"地表资源与标记",18,Ink,Left,true);
            if(Btn(new Rect(947,171,165,38),F.ModernGeology?"已勘探矿脉":"起点矿脉",!markerTab))markerTab=false;
            if(Btn(new Rect(1121,171,167,38),"我的标记",markerTab))markerTab=true;
            if(!markerTab&&F.ModernGeology){
                MapMinerals();
            }else if(!markerTab){
                for(int i=0;i<OreIds.Length;i++){
                    var o=OrePoints[i];
                    var r=new Rect(947+i%2*175,221+i/2*62,166,55);
                    Box(r,Hover(r)?Raised:Panel);
                    if(selectedX==o.x&&selectedZ==o.y)Border(r,Accent);
                    Icon(new Rect(r.x+10,r.y+11,32,32),OreIds[i]);
                    Text(new Rect(r.x+54,r.y+4,108,25),Catalog.Name(OreIds[i]),15,Ink,Left,true);
                    Text(new Rect(r.x+54,r.y+27,108,23),o.x+" , "+o.y,14,Muted);
                    if(Hit(r)){selectedX=mapX=o.x;selectedZ=mapZ=o.y;mapTextureDirty=true;}
                }
            }else{
                if(game.marks.Count==0)Text(new Rect(948,257,340,88),"选择地图上的一点，输入名称添加标记。",15,Muted,Mid,false,true);
                Rect zone=new Rect(947,222,341,302);
                if(Hover(zone)&&e.type==EventType.ScrollWheel){markScroll=Mathf.Clamp(markScroll+Math.Sign(e.delta.y),0,Math.Max(0,game.marks.Count-6));e.Use();}
                for(int i=markScroll;i<Math.Min(markScroll+6,game.marks.Count);i++){
                    var m=game.marks[i];
                    int y=222+50*(i-markScroll);
                    if(Btn(new Rect(947,y,279,43),m.name+"   ("+m.x+", "+m.z+")",false,true,15)){
                        SelectMapPoint(m.x,m.z);
                    }
                    if(Btn(new Rect(1234,y,54,43),"删")){
                        Ask("删除标记","确定移除「"+m.name+"」吗？",()=>{game.marks.Remove(m);markScroll=0;});
                    }
                }
            }
            Box(new Rect(948,540,340,1),Edge);
            int top=view.Top(selectedX,selectedZ,255);
            Text(new Rect(948,552,342,31),$"X {selectedX}   Z {selectedZ}    /    {Catalog.Name(view.Get(selectedX,top,selectedZ))}",16,Ink,Left,true);
            markName=UI.Input(new Rect(948,599,210,40),markName,"标记名称",11);
            if(Btn(new Rect(1167,599,121,40),"添加标记",false,!string.IsNullOrWhiteSpace(markName))){
                game.marks.Insert(0,new Marker{x=selectedX,z=selectedZ,name=markName.Trim()});
                markName="";markerTab=true;markScroll=0;
            }
            if(Btn(new Rect(948,653,341,45),"前往选中位置",true))Jump(selectedX,selectedZ);
            if(Btn(new Rect(948,708,341,34),"地图回到起点"))SelectMapPoint(0,0);
        }
    }
}
