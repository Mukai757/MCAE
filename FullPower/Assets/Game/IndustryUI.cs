using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;
namespace FullPower
{
    public sealed partial class GameApp
    {
        static readonly string[] sections={"工业设施","ME 子网","工业贸易","物质重构","轨道工程","工程路线"};
        static readonly string[] firstDevice={"high_furnace","me_drive","exchange","scanner","launchpad"};
        static readonly string[] facilityTabs={"生产","结构","仓口与供能"};
        static readonly string[] firstIdeas={"engineering","high_furnace","steam_boiler","press","chemical","line_factory","reactor","fusion_plant"};
        int plantTab,facilityTab,facilityPage,layerPreview,cargoTab,shellNetPage;
        string plantSearch="",processLimit="0";
        Machine station;
        bool revealFacility;
        readonly List<Machine> plantList=new List<Machine>();
        void ResetIndustryUI(){
            plantTab=facilityTab=facilityPage=cargoTab=shellNetPage=layerPreview=0;
            siteSelected=siteOre=siteDiscard=siteChunk=manualSite=false;siteStage=siteFloor=siteMode=stationId=0;
            sitePreview=null;station=null;plantSearch="";resetDrive=true;samplePick="";siteY=65;
        }
        void EnterIndustryPanel(Machine m){
            int tab=page=="network"?1:0;
            if(m!=null){
                if(m.id=="me_drive")tab=1;
                if(m.id=="exchange")tab=2;
                if(m.id=="scanner"||m.id=="replicator"||m.id=="uu_maker")tab=3;
                if(m.id=="launchpad"||m.id=="dyson")tab=4;
            }
            plantSearch="";plantTab=tab;facilityPage=0;resetDrive=true;
            PickFacility(m);revealFacility=m!=null;
        }
        void PickFacility(Machine m){
            bool port=m!=null&&(m.id=="energy_hatch"||m.id=="input_hatch"||m.id=="output_hatch");
            station=F.OwnerOf(m)??m;
            if(station!=null&&F.At(station.x,station.y,station.z)!=station)station=null;
            if(station!=null){
                if(station.id=="me_drive")plantTab=1;
                else if(station.id=="exchange")plantTab=2;
                else if(station.id=="scanner"||station.id=="replicator"||station.id=="uu_maker")plantTab=3;
                else if(station.id=="launchpad"||station.id=="dyson")plantTab=4;
            }
            layerPreview=shellNetPage=0;
            facilityTab=station!=null&&Factory.Multi(station.id)&&!F.Formed(station)?1:port?2:0;
            processLimit=(station?.target??0).ToString();
            resetDrive=true;samplePick="";samplePage=0;
        }
        bool PaneMatches(Machine m){
            if(m==null||Factory.ShellPart(m.id)||m.id=="pipe")return false;
            if(plantSearch!=""&&Catalog.Name(m.id).IndexOf(plantSearch,StringComparison.OrdinalIgnoreCase)<0&&!m.uid.ToString().Contains(plantSearch))return false;
            return plantTab switch {
                1=>m.id=="me_drive",2=>m.id=="exchange",
                3=>m.id=="scanner"||m.id=="replicator"||m.id=="uu_maker",
                4=>m.id=="launchpad"||m.id=="dyson",
                _=>m.id!="me_drive"&&m.id!="exchange"&&m.id!="scanner"&&m.id!="replicator"&&m.id!="uu_maker"&&m.id!="launchpad"&&m.id!="dyson"
            };
        }
        void Report(string error,string ok){Toast(error??ok,error!=null);}
        static int IntBox(string text,int lo,int hi,int fallback=0)=>int.TryParse(text,out int n)&&n>=lo&&n<=hi?n:fallback;
        static void SubTitle(float x,float y,float w,string caption,string detail=""){
            Text(new Rect(x,y,w,29),caption,17,Ink,Left,true);
            Text(new Rect(x,y+30,w,49),detail,15,Muted,TextAnchor.UpperLeft,false,true);
        }
        static bool Pager(float x,float y,int dataCount,int length,ref int start){
            int count=Math.Max(1,(dataCount+length-1)/length);
            start=Mathf.Clamp(start,0,count-1);
            int old=start;
            if(Btn(new Rect(x,y,43,32),"‹",false,start>0,20))start--;
            Text(new Rect(x+43,y,82,32),(start+1)+" / "+count,14,Muted,Mid);
            if(Btn(new Rect(x+125,y,43,32),"›",false,start+1<count,20))start++;
            return old!=start;
        }
        static void LayoutName(float x,float y,float w,string id,string suffix="",int s=16){
            Icon(new Rect(x,y,29,29),id);
            Text(new Rect(x+37,y,w-37,29),Catalog.Name(id)+suffix,s,Ink,Left,true);
        }
        void IndustryPanel(Machine initial){
            Window(86,45,1268,718,"工业调度","I    /    "+game.name+"    ·    本世界 "+F.Facilities.Count+" 个工业方块");
            for(int i=0;i<sections.Length;i++){
                if(Btn(new Rect(108+i*164,124,155,41),sections[i],plantTab==i)){
                    if(i==5){Open("road");return;}
                    plantTab=i;plantSearch="";facilityPage=0;PickFacility(null);return;
                }
            }
            if(Btn(new Rect(1100,124,112,41),"合成终端")){Open("terminal");return;}
            if(Btn(new Rect(1221,124,111,41),"关闭 Esc")){Open("");return;}
            Skin(new Rect(108,179,288,562),"panel");Skin(new Rect(410,179,922,562),"panel");
            string f=UI.Input(new Rect(120,193,263,38),plantSearch,"搜索名称或设备编号",18);
            if(f!=plantSearch){plantSearch=f;facilityPage=0;revealFacility=false;}
            plantList.Clear();
            foreach(var m in F.Facilities)if(PaneMatches(m))plantList.Add(m);
            if(station!=null&&F.At(station.x,station.y,station.z)!=station)station=null;
            if(station==null&&plantList.Count>0)PickFacility(plantList[0]);
            bool extra=plantTab==0&&station!=null&&(station.id=="pipe"||Factory.ShellPart(station.id));
            if(extra)plantList.Insert(0,station);
            if(revealFacility){
                int pos=plantList.IndexOf(station);
                if(pos>=0)facilityPage=pos/6;
                revealFacility=false;
            }
            if(plantList.Count==0){
                Text(new Rect(128,255,248,72),f!=""?"没有匹配设备":"此类设备还未建设。可先查看配方与研究条件。",16,Muted,Left,false,true);
            }
            Pager(166,635,plantList.Count,6,ref facilityPage);
            for(int i=0;i<6&&i+facilityPage*6<plantList.Count;i++){
                var m=plantList[i+facilityPage*6];
                float y=241+i*65;var r=new Rect(120,y,263,60);
                Skin(r,m==station?"active":Hover(r)?"button":"slot");
                Icon(new Rect(131,y+13,34,34),m.id);
                Text(new Rect(176,y+5,201,25),Catalog.Name(m.id)+"  #"+m.uid,15,Ink,Left,true);
                Text(new Rect(176,y+28,201,24),m.status,13,m.online?Muted:Gold);
                if(Hover(r))Tip("X "+m.x+"   Y "+m.y+"   Z "+m.z+"    "+m.status);
                if(Hit(r)){PickFacility(m);return;}
            }
            if(Btn(new Rect(120,681,124,42),"建造设备",false,true,15))panels.BrowseBuild(firstDevice[plantTab]);
            if(Btn(new Rect(252,681,131,42),"电网与改装",false,true,15))OpenUpgrade(null,2);
            var unit=station;
            if(plantTab==2){TradePanel();return;}
            if(plantTab==1&&unit?.id=="me_drive"){DrivePanel(unit);return;}
            if(unit==null){PlantStart();return;}
            var state=unit.unit;
            Icon(new Rect(433,197,50,50),unit.id);
            Text(new Rect(497,192,410,35),Catalog.Name(unit.id)+"  #"+unit.uid,21,Ink,Left,true);
            Text(new Rect(497,227,435,25),$"X {unit.x}   Y {unit.y}   Z {unit.z}      {unit.status}",15,unit.online?Accent:Gold);
            Text(new Rect(935,197,372,28),$"电网 {unit.grid}     {unit.demand:N0} / {unit.supply:N0} kW",16,Ink,Right,true);
            Text(new Rect(935,227,372,25),"本机负载 "+unit.power+" kW     启动附加 "+unit.startupKW+" kW",14,Muted,Right);
            if(Factory.Multi(unit.id)){
                for(int i=0;i<3;i++)if(Btn(new Rect(431+i*294,266,287,37),facilityTabs[i],facilityTab==i))facilityTab=i;
                if(facilityTab==1||!F.Formed(unit))ShellPanel(unit);
                else if(facilityTab==2)PortsPanel(unit);
                else PlantDetail(unit);
            }else PlantDetail(unit);
            Box(new Rect(432,660,877,1),Edge);
            if(Btn(new Rect(431,678,123,43),unit.enabled?"关闭设备":"开启设备"))Report(F.Toggle(unit),"设备状态已更新");
            if(Btn(new Rect(564,678,99,43),"定位"))Focus(unit);
            if(Btn(new Rect(673,678,159,43),"电力与频道"))OpenUpgrade(unit,2);
            if(Btn(new Rect(842,678,130,43),"查看配方"))panels.BrowseRecipe(unit.id);
            if(Btn(new Rect(982,678,163,43),"同类设备",false,true,15))panels.BrowseBuild(unit.id);
            if(Btn(new Rect(1155,678,151,43),"选择研究"))Open("research");
        }
        void PlantStart(){
            Text(new Rect(436,202,822,42),plantTab==0?"选择工业设备":"建立"+sections[plantTab],22,Ink,Left,true);
            string[] items=plantTab switch {
                1=>new[]{"me_drive","cell_1k","ae_card","input_hatch","output_hatch","fluid_port"},
                3=>new[]{"scanner","uu_maker","replicator"},
                4=>new[]{"launchpad","satellite","rocket","dyson"},
                _=>firstIdeas};
            for(int i=0;i<items.Length;i++){
                var d=Catalog.Item(items[i]);float x=435+i%2*443,y=262+i/2*112;
                var r=new Rect(x,y,428,101);
                Skin(r,Hover(r)?"button":"slot");
                LayoutName(x+14,y+11,280,d.id);
                Text(new Rect(x+255,y+8,157,32),F.Unlocked(d.id)?"配方  ›":Catalog.Name(d.tech)+"  ›",14,F.Unlocked(d.id)?Accent:Gold,Right);
                Text(new Rect(x+14,y+46,396,50),d.desc,14,Muted,TextAnchor.UpperLeft,false,true);
                if(Hit(r)){
                    if(F.Unlocked(d.id))panels.BrowseRecipe(d.id);else panels.ResearchItem(d.tech);
                    return;
                }
            }
        }
        void PlantDetail(Machine m){
            if(Factory.ProcessHost(m.id))ProcessPanel(m);
            else if(Factory.FluidDevice(m.id))PipePanel(m);
            else if(m.id=="scanner"||m.id=="replicator"||m.id=="uu_maker")MatterPanel(m);
            else if(m.id=="dyson"||m.id=="launchpad")FlightPanel(m);
            else if(m.id=="engineering"){
                SubTitle(435,299,800,"工程站 · 自动施工","在地图上框选区域。使用 J 随时查看任务，断电后会保留当前进度。");
                if(Btn(new Rect(435,410,260,46),"进入施工台",true)){SelectStation(m);Open("site");}
            }else if(Factory.ShellPart(m.id))SubTitle(435,299,800,"未接入多方块结构","请从控制器进行组装。已在正确位置的零件会直接复用。");
        }
        bool SolidGround(int x,int y,int z){
            if(y<0)return false;
            var block=view.Get(x,y,z);
            return block!="air"&&block!="water"||F.At(x,y,z) is Machine t&&t.id!="pipe"&&t.id!="cable";
        }
        string BlockedCell(int x,int y,int z){
            string id=view.Get(x,y,z);return id=="air"?null:"地形占用";
        }
        void ShellPanel(Machine m){
            var p=F.PlanStructure(m,BlockedCell,SolidGround);
            int h=p.height;
            Text(new Rect(434,317,416,32),"结构投影   "+p.Size+"    /    "+(layerPreview+1)+" 层",17,Ink,Left,true);
            Pager(690,316,h,1,ref layerPreview);
            float cell=Math.Min(55,237/Math.Max(p.width,p.depth));
            int lx=int.MaxValue,lz=int.MaxValue,hx=int.MinValue,hz=int.MinValue;
            foreach(var c in p.cells){lx=Math.Min(lx,c.x);lz=Math.Min(lz,c.z);hx=Math.Max(hx,c.x);hz=Math.Max(hz,c.z);}
            void Stamp(int x,int z,string id,bool built,bool bad){
                var r=new Rect(643+(x-lx-(hx-lx+1)/2f)*cell,478+(hz-z-(hz-lz+1)/2f)*cell,cell-2,cell-2);
                Skin(r,built?"active":"slot");
                Icon(new Rect(r.x+4,r.y+4,r.width-8,r.height-8),id);
                if(bad)Border(r,Red,2);
                if(Hover(r))Tip(Catalog.Name(id)+"    X "+x+"    Z "+z+(built?"    已建造":bad?"    障碍":"    待建造"));
            }
            if(layerPreview==0)Stamp(m.x,m.z,m.id,true,false);
            foreach(var c in p.cells)if(c.layer==layerPreview){
                var t=F.At(c.x,c.y,c.z);bool built=t?.id==c.id&&(t.unit.parent==0||t.unit.parent==m.uid);
                Stamp(c.x,c.z,c.id,built,c.layer==0&&!SolidGround(c.x,c.y-1,c.z)||!built&&(t!=null||BlockedCell(c.x,c.y,c.z)!=null));
            }
            Text(new Rect(432,606,417,35),"青框 已建造    红框 占用    其余 待装配",14,Muted,Mid);
            Text(new Rect(882,316,430,32),F.Formed(m)?"结构已就绪":"待领用材料    "+p.missing.Count+" 个方块",17,Ink,Left,true);
            for(int i=0;i<p.cost.Count;i++){
                var s=p.cost[i];int have=F.Count(s.id);int need=s.count-have;
                LayoutName(882,352+i*38,182,s.id,"",15);
                Text(new Rect(1054,352+i*38,129,30),have+" / "+s.count,15,need>0?Gold:Muted,Right);
                if(Btn(new Rect(1194,352+i*38,108,31),need>0?"缺料下单":"配方",false,true,14)){
                    if(need>0)OrderSupply(s.id,need);else panels.BrowseRecipe(s.id);
                    return;
                }
            }
            if(F.Formed(m)){
                SubTitle(882,359,406,"生产和供能","查看仓口页可绑定子网卡、选择无线供电频道。回收结构时退回外壳、线圈和仓口，保留控制器。");
                if(Btn(new Rect(882,502,413,44),"回收结构",false,true,16))
                    Ask("回收结构","仅拆除该控制器所属的结构部件，保留控制器和地基。",()=>Report(F.UnbuildStructure(m),"结构已回收"));
            }else{
                Text(new Rect(882,542,424,38),p.problem??"材料齐备，已有零件将保留",15,p.ready?Accent:Gold);
                if(Btn(new Rect(879,590,202,47),"自动建造",true,p.ready)){
                    string error=F.AssembleStructure(m,BlockedCell,SolidGround);
                    Report(error,"组装完成");if(error==null)facilityTab=0;
                }
                if(Btn(new Rect(1092,590,210,47),"准备工地"))PrepareSite(m,p);
            }
        }
        void OrderSupply(string id,int n){
            var preview=F.Preview(id,n);
            if(preview.ready){
                Ask("向终端提交工单","生产 "+Catalog.Name(id)+" × "+n+"，将预留全套材料。",()=>Report(F.Submit(id,n),"已提交工单"));
            }else {panels.OrderItem(id);Toast(preview.error,true);}
        }
        void PrepareSite(Machine m,StructurePlan plan){
            int x0=m.x,x1=m.x,z0=m.z,z1=m.z;
            foreach(var c in plan.cells){x0=Math.Min(x0,c.x);x1=Math.Max(x1,c.x);z0=Math.Min(z0,c.z);z1=Math.Max(z1,c.z);}
            siteA=new Vector3Int(x0,m.y-1,z0);siteB=new Vector3Int(x1,m.y-1,z1);
            siteY=m.y-1;siteSelected=true;siteChunk=siteDiscard=siteOre=false;siteMode=1;
            Open("site");
        }
    }
}
