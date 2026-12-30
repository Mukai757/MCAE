using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace FullPower {
    public sealed partial class GameApp {
        IEnumerator VerifyPacks(){
            // Use the same working installation for all captures. Selection only
            // changes the renderer, including while a rocket is still in flight.
            Open("");game.pitch=52;game.x=-1.5f;game.z=2;game.zoom=11;
            var savedFactory=F;
            var savedView=view;
            var host=F.At(-9,65,6);
            var lift=F.At(7,65,-5);
            int oldMission=lift.unit.mission;
            int oldTick=F.ticks;
            var classicPanel=Art.ClassicPack.Tile("skin_panel");
            var basePanel=Art.FactoryPack.Tile("skin_panel");
            Expect(classicPanel!=basePanel&&classicPanel!=Art.GeminiPack.Tile("skin_panel"),"distinct pack frames");
            Expect(Art.Find(null)==Art.FactoryPack&&Art.Find("bad-previous-style")==Art.FactoryPack,"older preferences use original style");
            Expect(Art.Find(JsonUtility.FromJson<Options>("{\"angle\":48}").texturePack)==Art.FactoryPack,"load pre-pack settings");
            var keys=Resources.LoadAll<TextAsset>("MCAE");
            foreach(var pack in Art.All){
                int verified=0;
                foreach(var key in keys){
                    var tex=pack.Raw(key.name);
                    if(tex&&tex.name==key.name&&tex.width>=16&&tex.width==tex.height)verified++;
                    else Debug.LogWarning("PACK_MISSING "+pack.id+"/"+key.name);
                }
                Expect(verified==keys.Length,"resolved all tiles "+pack.id);
            }
            StartSettings("pause");
            yield return null;
            PanelClick(711,186);
            Expect(settingPage==2&&screen=="settings","select pack settings by click");
            yield return Shot("packs");
            Expect(packViews[0]&&packViews[1]&&packViews[2]&&packViews[0]!=packViews[1],"three isolated plant thumbnails");
            PanelClick(735,342);
            Expect(Art.Classic&&opt.texturePack=="classic","choose grey pack on card");
            yield return Shot("packs-classic");
            PanelClick(889,527);
            Expect(scenic,"enter live pack comparison");
            yield return Shot("compare-classic");
            string reference=JsonUtility.ToJson(F);
            PanelClick(805,751);
            Expect(Art.Gemini&&scenic,"switch material on paused factory");
            yield return Shot("compare-gemini");
            PanelClick(338,749);
            Expect(Art.Current==Art.FactoryPack&&scenic,"recover original material on live factory");
            yield return Shot("compare-factory");
            PanelClick(1085,756);
            Expect(!scenic&&settingPage==2,"back to packs");
            PanelClick(927,300);
            Expect(Art.Gemini,"choose gemini on card");
            yield return Shot("packs-gemini");
            PanelClick(791,683);
            Expect(screen=="pause"&&disk.Preferences().texturePack=="gemini","persist selected art to preferences");
            Expect(view==savedView&&F==savedFactory&&F.At(-9,65,6)==host&&F.ticks==oldTick&&lift.unit.mission==oldMission&&
                JsonUtility.ToJson(F)==reference,"style switch leaves factory and mission untouched");
            foreach(var pack in Art.All){
                SelectPack(pack);Change("play");Open("");ClearTool();
                string suffix="-"+pack.id;
                game.x=-1.5f;game.z=3;game.zoom=11;game.pitch=48;
                hideUI=true;yield return Shot("pack-yard"+suffix);
                game.x=-.25f;game.z=.55f;game.pitch=56;game.zoom=4.7f;
                yield return Shot("pack-machines"+suffix);
                hideUI=false;
                yield return Shot("pack-hud"+suffix);
                Open("terminal");yield return Shot("pack-terminal"+suffix);
                Open("machine",F.At(-2,65,0));yield return Shot("pack-bays"+suffix);
                Open("machine",F.At(-9,65,5));yield return Shot("pack-drive"+suffix);
                Open("craft");yield return Shot("pack-craft"+suffix);
                Open("");game.pitch=90f;hideUI=true;
                yield return Shot("pack-top"+suffix);
                side=true;slice=0;game.ceiling=65;
                yield return Shot("pack-cut"+suffix);
                side=false;game.ceiling=255;hideUI=false;
            }
            Expect(F==savedFactory&&view==savedView&&F.ticks==oldTick&&lift.unit.mission==oldMission,"pack sample cameras never tick or recreate the factory");
            // Repeatedly rebuild already visible pages and the Y/Z section while
            // comparing the exact same mission, active recipes and inventory.
            var beforeCycles=JsonUtility.ToJson(F);
            for(int i=0;i<12;i++){
                side=i%2==0;game.ceiling=side?65:255;
                if(side)game.pitch=90;
                SelectPack(Art.All[i%3]);
                UpdateWorld();
                yield return null;
            }
            side=false;game.ceiling=255;
            Expect(F==savedFactory&&view==savedView&&JsonUtility.ToJson(F)==beforeCycles,"cycled desktop and cross-section styles preserve every production field");
            var folder=Art.ClassicPack.DirectoryName;
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder,"coal.png"),Resources.Load<TextAsset>("Styles/Gemini/Tiles/core").bytes);
            var some=Resources.Load<TextAsset>("Styles/Gemini/Tiles/skin_button").bytes;
            Expect(TexturePack.PngAllowed("skin_button",some),"valid 32 pixel skin");
            var invalid=(byte[])some.Clone();invalid[18]=255;
            Expect(!TexturePack.PngAllowed("foo",invalid),"reject oversized PNG header before decoding");
            Expect(!TexturePack.PngAllowed("foo",new byte[524289]),"oversized overlay file refused");
            File.WriteAllBytes(Path.Combine(folder,"diamond.png"),new byte[88]);
            File.WriteAllBytes(Path.Combine(folder,"skin_active.png"),new byte[2]);
            File.WriteAllText(Path.Combine(folder,"unregistered.txt"),"ignored");
            ReloadPacks();
            Expect(Art.ClassicPack.Replaced("coal")&&Art.ClassicPack.CustomCount==1&&Art.ClassicPack.Ignored==2&&
                Art.ClassicPack.Tile("diamond").width>=16&&!Art.GeminiPack.Replaced("coal"),"overlay validation and isolation");
            SelectPack(Art.ClassicPack);StartSettings("pause");settingPage=2;
            yield return null;PanelClick(701,613);
            Expect(opt.noOverlays&&Art.ClassicPack.CustomCount==0,"disable personal overlays");
            PanelClick(702,615);PanelClick(944,610);
            Expect(!opt.noOverlays&&Art.ClassicPack.CustomCount==1,"reload personal overlays");
            PanelClick(429,672);
            Expect(Art.Current==Art.FactoryPack&&opt.texturePack=="factory","reset style without factory reset");
            Change("play");
            Expect(F==savedFactory&&view==savedView&&F.ticks==oldTick&&lift.unit.mission==oldMission,"reload packs never touches flight");
            Debug.Log("QA_PACKS builtin="+Art.All.Length+" gemini="+Resources.LoadAll<TextAsset>("Styles/Gemini/Tiles").Length+
                " classicLocal="+Resources.LoadAll<TextAsset>("ClassicLocal").Length+" base="+keys.Length);
        }
    }
}
