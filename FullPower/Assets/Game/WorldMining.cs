using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class GameApp
    {
        Factory lastMiningWorld;
        int lastScanX,lastScanZ,lastScanLevel=-1,lastMiningRevision;
        bool wasScanning,showCards,showStrataOnMap;
        int mapOrePage,surveyOrePage,cardPage,cardFilter;
        OreBody currentCard;
        string cardKind="",lowEntry="",highEntry="";
        readonly List<OreBody> visibleCards=new List<OreBody>();
        readonly List<OreBody> localCards=new List<OreBody>();
        readonly Dictionary<string,OreBody> nearestOnMap=new Dictionary<string,OreBody>();
        int nearX,nearZ,nearRev,nearUid,nearCount;
        readonly List<Rect> mineTagBounds=new List<Rect>(32);
        static readonly string[] ScanNames={"露头调查","短程探矿","深井测绘","精密探地","卫星勘探"};

        void MiningFrame()
        {
            if(lastMiningWorld!=F)
            {
                lastMiningWorld=F;
                lastScanLevel=-1;wasScanning=false;showCards=false;surveyOpen=false;lastMiningRevision=-1;
                currentCard=null;visibleCards.Clear();localCards.Clear();
                nearestOnMap.Clear();
                cardKind="";cardFilter=mapOrePage=surveyOrePage=cardPage=0;
                showStrataOnMap=false;
            }
            if(F==null||!F.ModernGeology)return;
            int level=F.ScanLevel;
            bool on=scan||level>=4;
            int x=Mathf.FloorToInt(game.x),z=Mathf.FloorToInt(game.z);
            if(on&&(!wasScanning||level!=lastScanLevel||
                Math.Max(Math.Abs(x-lastScanX),Math.Abs(z-lastScanZ))>=Math.Max(4,F.ScanRadius/4)))
            {
                int count=F.ScanArea(x,z);
                if(scan&&(!wasScanning||level!=lastScanLevel))
                    Toast(ScanNames[level]+"   ·   半径 "+F.ScanRadius+" 格   /   "+DepthNote()+"   ·   M 查看矿区卡");
                else if(scan&&count>0)Toast("发现 "+count+" 个新矿区，按 M 查看");
                lastScanX=x;lastScanZ=z;lastScanLevel=level;
            }
            wasScanning=on;
            if(lastMiningRevision!=F.RevisionMining)
            {
                lastMiningRevision=F.RevisionMining;
                mapTextureDirty=strataDirty=true;
                if(page=="map"&&showCards)RefreshCards();
            }
            if(!string.IsNullOrEmpty(F.MineNotice))
            {
                Toast(F.MineNotice,!F.MineNotice.Contains("接管成功"));
                F.MineNotice=null;
            }
        }
        string DepthNote()=>F.ScanDepth>=255?"直达基岩":"探深 "+F.ScanDepth+" 格";
        void MineTags()
        {
            if(Event.current.type!=EventType.Repaint)return;
            mineTagBounds.Clear();
            int margin=Mathf.CeilToInt(game.zoom*3);
            int x=Mathf.FloorToInt(game.x),z=Mathf.FloorToInt(game.z);
            F.LocalDeposits(x-margin,x+margin,z-margin,z+margin,localCards);
            foreach(var b in localCards)
            {
                if(b.left==0||game.ceiling<b.y-b.depth+1||Math.Abs(b.x-game.x)>game.zoom*3||
                    Math.Abs(b.z-game.z)>game.zoom*3)continue;
                int top=view.Top(b.x,b.z,game.ceiling);
                var p=Project(b.x+.5f,top+1.05f,b.z+.5f);
                if(p.x<78||p.x>1247||p.y<166||p.y>667)continue;
                Color tint=WorldSurface.OreTint(b.ore);
                Box(new Rect(p.x-5,p.y-5,10,10),Bg);
                Box(new Rect(p.x-3,p.y-3,6,6),tint);
                Rect tag=new Rect(p.x-64,p.y-48,128,30);
                bool blocked=false;
                foreach(var r in mineTagBounds)if(r.Overlaps(tag)){blocked=true;break;}
                if(blocked)continue;
                mineTagBounds.Add(tag);
                Box(tag,A(Bg,.94f));Box(new Rect(p.x-1,p.y-18,2,13),tint);
                Icon(new Rect(tag.x+6,tag.y+4,22,22),b.ore);
                Text(new Rect(tag.x+32,tag.y,94,30),Catalog.Name(b.ore)+"  Y"+b.y,14,Ink,Mid);
                if(b.drills>0)Bar(new Rect(tag.x,tag.yMax-2,tag.width,2),b.left/(float)b.capacity,b.left<b.capacity/10?Red:Accent);
            }
        }

        void ProbeMap()
        {
            if(!F.ModernGeology)return;
            int x=Mathf.FloorToInt(game.x),z=Mathf.FloorToInt(game.z);
            if(F.ScanLevel>=4){x=selectedX;z=selectedZ;}
            if(F.ScanArea(x,z)>0)
            {
                mapTextureDirty=true;
                if(lastMiningWorld==F&&!showCards)lastMiningRevision=F.RevisionMining;
            }
            strataDirty=true;
        }
        void SelectMapPoint(int x,int z,bool recenter=true)
        {
            selectedX=x;selectedZ=z;
            if(recenter){mapX=x;mapZ=z;mapTextureDirty=true;}
            if(F.ModernGeology&&F.ScanLevel>=4)ProbeMap();
        }
        void MapCoverage()
        {
            int radius=F.ScanRadius;
            int x=F.ScanLevel>=4?selectedX:Mathf.FloorToInt(game.x);
            int z=F.ScanLevel>=4?selectedZ:Mathf.FloorToInt(game.z);
            Vector2 start=OnMap(x-radius,z+radius),end=OnMap(x+radius,z-radius);
            float left=Mathf.Max(start.x,Atlas.x),right=Mathf.Min(end.x,Atlas.xMax);
            float top=Mathf.Max(start.y,Atlas.y),bottom=Mathf.Min(end.y,Atlas.yMax);
            if(left>=right||top>=bottom)return;
            var color=A(Accent,.84f);
            if(start.x>=Atlas.x)Box(new Rect(left,top,2,bottom-top),color);
            if(end.x<=Atlas.xMax)Box(new Rect(right-2,top,2,bottom-top),color);
            if(start.y>=Atlas.y)Box(new Rect(left,top,right-left,2),color);
            if(end.y<=Atlas.yMax)Box(new Rect(left,bottom-2,right-left,2),color);
        }
        string MineralHint(string id)
        {
            int required=Factory.MinimumScan(id);
            if(F.ScanLevel<required)return ScanNames[required];
            if(id=="iron_ore"||id=="copper_ore"||id=="coal_ore")return "寻找露头";
            if(id=="iridium_ore")return "铜金热液带";
            if(id=="platinum_ore"||id=="uranium_ore"||id=="osmium_ore"||id=="tungsten_ore")
                return "镍铂岩浆带";
            if(id=="diamond_ore"||id=="emerald_ore")return "晶体变质带";
            return "尚无记录";
        }
        static long DistanceSq(OreBody b,int x,int z)
        {
            long dx=b.x-x,dz=b.z-z;
            return dx*dx+dz*dz;
        }
        OreBody Nearest(string kind,bool preferDeep=false)
        {
            if(nearX!=selectedX||nearZ!=selectedZ||nearRev!=F.RevisionMining||nearUid!=F.nextUid||nearCount!=F.machines.Count)
            {
                nearX=selectedX;nearZ=selectedZ;nearRev=F.RevisionMining;
                nearUid=F.nextUid;nearCount=F.machines.Count;
                nearestOnMap.Clear();
            }
            if(!preferDeep&&nearestOnMap.TryGetValue(kind,out var cached))return cached;
            OreBody best=null;
            long min=long.MaxValue;
            foreach(var b in F.Deposits(kind))
            {
                if(b.left<=0)continue;
                long d=DistanceSq(b,selectedX,selectedZ);
                if(preferDeep&&!b.Rich)d+=100000000000L;
                if(b.drills==b.slots)d+=10000000000L;
                if(d<min){best=b;min=d;}
            }
            if(!preferDeep)nearestOnMap[kind]=best;
            return best;
        }
        void SelectMineCard(OreBody b)
        {
            currentCard=b;
            if(b==null)return;
            var r=F.Dispatch(b.ore);
            lowEntry=r.low.ToString(); highEntry=r.high.ToString();
        }
        void OpenMineCards(OreBody preferred=null,string kind="")
        {
            showCards=true;surveyOpen=false;
            cardFilter=cardPage=0;cardKind=kind;
            SelectMineCard(preferred??Nearest(kind));
            RefreshCards();
        }
        void RefreshCards()
        {
            visibleCards.Clear();
            foreach(var b in F.Deposits(cardKind))
            {
                if(cardFilter==1&&b.drills==0||cardFilter==2&&(b.drills==0||b.left>b.capacity/10)
                    ||cardFilter==3&&(b.left==0||b.slots<=b.drills))continue;
                visibleCards.Add(b);
            }
            visibleCards.Sort((a,b)=>DistanceSq(a,selectedX,selectedZ).CompareTo(DistanceSq(b,selectedX,selectedZ)));
            if(!visibleCards.Contains(currentCard))SelectMineCard(visibleCards.Count>0?visibleCards[0]:null);
            cardPage=Math.Max(0,visibleCards.IndexOf(currentCard))/8;
        }
        string CardLocation(OreBody b)=>$"X {b.x}    Y {b.y}    Z {b.z}";
        string ReserveText(OreBody b)
        {
            if(b.left==0)return "已枯竭";
            if(F.ScanLevel>=3||b.drills>0)return b.left.ToString("N0");
            int interval=F.ScanLevel>=2?50:100;
            int low=(b.left-1)/interval*interval;
            return (low+1)+"–"+(low+interval);
        }
        string CardStatus(OreBody b)
        {
            if(b.left==0)return "枯竭";
            if(b.drills==0)
            {
                if(!F.ground.Untouched(b.x,b.y,b.z))
                {
                    var state=F.LocatePad(b,out _,out _,out _);
                    if(state==DrillAccess.Refill)return "待回填";
                    if(state==DrillAccess.Blocked)return "受阻";
                }
                return "待开发";
            }
            if(b.standby)return F.IsPreferred(F.Dispatch(b.ore),b)?"预选站":"备用";
            if(F.OreRate(b)>0)return "开采中";
            return "待机";
        }
        string Eta(float minutes)
        {
            if(minutes<0||float.IsNaN(minutes)||float.IsInfinity(minutes))return "暂无速率";
            if(minutes<1)return Mathf.CeilToInt(minutes*60)+" 秒";
            return minutes<60?minutes.ToString("0.#")+" 分":(minutes/60f).ToString("0.#")+" 小时";
        }
        void MapMinerals()
        {
            string[] kinds=Catalog.OreKinds;
            int offset=mapOrePage*8;
            for(int i=0;i<8&&i+offset<kinds.Length;i++)
            {
                string id=kinds[i+offset];
                var body=Nearest(id);
                var r=new Rect(947+i%2*175,222+i/2*59,166,53);
                Box(r,body!=null&&Hover(r)?Raised:Panel);
                if(body!=null&&selectedX==body.x&&selectedZ==body.z)Border(r,Accent);
                Icon(new Rect(r.x+9,r.y+10,32,32),id);
                Text(new Rect(r.x+50,r.y+2,113,25),Catalog.Name(id),15,body==null?Muted:Ink,Left,true);
                Text(new Rect(r.x+50,r.y+25,113,24),body==null?MineralHint(id):$"{body.x}, {body.z}   Y {body.y}",13,body==null?Gold:Muted);
                if(Hover(r))Tip(body==null?"尚无记录。研究更深的探测技术或前往其他地质带。绿色边界为当前测绘范围。":CardLocation(body)+"   /   查看该矿种的全部矿区");
                if(Hit(r,body!=null))
                {
                    SelectMapPoint(body.x,body.z);
                    OpenMineCards(body,id);return;
                }
            }
            int pages=(kinds.Length+7)/8;
            if(Btn(new Rect(947,463,61,30),"上一页",false,mapOrePage>0,14))mapOrePage--;
            Text(new Rect(1011,463,58,30),(mapOrePage+1)+" / "+pages,14,Muted,Mid);
            if(Btn(new Rect(1070,463,61,30),"下一页",false,mapOrePage<pages-1,14))mapOrePage++;
            if(Btn(new Rect(1140,463,148,30),"显示地下矿脉",showStrataOnMap,true,14))showStrataOnMap=!showStrataOnMap;
            Text(new Rect(947,498,341,36),F.GeologyAt(selectedX,selectedZ)+"   /   "+ScanNames[F.ScanLevel]+"   ·   "+DepthNote(),14,Gold);
        }
        void MineCardPanel()
        {
            Window(126,48,1188,714,"矿区调度",game.name+"    /    已发现 "+F.mining.cards.Count+" 处");
            if(Btn(new Rect(314,62,124,36),"地表地图"))
            {
                showCards=false;
                if(currentCard!=null)SelectMapPoint(currentCard.x,currentCard.z);
                return;
            }
            if(Btn(new Rect(446,62,124,36),"地质剖面"))
            {
                showCards=false;BeginSurvey();
                if(currentCard!=null&&currentCard.left>0)SelectSection(currentCard);
                return;
            }
            if(Btn(new Rect(1185,124,103,35),"关闭  Esc")){Open("");return;}
            string[] titles={"全部矿脉","已建矿站","余量偏低","空闲钻位"};
            for(int i=0;i<titles.Length;i++)
                if(Btn(new Rect(151+114*i,126,107,34),titles[i],cardFilter==i,true,15)){cardFilter=i;RefreshCards();}
            if(Btn(new Rect(609,126,137,34),cardKind==""?"全部矿种":Catalog.Name(cardKind)+"  ×",false,cardKind!="",15))
            {cardKind="";RefreshCards();}
            Text(new Rect(163,170,229,26),"矿种与坐标",14,Muted);
            Text(new Rect(415,170,113,26),"剩余储量",14,Muted,Mid);
            Text(new Rect(544,170,70,26),"钻位",14,Muted,Mid);
            Text(new Rect(627,170,100,26),"状态",14,Muted,Mid);
            Rect track=new Rect(151,202,595,462);
            int total=Math.Max(1,(visibleCards.Count+7)/8);
            var e=Event.current;
            if(Hover(track)&&e.type==EventType.ScrollWheel)
            {
                cardPage=Mathf.Clamp(cardPage+Math.Sign(e.delta.y),0,total-1);e.Use();
            }
            for(int i=0;i<8&&8*cardPage+i<visibleCards.Count;i++)
            {
                var b=visibleCards[8*cardPage+i];
                var r=new Rect(151,202+i*58,595,53);
                Box(r,b==currentCard||Hover(r)?Raised:Panel);
                if(b==currentCard)Border(r,Accent);
                Icon(new Rect(163,r.y+10,34,34),b.ore);
                Text(new Rect(210,r.y+1,216,26),Catalog.Name(b.ore)+(b.Rich?"   ·   富矿":""),16,b.Rich?Gold:Ink,Left,true);
                Text(new Rect(210,r.y+25,220,24),CardLocation(b),14,Muted);
                Text(new Rect(415,r.y+4,113,32),ReserveText(b),15,Ink,Mid);
                Bar(new Rect(420,r.y+37,102,4),b.left/(float)b.capacity,b.left<b.capacity/10?Red:Accent);
                Text(new Rect(544,r.y+7,70,39),b.drills+" / "+b.slots,16,Muted,Mid);
                Text(new Rect(627,r.y+7,100,39),CardStatus(b),15,b.left==0?Red:b.standby?Gold:Accent,Mid);
                if(Hit(r))SelectMineCard(b);
            }
            if(visibleCards.Count==0)Text(track,"此筛选下暂无矿区",17,Muted,Mid);
            if(Btn(new Rect(151,673,104,34),"上一页",false,cardPage>0))cardPage--;
            Text(new Rect(260,673,112,34),(cardPage+1)+"  /  "+total,15,Muted,Mid);
            if(Btn(new Rect(377,673,104,34),"下一页",false,cardPage<total-1))cardPage++;
            if(Btn(new Rect(497,673,249,34),"只看选中的矿种",false,currentCard!=null)){cardKind=currentCard.ore;RefreshCards();}
            Text(new Rect(151,712,608,36),"起钻范围为下方 3×3 格、深 3 层。挖空后可在标记处回填石头或地板，继续采余矿。",14,Muted);
            if(currentCard!=null)MineInspector(currentCard);
        }
        void MineInspector(OreBody b)
        {
            var r=F.Dispatch(b.ore);
            float rate=F.OreRate(b);
            Text(new Rect(774,123,406,39),Catalog.Name(b.ore)+"   /   "+F.GeologyAt(b.x,b.z),20,Ink,Left,true);
            Box(new Rect(774,171,514,134),Panel);
            Text(new Rect(790,179,268,30),CardLocation(b),16,Muted);
            Text(new Rect(1052,179,221,30),ReserveText(b)+" 份",16,Gold,Right,true);
            Bar(new Rect(790,214,483,6),b.left/(float)b.capacity,b.left<b.capacity/10?Red:Accent);
            Text(new Rect(790,221,485,26),$"此站  {rate:0.#} 份/分     ·     预计采完    "+Eta(rate>0?b.left/rate:-1),15,Ink);
            int used=F.Recent(b.ore,true);
            string runout=Eta(used>0?F.StockedOre(b.ore)/(float)used:-1);
            var useRect=new Rect(790,247,485,24);
            Text(useRect,$"世界库存  {F.Count(b.ore)}     ·     消耗  {used}/分     ·     可供  "+runout,14,Muted);
            if(Hover(useRect))Tip("按近 60 游戏秒的用量估算库存与已接电矿区的合计供应时间，不计备用站。");
            int separators=0,recovery=0,full=0;
            if(b.rigs!=null)foreach(var rig in b.rigs)
            {
                if(F.Separating(rig))separators++;
                var factor=F.RecoveryFactor(rig);
                if(factor>=2)full++;
                else if(factor>1)recovery++;
            }
            var extras=new Rect(790,273,386,26);
            Text(extras,$"分离{Catalog.Name(Factory.Companion(b.ore))}  {separators} 台   ·   回收 1.5×  {recovery} 台   /   2×  {full} 台",14,Accent);
            if(Hover(extras))Tip("每台分离器每采 8 份额外分离 1 份。回收器额外产出"+Catalog.Name(Factory.OreProduct(b.ore))+"，本世界待发 "+F.RecoveryWaiting(b.ore)+" 份。");
            if(Btn(new Rect(1177,273,97,26),"改装矿机",false,b.drills>0,14)){OpenUpgrade(b.rigs[0]);return;}
            if(Btn(new Rect(774,315,158,37),"前往地表")){Jump(b.x,b.z);Surface();return;}
            if(Btn(new Rect(941,315,162,37),"查看剖面",false,b.left>0)){SelectSection(b);showCards=false;surveyOpen=true;return;}
            var access=F.LocatePad(b,out int ax,out int ay,out int az);
            string padLabel=access==DrillAccess.Full?"钻位已满":access==DrillAccess.Blocked?"钻位受阻":
                access==DrillAccess.Exhausted?"矿区已枯竭":access==DrillAccess.Refill?"定位回填点":"定位钻位";
            bool usable=access==DrillAccess.Ready||access==DrillAccess.Clear||access==DrillAccess.Refill;
            string padHint=!usable?"查看剖面检查现有设备或选择其他矿区。":
                $"X {ax}   Y {ay}   Z {az}    /    "+(access==DrillAccess.Refill?"回填石头或地板，矿石不能恢复储量。":"在此格上方放置采矿机。");
            if(Btn(new Rect(1112,315,176,37),padLabel,true,usable,15,padHint)){SelectSection(b);VisitSample();return;}
            Text(new Rect(774,368,280,30),Catalog.Name(b.ore)+"    库存控制    "+Brief(F.MiningLevel(r)),16,Ink,Left,true);
            if(Btn(new Rect(1056,364,231,33),r.includeRefined?"原矿 + 冶炼品折算":"仅按原矿计数",r.includeRefined,true,14,
                "电炉自动冶炼时，开启折算可防止过度开采。按冶炼配方折算本世界主仓内的成品，预留材料和子网库存不计入。")){
                r.includeRefined=!r.includeRefined;r.paused=false;
            }
            if(Btn(new Rect(774,406,118,34),r.demand?"按需开采":"持续开采",r.demand,true,15,"降至下限后启动，达到上限后停机。全世界同种矿共用阈值。"))r.demand=!r.demand;
            Text(new Rect(902,406,42,34),"下限",14,Muted);
            lowEntry=UI.Number(new Rect(941,406,87,34),lowEntry,"下限",7);
            Text(new Rect(1037,406,42,34),"上限",14,Muted);
            highEntry=UI.Number(new Rect(1076,406,87,34),highEntry,"上限",7);
            if(Btn(new Rect(1173,406,115,34),"保存阈值",false,true,15))
            {
                if(int.TryParse(lowEntry,out int low)&&int.TryParse(highEntry,out int high)&&low>=0&&low<high)
                {r.low=low;r.high=high;r.demand=true;r.paused=false;Toast("按需开采已启用");}
                else Toast("下限须为非负整数且小于上限",true);
            }
            Text(new Rect(774,452,514,28),"接管策略    /    当前供给不足约 3 分钟时启用备用站",16,Ink,Left,true);
            bool enabled=F.ScanLevel>=2;
            if(Btn(new Rect(774,488,160,36),b.standby?"立即启用":"预选此备用站",b.standby,
                enabled&&b.drills>0&&b.left>0,15,"在另一处同种矿安装采矿机并接电，然后设为预选。预选期间该站待机。"))
            {
                var err=F.ToggleStandby(b);Toast(err??(b.standby?"已将此矿站设为优先接管":"此站恢复开采"),err!=null);
            }
            if(Btn(new Rect(943,488,160,36),"自动换站",r.autoSwitch,enabled,15,"主站缺矿或连续断电 15 秒时，在同矿种有电的备用站中接管，优先使用预选站。"))
            {
                r.autoSwitch=!r.autoSwitch;
                if(!r.autoSwitch)r.autoBuild=false;
            }
            if(Btn(new Rect(1112,488,176,36),"允许自动建站",r.autoBuild,F.ScanLevel>=3,15,"自动换站时允许消耗已预存的套件。仅在已探明、井口有空地的矿区建造。"))
            {r.autoBuild=!r.autoBuild;if(r.autoBuild)r.autoSwitch=true;}
            Text(new Rect(774,534,514,31),!enabled?"研究深井测绘后可安排备用站":!string.IsNullOrEmpty(r.message)?r.message:
                r.preferred?$"优先接管    X {r.preferredX}   Y {r.preferredY}   Z {r.preferredZ}":"请先建好另一处同种矿站并接通电源",15,Gold);
            Box(new Rect(774,575,514,157),Panel);
            Text(new Rect(788,583,492,34),"建站套件    × "+r.kits+"    /    采矿机和发电机各 1 台",16,Ink,Left,true);
            if(Btn(new Rect(788,624,234,36),"预存一套",false,F.ScanLevel>=3,15))KitButton(r,false);
            if(Btn(new Rect(1034,624,239,36),"取回一套",false,F.ScanLevel>=3&&r.kits>0,15))KitButton(r,true);
            Text(new Rect(789,668,483,55),F.ScanLevel<3?"精密探地可显示精确储量，支持自动建站。":"套件单独保留，工单不会消耗。自动建站需要两格相邻空地，不会拆旧站、挖开岩层或覆盖设备。",14,Muted,Left,false,true);
        }
        void KitButton(MineDispatch r,bool withdraw)
        {
            string err=F.HoldKit(r,withdraw);Toast(err??(withdraw?"已取回建站套件":"已预存建站套件"),err!=null);
        }
    }
}
