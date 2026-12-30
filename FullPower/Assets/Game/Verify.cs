using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace FullPower {
    public sealed partial class GameApp {
        // -fpVerify creates a temporary save root. No user data is read or written.
        string checks;
        int failures;
        RenderTexture offscreen;
        int qaFrames,qaEvents;
        void Expect(bool value,string title){
            if(!value){failures++; Debug.LogError("CHECK_FAIL "+title);}
            else Debug.Log("CHECK_OK "+title);
        }
        IEnumerator Shot(string file){
            message="";qaScene=file;
            for(int i=0;i<3;i++)yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D image;
            if(sandbox)image=ScreenCapture.CaptureScreenshotAsTexture();
            else{
                if(qaFrames==0){cam.Render();CaptureOverlay();}
                var prev=RenderTexture.active;
                RenderTexture.active=offscreen;
                image=new Texture2D(offscreen.width,offscreen.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);
                image.Apply(false);
                RenderTexture.active=prev;
            }
            if(qaMeasuring)ReadAlignment(image);
            File.WriteAllBytes(Path.Combine(checks,file+".png"),image.EncodeToPNG());Destroy(image);
            Debug.Log("QA_CAPTURE "+file+" frame "+qaFrames);
        }
        IEnumerator Verify(){
            string[] args=Environment.GetCommandLineArgs();
            int resumeIndex=Array.IndexOf(args,"-fpResumeTest");
            if(!sandbox&&resumeIndex>0&&args.Length>resumeIndex+1&&Guid.TryParseExact(args[resumeIndex+1],"N",out Guid testId)){
                var settings=new Storage(Path.Combine(Application.temporaryCachePath,"Checks",testId.ToString("N")));
                Expect(Art.Find(settings.Preferences().texturePack)==Art.GeminiPack,"separate process reads selected style");
                var saved=new Storage(Path.Combine(Application.temporaryCachePath,"Checks",testId.ToString("N"),"Transit"));
                var files=saved.Scan();
                Expect(files.Count==1&&!files[0].bad,"separate process found checkpoint");
                if(files.Count==1&&!files[0].bad){
                    var checkpoint=saved.Load(files[0].key,out bool fromBackup);
                    StartGame(checkpoint);yield return null;
                    Expect(!fromBackup&&F.orders.Count==1&&F.machines.Count==12,"separate process restored running order");
                    Expect(view.Get(-23,183,13)=="stone"&&F.Claimed("power"),"separate process terrain and reward");
                    for(int i=0;i<200;i++)F.Tick();
                    Expect(F.completed==1&&F.Count("miner")==1&&F.orders.Count==0,"separate process completed order once");
                }
                var modern=new Storage(Path.Combine(Application.temporaryCachePath,"Checks",testId.ToString("N"),"Modern"));
                var list=modern.Scan();
                Expect(list.Count==1&&!list[0].bad,"separate process found industrial checkpoint");
                if(list.Count==1&&!list[0].bad){
                    StartGame(modern.Load(list[0].key,out bool backup));yield return null;
                    Expect(!backup&&F.subnets.Count==1&&F.subnets[0].name=="冶炼专线"&&game.earthworks.running,"restore industrial network and station");
                    for(int i=0;i<480;i++){F.Tick();SiteTick();}
                    Expect(F.space.satellites==1&&F.subnets[0].rules.Count==2&&!game.earthworks.running&&view.Get(0,76,35)=="steel_floor","complete industrial checkpoint once");
                }
                Debug.Log("QA_RESUMED failures="+failures);
                Application.Quit(failures==0?0:1);yield break;
            }
            checks=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../BuildLogs/",sandbox?"Interface":"Shots"));
            Directory.CreateDirectory(checks);
            if(!sandbox){
                while(!UnityEngine.Rendering.SplashScreen.isFinished)yield return null;
                yield return new WaitForSecondsRealtime(1.5f);
                offscreen=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32);
                offscreen.Create();
                cam.targetTexture=offscreen;
                CreateCapturePanel();UI.checkLabel=CheckLabel;
            }
            Debug.Log("QA_START rendering "+Screen.width+"x"+Screen.height+" cam "+cam.isActiveAndEnabled);
            if(!sandbox)yield return LayoutProof();
            if(!sandbox&&Array.IndexOf(args,"-fpAlignment")>=0){
                DisposeCapturePanel();
                Application.Quit(failures==0?0:1);yield break;
            }
            int unique=Resources.LoadAll<TextAsset>("MCAE").Length,local=Resources.LoadAll<TextAsset>("Pixels").Length;
            int clips=Resources.LoadAll<AudioClip>("SFX").Length;
            Debug.Log("QA_ASSETS version="+Application.version+" independent="+unique+" local="+local+" sound="+clips);
            Debug.Log("QA_CONTENT items="+Catalog.Items.Count+" recipes="+Catalog.Recipes.Count+" research="+Catalog.Techs.Count+
                " quests="+Catalog.Quests.Count+" projects="+Factory.Projects.Length);
            foreach(var item in Catalog.Items){
                Expect(Art.Get(item.id).name==item.id,"texture "+item.id);
                Expect(Resources.Load<TextAsset>("MCAE/"+item.id)!=null,"fallback "+item.id);
            }
            foreach(var tech in Catalog.Techs)Expect(Art.Get(tech.icon).name==tech.icon,"research texture "+tech.id);
            foreach(string skin in new[]{"panel","button","slot","tab","active","well"})Expect(Art.Get("skin_"+skin).name=="skin_"+skin,"skin "+skin);
            foreach(var q in Catalog.Quests)Expect(Art.Get(q.icon).name==q.icon,"quest texture "+q.id);
            yield return Shot("menu");
            if(!sandbox){
                yield return VerifyMaterialBook();
                SelectPack(Art.ClassicPack);yield return Shot("menu-classic");
                SelectPack(Art.GeminiPack);yield return Shot("menu-gemini");
                SelectPack(Art.FactoryPack);
            }
            Browse("menu");yield return Shot("worlds");
            NewGameForm(null);yield return Shot("create");
            var data=SaveGame.New("云杉谷",71233,false,60,legacy:true);
            disk.Save(data);StartGame(data);yield return Shot("start");
            bool PlaceAt(string id,int x,int z)=>Put(new Vector3Int(x,65,z),id,0,false);
            Expect(PlaceAt("generator",0,0),"generator");
            Expect(PlaceAt("miner",-4,0)&&PlaceAt("miner",4,0),"both mines");
            Expect(PlaceAt("furnace",0,1),"furnace");
            wireStart=new Vector3Int(-4,65,0);
            var end=new Vector3Int(4,65,0);
            int initial=F.Count("cable");
            view.Set(-2,65,0,"stone");
            FinishRoute(end);
            Expect(F.Count("cable")==initial&&F.machines.Count==4,"blocked line leaves inventory intact");
            view.Set(-2,65,0,"air");
            FinishRoute(end);
            Expect(F.Count("cable")==initial-6&&F.machines.Count==10&&F.At(-4,65,0).online&&F.At(4,65,0).online,"line through existing generator");
            FinishRoute(end);
            Expect(F.Count("cable")==initial-6,"reuse line");
            for(int i=0;i<500;i++)F.Tick();
            Expect(F.Count("iron_ingot")>6&&F.Count("copper_ingot")>4,"extraction and smelting");
            Expect(F.Hand("wire")==null&&F.Hand("plate")==null&&F.Hand("motor")==null,"hand starter");
            Expect(F.StartResearch("automation")==null,"start study");
            for(int i=0;i<100;i++)F.Tick();
            Expect(F.HasTech("automation")&&F.Hand("assembler")==null&&F.Hand("terminal")==null,"unlocked infrastructure");
            Expect(PlaceAt("assembler",1,1)&&PlaceAt("terminal",-1,1),"factory online");
            F.Hand("plate");F.Hand("wire");F.Hand("pattern");
            var maker=F.At(1,65,1);
            foreach(var id in new[]{"plate","wire","motor","miner"})Expect(F.TogglePattern(maker,id)==null,"pattern "+id);
            Expect(F.Submit("miner",1)==null,"order");
            for(int i=0;i<17;i++)F.Tick();
            Expect(F.orders.Count>0,"queued before save");
            Open("machine",maker);yield return Shot("machine");
            Open("");
            game.zoom=6.2f;
            yield return Shot("game");
            game.pitch=90;yield return Shot("top");
            game.pitch=60;ToggleSide();yield return Shot("section");
            game.ceiling=36;scan=true;yield return Shot("deep");Surface();
            view.Set(-23,183,13,"stone");
            F.Claim("power");
            Expect(Save(false),"serialize game");
            Expect(File.Exists(disk.PreviewPath(game.key)),"world thumbnail");
            var other=disk.Load(game.key,out var bak);
            if(!sandbox){
                new Storage(Path.Combine(disk.Root,"Transit")).Save(other);
                Debug.Log("QA_TRANSIT "+Path.GetFileName(disk.Root));
            }
            Expect(!bak&&other.factory.orders.Count==1&&other.factory.machines.Count==12&&other.factory.Claimed("power"),"restore serializable machines and order");
            for(int i=0;i<200;i++){F.Tick();other.factory.Tick();}
            Expect(F.completed==1&&F.Count("miner")==1,"recursive result");
            foreach(var item in Catalog.Items)Expect(F.Count(item.id)==other.factory.Count(item.id),"inventory "+item.id);
            StartGame(other);yield return null;
            Expect(view.Get(-23,183,13)=="stone","restore edits");
            F.Submit("miner",1);
            foreach(var key in Pages){Open(key);yield return Shot(key);}
            Open("map");BeginSurvey();
            foreach(string ore in OreIds)Expect(FindOre(ore)&&view.Rich(sampleX,sampleY,sectionZ),"survey "+ore);
            yield return Shot("survey");
            VisitSample();yield return Shot("deposit");
            var deep=beacon+Vector3Int.up;
            Break(deep,true);Break(deep+Vector3Int.right,true);
            F.Add("miner",1);F.Add("generator",1);
            Expect(Put(deep,"miner",0,false)&&Put(deep+Vector3Int.right,"generator",0,false)&&At(deep).deepSeam,"deep site connected");
            int previous=F.DeepMade("platinum_ore");
            for(int i=0;i<25;i++)F.Tick();
            Expect(F.DeepMade("platinum_ore")==previous+2,"natural deposit bonus");
            Break(deep,true);Break(deep+Vector3Int.right,true);Break(beacon,true);
            Expect(Put(beacon,"platinum_ore",0,false)&&!view.Rich(beacon.x,beacon.y,beacon.z),"replaced ore is ordinary");
            Jump(0,0);Surface();
            Open("");pickBlueprint=1;CapturePoint(new Vector3Int(-1,65,0));CapturePoint(new Vector3Int(1,65,1));
            yield return Shot("stamp");
            Expect(game.stamps.Count==1&&game.stamps[0].tiles.Count==6,"blueprint");
            Open("");
            activeStamp=game.stamps[0];CalculateNeeds(activeStamp);rotation=1;
            foreach(var cost in needs)F.Add(cost.Key,cost.Value);
            var anchor=new Vector3Int(4,65,-2);
            PasteStamp(anchor);
            Expect(F.machines.Count==18&&F.At(5,65,-4)?.patterns.Count==4&&F.At(5,65,-4)?.rot==1,"rotated copy with patterns");
            foreach(var cost in needs)F.Add(cost.Key,cost.Value);
            int cables=F.Count("cable");
            PasteStamp(anchor);
            Expect(F.machines.Count==18&&cables==F.Count("cable"),"reject duplicate copy without spending");
            ClearTool();
            Open("");Change("pause");yield return Shot("pause");
            StartSettings("pause");yield return Shot("options");LeaveSettings();
            Change("play");Open("victory");yield return Shot("victory");
            F.orderedCores=1;game.finished=true; Open("contracts");yield return Shot("contracts");
            commissionShop=true;yield return Shot("shop");commissionShop=false;
            Open("");ToggleSide();game.ceiling=36;yield return null;Save(false);
            var resumed=disk.Load(game.key,out _);
            StartGame(resumed);
            Expect(side&&game.ceiling==36&&slice==0&&game.stamps.Count==1,"restore section and plans");
            Surface();yield return null;StopToMenu();
            Browse("menu");yield return Shot("worldlist");
            Expect(library.Count==1&&!library[0].bad,"list saves");
            var file=Path.Combine(disk.Root,"Worlds",library[0].key+".json");
            File.WriteAllText(file,"{}");
            var back=disk.Load(library[0].key,out var recovered);
            Expect(recovered&&back.factory.completed==1,"recover backup");
            disk.Save(back);
            File.WriteAllText(file,"{}");
            var second=disk.Load(back.key,out recovered);
            Expect(recovered&&second.factory.completed==1,"backup remains valid after first repair");
            disk.Save(second);
            if(!sandbox)yield return VerifyArchive(second);
            var lab=SaveGame.New("沙盒",71233,true,90,legacy:true);
            StartGame(lab);
            Expect(F.creative&&F.HasTech("fusion")&&F.machines.Count==0&&F.Count("cable")==999,"isolated creative world");
            ToggleSide();
            wireStart=new Vector3Int(0,65,0);FinishRoute(new Vector3Int(0,75,0));
            Expect(F.machines.Count==11&&F.Count("cable")==999,"vertical cabling");
            Expect(Put(new Vector3Int(0,255,0),"cable",0,false)&&!Put(new Vector3Int(0,0,0),"cable",0,false),"top and bottom bounds");
            if(!sandbox){
                yield return StressFrame();
                int fixture=Array.IndexOf(args,"-fpLegacyFixture");
                if(fixture>0&&fixture+1<args.Length)yield return VerifyOldSave(args[fixture+1]);
            }
            yield return VerifyModern();
            Menu();
            Debug.Log("QA_SCREEN events="+qaEvents+" repaints="+qaFrames+" offscreen="+panelPaints);
            if(qaDocument!=null)Expect(panelPaints>0||qaFrames>0,"Unity IMGUI repainted");
            UI.checkLabel=null;
            if(!sandbox){
                Debug.Log("QA_LAYOUT labels="+labelCount+" overflows="+qaLabelSet.Count+" clicks="+pointerCount);
                Expect(labelCount>5000&&pointerCount>=41,"label checks and input smoke coverage");
            }
            DisposeCapturePanel();
            Debug.Log("QA_FINISHED failures="+failures);
            if(sandbox){qa=false;Application.runInBackground=false;library=disk.Scan();Change("menu");}
            else Application.Quit(failures==0?0:1);
        }
        IEnumerator VerifyArchive(SaveGame repaired){
            string orig=repaired.key;
            string file=Path.Combine(disk.Root,"Worlds",orig+".json");
            repaired.name="备份工厂";
            disk.Save(repaired);
            repaired.name="运行中工厂";
            disk.Save(repaired);
            string start=File.ReadAllText(file),previous=File.ReadAllText(file+".bak");
            Browse("menu");
            Expect(library.Count==1&&library[0].hasPrevious,"previous save offered");
            PanelClick(465,693);PanelClick(836,476);
            Expect(library.Count==2&&library[selectedWorld].name=="运行中工厂 · 副本","copy progress from world list");
            var copy=disk.Load(library[selectedWorld].key,out _);
            Expect(copy.key!=orig&&copy.factory.completed==repaired.factory.completed&&copy.stamps.Count==1&&copy.edits.Count==repaired.edits.Count,"cloned state includes factory and plans");
            string cloned=copy.key;
            PanelClick(977,693);PanelClick(836,476);
            Expect(library.Count==1&&library[0].key==orig,"archive the copy only");
            PanelClick(1129,584);
            Expect(browsingArchive&&library.Count==1&&library[0].key==cloned,"archive browser opens");
            yield return Shot("archive");
            PanelClick(454,646);PanelClick(836,476);
            Expect(!browsingArchive&&library.Count==2&&library[selectedWorld].key!=cloned&&disk.Scan(true).Count==1,"restore to independent slot and keep archive");
            selectedWorld=library.FindIndex(s=>s.key==orig);
            PanelClick(631,693);PanelClick(836,476);
            Expect(library.Count==3&&library[selectedWorld].name=="备份工厂 · 上一版","open previous save without rolling back the current world");
            Expect(File.ReadAllText(file)==start&&File.ReadAllText(file+".bak")==previous,"copy and restore preserve both source files");
            yield return Shot("forks");
            var orphan=SaveGame.New("仅存上一版",1337,false,60,true);
            disk.Save(orphan);disk.Save(orphan);
            string orphanFile=Path.Combine(disk.Root,"Worlds",orphan.key+".json");
            File.Move(orphanFile,orphanFile+".moved");
            var entry=disk.Scan().Find(s=>s.key==orphan.key);
            Expect(entry!=null&&entry.backup&&!entry.bad&&!entry.hasPrevious,"detect standalone backup");
            var restored=disk.Load(orphan.key,out var fromBackup);
            disk.Save(restored);
            Expect(fromBackup&&File.Exists(orphanFile)&&File.Exists(orphanFile+".bak"),"preserve orphaned backup after repair");
        }
        IEnumerator VerifyOldSave(string path){
            var original=JsonUtility.FromJson<SaveGame>(File.ReadAllText(path));
            original.Restore();
            StartGame(original);yield return null;
            Expect(!F.ModernGeology&&!F.modern&&!F.classic&&!F.DynamicEnergy&&F.machines.Count==12,"original 0.9 save stays on legacy map");
            Expect(F.orders.Count==1&&F.Claimed("power")&&view.Get(-23,183,13)=="stone","legacy order and edit preserved");
            for(int i=0;i<240;i++)F.Tick();
            Expect(F.completed==1&&F.Count("miner")==1&&F.orders.Count==0,"legacy order delivered exactly once");
            F.learned.Add("plant");F.Add("press",1);
            Expect(Put(new Vector3Int(0,65,-1),"press",0,false)&&F.DynamicEnergy,"legacy factory accepts upgrades");
            disk.Save(original);StartGame(disk.Load(original.key,out bool backup));
            for(int i=0;i<50;i++)F.Tick();
            Expect(!backup&&F.completed==1&&F.DynamicEnergy&&!F.ModernGeology&&F.At(0,65,-1)?.unit!=null,"legacy migration round trip");
            yield return Shot("legacy-09");
        }
        IEnumerator StressFrame(){
            var stress=SaveGame.New("负载测试",6391,true,90f,legacy:true);
            stress.zoom=30;stress.x=stress.z=0;
            StartGame(stress);focusHeight=94;
            string[] pattern={"generator","cable","miner","cable","furnace","terminal","cpu","controller","assembler","cable"};
            using(var batch=F.Batch()){
                for(int i=0;i<5000;i++){
                    string id=pattern[i%pattern.Length];
                    F.Place(id,i%100-50,94,i/100-25,0,id=="miner"?"iron_ore":"");
                }
            }
            Expect(F.machines.Count==5000&&F.At(-49,94,-25).online,"5000 devices in a connected grid");
            yield return null;yield return null;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<16;i++){
                F.Tick();game.x=.1f*i;UpdateWorld();
                cam.Render();
                yield return null;
            }
            timer.Stop();
            Debug.Log("QA_RENDER_STRESS 5000 objects 16 updates and offscreen renders, including yields, ms="+timer.ElapsedMilliseconds);
            yield return Shot("stress");
            disk.Save(stress);
            Expect(disk.Load(stress.key,out _).factory.machines.Count==5000,"5000 device save and reload");
        }
    }
}
