using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace FullPower {
    public sealed partial class GameApp {
        readonly Dictionary<string,Texture2D> thumbnails=new Dictionary<string,Texture2D>();
        string lastPhoto;
        float photoTime=-10f;
        void ClearThumbnails(){
            foreach(var t in thumbnails.Values)if(t)Destroy(t);
            thumbnails.Clear();
        }
        void SaveThumbnail(){
            if(!cam||view==null||game==null||lastPhoto==game.key&&Time.unscaledTime-photoTime<.75f)return;
            RenderTexture oldActive=RenderTexture.active,original=cam.targetTexture,rt=null;
            Texture2D frame=null;
            try{
                const int w=256,h=144;
                rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
                cam.targetTexture=rt;cam.Render();
                RenderTexture.active=rt;
                frame=new Texture2D(w,h,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,w,h),0,0,false);
                frame.Apply(false);
                File.WriteAllBytes(disk.PreviewPath(game.key),frame.EncodeToPNG());
                lastPhoto=game.key;photoTime=Time.unscaledTime;
            }catch(Exception ex){Debug.LogWarning("未更新世界预览图 "+ex.Message);}
            finally{
                cam.targetTexture=original;RenderTexture.active=oldActive;
                if(rt)RenderTexture.ReleaseTemporary(rt);
                if(frame)Destroy(frame);
            }
        }
        void DrawThumbnail(Rect rect,SaveInfo save){
            if(Event.current.type!=EventType.Repaint)return;
            if(!thumbnails.TryGetValue(save.key,out var tex)){
                try{
                    var path=disk.PreviewPath(save.key);
                    if(File.Exists(path)&&new FileInfo(path).Length<400000){
                        tex=new Texture2D(2,2,TextureFormat.RGB24,false);
                        if(!tex.LoadImage(File.ReadAllBytes(path),true)){Destroy(tex);tex=null;}
                    }
                }catch(Exception){if(tex)Destroy(tex);tex=null;}
                thumbnails[save.key]=tex;
            }
            UI.Box(rect,UI.Bg);
            if(tex)GUI.DrawTexture(rect,tex);
            else UI.Icon(new Rect(rect.x+25,rect.y+4,46,46),save.bad?"bedrock":save.creative?"fluix_block":save.level>=10?"controller":"grass");
        }
    }
}
