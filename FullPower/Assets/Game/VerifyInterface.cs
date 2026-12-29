using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;

namespace FullPower {
    public sealed partial class GameApp {
        // Minimized Windows players suppress the main screen's OnGUI. Use an isolated
        // offscreen panel to run the same view methods for the screenshot tests.
        UIDocument qaDocument;
        PanelSettings qaSettings;
        RenderTexture qaOverlay;
        IMGUIContainer qaContainer;
        MethodInfo qaRepaint;
        int panelPaints;
        void CreateCapturePanel(){
            var go=new GameObject("Verification panel");go.SetActive(false);
            qaSettings=ScriptableObject.CreateInstance<PanelSettings>();
            qaOverlay=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32);
            qaOverlay.Create();
            qaSettings.targetTexture=qaOverlay;
            qaSettings.scaleMode=PanelScaleMode.ConstantPixelSize;
            qaSettings.clearDepthStencil=true;
            qaSettings.clearColor=true;
            qaSettings.colorClearValue=Color.clear;
            qaDocument=go.AddComponent<UIDocument>();
            qaDocument.panelSettings=qaSettings;
            go.SetActive(true);
            var root=qaDocument.rootVisualElement;
            qaContainer=new IMGUIContainer(()=>{
                if(cam==null||screen==null||Screen.width<10)return;
                RenderUI();
                if(Event.current.type==EventType.Repaint)panelPaints++;
            });
            qaContainer.style.position=Position.Absolute;
            qaContainer.style.width=Screen.width;qaContainer.style.height=Screen.height;
            root.Add(qaContainer);
            var panel=root.panel;
            if(panel!=null)qaRepaint=panel.GetType().GetMethod("Repaint",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,new[]{typeof(Event)},null);
            Debug.Log("QA_PANEL type="+panel?.GetType()+" repaint="+qaRepaint);
        }
        void CaptureOverlay(){
            if(qaContainer==null||qaDocument==null)return;
            var panel=qaDocument.rootVisualElement.panel;
            if(qaRepaint==null||panel==null)return;
            qaContainer.MarkDirtyRepaint();
            var saved=RenderTexture.active;
            try{
                RenderTexture.active=qaOverlay;
                GL.Clear(true,true,Color.clear);
                qaRepaint.Invoke(panel,new object[]{new Event{type=EventType.Repaint}});
                RenderTexture.active=offscreen;
                GL.PushMatrix();
                try{
                    GL.LoadPixelMatrix(0,offscreen.width,offscreen.height,0);
                    Graphics.DrawTexture(new Rect(0,0,offscreen.width,offscreen.height),qaOverlay);
                }finally{GL.PopMatrix();}
            }finally{RenderTexture.active=saved;}
        }
        void DisposeCapturePanel(){
            if(qaDocument!=null)Destroy(qaDocument.gameObject);
            if(qaOverlay!=null)Destroy(qaOverlay);
            if(qaSettings!=null)Destroy(qaSettings);
            qaContainer=null;qaDocument=null;
        }
    }
}
