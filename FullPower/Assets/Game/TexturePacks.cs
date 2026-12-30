using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object=UnityEngine.Object;

namespace FullPower {
    [Serializable]
    internal sealed class PackSpec {
        public string name,description,ink,muted,bg,panel,raised,edge,accent,gold,red,blue,grass,leaves,water,wire;
    }

    // The save game knows nothing about the pack. The small per-pack cache lets the
    // picker show all three actual materials at once, without touching the world.
    internal sealed class TexturePack {
        internal const string DefaultId="factory",ClassicId="classic",GeminiId="gemini";
        internal readonly string id,name,description;
        internal readonly bool classic,gemini;
        internal readonly Color ink,muted,bg,panel,raised,edge,accent,gold,red,blue,grass,leaves,water,wire;
        readonly Dictionary<string,Texture2D> cache=new Dictionary<string,Texture2D>(StringComparer.Ordinal);
        readonly Dictionary<Texture2D,(Vector2 offset,float width)> spriteBounds=new Dictionary<Texture2D,(Vector2,float)>();
        readonly Dictionary<string,GUIStyle> skins=new Dictionary<string,GUIStyle>();
        readonly HashSet<string> custom=new HashSet<string>(StringComparer.Ordinal);
        internal string DirectoryName {get; private set;}
        readonly HashSet<string> invalid=new HashSet<string>(StringComparer.Ordinal);
        internal bool Invalid(string key)=>invalid.Contains(key);
        internal int Ignored=>invalid.Count;
        internal int CustomCount=>custom.Count;
        internal bool Replaced(string key)=>custom.Contains(key);
        readonly HashSet<string> fromDisk=new HashSet<string>(StringComparer.Ordinal);
        internal bool LocalTile(string key)=>fromDisk.Contains(key);

        internal TexturePack(string key,PackSpec spec){
            id=key;classic=id==ClassicId;gemini=id==GeminiId;
            name=spec.name;description=spec.description;
            ink=UI.Hex(spec.ink);muted=UI.Hex(spec.muted);bg=UI.Hex(spec.bg);panel=UI.Hex(spec.panel);
            raised=UI.Hex(spec.raised);edge=UI.Hex(spec.edge);accent=UI.Hex(spec.accent);
            gold=UI.Hex(spec.gold);red=UI.Hex(spec.red);blue=UI.Hex(spec.blue);
            grass=UI.Hex(spec.grass);leaves=UI.Hex(spec.leaves);water=UI.Hex(spec.water);wire=UI.Hex(spec.wire);
        }
        internal void Reset(string root,bool allowFiles){
            foreach(var texture in cache.Values)if(texture)Object.Destroy(texture);
            skins.Clear();spriteBounds.Clear();cache.Clear();custom.Clear();invalid.Clear();fromDisk.Clear();
            DirectoryName=Path.Combine(root,id);
            if(!allowFiles||!Directory.Exists(DirectoryName))return;
            // Read by known ID only. Never execute pack scripts, load bundles or
            // traverse arbitrary folder trees. Malformed images affect one ID only.
            foreach(var item in Resources.LoadAll<TextAsset>("MCAE")){
                string path=Path.Combine(DirectoryName,item.name+".png");
                if(!File.Exists(path))continue;
                try{
                    var file=new FileInfo(path);
                    if(file.Length>524288||file.Length<44)throw new InvalidDataException();
                    byte[] data=File.ReadAllBytes(path);
                    if(!PngAllowed(item.name,data))throw new InvalidDataException();
                    var tex=Decode(data,item.name,false);
                    if(!tex)throw new InvalidDataException();
                    custom.Add(item.name);cache.Add(item.name,tex);
                }catch(Exception){invalid.Add(item.name);Debug.LogWarning("跳过未能读取的自定义材质 "+id+"/"+item.name);}
            }
        }
        // Reject truncated or damaged image chunks before handing a PNG to
        // Unity. A single broken replacement can then fall back quietly.
        static readonly uint[] crcTable=MakeTable();
        static uint[] MakeTable(){
            var table=new uint[256];
            for(uint i=0;i<table.Length;i++){
                uint n=i;
                for(int k=0;k<8;k++)n=(n&1)==0?n>>1:(n>>1)^0xedb88320u;
                table[i]=n;
            }
            return table;
        }
        static int Word(byte[] b,int i)=>b[i]<<24|b[i+1]<<16|b[i+2]<<8|b[i+3];
        internal static bool PngAllowed(string key,byte[] bytes){
            if(bytes==null||bytes.Length<44||bytes.Length>524288||Word(bytes,0)!=unchecked((int)0x89504e47)
                ||Word(bytes,4)!=0x0d0a1a0a||Word(bytes,8)!=13||Word(bytes,12)!=0x49484452)return false;
            int w=Word(bytes,16);
            if(Word(bytes,20)!=w||!(w==16||w==32||w==64||w==128))return false;
            if(key.StartsWith("skin_",StringComparison.Ordinal)&&w!=32)return false;
            bool payload=false;
            for(int pos=8;pos<=bytes.Length-12;){
                int n=Word(bytes,pos),kind=Word(bytes,pos+4);
                if(n<0||n>bytes.Length-pos-12||pos!=8&&kind==0x49484452)return false;
                int end=pos+8+n;
                uint crc=0xffffffffu;
                for(int j=pos+4;j<end;j++)crc=crcTable[(byte)(crc^bytes[j])]^(crc>>8);
                if(unchecked((uint)Word(bytes,end))!=~crc)return false;
                if(kind==0x49444154&&n>0)payload=true;
                if(kind==0x49454e44)return n==0&&payload&&end+4==bytes.Length;
                pos=end+4;
            }
            return false;
        }
        static Texture2D Decode(byte[] data,string key,bool animated){
            var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
            try{
                if(!t.LoadImage(data,false)){Object.Destroy(t);return null;}
                if(animated&&t.height>t.width){
                    int w=t.width;
                    var tile=new Texture2D(w,w,TextureFormat.RGBA32,false);
                    tile.SetPixels(t.GetPixels(0,t.height-w,w,w));
                    tile.Apply(false);Object.Destroy(t);t=tile;
                }
                t.name=key;t.filterMode=FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;
                return t;
            }catch{Object.Destroy(t);throw;}
        }
        internal Texture2D Tile(string key){
            if(string.IsNullOrEmpty(key))return Texture2D.whiteTexture;
            var t=Raw(key);
            if(t)return t;
            string fallback=Catalog.Tech(key)?.icon;
            if(!string.IsNullOrEmpty(fallback)&&fallback!=key)t=Raw(fallback);
            if(!t&&key!="stone")t=Raw("stone");
            return t?t:Texture2D.whiteTexture;
        }
        internal Texture2D Raw(string key){
            if(cache.TryGetValue(key,out var t))return t;
            if(classic&&key.StartsWith("skin_",StringComparison.Ordinal))
                t=ClassicPixels.Frame(key);
            var source=t?null:Resources.Load<TextAsset>((classic?"ClassicLocal/":gemini?"Styles/Gemini/Tiles/":"Pixels/")+key);
            if(!source&&!t&&classic)source=Resources.Load<TextAsset>("Pixels/"+key);
            if(source&&!gemini)fromDisk.Add(key);
            if(!source&&!t&&classic)t=ClassicPixels.Block(key);
            if(!source&&!t)source=Resources.Load<TextAsset>("MCAE/"+key);
            if(source)t=Decode(source.bytes,key,!key.StartsWith("ui_",StringComparison.Ordinal));
            if(t&&classic&&fromDisk.Contains(key)&&(key=="tungsten_ore"||key=="tungsten_ingot"))
                ClassicPixels.Tungsten(t,key=="tungsten_ore"?Raw("stone"):null);
            cache[key]=t;
            return t;
        }
        internal void Draw(Rect r,string type){
            if(Event.current.type!=EventType.Repaint||r.width<12||r.height<12)return;
            if(!skins.TryGetValue(type,out var gui)){
                bool vanilla=type.StartsWith("ui_",StringComparison.Ordinal);
                var t=Raw(vanilla?type:"skin_"+type);
                if(!t)return;
                int edgeSize=vanilla?2:5;
                gui=new GUIStyle{border=new RectOffset(edgeSize,edgeSize,edgeSize,edgeSize)};
                gui.normal.background=t;
                skins[type]=gui;
            }
            gui.Draw(r,GUIContent.none,false,false,false,false);
        }
        // Centre only the ink in an icon. Preserve the resolution, relative size
        // and silhouette. Atlas UVs for the same block in the world never change.
        (Vector2 offset,float width) SpriteBounds(Texture2D tile){
            if(spriteBounds.TryGetValue(tile,out var bounds))return bounds;
            int w=tile.width,h=tile.height,x0=w,y0=h,x1=-1,y1=-1;
            if(tile.isReadable){
                var pixels=tile.GetPixels32();
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    if(pixels[y*w+x].a<64)continue;
                    if(x<x0)x0=x;if(x>x1)x1=x;if(y<y0)y0=y;if(y>y1)y1=y;
                }
            }
            // Unity reads pixel rows from the bottom up. IMGUI's y grows down.
            float side=Mathf.Max(w,h);
            bounds=x1<0 ? (Vector2.zero,1f) : (new Vector2(w-x0-x1-1,y0+y1+1-h)*(.5f/side),(x1-x0+1)/side);
            spriteBounds[tile]=bounds;
            return bounds;
        }
        bool Composite(string key)=>!gemini&&!Replaced(key)&&(key=="terminal"||key=="assembler"||key=="molecular_assembler");
        internal float VisibleWidth(string key,float side){
            return (Composite(key)?1:SpriteBounds(Tile(key)).width)*side;
        }
        void DrawIcon(Rect area,Texture2D tile,bool composite=false){
            if(!composite)area.position+=SpriteBounds(tile).offset*Mathf.Min(area.width,area.height);
            GUI.DrawTexture(area,tile,ScaleMode.ScaleToFit,true);
        }
        internal void Icon(Rect r,string key){
            if(Event.current.type!=EventType.Repaint||string.IsNullOrEmpty(key))return;
            var old=GUI.color;
            if(key=="leaves"&&!gemini&&!Replaced(key))GUI.color=classic?leaves:UI.Hex("85c965");
            bool composite=Composite(key);
            if(composite){
                if(key=="terminal")DrawIcon(r,Tile("drive_side"),true);
                else{
                    DrawIcon(r,Tile("fluix_block"),true);
                    DrawIcon(UI.AtCenter(r,r.width*.56f,r.height*.56f),Tile("material_logic_processor"));
                }
            }
            DrawIcon(r,Tile(key),composite);
            GUI.color=old;
        }
    }

    public static class Art {
        internal static readonly TexturePack FactoryPack=new TexturePack(TexturePack.DefaultId,new PackSpec{
            name="能量全满",description="原有的青绿灯带与深蓝钢架，保留立体设备和动态机械结构。",
            ink="edf6f7",muted="a1b7c4",bg="0e1921",panel="18252f",raised="253744",edge="374f60",
            accent="59e7c4",gold="ffca70",red="ff8d7e",blue="73b8ff",grass="75a363",leaves="85c965",water="336b96",wire="59e7c4"
        });
        internal static readonly TexturePack ClassicPack=new TexturePack(TexturePack.ClassicId,new PackSpec{
            name="经典方块",description="灰底机器和方块机壳，浅灰容器、内凹物品格与九格快捷栏。",
            ink="222222",muted="3d4147",bg="c6c6c6",panel="c6c6c6",raised="b4b4b4",edge="575757",
            accent="144e79",gold="734400",red="91241b",blue="143a86",grass="90c760",leaves="65aa45",water="3f76e4",wire="bc6232"
        });
        internal static TexturePack GeminiPack {get; private set;}
        internal static TexturePack[] All {get; private set;}
        internal static TexturePack Current {get; private set;}=FactoryPack;
        internal static string Root {get; private set;}
        internal static bool Classic=>Current.classic;
        internal static bool Gemini=>Current.gemini;
        internal static bool Local {get; private set;}
        internal static void Initialize(string root,bool overlays){
            if(All==null){
                var json=Resources.Load<TextAsset>("Styles/Gemini/theme");
                if(json==null)throw new InvalidDataException("缺少星穹曜石的配色文件");
                GeminiPack=new TexturePack(TexturePack.GeminiId,JsonUtility.FromJson<PackSpec>(json.text));
                All=new[]{FactoryPack,ClassicPack,GeminiPack};
                Local=Resources.Load<TextAsset>("ClassicLocal/ui_hotbar")!=null;
            }
            Root=Path.Combine(root,"TexturePacks");
            foreach(var pack in All)pack.Reset(Root,overlays);
        }
        internal static TexturePack Find(string key){
            if(key==TexturePack.ClassicId)return ClassicPack;
            if(key==TexturePack.GeminiId&&GeminiPack!=null)return GeminiPack;
            return FactoryPack;
        }
        internal static void Use(TexturePack pack){
            Current=pack;
            UI.ResetSkin();
        }
        public static Texture2D Get(string key)=>Current.Tile(key);
    }
}
