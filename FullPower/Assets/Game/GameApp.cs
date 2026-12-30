using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;
using Keys=UnityEngine.KeyCode;
using K=UnityEngine.Input;
using Random=UnityEngine.Random;

namespace FullPower {
    public sealed partial class GameApp:MonoBehaviour {
        const int W=1440,H=810;
        const string Version="1.1.1";
        const TextAnchor Mid=TextAnchor.MiddleCenter,Right=TextAnchor.MiddleRight,Left=TextAnchor.MiddleLeft;
        Camera cam;
        WorkshopAudio sound;
        Options opt;
        Storage disk;
        SaveGame game;
        WorldView view;
        Factory demo;
        List<SaveInfo> library;
        Panels panels;
        Machine target;
        string screen="menu",page="",returnTo="menu",message="",confirmTitle,confirmBody;
        Action yes;
        float toastUntil,autosaveDue;
        bool warning,inSession,qa,focusClear,sandbox;
        float verifyStart;
        int selectedWorld=-1,rotation,pauseSpeed=1,speed=1,slice;
        bool side,scan,hideUI,editingField;
        float simRemainder,camX,camZ;
        float Scale=>Mathf.Min(Screen.width/(float)W,Screen.height/(float)H);
        float LeftEdge=>(Screen.width-W*Scale)*.5f;
        float TopEdge=>(Screen.height-H*Scale)*.5f;
        Rect Full=>new Rect(-LeftEdge/Scale-1,-TopEdge/Scale-1,Screen.width/Scale+2,Screen.height/Scale+2);
        Vector2 Mouse=>new Vector2((K.mousePosition.x-LeftEdge)/Scale,(Screen.height-K.mousePosition.y-TopEdge)/Scale);
        public Factory F=>game?.factory;
        public int Slot{get;private set;}
        public string[] Hotbar=>game.hotbar;
        public string Tracked{get=>game?.tracked??"";set{if(game!=null)game.tracked=value??"";}}
        bool Playing=>screen=="play"&&yes==null;
        bool Free=>Playing&&page=="";
        static readonly string[] Pages={"build","inventory","craft","terminal","quests","research","stats","map","blueprint","help"};
        static readonly string[] Captions={"建造","库存","制作","终端","任务","研究","统计","地图","蓝图","指南"};
        public static readonly string[] Signals={"assembler","chest_face","crafting_table_front","terminal","book","processor","comparator","map","paper","knowledge_book"};
        public string PanelKey(int index)=>keys[index].ToString();
        static readonly Keys[] Defaults={Keys.B,Keys.E,Keys.C,Keys.Tab,Keys.L,Keys.T,Keys.G,Keys.M,Keys.P,Keys.H,
            Keys.R,Keys.V,Keys.X,Keys.F,Keys.Home,Keys.N,Keys.PageUp,Keys.PageDown,Keys.End,Keys.Space};
        static readonly string[] Bindings={"建造","库存","制作","终端","任务书","研究","统计","地图","蓝图","指南","旋转","侧视剖面","拆除工具","矿脉扫描","回到起点","网格","升一层","降一层","回到地表","暂停生产"};
        Keys[] keys=(Keys[])Defaults.Clone();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){
            if(FindObjectOfType<GameApp>()==null)new GameObject("能量全满 · Full Power").AddComponent<GameApp>();
        }
        void Awake(){
            Application.targetFrameRate=60;
            QualitySettings.vSyncCount=0;
            QualitySettings.antiAliasing=0;
            Application.runInBackground=false;
            cam=Camera.main;
            if(!cam){cam=new GameObject("Orthographic").AddComponent<Camera>();cam.tag="MainCamera";}
            cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Bg;
            if(!FindObjectOfType<AudioListener>())cam.gameObject.AddComponent<AudioListener>();
            qa=Array.IndexOf(Environment.GetCommandLineArgs(),"-fpVerify")>=0;
            sandbox=Array.IndexOf(Environment.GetCommandLineArgs(),"-fpSandbox")>=0;
            string path=qa||sandbox?Path.Combine(Application.temporaryCachePath,"Checks",Guid.NewGuid().ToString("N")):Application.persistentDataPath;
            disk=new Storage(path);opt=disk.Preferences();
            Art.Initialize(disk.Root,!opt.noOverlays);
            sound=new WorkshopAudio(gameObject);UI.click=()=>sound.Play("tap",.35f);
            ApplyOptions();
            library=disk.Scan();
            Debug.Log("Full Power / saves "+path);
            Menu();
            if(qa){Application.runInBackground=true;StartCoroutine(Verify());}
        }
        void ApplyOptions(){
            SelectPack(Art.Find(opt.texturePack));
            sound.volume=Mathf.Clamp01(opt.volume);
            sound.ambient=Mathf.Clamp01(opt.ambience);
            opt.angle=Mathf.Clamp(opt.angle,35,90);
            opt.keys??=new List<string>();
            for(int i=0;i<Defaults.Length;i++)keys[i]=i<opt.keys.Count&&Enum.TryParse(opt.keys[i],out Keys key)?key:Defaults[i];
            // Older versions allowed these three new fixed shortcuts to be
            // assigned. Never take another action's custom binding to repair one.
            for(int i=0;i<keys.Length;i++){
                if(keys[i]!=Keys.Z&&keys[i]!=Keys.J&&keys[i]!=Keys.I)continue;
                Keys replacement=Defaults[i];
                if(Array.IndexOf(keys,replacement)>=0)
                    foreach(var fallback in Defaults)
                        if(Array.IndexOf(keys,fallback)<0){replacement=fallback;break;}
                keys[i]=replacement;
                opt.keys[i]=replacement.ToString();
            }
        }
        void Preferences(){
            try{disk.WriteOptions(opt);}catch(Exception e){Debug.LogWarning(e.Message);Toast("设置写入失败",true);}
        }
        void OnApplicationQuit(){
            if(!qa && inSession)Save(false);
            if(!qa)Preferences();
            view?.Dispose();view=null;
        }
        void OnDestroy(){
            ClearStyleViews();ClearThumbnails();
            view?.Dispose();
            if(mapTex)Destroy(mapTex);
            if(strata)Destroy(strata);
            if(offscreen)Destroy(offscreen);
            UI.click=null;
        }
        void Change(string next){
            EndRoute();
            screen=next;page="";target=null;focusClear=true;
            listen=-1;yes=null;hideUI=false;menuScroll=0;message="";
        }
        void Menu(){
            view?.Dispose();view=null;
            game=null; inSession=false;
            demo=new Factory();demo.Initialize(true);
            void Add(string id,int x,int z,string ore=""){
                demo.Place(id,x,65,z,0,ore);
            }
            for(int z=-3;z<=3;z++)Add("cable",0,z);
            for(int x=-5;x<=5;x++){
                if(x!=0){Add("cable",x,0);Add("cable",x,3);}
            }
            Add("generator",-1,1);Add("generator",-1,-1);
            Add("generator",1,1);Add("generator",1,-1);
            Add("terminal",-1,2);Add("controller",1,2);Add("cpu",0,4);Add("cpu",-1,4);Add("cpu",1,4);
            foreach(int d in new[]{-1,1}){
                string ore=d<0?"iron_ore":"copper_ore";
                for(int x=3;x<6;x++){Add("miner",x*d,1,ore);Add("miner",x*d,-1,ore);}
                Add("furnace",d*2,1); Add("furnace",d*2,-1);
                Add("assembler",d*3,2);Add("assembler",d*4,2);
                Add("terminal",d*3,-2);Add("controller",d*4,-2);
            }
            view=new WorldView(cam,3377,new List<BlockEdit>(),demo);
            view.Grid=false;
            Change("menu");
        }
        void StartGame(SaveGame save){
            ClearThumbnails();
            view?.Dispose();view=null;
            inSession=false;demo=null;game=save;
            view=new WorldView(cam,save.seed,save.edits,F);
            panels=new Panels(this);
            ResetIndustryUI();
            F.NoteProjects();routeIndex=F.NextProject();
            side=save.sideView;slice=Mathf.FloorToInt(save.z);verticalPan=0;scan=false;speed=1;pauseSpeed=1;Slot=-1;simRemainder=0;rotation=0;
            focusHeight=save.ceiling==255?65:save.ceiling+1;
            ClearTool();picked=false;
            activeStamp=null;markName="";pickBlueprint=0;bpIndex=-1;
            mapTextureDirty=true;beaconOn=false;
            Change("play");
            inSession=true;
            MiningFrame();
            autosaveDue=Time.realtimeSinceStartup+opt.autosave;
            if(opt.hints&&F.ticks==0)Toast("按 "+keys[9]+" 查看操作指南    ·    按 "+keys[4]+" 打开任务书");
        }
        bool Save(bool notify=true){
            if(!inSession||game==null)return false;
            try {
                game.sideView=side;
                disk.Save(game);
                SaveThumbnail();
                autosaveDue=Time.realtimeSinceStartup+opt.autosave;
                if(notify)Toast("已保存   ·   "+game.name);return true;
            }catch(Exception e){
                Debug.LogException(e);Toast("存档写入失败，进度仍保留在游戏中",true);return false;
            }
        }
        void LoadWorld(int i){
            if(i<0||i>=library.Count||library[i].bad)return;
            try {
                var save=disk.Load(library[i].key,out bool backup);
                StartGame(save);
                if(backup)Toast("已从上一次备份恢复世界",true);
            }catch(Exception e){Debug.LogException(e);Toast("无法加载，原存档已保留",true);}
        }
        void StopToMenu(){
            if(!Save(false))return;
            library=disk.Scan();Menu();
        }
        public void Toast(string text,bool bad=false){
            message=text;toastUntil=Time.unscaledTime+3.25f;warning=bad;
            if(bad)sound?.Play("spark",.18f);
        }
        public void Open(string next,Machine m=null){
            EndRoute();
            if(next=="machine"&&m!=null){
                if(Factory.Industrial(m.id))next=m.id=="me_drive"?"network":"plant";
                else if(m.id=="workbench"||m.id=="kiln")next="craft";
            }
            page=next??"";target=m;focusClear=true;hideUI=false;
            if(page!=""){dragging=false;pan=false;}
            if(page=="site")InitSitePanel();
            if(page=="road"){F.NoteProjects();routeIndex=F.NextProject();}
            if(page=="plant"||page=="network"||page=="industry")EnterIndustryPanel(m);
            if(page=="map")OpenMap();
            if(page=="blueprint")OpenBlueprint();
            if(page=="help")helpTab=0;
        }
        public void Focus(Machine m){if(m!=null) Jump(m.x,m.z,m.y);}
        void Jump(int x,int z,int y=255){
            game.x=x+.5f;game.z=z+.5f;
            game.ceiling=y<64?y:255;
            focusHeight=y==255?65:y+1;
            side=false; Open("");ClearTool();
        }
        public void Pin(string id,int index){
            if(index<0||index>=9||Catalog.Item(id)==null)return;
            Hotbar[index]=id;
            if(Slot==index&&BuildingTool)tool=id;
        }
        public void Select(string id){
            Open("");ClearTool();
            Slot=Array.IndexOf(Hotbar,id);
            tool=id??"";
            rotation=0;
        }
        void Ask(string title,string text,Action onConfirm){
            confirmTitle=title;confirmBody=text;yes=onConfirm;focusClear=true;
        }
        void Escape(){
            if(yes!=null){yes=null;return;}
            if(listen>=0){listen=-1;return;}
            if(screen=="menu"){Ask("退出游戏","确定要关闭《能量全满！》吗？",()=>Application.Quit());return;}
            if(screen=="settings"){if(scenic)scenic=false;else if(materialBook)CloseMaterialBook();else LeaveSettings();return;}
            if(screen=="create"||screen=="rename"){Change("saves");return;}
            if(screen=="saves"){if(browsingArchive)Browse(returnTo);else Change(returnTo);return;}
            if(screen=="pause"){Change("play");return;}
            if(page!=""){Open("");return;}
            if(hideUI){hideUI=false;return;}
            if(tool!=""||activeStamp!=null||pickBlueprint!=0){ClearTool();return;}
            Change("pause");
        }
        void Update(){
            if(qa&&Time.realtimeSinceStartup-verifyStart>150){Debug.LogError("QA_TIMEOUT");Application.Quit(9);return;}
            if(!qa&&sandbox&&screen=="menu"&&K.GetKeyDown(Keys.F9)){
                verifyStart=Time.realtimeSinceStartup;
                disk=new Storage(Path.Combine(Application.temporaryCachePath,"Checks",Guid.NewGuid().ToString("N")));
                qa=true;Application.runInBackground=true;StartCoroutine(Verify());return;
            }
            if(!qa&&K.GetKeyDown(Keys.Escape)) Escape();
            else if(listen<0 && K.GetKeyDown(Keys.F11)) ToggleScreen();
            else if(!qa&&scenic&&screen=="settings"){
                for(int i=0;i<3;i++)if(K.GetKeyDown(Keys.Alpha1+i)||K.GetKeyDown(Keys.Keypad1+i))SelectPack(Art.All[i]);
            }
            else if(!qa&&Free)Controls();
            else if(!qa&&Playing&&page!="victory"&&!editingField&&!Ctrl){
                bool switched=false;
                for(int i=0;i<Pages.Length;i++)if(K.GetKeyDown(keys[i])){
                    Open(page==Pages[i]?"":Pages[i]);sound.Play("tap",.3f);switched=true;break;
                }
                if(!switched&&K.GetKeyDown(Keys.I))Open(page=="industry"||page=="plant"||page=="network"?"":"industry");
                else if(!switched&&K.GetKeyDown(Keys.J))Open(page=="site"?"":"site");
            }
            else if(screen=="pause"&&yes==null&&K.GetKeyDown(Keys.F5))Save();
            if(view==null)return;
            if(screen=="settings"&&settingPage==2&&!scenic&&!materialBook)UpdateStyleViews();
            var dt=Time.unscaledDeltaTime;
            if(inSession){
                if(Playing&&speed>0&&!qa) Simulate(dt*speed);
                if(Playing && !qa && opt.autosave>0 && Time.realtimeSinceStartup>autosaveDue){
                    autosaveDue=Time.realtimeSinceStartup+30;
                    if(Save(false))Toast("进度已自动保存");
                }
                UpdateWorld();
            }else {
                simRemainder+=dt;
                if(simRemainder>=.1f){demo.Tick();simRemainder=0;}
                float t=Time.unscaledTime*.11f;
                view.Frame(-4.0f+Mathf.Sin(t)*1.3f,.4f+Mathf.Cos(t*.84f)*1.4f,7.3f,49f,255,false,0);
            }
            sound.Update(F,camX,camZ,Playing&&speed>0);
        }
        void Simulate(float dt){
            simRemainder+=Mathf.Min(1f,dt);
            while(simRemainder>=.1f){
                simRemainder-=.1f;
                string before=F.research;int done=F.completed;
                bool wasReady=F.commissions.ready,wasLate=F.commissions.failed;
                F.Tick();
                var first=F.UpdateSurvival();
                if(first!=null)Toast(first);
                SiteTick();
                if(F.industryNotice!=""){if(!string.IsNullOrEmpty(F.industryNotice))Toast(F.industryNotice);F.industryNotice="";}
                if(!wasReady&&F.commissions.ready)Toast("已达到工业委托目标，打开委托板结算");
                if(!wasLate&&F.commissions.failed)Toast("本次委托已超时，可在委托板重新接取",true);
                if(!string.IsNullOrEmpty(before)&&string.IsNullOrEmpty(F.research)){
                    Toast("研究完成    "+Catalog.Name(before));sound.Play("notify",.55f);
                }
                if(F.space.complete&&!game.sawStar&&yes==null){
                    F.NoteProjects();game.sawStar=true;
                    sound.Play("notify",.65f);Open("victory");Save(false);
                }
                if(F.completed>done){
                    sound.Play("notify",.45f);
                    Toast("生产完成   ·   成品已进入共享库存");
                    if(F.orderedCores>0&&!game.finished){
                        game.finished=true;Open("victory");Save(false);
                    }
                }
            }
        }
        void OnGUI(){
            if(qa)qaEvents++;
            if(cam==null||screen==null||Screen.width<10)return;
            if(offscreen && Event.current.type==EventType.Repaint){
                var saved=RenderTexture.active;
                RenderTexture.active=offscreen;
                GL.PushMatrix();
                GL.LoadPixelMatrix(0,Screen.width,Screen.height,0);
                try { RenderUI(); qaFrames++; }
                finally { GL.PopMatrix(); RenderTexture.active=saved; }
                return;
            }
            RenderUI();
        }
        void RenderUI(){
            GUI.matrix=Matrix4x4.TRS(new Vector3(LeftEdge,TopEdge,0),Quaternion.identity,Vector3.one*Scale);
            if(qa&&qaPointer.HasValue&&Event.current.isMouse){
                // The Windows player reports (0,0) for the hidden panel. Feed its
                // test hit position after the display scaling matrix is applied.
                var shift=(Event.current.mousePosition-qaPointer.Value)*Scale;
                GUI.matrix=Matrix4x4.Translate(new Vector3(shift.x,shift.y,0))*GUI.matrix;
            }
            UI.Begin();
            if(qa&&qaMeasuring){AlignmentGrid();return;}
            if(focusClear){GUI.FocusControl(null);focusClear=false;}
            if(listen>=0)CaptureKey();
            bool modal=yes!=null;
            GUI.enabled=!modal;
            if(screen=="play"){
                if(page==""){
                    WireInput();
                    if(!hideUI){Hud(); SiteOverlay();}
                }else{
                    Box(Full,A(Curtain,.65f));
                    if(page=="map")MapPanel();
                    else if(page=="blueprint")Blueprints();
                    else if(page=="help")Guide();
                    else if(page=="victory")Victory();
                    else if(page=="contracts")CommissionPanel();
                    else if(page=="intro")SurvivalGuide();
                    else if(page=="upgrade")UpgradePanel(target);
                    else if(page=="site")SitePanel();
                    else if(page=="road")RoutePanel();
                    else if(page=="tour")TourPanel();
                    else if(page=="industry"||page=="network"||page=="plant")IndustryPanel(target);
                    else panels.Draw(page,target);
                }
            } else {
                if(screen=="menu")MainMenu();
                else if(screen=="settings"&&scenic)StyleScenery();
                else {
                    Box(Full,A(Curtain,.72f));
                    if(screen=="saves")SaveList();
                    else if(screen=="create"||screen=="rename")CreateForm();
                    else if(screen=="settings"&&materialBook)MaterialBook();
                    else if(screen=="settings")Settings();
                    else if(screen=="pause")Pause();
                }
            }
            GUI.enabled=true;
            if(modal&&yes!=null){
                tip="";
                Box(Full,A(Curtain,.80f));Window(438,285,564,240,confirmTitle);
                Text(new Rect(468,361,504,74),confirmBody,18,Ink,Left,false,true);
                if(Btn(new Rect(468,451,235,48),"取消   Esc"))yes=null;
                if(Btn(new Rect(718,451,254,48),"确定",true)){var act=yes;yes=null;act?.Invoke();}
            }
            if(!string.IsNullOrEmpty(message)&&toastUntil>Time.unscaledTime&&!hideUI){
                float y=page!=""?754:screen=="play"?618:741;
                float w=Mathf.Clamp(Style(16).CalcSize(new GUIContent(message)).x+48,208,1080);
                var rr=new Rect(720-w/2,y,w,40);
                if(Free)GuardHud(rr);
                Box(rr,A(Bg,.96f));Border(rr,warning?Red:Accent);
                Text(rr,message,16,warning?Red:Ink,Mid);
            }
            if(Event.current.type==EventType.Repaint)editingField=GUI.GetNameOfFocusedControl().StartsWith("fpText");
            if(!qa)UI.DrawTip();
        }
        void Window(float x,float y,float width,float height,string title,string note=""){
            Box(new Rect(x+6,y+7,width,height),new Color(0,0,0,.25f));
            WindowShell(new Rect(x,y,width,height),64);
            Text(new Rect(x+26,y+6,width-42,52),title,24,Ink,Left,true);
            Text(new Rect(x+200,y+6,width-224,52),note,15,Muted,Right);
        }
        static string TimeText(int ticks){var t=TimeSpan.FromSeconds(ticks/10);return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";}
    }
}
