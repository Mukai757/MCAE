using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FullPower
{
    // Rendering has no ownership of production. Even a section cut or unloading
    // every page cannot stop a machine or change the contents of a world.
    public sealed class WorldView : IDisposable
    {
        public bool Grid { get; set; }=true;
        public bool OreScan { get; set; }
        public float TimeScale { get; set; }=1;
        public float FocusY { get; set; }=65;
        public int VisibleChunks=>side?0:chunks.Count;
        readonly Camera camera;
        readonly Factory factory;
        readonly GameObject root;
        readonly VoxelTerrain terrain;
        readonly VoxelMesh mesh;
        readonly WorldSurface surface;
        readonly TileAtlas atlas;
        readonly DrawBatch section,selection;
        readonly PlantRenderer plant;
        readonly Dictionary<Vector2Int,DrawBatch> chunks=new Dictionary<Vector2Int,DrawBatch>();
        readonly Stack<DrawBatch> idle=new Stack<DrawBatch>();
        readonly List<Vector2Int> released=new List<Vector2Int>();
        readonly HashSet<Vector2Int> stale=new HashSet<Vector2Int>();
        readonly List<BlockEdit> edits;
        const int SectionDepth=96;
        static readonly int GridId=Shader.PropertyToID("_Grid");
        static readonly int ClockId=Shader.PropertyToID("_Clock");
        static readonly int SectionId=Shader.PropertyToID("_SectionZ");
        bool side,sectionDirty=true,oldScan,disposed;
        int ceiling=255,slice,sectionX,sectionEnd,sectionY,sectionTop,highestEdit;
        float simClock;
        Vector3Int lastPreview;
        string lastId;
        int lastAngle,lastRevision;
        bool lastValid;

        public WorldView(Camera camera,int seed,List<BlockEdit> edits,Factory factory)
        {
            this.camera=camera; this.factory=factory;
            this.edits=edits??new List<BlockEdit>();
            foreach(var e in this.edits)if(e!=null)highestEdit=Math.Max(highestEdit,e.y);
            terrain=new VoxelTerrain(seed,this.edits,factory);
            root=new GameObject("全满 • 世界");
            atlas=new TileAtlas();
            mesh=new VoxelMesh(atlas);
            surface=new WorldSurface(terrain,mesh);
            section=new DrawBatch(root.transform,atlas,"纵向剖面",true);
            selection=new DrawBatch(root.transform,atlas,"建造预览",true);
            plant=new PlantRenderer(root.transform,mesh,factory);
            camera.orthographic=true;
            camera.nearClipPlane=.1f;
            camera.farClipPlane=1180f;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.allowHDR=false;
            camera.allowMSAA=false;
            camera.useOcclusionCulling=false;
            factory.OreChanged+=RefreshSeam;
        }

        internal static Texture2D PreviewLine(){
            const int width=448,height=134,layer=30;
            var line=new Factory();line.Initialize(true);
            string[] ids={"miner","generator","cable","furnace","assembler","terminal","cpu"};
            for(int i=0;i<ids.Length;i++)line.Place(ids[i],i-3,65,0,0,i==0?"iron_ore":"");
            for(int i=0;i<35;i++)line.Tick();

            var go=new GameObject("材质预览");
            var cam=go.AddComponent<Camera>();
            cam.enabled=false;cam.cullingMask=1<<layer;
            RenderTexture old=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
            cam.targetTexture=rt;
            try{
                using(var v=new WorldView(cam,3377,new List<BlockEdit>(),line)){
                    v.Grid=false;v.TimeScale=0;v.FocusY=65.45f;
                    v.Frame(.5f,.5f,2.5f,57,255,false,0);
                    cam.orthographicSize=1.13f;
                    foreach(var tr in v.root.GetComponentsInChildren<Transform>(true))tr.gameObject.layer=layer;
                    cam.Render();
                    RenderTexture.active=rt;
                    var tex=new Texture2D(width,height,TextureFormat.RGB24,false){
                        name="风格 / "+Art.Current.name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
                    };
                    tex.ReadPixels(new Rect(0,0,width,height),0,0,false);
                    tex.Apply(false,true);
                    return tex;
                }
            }finally{
                cam.targetTexture=null;RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(rt);Object.Destroy(go);
            }
        }

        public void RefreshArt(){
            if(disposed)return;
            atlas.Refresh();
            plant.ChangeStyle();
            foreach(var pos in chunks.Keys)stale.Add(pos);
            sectionDirty=true;lastId=null;selection.Visible=false;
        }

        void RefreshSeam(OreBody b)
        {
            if(b==null)
            {
                foreach(var page in chunks.Keys)stale.Add(page);
                sectionDirty=true;
                return;
            }
            // Ore/stone swaps leave neighbouring faces and occlusion intact.
            // Remote satellite passes need not rebuild local terrain.
            if(side)
            {
                if(b.x+b.rx>=sectionX&&b.x-b.rx<=sectionEnd&&b.z+b.rz>=slice&&b.z-b.rz<slice+SectionDepth&&
                    b.y>=sectionY&&b.y-b.depth<sectionTop)sectionDirty=true;
                return;
            }
            if(b.y-b.depth>=ceiling)return;
            for(int x=(b.x-b.rx)>>4;x<=(b.x+b.rx)>>4;x++)
            for(int z=(b.z-b.rz)>>4;z<=(b.z+b.rz)>>4;z++)
            {
                var key=new Vector2Int(x,z);
                if(chunks.ContainsKey(key))stale.Add(key);
            }
        }

        public string Get(int x,int y,int z)=>terrain.Get(x,y,z);
        public string CanExcavate(int x,int y,int z,bool allowOre)=>terrain.CanExcavate(x,y,z,allowOre);
        public bool Rich(int x,int y,int z)=>y>=1&&y<=32&&VoxelTerrain.IsOre(Get(x,y,z))&&terrain.Untouched(x,y,z)
            &&(!factory.ModernGeology||factory.OreAt(x,y,z)?.Rich==true);
        public int Top(int x,int z,int ceiling)=>terrain.Top(x,z,ceiling);
        public void Set(int x,int y,int z,string id)
        {
            if(y<=0||y>255)return;
            terrain.Set(x,y,z,id);
            highestEdit=Math.Max(highestEdit,y);
            sectionDirty=true;
            for(int a=(x-1)>>4;a<=(x+1)>>4;a++)for(int b=(z-1)>>4;b<=(z+1)>>4;b++)
                stale.Add(new Vector2Int(a,b));
        }
        public void Frame(float cx,float cz,float zoom,float angle,int ceiling,bool side,int sliceZ)
        {
            if(disposed)return;
            angle=Mathf.Clamp(angle,35f,90f);
            ceiling=Mathf.Clamp(ceiling,0,255);
            zoom=Mathf.Clamp(zoom,2,50);
            bool modeChange=side!=this.side;
            int hardCeiling=Math.Max(highestEdit,96);
            bool refresh=modeChange || oldScan!=OreScan || Math.Min(this.ceiling,hardCeiling)!=Math.Min(ceiling,hardCeiling);
            if(this.ceiling!=ceiling||modeChange||slice!=sliceZ||oldScan!=OreScan)sectionDirty=true;
            oldScan=OreScan;
            this.side=side;this.ceiling=ceiling;this.slice=sliceZ;
            camera.orthographicSize=zoom;
            float delta=Mathf.Min(.1f,Time.unscaledDeltaTime)*TimeScale;
            simClock+=delta;
            var target=side?new Vector3(cx,ceiling+.5f,sliceZ):
                new Vector3(cx,Mathf.Min(FocusY,ceiling+1),cz);
            var rotation=Quaternion.Euler(side?0:angle,0,0);
            camera.transform.SetPositionAndRotation(target-rotation*Vector3.forward*512f,rotation);
            camera.backgroundColor=Art.Gemini?(side?new Color(.105f,.057f,.14f):new Color(.23f,.15f,.31f)):
                Art.Classic?(side?new Color(.19f,.19f,.208f):new Color(.5f,.69f,.95f)):
                side?new Color(.101f,.163f,.215f):new Color(.23f,.38f,.47f);
            atlas.material.SetFloat(GridId,Grid?.56f:0f);
            atlas.material.SetFloat(ClockId,simClock);
            atlas.material.SetFloat(SectionId,side?slice:1000000f);
            float halfWidth=camera.aspect*zoom;
            int left=Mathf.FloorToInt(cx-halfWidth)-2,right=Mathf.CeilToInt(cx+halfWidth)+2;
            if(side)
            {
                if(modeChange)ReleaseAll();
                int bottom=Math.Max(0,Mathf.FloorToInt(target.y-zoom)-2);
                int top=Math.Min(255,Mathf.CeilToInt(target.y+zoom)+2);
                if(sectionDirty||left<sectionX||right>sectionEnd||bottom<sectionY||top>sectionTop)
                {
                    sectionX=left-10; sectionEnd=right+10;
                    sectionY=Math.Max(0,bottom-6);sectionTop=Math.Min(255,top+6);
                    surface.Section(section,sectionX,sectionEnd,sectionY,sectionTop,slice,SectionDepth,OreScan);
                    sectionDirty=false;
                }
                section.Visible=true;
            }
            else
            {
                section.Visible=false;
                float pitch=angle*Mathf.Deg2Rad;
                float inv=1f/Mathf.Sin(pitch),cot=inv*Mathf.Cos(pitch);
                float margin=zoom*inv+2;
                float close=Mathf.Max(0,Mathf.Min(ceiling+1,96)-target.y)*cot;
                float far=Mathf.Max(0,target.y-53)*cot;
                int z0=Mathf.FloorToInt(cz-margin-close)>>4,z1=Mathf.CeilToInt(cz+margin+far)>>4;
                // High towers and open shafts can project onto the view from
                // beyond the unmodified terrain's normal depth range.
                if(highestEdit>95 && cot>.001f)
                {
                    foreach(var e in edits)
                    {
                        if(e==null||e.y<=95||e.y>ceiling||e.x<left||e.x>right||e.id=="air")continue;
                        float z=e.z+(e.y-target.y)*cot;
                        if(Math.Abs(z-cz)<margin)z0=Math.Min(z0,e.z>>4);
                    }
                }
                Pages(left>>4,right>>4,z0,z1,refresh);
            }
            stale.Clear();
            plant.Frame(camera,target,zoom,side,slice,SectionDepth,ceiling,simClock,OreScan);
        }
        void Pages(int minX,int maxX,int minZ,int maxZ,bool refresh)
        {
            foreach(var pair in chunks)
            {
                var p=pair.Key;
                if(p.x<minX||p.x>maxX||p.y<minZ||p.y>maxZ)
                {
                    pair.Value.Visible=false;
                    idle.Push(pair.Value);
                    released.Add(p);
                }
            }
            foreach(var p in released)chunks.Remove(p);
            released.Clear();
            for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++)
            {
                var key=new Vector2Int(x,z);
                if(!chunks.TryGetValue(key,out var batch))
                {
                    batch=idle.Count>0?idle.Pop():new DrawBatch(root.transform,atlas,"地表区块");
                    chunks.Add(key,batch);
                }
                else if(!refresh&&!stale.Contains(key))continue;
                surface.TerrainChunk(batch,x<<4,z<<4,ceiling,OreScan);
            }
            while(idle.Count>20)idle.Pop().Dispose();
        }
        void ReleaseAll()
        {
            foreach(var pair in chunks){pair.Value.Visible=false;idle.Push(pair.Value);}
            chunks.Clear();
        }
        public bool Pick(Vector2 screenPos,out Vector3Int cell)
        {
            cell=default;
            if(disposed)return false;
            Ray ray=camera.ScreenPointToRay(screenPos);
            int x=Mathf.FloorToInt(ray.origin.x);
            if(side)
            {
                int level=Mathf.FloorToInt(ray.origin.y);
                if(level<0||level>255)return false;
                for(int a=slice;a<slice+SectionDepth;a++)
                    if(factory.At(x,level,a)!=null||Get(x,level,a)!="air"){cell=new Vector3Int(x,level,a);return true;}
                return false;
            }
            var sample=new VoxelRay(ray,ceiling);
            while(sample.Inside)
            {
                var m=factory.At(x,sample.y,sample.z);
                bool machine=m!=null && ((m.id!="cable"&&m.id!="pipe")||sample.IntersectsHeight(m.id=="pipe"?.67f:.39f)||factory.At(x,sample.y+1,sample.z)!=null);
                if(machine||Get(x,sample.y,sample.z)!="air")
                {
                    cell=new Vector3Int(x,sample.y,sample.z);
                    return true;
                }
                sample.Advance();
            }
            return false;
        }

        public void Preview(Vector3Int cell,string id,int rot,bool valid)
        {
            if(disposed)return;
            if(id=="hide"){selection.Visible=false;lastId="hide";return;}
            int revision=unchecked(factory.nextUid*541+factory.machines.Count+plant.RenderRevision);
            if(selection.Visible&&cell==lastPreview&&lastId==id&&lastAngle==rot&&lastValid==valid&&lastRevision==revision)return;
            lastRevision=revision;
            lastPreview=cell;lastId=id;lastAngle=rot;lastValid=valid;
            AppendPreview(cell,id,rot,valid,false);
            mesh.Commit(selection);
        }
        public void PreviewBatch(List<Vector3Int> positions,List<string> ids,List<int> rotations,bool valid)
        {
            if(disposed)return;
            int count=Math.Min(positions?.Count??0,Math.Min(ids?.Count??0,rotations?.Count??0));
            if(count==0){Preview(default,"hide",0,false);return;}
            int state=unchecked(factory.nextUid*541+factory.machines.Count+plant.RenderRevision);
            for(int i=0;i<count;i++)
            {
                unchecked
                {
                    state=(state*397)^positions[i].GetHashCode();
                    state=(state*397)^(ids[i]?.GetHashCode()??0);
                    state=state*31+rotations[i];
                }
            }
            if(selection.Visible&&lastId=="@batch"&&lastRevision==state&&lastValid==valid)return;
            lastRevision=state;lastId="@batch";lastValid=valid;
            for(int i=0;i<count;i++)plant.Planned[positions[i]]=ids[i];
            for(int i=0;i<count;i++)AppendPreview(positions[i],ids[i],rotations[i],valid,true);
            plant.Planned.Clear();
            mesh.Commit(selection);
        }
        void AppendPreview(Vector3Int cell,string id,int rot,bool valid,bool batch)
        {
            float x=cell.x,y=cell.y,z=cell.z;
            var signal=valid?new Color(.33f,.99f,.81f):new Color(1f,.29f,.26f);
            if(!string.IsNullOrEmpty(id)&&(valid||batch))
            {
                int start=mesh.Count;
                if(Catalog.IsMachine(id))plant.Ghost(id,cell,rot);
                else
                {
                    mesh.Box(x+.02f,y+.02f,z+.02f,.96f,.96f,.96f,Color.white,WorldSurface.Tex(id,false));
                    mesh.Top(x+.02f,y+.981f,z+.02f,.96f,.96f,atlas[WorldSurface.Tex(id,true)],Color.white);
                }
                mesh.Tint(start,signal,.37f);
            }
            if(string.IsNullOrEmpty(id)&&valid)signal=new Color(1f,.95f,.74f);
            const float d=.012f,w=.041f;
            mesh.Rim(x-d,y+1+d,z-d,1+2*d,1+2*d,w,signal);
            mesh.Rim(x-d,y+d,z-d,1+2*d,1+2*d,w,signal);
            mesh.Front(x-d,y-d,z-d,1+2*d,w,atlas.solid,signal);
            mesh.Front(x-d,y+1+d-w,z-d,1+2*d,w,atlas.solid,signal);
            mesh.Front(x-d,y-d,z-d,w,1+2*d,atlas.solid,signal);
            mesh.Front(x+1+d-w,y-d,z-d,w,1+2*d,atlas.solid,signal);
            if(!valid)
            {
                for(int i=0;i<7;i++)
                {
                    mesh.Flat(x+.18f+i*.09f,y+1.02f,z+.18f+i*.09f,.095f,.095f,signal);
                    mesh.Flat(x+.72f-i*.09f,y+1.02f,z+.18f+i*.09f,.095f,.095f,signal);
                }
            }
        }
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            root.SetActive(false);
            factory.OreChanged-=RefreshSeam;
            if(factory.ground==terrain)factory.BindMining(null);
            ReleaseAll();
            while(idle.Count>0)idle.Pop().Dispose();
            plant.Dispose();
            section.Dispose(); selection.Dispose(); atlas.Dispose(); Object.Destroy(root);
        }
    }
}
