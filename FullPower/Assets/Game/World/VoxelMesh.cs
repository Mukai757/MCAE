using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FullPower
{
    // The outer 16 pixels of every 64 px tile are extended edge colours. At
    // far zoom this prevents mipmap sampling from bleeding into the next tile.
    internal sealed class TileAtlas : IDisposable
    {
        public readonly Material material;
        Texture2D texture;
        readonly Dictionary<string,Rect> tiles = new Dictionary<string,Rect>(StringComparer.Ordinal);
        public Rect solid {get; private set;}
        static readonly string[] ids = {
            "", "grass_block_top","grass_block_side","dirt","stone","sand","gravel","bedrock",
            "water_still","oak_log","oak_log_top","oak_leaves","iron_ore","copper_ore","quartz_ore","coal_ore",
            "tin_ore","nickel_ore","silver_ore","platinum_ore","gold_ore","redstone_ore","iron_block","smooth_stone",
            "furnace_side","furnace_top","furnace_front","blast_furnace_front","cut_copper","dark_oak_planks","obsidian","drive_top",
            "drive_side","drive_front","molecular_assembler","controller","controller_powered","energy_cell","energy_acceptor","fluix_block",
            "interface","inscriber","miner","generator","furnace","assembler","terminal","cable",
            "cpu","grass","leaves","water","log","cable_skin","generator_top","miner_top",
            "channel","energy_cell7","quantum_link","crafting_table_top","crafting_table_front","glowstone",
            "material_calculation_processor","material_logic_processor","storage_cell_64k","redstone_block","chest_face",
            "machine_shell","wooden_side","generator_idle","miner_idle","furnace_idle","kiln_lit"
        };

        public TileAtlas()
        {
            var shader=Resources.Load<Shader>("FoundryVoxel");
            if(shader==null)throw new InvalidOperationException("缺少渲染资源 FoundryVoxel");
            material=new Material(shader){name="World • atlas material"};
            Refresh();
        }
        public void Refresh()
        {
            var names=new List<string>(ids);
            // All styles keep exactly the same atlas addresses, including local
            // variants. The underlying world, orders and power graph stay alive.
            var previous=texture;
            tiles.Clear();
            foreach(var item in Catalog.Items)if(!names.Contains(item.id))names.Add(item.id);
            int width=16;
            while(width*width<names.Count)width*=2;
            int n=64*width;
            texture=new Texture2D(n,n,TextureFormat.RGBA32,true,false) {
                name="World • tiles",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,mipMapBias=-0.25f
            };
            var data=new Color32[n*n];
            for(int i=0;i<names.Count;i++)
            {
                string id=names[i];
                Texture2D src=i==0? null:Art.Get(id);
                Color32[] pix=src!=null?src.GetPixels32():null;
                int w=src==null?1:src.width;
                int h=src==null?1:src.height;
                int x0=(i%width)*64,y0=(i/width)*64;
                bool tintNature=!Art.Gemini&&!Art.Current.Replaced(id);
                Color32 backing=Art.Gemini?(Color32)Art.Current.panel:
                    Art.Classic?new Color32(162,164,166,255):new Color32(60,75,86,255);
                for(int y=0;y<64;y++)
                {
                    int t=Mathf.Clamp(y-16,0,31)*Math.Min(w,h)/32+Math.Max(0,h-w);
                    for(int x=0;x<64;x++)
                    {
                        int u=Mathf.Clamp(x-16,0,31)*w/32;
                        Color32 pixel=pix==null?new Color32(255,255,255,255):pix[t*w+u];
                        // Leaves and water are viewed as solid terrain even
                        // when the corresponding source sprite has cutouts.
                        if(tintNature&&id=="water_still")
                        {
                            int light=164+pixel.g/3;
                            pixel=new Color32((byte)light,(byte)light,(byte)light,255);
                        }
                        else if(tintNature&&id=="oak_leaves")
                        {
                            byte tone=(byte)(pixel.a<96?75:55+pixel.g*3/4);
                            pixel=new Color32(tone,tone,tone,255);
                        }
                        else if(tintNature&&id=="grass_block_top")
                        {
                            byte tone=(byte)(93+pixel.g*5/8);
                            pixel=new Color32(tone,tone,tone,255);
                        }
                        else if(pixel.a<70)pixel=backing;
                        else pixel.a=255;
                        data[(y0+y)*n+x0+x]=pixel;
                    }
                }
                tiles.Add(id,new Rect((x0+16.06f)/n,(y0+16.06f)/n,31.88f/n,31.88f/n));
            }
            solid=tiles[""];
            texture.SetPixels32(data);
            texture.Apply(true,true);
            material.mainTexture=texture;
            material.SetColor("_FogTint",Art.Gemini?new Color(.18f,.12f,.24f):Art.Classic?new Color(.28f,.29f,.31f):new Color(.119f,.194f,.253f));
            if(previous)Object.Destroy(previous);
        }
        public Rect this[string id] => id!=null && tiles.TryGetValue(id,out Rect r)?r:tiles["stone"];
        public void Dispose(){ Object.Destroy(material); Object.Destroy(texture); }
    }

    internal sealed class DrawBatch : IDisposable
    {
        public readonly Mesh mesh;
        readonly GameObject obj;
        readonly MeshRenderer renderer;
        public bool Visible { get=>renderer.enabled; set=>renderer.enabled=value; }
        public DrawBatch(Transform root,TileAtlas atlas,string name,bool dynamic=false)
        {
            obj=new GameObject(name);
            obj.transform.SetParent(root,false);
            mesh=new Mesh(){name=name};
            if(dynamic) mesh.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=atlas.material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }

        public void Dispose(){ Object.Destroy(mesh); Object.Destroy(obj); }
    }

    internal sealed class VoxelMesh
    {
        readonly List<Vector3> pos=new List<Vector3>(4096);
        readonly List<Vector2> uv=new List<Vector2>(4096);
        readonly List<Vector2> effects=new List<Vector2>(4096);
        readonly List<Color32> colors=new List<Color32>(4096);
        readonly List<int> indices=new List<int>(6144);
        public readonly TileAtlas atlas;
        public VoxelMesh(TileAtlas atlas){this.atlas=atlas;}
        public int Count=>pos.Count;

        public void Commit(DrawBatch batch)
        {
            var mesh=batch.mesh;
            mesh.Clear(false);
            batch.Visible=pos.Count!=0;
            if(pos.Count==0) return;
            var format=pos.Count>65530?IndexFormat.UInt32:IndexFormat.UInt16;
            if(mesh.indexFormat!=format) mesh.indexFormat=format;
            mesh.SetVertices(pos);
            mesh.SetUVs(0,uv);
            mesh.SetUVs(1,effects);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0,true);
            Clear();
        }
        public void Clear()
        {
            pos.Clear();uv.Clear();effects.Clear();colors.Clear();indices.Clear();
        }

        // Clockwise LL, UL, UR, LR. effects.x is 0 on solids, 1 surveyed top,
        // 2 animated water, 3 active emitters.
        public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Rect r,Color col,float fx=0)
        {
            int n=pos.Count;
            pos.Add(a);pos.Add(b);pos.Add(c);pos.Add(d);
            Color32 t=col;
            colors.Add(t);colors.Add(t);colors.Add(t);colors.Add(t);
            uv.Add(new Vector2(r.xMin,r.yMin));uv.Add(new Vector2(r.xMin,r.yMax));
            uv.Add(new Vector2(r.xMax,r.yMax));uv.Add(new Vector2(r.xMax,r.yMin));
            Vector2 k=new Vector2(fx,0);
            effects.Add(k);effects.Add(k);effects.Add(k);effects.Add(k);
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);
            indices.Add(n+2);indices.Add(n+3);indices.Add(n);
        }
        public void LastTints(Color a,Color b,Color c,Color d)
        {
            int n=colors.Count-4;
            colors[n]=a;colors[n+1]=b;colors[n+2]=c;colors[n+3]=d;
        }
        public void TurnTile(int rotations)
        {
            int n=uv.Count-4;
            for(int i=0;i<(rotations&3);i++)
            {
                Vector2 origin=uv[n];
                uv[n]=uv[n+1];uv[n+1]=uv[n+2];uv[n+2]=uv[n+3];uv[n+3]=origin;
            }
        }
        public void Top(float x,float y,float z,float w,float d,Rect tile,Color tint,float fx=0)
        {
            Face(new Vector3(x,y,z),new Vector3(x,y,z+d),new Vector3(x+w,y,z+d),new Vector3(x+w,y,z),tile,tint,fx);
        }
        public void Flat(float x,float y,float z,float w,float d,Color tint,float fx=0)
        {
            Top(x,y,z,w,d,atlas.solid,tint,fx);
        }
        public void Bottom(float x,float y,float z,float w,float d,Rect tile,Color tint)
        {
            Face(new Vector3(x,y,z),new Vector3(x+w,y,z),new Vector3(x+w,y,z+d),new Vector3(x,y,z+d),tile,tint);
        }
        public void Front(float x,float y,float z,float w,float h,Rect tile,Color tint,float fx=0)
        {
            Face(new Vector3(x,y,z),new Vector3(x,y+h,z),new Vector3(x+w,y+h,z),new Vector3(x+w,y,z),tile,tint,fx);
        }
        public void Back(float x,float y,float z,float w,float h,Rect tile,Color tint)
        {
            Face(new Vector3(x+w,y,z),new Vector3(x+w,y+h,z),new Vector3(x,y+h,z),new Vector3(x,y,z),tile,tint);
        }
        public void Left(float x,float y,float z,float d,float h,Rect tile,Color tint)
        {
            Face(new Vector3(x,y,z+d),new Vector3(x,y+h,z+d),new Vector3(x,y+h,z),new Vector3(x,y,z),tile,tint);
        }
        public void Right(float x,float y,float z,float d,float h,Rect tile,Color tint)
        {
            Face(new Vector3(x,y,z),new Vector3(x,y+h,z),new Vector3(x,y+h,z+d),new Vector3(x,y,z+d),tile,tint);
        }
        public void Box(float x,float y,float z,float w,float h,float d,Color c,string id="",float fx=0)
        {
            if(w<=0 || h<=0 || d<=0)return;
            Rect t=id.Length==0?atlas.solid:atlas[id];
            Top(x,y+h,z,w,d,t,c,fx);
            Front(x,y,z,w,h,t,c*.83f,fx);
            Left(x,y,z,d,h,t,c*.85f);
            Right(x+w,y,z,d,h,t,c*.6f);
            Back(x,y,z+d,w,h,t,c*.61f);
            Bottom(x,y,z,w,d,t,c*.39f);
        }
        public void Rim(float x,float y,float z,float w,float d,float thick, Color color,float fx=0)
        {
            Flat(x,y,z,w,thick,color,fx);
            Flat(x,y,z+d-thick,w,thick,color,fx);
            Flat(x,y,z+thick,thick,d-thick*2,color,fx);
            Flat(x+w-thick,y,z+thick,thick,d-thick*2,color,fx);
        }
        public void RotateY(int first,int quadrant,Vector3 pivot)
        {
            int q=quadrant&3;
            if(q==0)return;
            for(int i=first;i<pos.Count;i++)
            {
                var p=pos[i]-pivot;
                if(q==1)pos[i]=new Vector3(p.z,p.y,-p.x)+pivot;
                if(q==2)pos[i]=new Vector3(-p.x,p.y,-p.z)+pivot;
                if(q==3)pos[i]=new Vector3(-p.z,p.y,p.x)+pivot;
            }
        }
        public void Tint(int first,Color color,float blend)
        {
            for(int i=first;i<colors.Count;i++)colors[i]=Color.Lerp(colors[i],color,blend);
        }
    }
}
