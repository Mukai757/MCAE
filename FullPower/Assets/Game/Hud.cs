using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;
using K=UnityEngine.Input;
using Keys=UnityEngine.KeyCode;
namespace FullPower {
    public sealed partial class GameApp {
        static readonly string[] Compass={"南","西","北","东"};
        static readonly string[] TrackIds={"iron_ore","copper_ore","iron_ingot","copper_ingot","wire","pattern"};
        static readonly Vector2Int[] OrePoints={new Vector2Int(-4,0),new Vector2Int(4,0),new Vector2Int(-1,5),
            new Vector2Int(-6,5),new Vector2Int(6,5),new Vector2Int(-6,-5),new Vector2Int(5,-5),new Vector2Int(12,-3),new Vector2Int(-12,4),new Vector2Int(9,-12)};
        static readonly string[] OreIds={"iron_ore","copper_ore","coal_ore","quartz_ore","redstone_ore","tin_ore","gold_ore","silver_ore","nickel_ore","platinum_ore"};
        static string Brief(int count)=>count>=1000000?(count/1000000f).ToString("0.#")+"M":count>=10000?(count/1000f).ToString("0.#")+"k":count.ToString();
        static readonly Rect OrderCard=new Rect(1156,584,266,74);
        readonly List<Rect> hudHitAreas=new List<Rect>(32);
        int hudHitFrame=-2;
        void GuardHud(Rect r){
            if(Event.current.type!=EventType.Repaint)return;
            if(hudHitFrame!=Time.frameCount){hudHitFrame=Time.frameCount;hudHitAreas.Clear();}
            hudHitAreas.Add(r);
        }
        void Tile(Rect r,bool highlight=false){
            GuardHud(r);
            Box(new Rect(r.x+2,r.y+3,r.width,r.height),Color.black*.20f);
            Skin(r,"panel");if(highlight)Border(r,Accent);
        }
        void Hud(){
            // Large uninterrupted centre area for world interaction.
            if(Event.current.type==EventType.Repaint)MapTags();
            Tile(new Rect(18,16,1404,52));
            Bolt(24,27,4.4f,Accent);
            Text(new Rect(68,15,133,52),game.name,17,Ink,Left,true);
            for(int i=0;i<TrackIds.Length;i++){
                string id=TrackIds[i];float x=211+i*95;
                var r=new Rect(x,20,93,44);
                if(Hover(r)){Box(r,Raised);Tip(Catalog.Name(id)+"   "+F.Count(id)+"    /    预留 "+F.Reserved(id));}
                Icon(new Rect(x+8,29,26,26),id);
                Text(new Rect(x+42,18,52,48),F.creative?"∞":Brief(F.Count(id)),16,Ink,Left,true);
                if(Hit(r))panels.ShowItem(id);
            }
            Box(new Rect(787,29,1,26),Edge);Bolt(802,29,3.6f,F.demand>F.supply?Red:Gold);
            int peak=Math.Max(F.demand,F.supply);
            string metered=peak>=1000000?$"{F.demand/1000000f:0.##} / {F.supply/1000000f:0.##} GW":
                peak>=10000?$"{F.demand/1000f:0.#} / {F.supply/1000f:0.#} MW":$"{F.demand} / {F.supply} kW";
            Text(new Rect(833,18,154,48),metered,15,F.demand>F.supply?Red:Gold,Left,true);
            if(Hover(new Rect(796,18,186,48)))Tip($"总负载 {F.demand:N0} kW    供电 {F.supply:N0} kW\n不同电网独立供电，点击查看电网与通量。");
            if(Hit(new Rect(796,18,186,48)))OpenUpgrade(null,2);
            Text(new Rect(976,18,152,48),TimeText(F.ticks),16,Muted,Mid);
            int[] values={0,1,2,4};
            for(int i=0;i<4;i++){
                int value=values[i];
                if(Btn(new Rect(1128+i*50,24,44,36),i==0?"II":value+"×",speed==value,true,15,i==0?"暂停生产   "+keys[19]:value+" 倍速度")){
                    if(value==0)TogglePause();else{pauseSpeed=speed=value;}
                }
            }
            if(Btn(new Rect(1335,24,76,36),"菜单",false,true,16,"暂停 / 保存    Esc")){Change("pause");return;}
            if(speed==0){
                Tile(new Rect(630,82,180,37));Text(new Rect(630,82,180,37),"生产已暂停",16,Gold,Mid,true);
            }
            Objectives();
            CameraPanel();
            Hotkeys();
            Tile(new Rect(18,356,280,48));
            if(Btn(new Rect(24,362,86,36),"施工  J",tool=="site",true,15,"铺设地板、整地和工程开挖"))Open("site");
            if(Btn(new Rect(116,362,86,36),"工业  I",false,true,15,"大型设备、子网、贸易与轨道工程"))Open("industry");
            if(Btn(new Rect(208,362,84,36),"扳手",tool=="wrench",true,15,"点击机器旋转，Shift 点击查看设备"))ChooseTool("wrench");
            if(picked){
                var r=new Rect(18,545,267,106);Tile(r);
                Icon(new Rect(32,561,36,36),hoverId=="air"?"iron_pickaxe":hoverId);
                Text(new Rect(80,553,191,28),Catalog.Name(hoverId),17,Ink,Left,true);
                Text(new Rect(80,581,193,23),$"X {pointed.x}   Y {pointed.y}   Z {pointed.z}",14,Muted);
                string state=hovered!=null?hovered.status:hoverId=="bedrock"?"地底边界":hoverId=="air"?"可以在剖面上放置方块":
                    tool=="harvest"?(F.CanDig(hoverId)??"左键获取 "+Catalog.Name(F.DropId(hoverId))):
                    Catalog.IsOre(hoverId)?"在附近勘探并部署采矿机":"按 Z 采集   ·   0 安全点击";
                Text(new Rect(32,608,241,34),state,15,hovered!=null&&!hovered.online?Gold:Accent);
            }
            string hint=pickBlueprint>0?(pickBlueprint==1?"蓝图   ·   点击矩形第一角":"蓝图   ·   点击对角确认范围"):
                activeStamp!=null?"蓝图   "+activeStamp.name+"     /     "+activeStamp.tiles.Count+" 格设备   ·   "+keys[10]+" 旋转":
                tool=="site"?SiteHint:
                tool=="harvest"?F.PickName+"    ·    左键采集    /    右键切回安全点击":
                tool=="wrench"?"扳手    ·    旋转设备    /    Shift + 点击检查":
                tool=="remove"?"拆除模式    ·    左键拖动回收    /    右键取消":
                tool=="cable"?(routing?(wirePath.turned?"自动换向    ·    ":"")+"线路   × "+route.Count+"     ·    "+keys[10]+" 切换拐弯方向    /    右键取消":"线缆    ·    拖动铺设，或依次点选两台设备    /    右键取消"):
                tool!=""?Catalog.Name(tool)+"    ·    朝"+Compass[rotation]+"    /    "+keys[10]+" 旋转    ·    右键取消":
                game.showHints?(side?"W S 上下移动    Ctrl + 滚轮切换剖面    V 返回俯视":"安全点击    ·    左键检查    Z 采集    "+keys[9]+" 指南"):"";
            if(!string.IsNullOrEmpty(reject)&&picked&&tool!="remove")hint=reject;
            if(!string.IsNullOrEmpty(hint)){
                float size=Mathf.Clamp(Style(15).CalcSize(new GUIContent(hint)).x+36,210,740);
                var r=new Rect(720-size/2,661,size,32);GuardHud(r);Box(r,A(Bg,.92f));
                Text(r,hint,15,!string.IsNullOrEmpty(reject)&&picked?Gold:Ink,Mid);
            }
            if(F.orders.Count>0){
                var o=F.orders[0];
                var r=OrderCard;
                Tile(r,Hover(r));
                Text(new Rect(1170,588,237,26),"工单   "+Catalog.Name(o.id)+" × "+o.count,16,Ink,Left,true);
                Text(new Rect(1170,612,235,26),o.status,14,Muted);
                Bar(new Rect(1170,643,235,5),o.progress);
                if(Hit(r))panels.ShowOrder(o.number);
            }
        }
        void Objectives(){
            if(F.CommissionsOpen){
                var task=F.CurrentCommission;
                var status=F.commissions;
                Rect box=new Rect(18,284,280,64);
                Tile(box,Hover(box));
                Icon(new Rect(31,299,34,34),task?.icon??"core");
                Text(new Rect(76,289,216,25),task?.name??"工业委托",16,Gold,Left,true);
                string extra=status.failed?"挑战超时":status.ready?"已达成，点击结算":task==null?"第 "+status.round+" 轮    /    "+status.points+" 积分":
                    task.kind==CommissionKind.Throughput?"剩余 "+Math.Max(0,task.seconds-status.elapsed/10)+" 秒":task.TypeName;
                Text(new Rect(76,315,213,25),extra,14,Muted);
                if(Hit(box))Open("contracts");
            }
            var research=new Rect(18,80,280,59);
            Tile(research,Hover(research));
            bool busy=!string.IsNullOrEmpty(F.research);
            Icon(new Rect(33,93,32,32),busy?Catalog.Tech(F.research)?.icon:game.showcase?"book":"processor");
            Text(new Rect(78,86,161,27),busy?Catalog.Name(F.research):game.showcase?"示范导览":F.creative?"创造模式":"技术研究",16,Ink,Left,true);
            Text(new Rect(213,86,69,27),busy?F.researchProgress.ToString("P0"):game.showcase?"9 站 ›":keys[5].ToString(),14,Accent,Right);
            Bar(new Rect(78,120,203,5),busy?F.researchProgress:F.creative?1f:F.learned.Count/(float)Catalog.Techs.Count,Blue);
            if(Hit(research))Open(game.showcase?"tour":"research");
            if(F.ShowIntro){
                var intro=new Rect(18,148,280,126);Tile(intro,Hover(intro));
                Box(new Rect(18,148,3,126),Gold);
                Text(new Rect(34,153,213,32),F.IntroTitle,16,Ink,Left,true);
                Text(new Rect(223,153,60,32),(F.IntroStep+1)+" / "+F.IntroCount,14,Gold,Right);
                Bar(new Rect(34,187,246,4),F.IntroStep/(float)F.IntroCount,Gold);
                Text(new Rect(34,196,249,72),F.IntroHint,14,Muted,Left,false,true);
                if(Hit(intro))Open("intro");return;
            }
            var q=Catalog.Quest(Tracked);
            if(q==null||F.Claimed(q.id))q=F.NextQuest();
            var r=new Rect(18,148,280,game.showHints&&q!=null?126:62);
            Tile(r,Hover(r));Box(new Rect(r.x,r.y,3,r.height),Gold);
            if(q==null){
                var phase=Factory.Projects[F.NextProject()];
                Icon(new Rect(31,164,30,30),F.space.complete?"badge_sun":phase.icon);
                Text(new Rect(74,152,205,26),F.space.complete?"恒星环已闭合":phase.name,16,Gold,Left,true);
                Text(new Rect(74,177,205,25),"工程路线   "+F.CompletedProjects+" / "+Factory.Projects.Length+"    ›",14,Muted);
                if(Hit(r))Open("road");return;
            }
            int n=F.Progress(q);
            Icon(new Rect(34,163,30,30),q.icon);
            Text(new Rect(77,155,161,30),q.name,17,Ink,Left,true);
            Text(new Rect(212,155,70,30),n>=q.goal?"可领取":n+" / "+q.goal,14,Gold,Right);
            Bar(new Rect(77,190,204,4),n/(float)q.goal,Gold);
            bool quick=game.showHints&&n>=q.goal;
            var title=quick?new Rect(r.x,r.y,r.width,57):r;
            if(quick){
                float x=35;
                foreach(var reward in q.rewards){
                    var gift=new Rect(x,220,26,26);Icon(gift,reward.id);
                    Text(new Rect(x+29,216,42,34),"×"+reward.count,14,Ink);
                    if(Hover(gift))Tip(Catalog.Name(reward.id)+" × "+reward.count);
                    x+=60;
                }
                if(Btn(new Rect(215,213,68,39),"领取",true,true,15)){
                    string err=F.Claim(q.id);
                    if(err==null){
                        if(Tracked==q.id)Tracked=F.NextQuest()?.id??"";
                        sound.Play("notify",.45f);
                    }
                    Toast(err??"任务奖励已入库    ·    "+q.name,err!=null);
                }
            }else if(game.showHints)Text(new Rect(35,199,246,68),q.desc,14,Muted,Left,false,true);
            if(Hover(title))Tip("任务书   "+keys[4]+"    ·    "+q.chapter);
            if(Hit(title))panels.ShowQuest(q.id);
        }
        void CameraPanel(){
            var r=new Rect(1149,80,273,side?232:190);Tile(r);
            Text(new Rect(1166,89,118,28),side?"侧面剖视":"正交俯视",16,Ink,Left,true);
            Text(new Rect(1276,89,128,28),side?"Z  "+slice:$"{game.pitch:0}°  /  {9.5f/game.zoom:0.0}×",15,Muted,Right);
            if(!side){
                int[] angles={40,60,90};
                for(int i=0;i<3;i++){
                    int a=angles[i];if(Btn(new Rect(1164+82*i,125,76,33),a+"°",game.pitch==a,true,15,"Ctrl + 滚轮微调俯角"))game.pitch=a;
                }
            }else{
                if(Btn(new Rect(1164,125,76,33),"Z −")){slice--;game.z=slice+.5f;}
                if(Btn(new Rect(1246,125,76,33),"原点")){slice=0;game.z=.5f;}
                if(Btn(new Rect(1328,125,76,33),"Z +")){slice++;game.z=slice+.5f;}
            }
            if(Btn(new Rect(1164,167,44,35),"−",false,true,18,"向下一层    "+keys[17]))Layer(Shift?-8:-1);
            var y=new Rect(1213,167,142,35);
            if(Btn(y,!side&&game.ceiling==255?"地表   /   256 层":"Y   "+game.ceiling,false,true,15,"返回地表    "+keys[18]))Surface();
            if(Btn(new Rect(1360,167,44,35),"+",false,true,18,"向上一层    "+keys[16]))Layer(Shift?8:1);
            if(Btn(new Rect(1164,212,116,40),side?"返回俯视":"侧视剖面",side,true,15,keys[11].ToString()))ToggleSide();
            if(Btn(new Rect(1288,212,116,40),"矿脉扫描",scan,true,15,keys[13].ToString()))scan=!scan;
            if(side)Text(new Rect(1160,261,251,36),"Ctrl + 滚轮   前后切片",15,Muted,Mid);
            if(Btn(new Rect(1354,349,68,40),"起点",false,true,15,keys[14].ToString())){Jump(0,0);Surface();}
            if(Btn(new Rect(1354,396,68,40),"网格",opt.grid,true,15,keys[15].ToString()))opt.grid=!opt.grid;
            if(Btn(new Rect(1354,443,68,40),"拆除",tool=="remove",true,15,keys[12].ToString())){bool off=tool=="remove";ClearTool();if(!off)tool="remove";}
            if(Btn(new Rect(1354,490,68,40),F.PickName,tool=="harvest",true,15,"Z    采集资源，镐子永久升级"))ChooseTool("harvest");
            if(Btn(new Rect(1354,537,68,40),"点击",SafeClick,true,15,"0    仅查看或操作机器，不破坏方块"))ClearTool();
        }
        void Hotkeys(){
            var bar=new Rect(372,700,696,94);
            if(Art.Classic){
                GuardHud(bar);
                if(Event.current.type==EventType.Repaint){
                    var bg=Art.Current.Replaced("skin_slot")?null:Art.Current.Raw("ui_hotbar");
                    if(bg)GUI.DrawTexture(new Rect(378.2f,707,691.6f,83.6f),bg);
                    else{Box(bar,A(Hex("161616"),.88f));Border(bar,Hex("aaaaaa"),3);}
                }
            }else Tile(bar);
            for(int i=0;i<9;i++){
                var id=Hotbar[i];float x=381+i*76;
                var slot=new Rect(x,709,70,76);
                bool sel=Slot==i;
                bool unlocked=F.Unlocked(id);
                string amount=!unlocked?"待研究":F.creative?"∞":Brief(F.Count(id));
                if(Art.Classic){
                    if(Event.current.type==EventType.Repaint){
                        bool custom=Art.Current.Replaced("skin_slot")||sel&&Art.Current.Replaced("skin_active");
                        if(custom)Skin(slot,sel?"active":"slot");
                        var frame=sel&&!custom?Art.Current.Raw("ui_highlight"):null;
                        if(frame)GUI.DrawTexture(new Rect(x-6.6f,703.2f,91.2f,87.4f),frame);
                        else if(!custom&&(sel||!Art.Local))Border(slot,sel?Color.white:Hex("8b8b8b"),sel?4:2);
                        if(Hover(slot))Box(new Rect(x+4,715,64,65),A(Color.white,.19f));
                        Icon(new Rect(x+12,720,50,50),id);
                        if(!unlocked)Box(new Rect(x+6,716,60,64),A(Color.black,.45f));
                        StackCount(new Rect(x+9,713,24,20),(i+1).ToString(),13,Color.white,Left);
                        if(unlocked)StackCount(new Rect(x+4,757,60,22),amount,15,Color.white,Right);
                        else ShadowText(new Rect(x+4,757,60,22),amount,15,Hex("ffffa0"),Right,true);
                    }
                }else{
                    Skin(slot,sel?"active":"slot");
                    Border(slot,sel?Accent:Hover(slot)?Muted:Edge,sel?2:1);
                    Text(new Rect(x+7,711,18,20),(i+1).ToString(),13,sel?Accent:Muted,Left,true);
                    Icon(new Rect(x+16,724,38,38),id);
                    if(!unlocked)Box(new Rect(x+2,711,66,70),A(Bg,.50f));
                    Text(new Rect(x+5,760,60,21),amount,14,!unlocked?Gold:F.Count(id)==0?Muted:Ink,Mid);
                }
                if(Hover(slot))Tip(Catalog.Name(id)+(unlocked?"   ·   "+Catalog.Item(id)?.desc:"   ·   研究 "+Catalog.Name(Catalog.Item(id)?.tech)+" 后解锁"));
                if(Hit(slot)){
                    if(unlocked)SetSlot(i);else Open("research");
                }
            }
            for(int i=0;i<Pages.Length;i++){
                int j=i%5;
                float x=(i<5?18:1082)+j*69;
                var r=new Rect(x,700,64,94);
                Tile(r,Hover(r));
                Icon(new Rect(x+17,710,30,30),Signals[i]);
                Text(new Rect(x,742,64,23),Captions[i],15,Ink,Mid,true);
                Text(new Rect(x,766,64,21),PanelKey(i),13,Muted,Mid);
                if(i==4){
                    foreach(var q in Catalog.Quests)if(!F.Claimed(q.id)&&F.Progress(q)>=q.goal){Box(new Rect(x+48,708,8,8),Gold);break;}
                }
                if(Hit(r))Open(Pages[i]);
            }
        }
        Vector2 Project(float x,float y,float z) {
            Vector3 p=cam.WorldToScreenPoint(new Vector3(x,y,z));
            return new Vector2((p.x-LeftEdge)/Scale,(Screen.height-p.y-TopEdge)/Scale);
        }
        void MapTags(){
            if(side){MarkDeposit();return;}
            if(F.ModernGeology&&scan)MineTags();
            else if((game.showHints&&(F.ticks<2000||!F.Claimed("dig")))||scan){
                for(int i=0;i<(scan?OreIds.Length:2);i++){
                    var v=OrePoints[i];var p=Project(v.x+.5f,65.1f,v.y+.5f);
                    if(p.x<55||p.x>1340||p.y<113||p.y>670||view.Get(v.x,64,v.y)!=OreIds[i])continue;
                    if(!scan&&F.At(v.x,65,v.y)!=null)continue;
                    var box=new Rect(p.x-41,p.y-54,82,25);
                    Box(box,A(Bg,.87f));Text(box,Catalog.Name(OreIds[i]),14,Ink,Mid);
                    Box(new Rect(p.x-1,p.y-29,2,12),Gold);
                }
            }
            if(game.zoom>17||F.machines.Count>800)return;
            foreach(var m in F.machines){
                if(m.y>game.ceiling||m.id=="cable")continue;
                var p=Project(m.x+.5f,m.y+1.1f,m.z+.5f);
                if(p.x<0||p.x>1440||p.y<76||p.y>736)continue;
                if(m.active){
                    Box(new Rect(p.x-17,p.y-5,34,6),Bg);
                    Bar(new Rect(p.x-16,p.y-4,32,4),m.progress,Accent);
                } else if(!m.online){
                    Box(new Rect(p.x-9,p.y-17,18,18),Bg);Text(new Rect(p.x-9,p.y-18,18,18),"!",14,Red,Mid,true);
                }
            }
        }
    }
}
