using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace FullPower {
    public sealed partial class GameApp {
        IEnumerator VerifyMaterialBook(){
            var previous=view;
            PanelClick(196,448);PanelClick(718,184);
            Expect(screen=="settings"&&settingPage==2&&!inSession,"open packs from main menu");
            PanelClick(971,525);
            Expect(materialBook&&materialMatches.Count==239&&materialDetail?.id=="coal_generator","compare every key from the picker");
            Expect(Array.TrueForAll(MaterialEntry.All,e=>e.id!=e.title)&&
                Array.TrueForAll(MaterialEntry.All,e=>Art.FactoryPack.Raw(e.id)&&Art.ClassicPack.Raw(e.id)&&Art.GeminiPack.Raw(e.id)),
                "every indexed tile has a translated title and three images");
            yield return Shot("material-index");
            PanelClick(488,683);
            Expect(materialPage==1&&materialDetail==materialMatches[9],"material page swipe");
            PanelClick(221,207);
            Expect(materialMatches.Count==19&&materialDetail.group=="矿物","filter material list to 19 ore types");
            materialSearch="镍矿";FilterMaterials();
            Expect(materialMatches.Count==1&&materialDetail.id=="nickel_ore","look up ore in Chinese");
            materialSearch="NICkel_ore.png";FilterMaterials();
            Expect(materialMatches.Count==1&&materialDetail.id=="nickel_ore","find filename regardless of case");
            PanelClick(938,331);
            Expect(Art.Classic&&materialBook,"choose entire classic style from tile preview");
            materialSearch="镍矿";FilterMaterials();
            yield return Shot("material-ore");
            materialSearch="钨矿";FilterMaterials();
            yield return Shot("material-tungsten");
            PanelClick(505,162);PanelClick(431,208);
            Expect(materialDetail.Skin&&materialMatches.Count>6,"browse interface and button assets");
            PanelClick(1180,329);
            Expect(Art.Gemini,"switch to commissioned pack in browser");
            yield return Shot("material-button");
            materialSearch="does-not-exist";FilterMaterials();
            Expect(materialMatches.Count==0&&materialDetail==null,"clear detail when no search results");
            PanelClick(300,465);
            Expect(materialMatches.Count==239&&materialSearch==""&&materialFilter==0,"restore full material list");
            Escape();Expect(!materialBook&&!scenic&&screen=="settings","return from material book with Escape");
            PanelClick(490,529);Expect(scenic,"main-menu comparison from demo");
            Escape();Expect(!scenic&&screen=="settings","leave full-screen comparison");
            PanelClick(422,339);
            PanelClick(774,682);
            Expect(screen=="menu"&&Art.Current==Art.FactoryPack&&view==previous&&!inSession&&disk.Scan().Count==0,
                "browsing all styles keeps demo and never creates a save");
        }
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
                    bool smallSearch=pack.classic&&key.name=="glyph_search"&&tex&&tex.width==12;
                    if(tex&&tex.name==key.name&&(tex.width>=16||smallSearch)&&tex.width==tex.height)verified++;
                    else Debug.LogWarning("PACK_MISSING "+pack.id+"/"+key.name);
                }
                Expect(verified==keys.Length,"resolved all tiles "+pack.id);
            }
            int supplied=0;
            foreach(var item in Catalog.Items)if(Art.ClassicPack.LocalTile(item.id))supplied++;
            Expect(supplied==(Art.Local?Catalog.Items.Count:0),"classic items from selected edition "+supplied+"/"+Catalog.Items.Count);
            Expect(!Array.Exists(keys,key=>Art.GeminiPack.LocalTile(key.name)),"independent third style never samples local material sources");
            StartSettings("pause");
            yield return null;
            PanelClick(711,186);
            Expect(settingPage==2&&screen=="settings","select pack settings by click");
            yield return Shot("packs");
            Expect(packViews[0]&&packViews[1]&&packViews[2]&&packViews[0]!=packViews[1],"three isolated plant thumbnails");
            PanelClick(735,342);
            Expect(Art.Classic&&opt.texturePack=="classic","choose grey pack on card");
            yield return Shot("packs-classic");
            PanelClick(591,527);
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
            MaterialEntry.WriteGuide(Art.Root);
            var guide=Path.Combine(Art.Root,"texture-ids.txt");
            var info=File.ReadAllText(guide);
            Expect(Directory.Exists(folder)&&Directory.Exists(Art.GeminiPack.DirectoryName)&&Directory.Exists(Art.FactoryPack.DirectoryName)&&
                info.Contains("nickel_ore.png\t矿物\t镍矿石")&&info.Contains("skin_slot.png\t界面\t物品槽"),"Chinese pack authoring reference");
            File.AppendAllText(guide,"my note");
            MaterialEntry.WriteGuide(Art.Root);
            Expect(File.ReadAllText(guide).EndsWith("my note"),"never overwrite personal notes in texture folder");
            File.WriteAllBytes(Path.Combine(folder,"coal.png"),Resources.Load<TextAsset>("Styles/Gemini/Tiles/core").bytes);
            var some=Resources.Load<TextAsset>("Styles/Gemini/Tiles/skin_button").bytes;
            Expect(TexturePack.PngAllowed("skin_button",some),"valid 32 pixel skin");
            var invalid=(byte[])some.Clone();invalid[invalid.Length-16]^=1;
            Expect(!TexturePack.PngAllowed("skin_button",invalid),"catch damaged pixels before decoding");
            invalid=(byte[])some.Clone();invalid[18]=255;
            Expect(!TexturePack.PngAllowed("foo",invalid),"reject oversized PNG header before decoding");
            Expect(!TexturePack.PngAllowed("foo",new byte[524289]),"oversized overlay file refused");
            File.WriteAllBytes(Path.Combine(folder,"diamond.png"),new byte[88]);
            File.WriteAllBytes(Path.Combine(folder,"skin_active.png"),new byte[2]);
            File.WriteAllText(Path.Combine(folder,"unregistered.txt"),"ignored");
            ReloadPacks();
            Expect(Art.ClassicPack.Replaced("coal")&&Art.ClassicPack.CustomCount==1&&Art.ClassicPack.Ignored==2&&
                Art.ClassicPack.Tile("diamond").width>=16&&!Art.GeminiPack.Replaced("coal"),"overlay validation and isolation");
            SelectPack(Art.ClassicPack);StartSettings("pause");settingPage=2;
            yield return null;
            PanelClick(987,526);PanelClick(507,206);
            Expect(materialBook&&materialMatches.Count==3&&Art.ClassicPack.Invalid("diamond"),"surface corrupt and accepted files together");
            materialSearch="diamond.png";FilterMaterials();
            yield return Shot("material-invalid");
            File.Delete(Path.Combine(folder,"diamond.png"));
            PanelClick(924,683);
            Expect(materialBook&&!Art.ClassicPack.Invalid("diamond")&&materialMatches.Count==0,"refresh invalid file filter after removal");
            PanelClick(1140,686);
            Expect(!materialBook&&screen=="settings","back to settings from material detail");
            PanelClick(701,613);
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
