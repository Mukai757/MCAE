using System;
using System.IO;
using System.Linq;
using UnityEngine;
using static FullPower.UI;

namespace FullPower {
    public sealed partial class GameApp {
        bool scenic;
        readonly Texture2D[] packViews=new Texture2D[3];
        void ClearStyleViews(){
            for(int i=0;i<packViews.Length;i++){
                if(packViews[i])Destroy(packViews[i]);
                packViews[i]=null;
            }
        }
        void UpdateStyleViews(){
            // One tiny, isolated preview per frame. Never repoint the player
            // camera, use a player's inventory, or attach to their power grid.
            for(int i=0;i<packViews.Length;i++){
                if(packViews[i])continue;
                var prior=Art.Current;
                try{
                    Art.Use(Art.All[i]);
                    packViews[i]=WorldView.PreviewLine();
                }finally{Art.Use(prior);}
                break;
            }
        }
        static readonly string[] packSamples={"iron_ore","copper_ore","generator","furnace","assembler","me_drive"};
        void SelectPack(TexturePack pack,bool force=false){
            opt.texturePack=pack.id;
            if(Art.Current==pack&&!force)return;
            Art.Use(pack);
            if(view!=null)view.RefreshArt();
            mapTextureDirty=true;
            lastPhoto=null;
        }
        void ReloadPacks(){
            ClearStyleViews();
            Art.Initialize(disk.Root,!opt.noOverlays);
            SelectPack(Art.Find(opt.texturePack),true);
        }
        void OpenTextureFolder(){
            try{
                foreach(var p in Art.All)Directory.CreateDirectory(p.DirectoryName);
                string file=Path.Combine(Art.Root,"texture-ids.txt");
                if(!File.Exists(file)){
                    var ids=Resources.LoadAll<TextAsset>("MCAE").Select(asset=>asset.name+".png").OrderBy(x=>x);
                    File.WriteAllLines(file,new[]{"将同名 PNG 放进 factory、classic 或 gemini 文件夹。",
                        "建议使用 16、32、64、128 像素正方形。skin_ 开头的界面皮肤使用 32 像素，边缘 5 像素。",
                        "保存后回游戏选择「重新加载」。此清单仅供参考，修改清单不改变资源。",""}.Concat(ids));
                }
                Application.OpenURL(new Uri(Art.Root+Path.DirectorySeparatorChar).AbsoluteUri);
            }catch(Exception e){
                Debug.LogWarning(e.Message);Toast("无法打开目录，请检查存档目录的访问权限",true);
            }
        }
        void StyleCard(int index){
            TexturePack p=Art.All[index];
            float x=344+index*254;
            var card=new Rect(x,228,244,226);
            bool selected=p==Art.Current,hover=Hover(card);
            if(Event.current.type==EventType.Repaint){
                Box(card,p.bg);
                PackSkin(p,new Rect(x+4,232,236,46),"panel");
                Text(new Rect(x+14,238,172,33),p.name,18,p.ink,Left,true);
                Text(new Rect(x+148,239,80,31),selected?"已选中":"0"+(index+1),14,p.accent,Right,true);
                var land=new Rect(x+10,286,224,67);
                if(packViews[index])GUI.DrawTexture(land,packViews[index]);
                else{
                    Box(land,p.panel);
                    for(int k=0;k<3;k++)p.Icon(new Rect(land.x+21+k*68,land.y+9,48,48),packSamples[2+k]);
                }
                for(int k=0;k<6;k++){
                    var slot=new Rect(x+10+k*38,361,34,34);
                    PackSkin(p,slot,"slot");p.Icon(new Rect(slot.x+4,slot.y+4,26,26),packSamples[k]);
                }
                PackSkin(p,new Rect(x+10,402,224,42),selected||hover?"active":"button");
                Text(new Rect(x+12,403,220,40),selected?"正在使用":"切换到此风格",16,selected||hover?p.accent:p.ink,Mid,true);
                Border(card,selected?Accent:hover?Gold:Edge,selected?3:1);
            }
            if(hover)Tip(p.description);
            if(Hit(card))SelectPack(p);
        }
        void StyleOptions(){
            for(int i=0;i<3;i++)StyleCard(i);
            var active=Art.Current;
            string label=Art.Gemini?"Gemini Neon":Art.Classic?"Minecraft 风格":"MCAE 默认风格";
            Text(new Rect(345,465,170,32),label,16,Accent,Left,true);
            Text(new Rect(509,465,587,32),active.description,15,Ink,Left);
            if(Btn(new Rect(344,506,752,43),inSession?"在当前世界对比三种风格":"在示范产线上对比三种风格",true)){
                scenic=true;focusClear=true;return;
            }
            string source=Art.Gemini?"星穹曜石 · 独立材质":Art.Local?Art.Classic?"本机经典材质已加载":"本机整合包材质已加载":"独立材质";
            Text(new Rect(344,554,752,37),source+"    /    "+(opt.noOverlays?"自定义覆盖已关闭":
                "已覆盖 "+active.CustomCount+" 项"+(active.Ignored>0?"   ·   跳过 "+active.Ignored+" 项无效图片":""))+
                "    /    设置适用于所有世界",14,active.Ignored>0?Gold:Muted);
            if(Btn(new Rect(344,593,244,41),"打开材质目录",false,true,15,"把同名 PNG 放进 "+active.id+" 目录。根目录内有文件名清单。"))OpenTextureFolder();
            if(Btn(new Rect(598,593,244,41),"自定义覆盖    "+(opt.noOverlays?"关":"开"),!opt.noOverlays,true,15,"关闭后会暂时忽略个人替换图，保留磁盘文件。")){
                opt.noOverlays=!opt.noOverlays;ReloadPacks();
            }
            if(Btn(new Rect(852,593,244,41),"重新加载",false,!opt.noOverlays,15,"更新三个风格目录中的自定义材质。")){
                ReloadPacks();Toast("材质已更新   ·   "+Art.Current.CustomCount+" 项自定义覆盖",Art.Current.Ignored>0);
            }
        }
        void StyleScenery(){
            var box=new Rect(246,698,948,91);
            Box(new Rect(box.x+4,box.y+5,box.width,box.height),A(Color.black,.3f));Skin(box,"panel");
            Text(new Rect(269,704,853,26),"全景对比     /     按 1、2、3 切换风格     ·     Esc 返回设置",15,Muted);
            for(int k=0;k<3;k++){
                var pack=Art.All[k];
                if(Btn(new Rect(264+k*230,734,220,41),(k+1)+"   "+pack.name,Art.Current==pack))SelectPack(pack);
            }
            if(Btn(new Rect(962,734,214,41),"返回设置"))scenic=false;
        }
    }
}
