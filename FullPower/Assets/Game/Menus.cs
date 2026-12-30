using System;
using System.IO;
using UnityEngine;
using static FullPower.UI;
using K=UnityEngine.Input;
using Keys=UnityEngine.KeyCode;

namespace FullPower {
    public sealed partial class GameApp {
        string newName="",seedText="";
        bool creative, classicStart;
        int menuScroll,listen=-1,settingPage;
        float newPitch=60,initialZoom=9.5f;
        static readonly string[] Flash={"    xxx","   xxx ","  xxx  "," xxxxx ","   xx  ","  xx   "," xx    "};
        static void Bolt(float x,float y,float unit,Color c) {
            for(int k=0;k<Flash.Length;k++){
                int start=Flash[k].IndexOf('x'),n=Flash[k].LastIndexOf('x')-start+1;
                Box(new Rect(x+unit*start,y+unit*k,unit*n,unit+.36f),c);
            }
        }
        void MainMenu(){
            Rect full=Full;
            Box(full,A(Curtain,.12f));
            Box(new Rect(full.x,full.y,492-full.x,full.height),A(Bg,.978f));
            for(int i=0;i<32;i++)Box(new Rect(492+i*4,full.y,4,full.height),A(Bg,.6f*(1f-i/32f)));
            Box(new Rect(492,full.y,2,full.height),A(Accent,.30f));
            if(Art.Classic){
                if(Event.current.type==EventType.Repaint){
                    var before=GUI.color;GUI.color=Hex("615953");
                    for(float a=full.x;a<492;a+=64)for(float b=full.y;b<full.yMax;b+=64)
                        GUI.DrawTexture(new Rect(a,b,Mathf.Min(64,492-a),64),Art.Get("dirt"));
                    GUI.color=before;
                }
                Skin(new Rect(42,45,413,725),"panel");
            }else if(Art.Gemini){
                Box(new Rect(52,53,391,3),Gold);Box(new Rect(52,699,391,2),Gold);
                Icon(new Rect(224,635,48,48),"helios_mark");
            }
            for(int i=0;i<8;i++)Box(new Rect(75+11*i,76,7,15),i<7?Accent:Gold);
            Text(new Rect(168,67.5f,252,32),"M C A E    /    F U L L   P O W E R",14,Muted,Right,true);
            Bolt(70,152.5f,9,Accent);
            if(Art.Classic)Text(new Rect(155,144,330,88),"能量全满！",57,Hex("8c8c8c"),Left,true);
            Text(new Rect(151,140,330,88),"能量全满！",57,Ink,Left,true);
            Text(new Rect(76,230,344,35),"采掘  ·  制造  ·  自动化",21,Muted,Mid);
            Text(new Rect(76,267,344,24),"Mine. Craft. Automate Everything!",14,A(Accent,.88f),Mid,true);
            int latest=library.FindIndex(a=>!a.bad);
            bool resume=latest>=0;
            float y=resume?314:339;
            if(resume) {
                if(BigAction(y,"继续游戏",library[latest].name,true)){LoadWorld(latest);return;}
                y+=80;
            }
            if(BigAction(y,"开始游戏","世界列表",!resume)){Browse("menu");return;}
            if(BigAction(y+80,"选项","材质 / 显示 / 按键",false)){StartSettings("menu");return;}
            if(BigAction(y+160,"退出游戏","",false)){Escape();return;}
            Box(new Rect(76,715,344,1),Edge);
            Text(new Rect(76,728,250,32),"WINDOWS     /     单人模式",14,Muted);
            Text(new Rect(285,728,135,32),"v"+Version,14,Muted,Right);
            var tag=new Rect(1078,710,324,60);
            Box(tag,A(Bg,.84f));Box(new Rect(tag.x,tag.y,4,tag.height),Gold);
            Text(new Rect(tag.x,tag.y+6,tag.width,24),"示范工厂    /    铜铁联合生产线",15,Ink,Mid,true);
            Text(new Rect(tag.x,tag.y+30,tag.width,24),$"在线设备  {demo.machines.Count}     ·     装机功率  {demo.supply} kW",14,Muted,Mid);
        }
        bool BigAction(float y,string label,string detail,bool active) {
            var r=new Rect(76,y,344,64);
            bool hover=Hover(r);
            bool caption=!string.IsNullOrEmpty(detail);
            // Both lines share the exact centre of the button. The shadow, rim
            // and hover ornament stay outside the text layout.
            var main=caption?new Rect(r.x,y+7,r.width,27):r;
            var sub=new Rect(r.x+13,y+36,r.width-26,21);
            if(Art.Classic){
                bool chosen=Btn(r,"",active);
                ShadowText(main,label,20,Color.white,Mid,true);
                ShadowText(sub,detail,14,hover||active?Hex("ffffa0"):Color.white,Mid);
                return chosen;
            }
            Color heading=active?Bg:Ink,small=active?A(Bg,.8f):Muted;
            if(Art.Gemini){
                Skin(r,active||hover?"active":"button");
                heading=active?Gold:Ink;small=Muted;
            }else{
                Box(r,active?(hover?Color.Lerp(Accent,Ink,.22f):Accent):hover?Raised:Panel);
                if(!active)Border(r,hover?Accent:Edge);
            }
            Text(main,label,20,heading,Mid,true);
            Text(sub,detail,14,small,Mid);
            if(hover||active){
                Color line=Art.Gemini?Gold:active?A(Bg,.57f):Accent;
                for(int sign=-1;sign<=1;sign+=2)
                    Box(new Rect(r.center.x+sign*139-9,main.center.y-1,18,2),line);
            }
            return Hit(r);
        }
        bool browsingArchive;
        void ForkWorld(SaveInfo row,bool previous=false){
            string action=previous?"恢复上一次保存":browsingArchive?"恢复归档":"复制进度";
            string detail=previous?"上一次成功保存的进度":browsingArchive?"这个归档":"所选世界的完整进度";
            Ask(action,"将"+detail+"另存为独立世界，保留原有存档与归档。",()=>{
                try{
                    string key=disk.Fork(row,previous);
                    Browse(returnTo);
                    selectedWorld=library.FindIndex(s=>s.key==key);
                    menuScroll=Mathf.Clamp(selectedWorld-2,0,Math.Max(0,library.Count-5));
                    Toast("已创建独立存档，选中后可直接进入");
                }catch(Exception e){Debug.LogWarning(e.Message);Toast("未能读取此版本，原存档保留",true);}
            });
        }
        void Browse(string back,bool archive=false){
            ClearThumbnails();
            returnTo=back;Change("saves");
            browsingArchive=archive;
            library=disk.Scan(archive);selectedWorld=library.FindIndex(a=>!a.bad);
        }
        void SaveList(){
            const int x=192;
            Window(x,74,1056,662,browsingArchive?"本地归档":"选择世界",$"{(browsingArchive?"归档":"存档")}   /   {library.Count} 个世界");
            var r=new Rect(x+30,159,996,414);
            int max=Math.Max(0,library.Count-5);
            if(Event.current.type==EventType.ScrollWheel && Hover(r)){
                menuScroll=Mathf.Clamp(menuScroll+(Event.current.delta.y>0?1:-1),0,max);
                Event.current.Use();
            }
            if(library.Count==0){
                Icon(new Rect(681,254,78,78),"map");
                Text(new Rect(370,354,700,40),browsingArchive?"还没有归档的世界":"创建你的第一座工厂",24,Ink,Mid,true);
                Text(new Rect(370,400,700,36),browsingArchive?"移入归档的世界可以在这里恢复为独立存档。":"世界按种子生成。每个世界有独立的仓库、产线和研究进度。",16,Muted,Mid);
            }
            for(int index=menuScroll;index<Math.Min(menuScroll+5,library.Count);index++){
                var s=library[index];float y=159+(index-menuScroll)*83;
                bool chosen=selectedWorld==index;
                var row=new Rect(x+30,y,980,76);
                Box(row,chosen?Raised:Hover(row)?A(Raised,.75f):Panel);
                if(chosen){Border(row,Accent);Box(new Rect(row.x,y,4,76),Accent);}
                DrawThumbnail(new Rect(x+46,y+11,96,54),s);
                Text(new Rect(x+160,y+8,468,32),s.name,20,s.bad?Red:Ink,Left,true);
                if(!s.bad){
                    Text(new Rect(x+160,y+40,560,26),$"{(s.showcase?"创造 · 示范":s.creative?"创造":s.classic?"生存 · 经典":"生存 · 工业")}   ·   种子 {s.seed}   ·   {s.devices} 台设备   ·   任务 {s.level}/{Catalog.Quests.Count}",15,Muted);
                    Text(new Rect(x+618,y+9,360,31),s.backup?"可从备份恢复":s.time,16,s.backup?Gold:Muted,Right);
                    Text(new Rect(x+618,y+40,360,25),"运行时长    "+TimeText(s.ticks),14,Muted,Right);
                }
                var e=Event.current;
                if(Hover(row)&&e.type==EventType.MouseDown&&e.button==0){
                    selectedWorld=index;UI.Sound();e.Use();
                    if(e.clickCount>1&&!s.bad){if(browsingArchive)ForkWorld(s);else RequestLoad();return;}
                }
            }
            if(max>0){
                float bar=408*5f/library.Count;
                Box(new Rect(x+1020,159,5,408),Panel);Box(new Rect(x+1020,159+menuScroll*(408-bar)/max,5,bar),Accent);
            }
            bool has=selectedWorld>=0&&selectedWorld<library.Count;
            SaveInfo sel=has?library[selectedWorld]:null;
            bool ok=has&&!sel.bad;
            bool current=has&&inSession&&sel.key==game.key;
            if(browsingArchive){
                Text(new Rect(x+30,575,980,34),"双击可恢复进度。恢复会创建一个新世界，不覆盖当前世界或原有归档。",15,Muted);
                if(Btn(new Rect(x+30,622,486,54),"恢复到世界列表",ok,ok,18)){ForkWorld(sel);return;}
                if(Btn(new Rect(x+527,622,498,54),"返回世界列表   Esc"))Browse(returnTo);
                return;
            }
            Text(new Rect(x+30,573,787,32),has?"双击进入   ·   复制进度保留工厂和库存，同种子新建会从头开始":"选择或创建一个世界",14,Muted);
            if(Btn(new Rect(x+846,571,179,32),"查看归档",false,true,15)){Browse(returnTo,true);return;}
            if(Btn(new Rect(x+30,611,487,48),"进入选中的世界",ok,ok,18)){RequestLoad();return;}
            if(Btn(new Rect(x+527,611,498,48),"创建新的世界",!ok,true,18)){
                NewGameForm(null);return;
            }
            if(Btn(new Rect(x+30,670,154,43),"编辑名称",false,ok)){
                newName=sel.name;Change("rename");return;
            }
            if(Btn(new Rect(x+195,670,154,43),"复制进度",false,ok,16,"复制整座工厂，包括库存、研究、蓝图和在制工单")){ForkWorld(sel);return;}
            if(Btn(new Rect(x+360,670,157,43),"恢复上一版",false,ok&&sel.hasPrevious,16,
                ok&&sel.hasPrevious?"将上一次成功保存的进度单独另存":"没有更早的备份")){ForkWorld(sel,true);return;}
            if(Btn(new Rect(x+527,670,166,43),"同种子新建",false,ok,16,"使用相同种子开新局，工厂进度从零开始")){NewGameForm(sel);return;}
            if(Btn(new Rect(x+704,670,155,43),"移入归档",false,has&&!current,16,current?"先退出正在运行的世界":null)){
                Ask("移出世界列表","将「"+sel.name+"」移入本地归档？之后可以点击「查看归档」恢复。",()=>{
                    try{disk.Archive(sel.key);Browse(returnTo);}
                    catch(Exception e){Debug.LogWarning(e.Message);Toast("未能完成归档，请检查文件是否正在使用",true);}
                });
            }
            if(Btn(new Rect(x+870,670,155,43),"返回   Esc"))Escape();
        }
        void RequestLoad(){
            if(!inSession)LoadWorld(selectedWorld);
            else Ask("切换世界","保存当前工厂并载入所选世界。",()=>{if(Save(false))LoadWorld(selectedWorld);});
        }
        void NewGameForm(SaveInfo copy){
            creative=copy!=null&&copy.creative;
            startExample=copy!=null&&copy.showcase;
            classicStart=copy==null||copy.classic;
            newName=copy==null?"新世界 "+(library.Count+1):copy.name+" · 新局";
            if(newName.Length>24)newName=newName.Substring(0,24);
            seedText=copy?.seed.ToString()??"";
            newPitch=opt.angle;initialZoom=9.5f;
            Change("create");
        }
        void CreateForm(){
            bool rename=screen=="rename";
            int h=rename?276:694;int y=(H-h)/2;
            Window(304,y,832,h,rename?"编辑世界名称":"创建新的世界",rename?"仅修改显示名称":"单人世界    /    256 层");
            Text(new Rect(344,y+90,190,46),"世界名称",17,Ink,Left,true);
            newName=UI.Input(new Rect(507,y+90,589,46),newName,"输入世界名称",24);
            if(!rename){
                Text(new Rect(344,y+154,155,46),"地图种子",17,Ink,Left,true);
                seedText=UI.Input(new Rect(507,y+154,461,46),seedText,"留空随机生成，或填写数字与文字",32);
                if(Btn(new Rect(981,y+154,115,46),"随机"))seedText=Storage.ParseSeed("").ToString();
                Text(new Rect(344,y+226,190,45),"游戏模式",17,Ink,Left,true);
                if(Btn(new Rect(507,y+226,288,45),"生存",!creative))creative=false;
                if(Btn(new Rect(808,y+226,288,45),"创造",creative))creative=true;
                Text(new Rect(344,y+286,155,45),creative?"初始布局":"开局物资",17,Ink,Left,true);
                if(!creative){
                    if(Btn(new Rect(507,y+286,288,45),"经典   ·   空背包",classicStart))classicStart=true;
                    if(Btn(new Rect(808,y+286,288,45),"工业   ·   基础设备",!classicStart))classicStart=false;
                }else{
                    if(Btn(new Rect(507,y+286,288,45),"自由建造",!startExample))startExample=false;
                    if(Btn(new Rect(808,y+286,288,45),"示范工厂   ·   可改建",startExample))startExample=true;
                }
                string info=creative?(startExample?"附带九处导览、两张生产蓝图和在运行的工业设施。可任意改建。":"免费建造与制作，供电、样板和频道照常运行。"):
                    classicStart?"从原木、工作台和木镐起步。首台矿机投产后赠送第二台矿机、电炉和线缆。":
                    "自带发电机、两台矿机、电炉和 32 根线缆，可以直接建设铜铁生产线。";
                Text(new Rect(507,y+340,596,40),info,15,Muted,Left,false,true);
                Box(new Rect(344,y+394,752,1),Edge);
                Text(new Rect(344,y+414,155,42),"初始镜头",17,Ink,Left,true);
                newPitch=AnglePicker(y+414,newPitch);
                Text(new Rect(344,y+469,140,42),"视野范围",17,Ink,Left,true);
                string[] labels={"近景","标准","远景"};
                float[] zooms={6.5f,9.5f,14.5f};
                for(int i=0;i<3;i++)if(Btn(new Rect(507+i*200,y+469,189,42),labels[i],initialZoom==zooms[i]))initialZoom=zooms[i];
                Icon(new Rect(344,y+543,33,33),!creative&&classicStart?"workbench":"terminal");
                Text(new Rect(393,y+533,703,53),!creative&&classicStart?
                    "按 Z 切换采集，按 0 切回安全点击。点击左上角开局目标查看每一步的图解。":
                    "在任意地点都能存取本世界的物资。电力和合成指令沿相邻的设备与线缆传递。",16,Muted,Left,false,true);
            }
            bool valid=!string.IsNullOrWhiteSpace(newName);
            if(Btn(new Rect(344,y+h-80,226,50),"取消   Esc")){Escape();return;}
            if(Btn(new Rect(583,y+h-80,513,50),rename?"确认修改":"创建并进入世界",true,valid,18)){
                void Commit(){
                    try{
                        if(rename){
                            string key=library[selectedWorld].key;
                            disk.Rename(key,newName);
                            if(inSession&&key==game.key)game.name=newName.Trim();
                            Browse(returnTo);
                        }
                        else {
                            if(inSession&&!Save(false))return;
                            var fresh=SaveGame.New(newName,Storage.ParseSeed(seedText),creative,newPitch,!creative&&classicStart);
                            fresh.zoom=initialZoom;fresh.showHints=opt.hints;
                            if(creative&&startExample)PopulateShowcase(fresh);
                            disk.Save(fresh);StartGame(fresh);
                            if(fresh.showcase){tourStop=0;Open("tour");}
                        }
                    }catch(Exception e){Debug.LogException(e);Toast("未能完成，已保留原存档",true);}
                }
                if(!rename && inSession)Ask("创建并切换世界","自动保存当前进度，然后进入新世界。",Commit);
                else Commit();
            }
        }
        static float AnglePicker(float y,float angle){
            if(Btn(new Rect(507,y,108,42),"40°",angle==40))angle=40;
            if(Btn(new Rect(623,y,108,42),"60°",angle==60))angle=60;
            if(Btn(new Rect(739,y,108,42),"90°",angle==90))angle=90;
            if(Btn(new Rect(855,y,51,42),"−"))angle=Mathf.Max(angle-5,35);
            Text(new Rect(906,y,139,42),$"俯角 {angle:0}°",16,Ink,Mid);
            if(Btn(new Rect(1045,y,51,42),"+"))angle=Mathf.Min(angle+5,90);
            return angle;
        }
        void Pause(){
            Window(500,119,440,572,"游戏暂停",game.name);
            Text(new Rect(535,191,375,38),$"世界时间   {TimeText(F.ticks)}   /   设备 {F.machines.Count}",16,Muted);
            if(Btn(new Rect(534,241,372,54),"继续游戏    Esc",true,true,18))Change("play");
            if(Btn(new Rect(534,307,372,49),"保存游戏    F5"))Save();
            if(Btn(new Rect(534,368,372,49),"加载存档")){if(Save(false))Browse("pause");}
            if(Btn(new Rect(534,429,372,49),"游戏设置"))StartSettings("pause");
            if(Btn(new Rect(534,490,372,49),"操作指南    "+PanelKey(9))){Change("play");Open("help");}
            if(Btn(new Rect(534,551,372,49),"保存并返回主菜单"))Ask("返回主菜单","保存世界并停止生产。下次载入后继续。",StopToMenu);
            if(Btn(new Rect(534,612,372,49),"保存并退出桌面"))Ask("退出游戏","确认保存进度并退出？",()=>{if(Save(false))Application.Quit();});
        }
        void ToggleScreen(){
            if(Screen.fullScreen)Screen.SetResolution(Mathf.Min(1440,Screen.currentResolution.width-80),Mathf.Min(810,Screen.currentResolution.height-90),FullScreenMode.Windowed);
            else Screen.SetResolution(Screen.currentResolution.width,Screen.currentResolution.height,FullScreenMode.FullScreenWindow);
        }
        void StartSettings(string back){returnTo=back;settingPage=0;scenic=false;materialBook=false;Change("settings");}
        void LeaveSettings(){scenic=false;materialBook=false;Preferences();Change(returnTo);}
        void CaptureKey(){
            var e=Event.current;
            if(e.type!=EventType.KeyDown||e.keyCode==Keys.None||e.keyCode==Keys.Escape)return;
            var k=e.keyCode;e.Use();
            if(k==Keys.F1||k==Keys.F2||k==Keys.F5||k==Keys.F11||(int)k>=(int)Keys.Mouse0||
                ((int)k>=(int)Keys.Alpha0&&(int)k<=(int)Keys.Alpha9)||k==Keys.W||k==Keys.S||k==Keys.A||k==Keys.D||
                k==Keys.Z||k==Keys.J||k==Keys.I||k==Keys.Q||k==Keys.LeftBracket||k==Keys.RightBracket||
                k==Keys.UpArrow||k==Keys.DownArrow||k==Keys.LeftArrow||k==Keys.RightArrow||
                k==Keys.LeftShift||k==Keys.LeftControl||k==Keys.LeftAlt||k==Keys.RightShift||k==Keys.RightControl||k==Keys.RightAlt){
                Toast("该按键为系统或镜头保留",true);listen=-1;return;
            }
            int other=Array.IndexOf(keys,k);
            if(other>=0)keys[other]=keys[listen];
            keys[listen]=k;listen=-1;
            opt.keys.Clear();foreach(var key in keys)opt.keys.Add(key.ToString());
        }
        void Settings(){
            Window(304,78,832,654,"选项","更改即时生效");
            if(Btn(new Rect(344,166,244,43),"显示与声音",settingPage==0)){settingPage=0;listen=-1;}
            if(Btn(new Rect(598,166,244,43),"材质包",settingPage==2)){settingPage=2;listen=-1;}
            if(Btn(new Rect(852,166,244,43),"快捷键",settingPage==1))settingPage=1;
            if(settingPage==0){
                void Label(float y,string n){Text(new Rect(344,y,170,42),n,16,Ink,Left,true);}
                Label(230,"相机俯角");
                opt.angle=AnglePicker(230,inSession?game.pitch:opt.angle);
                if(inSession)game.pitch=opt.angle;
                Label(287,"显示模式");
                if(Btn(new Rect(507,287,186,40),Screen.fullScreen?"无边框全屏":"窗口模式"))ToggleScreen();
                if(Btn(new Rect(705,287,186,40),opt.grid?"网格    开":"网格    关",opt.grid))opt.grid=!opt.grid;
                if(Btn(new Rect(903,287,193,40),opt.hints?"引导    开":"引导    关",opt.hints)){
                    opt.hints=!opt.hints;if(inSession)game.showHints=opt.hints;
                }
                Label(346,"自动保存");int[] choices={0,60,180,300};
                for(int i=0;i<choices.Length;i++){
                    int t=choices[i];
                    if(Btn(new Rect(507+149*i,346,141,40),t==0?"关闭":(t/60)+" 分钟",opt.autosave==t)){
                        opt.autosave=t; autosaveDue=Time.realtimeSinceStartup+t;
                    }
                }
                Label(409,"主音量");Label(469,"机器环境音");
                sound.volume=opt.volume=Volume(409,opt.volume);
                sound.ambient=opt.ambience=Volume(469,opt.ambience);
                Box(new Rect(344,533,752,1),Edge);
                Text(new Rect(344,547,750,32),"存档位置",15,Muted);
                Text(new Rect(344,578,745,57),disk.Root,15,Ink,TextAnchor.UpperLeft,false,true);
            }else if(settingPage==2)StyleOptions();
            else{
                for(int i=0;i<keys.Length;i++){
                    int x=344+(i/10)*388,y=220+i%10*39;
                    Text(new Rect(x,y,172,34),Bindings[i],16,Ink);
                    if(Btn(new Rect(x+176,y,188,34),listen==i?"按下新按键":keys[i].ToString(),listen==i))listen=listen==i?-1:i;
                }
                Text(new Rect(344,614,752,31),"固定按键     Z  切换采集    /    0  安全点击    /    J  施工    /    I  工业调度",15,Muted,Mid);
            }
            if(settingPage==2){
                if(Btn(new Rect(344,656,240,46),"恢复默认风格")){
                    opt.noOverlays=false;opt.texturePack=TexturePack.DefaultId;ReloadPacks();
                }
            }else if(Btn(new Rect(344,656,240,46),"恢复默认")){
                bool reload=opt.noOverlays;
                opt=new Options();ApplyOptions();if(reload)ReloadPacks();
                if(inSession){game.pitch=opt.angle;game.showHints=opt.hints;}
                listen=-1;autosaveDue=Time.realtimeSinceStartup+opt.autosave;
            }
            if(Btn(new Rect(602,656,494,46),"完成",true))LeaveSettings();
        }
        static float Volume(float y,float value){
            if(Btn(new Rect(507,y,50,42),"−"))value-=.05f;
            if(Btn(new Rect(1046,y,50,42),"+"))value+=.05f;
            var r=new Rect(577,y,368,42);
            if(Hover(r)&&(Event.current.type==EventType.MouseDown||Event.current.type==EventType.MouseDrag)){
                value=(Event.current.mousePosition.x-r.x)/r.width; Event.current.Use();
            }
            Bar(new Rect(r.x,y+16,r.width,10),value);
            Text(new Rect(950,y,86,42),Mathf.Clamp01(value).ToString("P0"),16,Ink,Mid);
            return Mathf.Clamp01(value);
        }
    }
}
