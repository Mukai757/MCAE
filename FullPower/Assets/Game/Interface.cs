using System;
using System.Collections.Generic;
using UnityEngine;

namespace FullPower {
    public static partial class UI {
        public static Color Ink=>Art.Current.ink;
        public static Color Muted=>Art.Current.muted;
        public static Color Bg=>Art.Current.bg;
        public static Color Panel=>Art.Current.panel;
        public static Color Raised=>Art.Current.raised;
        public static Color Edge=>Art.Current.edge;
        public static Color Accent=>Art.Current.accent;
        public static Color Gold=>Art.Current.gold;
        public static Color Red=>Art.Current.red;
        public static Color Blue=>Art.Current.blue;
        public static Color Curtain=>Art.Classic?new Color(.06f,.055f,.07f):Bg;
        internal static void ResetSkin(){field=null;}
        public static Color Hex(string hex) {
            return ColorUtility.TryParseHtmlString(hex.StartsWith("#")?hex:"#"+hex,out var c)?c:Color.white;
        }
        public static Color A(Color c,float alpha){c.a=alpha;return c;}
        static readonly Dictionary<int,GUIStyle> formats=new Dictionary<int,GUIStyle>();
        static GUIStyle field;
        static Font font;
        public static string tip;
        public static Action click;
        internal static Action<Rect,string,GUIStyle,bool> checkLabel;
        public static void Sound(){click?.Invoke();}
        public static void Begin(){
            if(!font) {
                font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","DengXian","SimHei","Arial"},18);
                formats.Clear();field=null;
            }
            // When downscaling, IMGUI advances to the left edge of a pixel.
            smallWindowInset=Mathf.Clamp01((1-GUI.matrix.m00)*4);
            GUI.skin.settings.cursorColor=Accent;
            GUI.skin.settings.selectionColor=A(Blue,.46f);
            tip=null;
        }
        public static GUIStyle Style(int size,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft,bool wrap=false){
            int key=size*100+((int)align)*4+(bold?2:0)+(wrap?1:0);
            if(formats.TryGetValue(key,out var style))return style;
            style=new GUIStyle {
                font=font,fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,
                alignment=align,clipping=TextClipping.Clip,wordWrap=wrap,richText=false,stretchWidth=false
            };
            style.normal.textColor=Color.white;
            return formats[key]=style;
        }
        // Draw a 9-slice directly from one region of a supplied container atlas.
        // The empty strip inside the outer rim prevents baked slots being stretched.
        static void Region(Rect r,Texture2D t,int x,int y,int w,int h,int border,float scale,bool plain=false){
            float edge=Mathf.Min(border*scale,Mathf.Min(r.width,r.height)*.5f);
            // Snap neighbouring edges as a pair so 3-, 4- and 5-pixel borders
            // cannot leave a hairline gap on non-integer window scales.
            edge=Mathf.Round(edge);
            float x1=Mathf.Round(r.x+edge),x2=Mathf.Round(r.xMax-edge);
            float y1=Mathf.Round(r.y+edge),y2=Mathf.Round(r.yMax-edge);
            for(int i=0;i<3;i++)for(int j=0;j<3;j++){
                float dx=i==0?r.x:i==1?x1:x2;
                float dy=j==0?r.y:j==1?y1:y2;
                float dw=(i==0?x1:i==1?x2:r.xMax)-dx,dh=(j==0?y1:j==1?y2:r.yMax)-dy;
                if(dw<=0||dh<=0)continue;
                int sx=x+(i==0?0:i==1?border:w-border);
                int sy=y+(j==0?0:j==1?border:h-border);
                float sw=i==1?w-2*border:border,sh=j==1?h-2*border:border;
                if(plain&&i==1&&j==1){sx=x+12;sy=y+9;sw=sh=1;}
                GUI.DrawTextureWithTexCoords(new Rect(dx,dy,dw,dh),t,
                    new Rect(sx/(float)t.width,1-(sy+sh)/t.height,sw/t.width,sh/t.height),true);
            }
        }
        internal static void PackSkin(TexturePack pack,Rect r,string name){
            if(Event.current.type!=EventType.Repaint||r.width<12||r.height<12)return;
            if(pack.classic&&Art.Local&&!pack.Replaced("skin_"+name)){
                if(name=="panel"){
                    var sheet=pack.Raw("ui_inventory");
                    if(sheet){Region(r,sheet,0,0,176,222,4,1.55f,true);return;}
                }else if(name=="slot"&&Mathf.Abs(r.width-r.height)<6&&r.width<=98){
                    var sheet=pack.Raw("ui_inventory");
                    if(sheet){Region(r,sheet,7,17,18,18,1,2f);return;}
                }
            }
            pack.Draw(r,name);
        }
        public static void Skin(Rect r,string name)=>PackSkin(Art.Current,r,name);
        public static void WindowShell(Rect r,int header){
            if(Art.Classic){
                Skin(r,"panel");
                Box(new Rect(r.x+9,r.y+header-2,r.width-18,1),Edge);
                Box(new Rect(r.x+9,r.y+header-1,r.width-18,1),Color.white);
                return;
            }
            Box(r,Bg);
            Skin(new Rect(r.x,r.y,r.width,header),"panel");
            Border(r,Edge);
            Box(new Rect(r.x+1,r.y+1,4,header-2),Accent);
            if(Art.Gemini){
                Border(new Rect(r.x+2,r.y+2,r.width-4,r.height-4),A(Gold,.55f));
                for(int i=0;i<2;i++)for(int j=0;j<2;j++){
                    float x=i==0?r.x+3:r.xMax-8,y=j==0?r.y+3:r.yMax-8;
                    Box(new Rect(x,y,5,5),Gold);Box(new Rect(x+1,y+1,3,3),Accent);
                }
            }
        }
        public static void ShadowText(Rect r,string value,int size,Color color,TextAnchor align=TextAnchor.MiddleCenter,bool bold=false){
            var s=r;s.x+=1.5f;s.y+=1.5f;
            Text(s,value,size,A(Color.black,.86f),align,bold);Text(r,value,size,color,align,bold);
        }
        public static void Box(Rect r,Color fill){
            if(Event.current.type!=EventType.Repaint || r.width<=0||r.height<=0) return;
            var old=GUI.color; GUI.color=fill;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;
        }
        public static void Border(Rect r,Color color,float width=1){
            Box(new Rect(r.x,r.y,r.width,width),color);
            Box(new Rect(r.x,r.yMax-width,r.width,width),color);
            Box(new Rect(r.x,r.y,width,r.height),color);
            Box(new Rect(r.xMax-width,r.y,width,r.height),color);
        }
        public static void Text(Rect r,string text,int size=16,Color? color=null,TextAnchor align=TextAnchor.MiddleLeft,bool bold=false,bool wrap=false) {
            if(Event.current.type!=EventType.Repaint||string.IsNullOrEmpty(text))return;
            var old=GUI.contentColor;GUI.contentColor=color??Ink;
            var style=Style(size,bold,align,wrap);
            checkLabel?.Invoke(r,text,style,wrap);
            GUI.Label(InkRect(r,text,size,align,wrap),text,style);
            GUI.contentColor=old;
        }
        public static bool Hover(Rect r) => GUI.enabled&&r.Contains(Event.current.mousePosition);
        public static void Tip(string message){if(!string.IsNullOrEmpty(message))tip=message;}
        internal static void StackCount(Rect r,string label,int size,Color color,TextAnchor align=TextAnchor.MiddleRight,bool bold=true){
            if(!Art.Classic){Text(r,label,size,color,align,bold);return;}
            if(Event.current.type!=EventType.Repaint||string.IsNullOrEmpty(label))return;
            Texture2D sheet=Art.Current.Raw("ui_ascii");
            int length=0;
            foreach(char c in label){
                if(c>127||c<32){sheet=null;break;}
                length+=c==','||c=='.'?3:6;
            }
            if(!sheet||length==0){
                ShadowText(r,label,size,Color.white,align,bold);
                return;
            }
            float px=Mathf.Min(size>=13?2f:1.75f,Mathf.Min(r.width/(length+1),r.height/8));
            float x=align==TextAnchor.MiddleLeft?r.x:align==TextAnchor.MiddleCenter?
                r.center.x-length*px*.5f:r.xMax-length*px;
            float y=r.center.y-4*px;
            var old=GUI.color;
            for(int pass=1;pass>=0;pass--){
                GUI.color=pass==0?Color.white:Hex("292929");
                float pos=x+px*pass;
                foreach(char ch in label){
                    int adv=ch==','||ch=='.'?3:6;
                    var uv=new Rect((ch%16)/16f,1-(ch/16+1)/16f,adv/128f,1f/16);
                    GUI.DrawTextureWithTexCoords(new Rect(pos,y+pass*px,adv*px,8*px),sheet,uv,true);
                    pos+=adv*px;
                }
            }
            GUI.color=old;
        }
        public static void DrawTip(){
            if(string.IsNullOrEmpty(tip)|| Event.current.type!=EventType.Repaint)return;
            var pos=Event.current.mousePosition;
            float width=Mathf.Clamp(Style(15).CalcSize(new GUIContent(tip)).x+28,70,410);
            float height=Style(15,false,TextAnchor.MiddleLeft,true).CalcHeight(new GUIContent(tip),width-24)+18;
            var r=new Rect(Mathf.Clamp(pos.x+16,5,1435-width),pos.y+height+25>810 ? pos.y-height-12 : pos.y+22,width,height);
            if(Art.Classic){Box(r,A(Hex("100010"),.97f));Border(new Rect(r.x+2,r.y+2,r.width-4,r.height-4),Hex("4b2685"),2);}else{Box(r,Bg); Border(r,Edge);}
            Text(new Rect(r.x+12,r.y+6,r.width-24,r.height-12),tip,15,Art.Classic?Color.white:Ink,TextAnchor.MiddleLeft,false,true);
        }
        public static bool Hit(Rect r,bool enabled=true) {
            bool prior=GUI.enabled; GUI.enabled=enabled&&prior;
            bool result=GUI.Button(r,GUIContent.none,GUIStyle.none);
            GUI.enabled=prior;
            if(result&&enabled)Sound();
            return result&&enabled;
        }
        public static bool Btn(Rect r,string text,bool primary=false,bool enabled=true,int size=16,string tip=null){
            bool hover=Hover(r);
            if(hover)Tip(tip);
            if(Art.Classic){
                bool down=hover&&enabled&&UnityEngine.Input.GetMouseButton(0);
                if(Event.current.type==EventType.Repaint){
                    string skin=primary?"active":"button";
                    var tex=Art.Local&&!Art.Current.Replaced("skin_"+skin)
                        ?Art.Current.Raw(!enabled?"ui_disabled":hover||primary?"ui_button_down":"ui_button"):null;
                    if(tex)Region(r,tex,0,0,tex.width,tex.height,3,Mathf.Min(1.9f,r.height/20));
                    else if(Art.Current.Replaced("skin_"+skin)){
                        Art.Current.Draw(r,skin);
                        if(hover)Border(r,Accent);
                    }else{
                        var highlight=hover||primary;
                        Color baseTint=!enabled?Hex("494949"):highlight?Hex("7379a5"):Hex("757575");
                        Box(r,baseTint);Border(r,Color.black,2);
                        var rim=new Rect(r.x+2,r.y+2,r.width-4,r.height-4);
                        Box(new Rect(rim.x,rim.y,rim.width,2),Color.Lerp(baseTint,Color.white,.43f));
                        Box(new Rect(rim.x,rim.y,2,rim.height),Color.Lerp(baseTint,Color.white,.43f));
                        Box(new Rect(rim.x,rim.yMax-3,rim.width,3),Color.Lerp(baseTint,Color.black,.46f));
                    }
                    if(primary){Box(new Rect(r.x+4,r.y+4,3,r.height-8),Hex("ffe891"));}
                    if(down)Box(r,A(Color.black,.27f));
                    if(down)r.y+=1;
                    ShadowText(r,text,size,!enabled?Hex("cccccc"):primary||hover?Hex("ffffa0"):Color.white,TextAnchor.MiddleCenter,primary);
                }
                return Hit(r,enabled);
            }
            if(enabled){
                Skin(r,primary?"active":"button");
                if(hover&&GUI.enabled){Box(r,A(primary?Accent:Blue,UnityEngine.Input.GetMouseButton(0)?.18f:.09f));Border(r,Accent);}
            }else{Box(r,A(Raised,.46f));Border(r,A(Edge,.44f));}
            Text(r,text,size,!enabled?A(Muted,.68f):primary?Accent:Ink,TextAnchor.MiddleCenter,primary);
            return Hit(r,enabled);
        }
        public static void Icon(Rect r,string id)=>Art.Current.Icon(r,id);
        public static string Number(Rect r,string value,string placeholder,int max)=>Input(r,value,placeholder,max,true);
        public static string Input(Rect r,string value,string placeholder="",int max=40,bool centered=false) {
            if(field==null) {
                field=new GUIStyle(Style(18));
                field.padding=new RectOffset(10,10,4,4);
                field.normal.textColor=field.focused.textColor=field.hover.textColor=field.active.textColor=Ink;
            }
            field.alignment=centered?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            // The two 87px survey limits accept seven digits. Keep room for
            // the full value and the caret. The field reserves an extra advance
            // at the right, and YaHei’s narrow 1 has a wider right bearing.
            int inset=centered?4:10;
            bool singleOne=centered && value=="1";
            field.padding.left=inset+(singleOne?2:0);
            field.padding.right=inset-(singleOne?2:centered?1:0);
            int up=Mathf.RoundToInt(BaselineShift(value??"",18));
            field.padding.top=4-up;field.padding.bottom=4+up;
            string name="fpText"+r.x+"."+r.y;
            bool focus=GUI.GetNameOfFocusedControl()==name;
            Skin(r,"well");Border(r,focus?Accent:Hover(r)?Muted:Edge);
            GUI.SetNextControlName(name);
            string result=GUI.TextField(r,value??"",max,field);
            if(result.Length==0&&!focus) Text(new Rect(r.x+inset,r.y,r.width-2*inset,r.height),placeholder,16,Muted,field.alignment);
            return result;
        }
        public static void Bar(Rect r,float ratio,Color? color=null){
            Box(r,A(Edge,.85f));Box(new Rect(r.x,r.y,r.width*Mathf.Clamp01(ratio),r.height),color??Accent);
        }
    }

    public sealed class WorkshopAudio {
        readonly Dictionary<string,AudioClip> sounds = new Dictionary<string,AudioClip>();
        readonly AudioSource main,ui,bed,heat,drill;
        public float volume=.55f;
        public float ambient=.3f;
        public WorkshopAudio(GameObject go) {
            foreach(var a in Resources.LoadAll<AudioClip>("SFX")) sounds[a.name]=a;
            main=go.AddComponent<AudioSource>(); ui=go.AddComponent<AudioSource>();
            bed=Loop(go,"power");heat=Loop(go,"heat");drill=Loop(go,"minerloop");
        }
        AudioSource Loop(GameObject go,string key){
            var s=go.AddComponent<AudioSource>();s.volume=0;
            s.loop=true; if(sounds.TryGetValue(key,out var c)) s.clip=c;
            return s;
        }
        public void Play(string id,float strength=1f) {
            if(volume<=0||!sounds.TryGetValue(id,out var clip))return;
            var s=id=="tap"?ui:main;
            s.pitch=1f+UnityEngine.Random.Range(-.044f,.044f);
            s.PlayOneShot(clip,volume*strength);
        }
        void Adjust(AudioSource s,float level){
            s.volume=Mathf.MoveTowards(s.volume,level*ambient*volume,Time.unscaledDeltaTime*.7f);
            if(!s.isPlaying && s.volume>.001f && s.clip)s.Play();
            if(s.isPlaying && s.volume==0)s.Stop();
        }
        public void Update(Factory f,float x,float z,bool on){
            float energy=0,fire=0,dig=0;
            if(on&&ambient>0&&f!=null) foreach(var m in f.machines){
                if(!m.online) continue;
                float w=Mathf.Clamp01(1f-(Mathf.Abs(x-m.x)+Mathf.Abs(z-m.z))/15f);
                if(m.id=="generator")energy=Mathf.Max(w,energy);
                if(m.active && m.id=="furnace")fire=Mathf.Max(w,fire);
                if(m.active && m.id=="miner")dig=Mathf.Max(w,dig);
            }
            Adjust(bed,energy*.45f);Adjust(heat,fire*.33f);Adjust(drill,dig*.22f);
        }
    }
}
