using System;
using System.Collections.Generic;
using UnityEngine;

namespace FullPower {
    public static class Art {
        static readonly Dictionary<string,Texture2D> textures = new Dictionary<string,Texture2D>();
        public static Texture2D Get(string id) {
            if(string.IsNullOrEmpty(id)) return Texture2D.whiteTexture;
            if(textures.TryGetValue(id,out var tex)) return tex;
            var bytes=Resources.Load<TextAsset>("Pixels/"+id)??Resources.Load<TextAsset>("MCAE/"+id);
            if(!bytes) {
                if(id=="stone") return Texture2D.whiteTexture;
                var tech=Catalog.Tech(id);
                return textures[id]=Get(tech==null || tech.icon==id ? "stone":tech.icon);
            }
            tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
            tex.LoadImage(bytes.bytes,false);
            if(tex.height>tex.width) {
                int w=tex.width;
                var frame=new Texture2D(w,w,TextureFormat.RGBA32,false);
                frame.SetPixels(tex.GetPixels(0,tex.height-w,w,w));
                frame.Apply(false);
                UnityEngine.Object.Destroy(tex);
                tex=frame;
            }
            tex.name=id;
            tex.filterMode=FilterMode.Point;
            tex.wrapMode=TextureWrapMode.Clamp;
            return textures[id]=tex;
        }
    }
    public static class UI {
        public static readonly Color Ink=Hex("edf6f7"),Muted=Hex("a1b7c4"),Bg=Hex("0e1921"),Panel=Hex("18252f"),
            Raised=Hex("253744"),Edge=Hex("374f60"),Accent=Hex("59e7c4"),Gold=Hex("ffca70"),Red=Hex("ff8d7e"),Blue=Hex("73b8ff");
        public static Color Hex(string hex) {
            return ColorUtility.TryParseHtmlString(hex.StartsWith("#")?hex:"#"+hex,out var c)?c:Color.white;
        }
        public static Color A(Color c,float alpha){c.a=alpha;return c;}
        static readonly Dictionary<int,GUIStyle> formats=new Dictionary<int,GUIStyle>();
        static GUIStyle field;
        static Font font;
        public static string tip;
        public static Action click;
        public static void Sound(){click?.Invoke();}
        public static void Begin(){
            if(!font) {
                font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","DengXian","SimHei","Arial"},18);
                formats.Clear();field=null;
            }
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
        static readonly Dictionary<string,GUIStyle> skins=new Dictionary<string,GUIStyle>();
        public static void Skin(Rect r,string name){
            if(Event.current.type!=EventType.Repaint||r.width<12||r.height<12)return;
            if(!skins.TryGetValue(name,out var style)){
                style=new GUIStyle{border=new RectOffset(5,5,5,5)};
                style.normal.background=Art.Get("skin_"+name);
                skins[name]=style;
            }
            style.Draw(r,GUIContent.none,false,false,false,false);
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
            GUI.Label(r,text,Style(size,bold,align,wrap));
            GUI.contentColor=old;
        }
        public static bool Hover(Rect r) => GUI.enabled&&r.Contains(Event.current.mousePosition);
        public static void Tip(string message){if(!string.IsNullOrEmpty(message))tip=message;}
        public static void DrawTip(){
            if(string.IsNullOrEmpty(tip)|| Event.current.type!=EventType.Repaint)return;
            var pos=Event.current.mousePosition;
            float width=Mathf.Clamp(Style(15).CalcSize(new GUIContent(tip)).x+28,70,410);
            float height=Style(15,false,TextAnchor.MiddleLeft,true).CalcHeight(new GUIContent(tip),width-24)+18;
            var r=new Rect(Mathf.Clamp(pos.x+16,5,1435-width),pos.y+height+25>810 ? pos.y-height-12 : pos.y+22,width,height);
            Box(r,Bg); Border(r,Edge);Text(new Rect(r.x+12,r.y+6,r.width-24,r.height-12),tip,15,Ink,TextAnchor.MiddleLeft,false,true);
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
            Color bg=primary?Accent:Raised;
            if(hover && enabled) bg=Color.Lerp(bg,primary?Color.white:Edge,.44f);
            if(hover && enabled && UnityEngine.Input.GetMouseButton(0))bg=Color.Lerp(bg,Bg,.15f);
            if(enabled){
                Skin(r,primary?"active":"button");
                if(hover&&GUI.enabled){Box(r,A(primary?Accent:Blue,UnityEngine.Input.GetMouseButton(0)?.18f:.09f));Border(r,Accent);}
            }else{Box(r,A(Raised,.46f));Border(r,A(Edge,.44f));}
            Text(r,text,size,!enabled?A(Muted,.68f):primary?Accent:Ink,TextAnchor.MiddleCenter,primary);
            return Hit(r,enabled);
        }
        public static void Icon(Rect r,string id) {
            if(Event.current.type!=EventType.Repaint||string.IsNullOrEmpty(id))return;
            var c=GUI.color;
            if(id=="leaves")GUI.color=Hex("85c965");
            if(id=="terminal")GUI.DrawTexture(r,Art.Get("drive_side"),ScaleMode.ScaleToFit,true);
            if(id=="assembler"||id=="molecular_assembler"){
                GUI.DrawTexture(r,Art.Get("fluix_block"),ScaleMode.ScaleToFit,true);
                GUI.DrawTexture(new Rect(r.x+r.width*.22f,r.y+r.height*.22f,r.width*.56f,r.height*.56f),Art.Get("material_logic_processor"),ScaleMode.ScaleToFit,true);
            }
            GUI.DrawTexture(r,Art.Get(id),ScaleMode.ScaleToFit,true);
            GUI.color=c;
        }
        public static string Input(Rect r,string value,string placeholder="",int max=40) {
            if(field==null) {
                field=new GUIStyle(Style(18));
                field.padding=new RectOffset(10,10,4,4);
            }
            string name="fpText"+r.x+"."+r.y;
            bool focus=GUI.GetNameOfFocusedControl()==name;
            Skin(r,"well");Border(r,focus?Accent:Hover(r)?Muted:Edge);
            GUI.SetNextControlName(name);
            string result=GUI.TextField(r,value??"",max,field);
            if(result.Length==0&&!focus) Text(new Rect(r.x+10,r.y,r.width-20,r.height),placeholder,16,Muted);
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
