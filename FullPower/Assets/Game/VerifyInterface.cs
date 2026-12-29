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
        string qaScene="";
        Vector2? qaPointer;
        int labelCount,pointerCount;
        readonly System.Collections.Generic.HashSet<string> qaLabelSet=new System.Collections.Generic.HashSet<string>();
        void CheckLabel(Rect r,string message,GUIStyle style,bool wrap){
            if(qaScene==""||r.width<1||r.height<1)return;
            labelCount++;
            var content=new GUIContent(message);
            float w=wrap?r.width:style.CalcSize(content).x;
            float h=wrap?style.CalcHeight(content,r.width):style.CalcSize(content).y;
            if(w<=r.width+2&&h<=r.height+4)return;
            string id=qaScene+" "+r.position+" "+message;
            if(qaLabelSet.Add(id))Debug.Log("QA_FIT "+qaScene+" "+Mathf.CeilToInt(w)+"x"+Mathf.CeilToInt(h)+" in "+r+" "+message.Replace("\n"," "));
        }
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
        // Test through the same IMGUI button hit boxes used by the player,
        // delivering events only to this test document, never to the desktop.
        void PanelClick(float x,float y,int button=0){
            if(qaContainer==null||sandbox)return;
            var position=new Vector2(LeftEdge+x*Scale,TopEdge+y*Scale);
            var send=typeof(IMGUIContainer).GetMethod("HandleIMGUIEvent",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,
                null,new[]{typeof(Event),typeof(bool)},null);
            if(send==null){Expect(false,"Unity input bridge");return;}
            var previous=Event.current;
            pointerCount++;
            try{
                qaPointer=new Vector2(x,y);
                foreach(var type in new[]{EventType.MouseDown,EventType.MouseUp}){
                    var e=new Event{type=type,mousePosition=position,button=button,clickCount=1};
                    send.Invoke(qaContainer,new object[]{e,true});
                }
            }finally{qaPointer=null;Event.current=previous;}
        }
        void DisposeCapturePanel(){
            if(qaDocument!=null)Destroy(qaDocument.gameObject);
            if(qaOverlay!=null)Destroy(qaOverlay);
            if(qaSettings!=null)Destroy(qaSettings);
            qaContainer=null;qaDocument=null;
        }
    }
}
