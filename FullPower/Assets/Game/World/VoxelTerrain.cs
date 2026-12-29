using System;
using System.Collections.Generic;
using UnityEngine;

namespace FullPower
{
    // The texture's first row is the bottom of the section. GUI rows run
    // from the top. A single transform keeps pointer, labels and pins aligned.
    internal readonly struct SurveyWindow
    {
        public const int Height=65;
        public readonly int low;
        public int high=>low+Height-1;
        SurveyWindow(int bottom){low=Math.Max(0,Math.Min(256-Height,bottom));}
        public static SurveyWindow Focus(int y)=>new SurveyWindow(((y+4+7-(Height-1))/8)*8);
        public SurveyWindow Shift(int dy)=>new SurveyWindow(low+dy);
        public bool Contains(int y)=>y>=low&&y<=high;
        public int HeightAt(int rowFromTop)=>high-rowFromTop;
        public int Row(int y)=>high-y;
    }

    [Serializable] public sealed class BlockEdit
    {
        public int x,y,z;
        public string id;
    }

    internal struct Column
    {
        public int rockY,solidY,highest,treeBase,treeTop,treeHeart;
        public uint bits;
        public float moisture;
        public string surface;
        public bool HasEdits;
        public bool TreeTrunk;
    }

    // The natural landscape is a deterministic function of world coordinates.
    // Cached pages are disposable. A save contains only the cells the player
    // changed, including cells explicitly mined to air.
    internal sealed class VoxelTerrain : IMineGround
    {
        const int Sea=62;
        readonly Factory owner;
        readonly Factory mine;
        static readonly (int x,int z)[] Grove={(-7,-5),(7,-6),(-7,6),(7,6)};
        readonly uint seed;
        readonly List<BlockEdit> edits;
        readonly Dictionary<Vector3Int,int> changed=new Dictionary<Vector3Int,int>();
        readonly Dictionary<Vector2Int,List<int>> columns=new Dictionary<Vector2Int,List<int>>();
        readonly Dictionary<Vector2Int,Column[]> pages=new Dictionary<Vector2Int,Column[]>();
        readonly Queue<Vector2Int> age=new Queue<Vector2Int>();
        readonly struct Vein
        {
            public readonly int x,z;
            public readonly string id;
            public Vein(int x,int z,string id){this.x=x;this.z=z;this.id=id;}
        }
        static readonly Vein[] Landing={
            new Vein(-4,0,"iron_ore"),new Vein(4,0,"copper_ore"),
            new Vein(-1,5,"coal_ore"),new Vein(-6,5,"quartz_ore"),
            new Vein(6,5,"redstone_ore"),new Vein(-6,-5,"tin_ore"),
            new Vein(5,-5,"gold_ore"),new Vein(12,-3,"silver_ore"),
            new Vein(-12,4,"nickel_ore"),new Vein(9,-12,"platinum_ore")
        };

        public VoxelTerrain(int mapSeed,List<BlockEdit> differences,Factory factory=null)
        {
            seed=(uint)mapSeed;
            owner=factory;
            mine=factory?.ModernGeology==true?factory:null;
            edits=differences??new List<BlockEdit>();
            for(int i=0;i<edits.Count;i++)
            {
                var e=edits[i];
                if(e==null || e.y<1 || e.y>255 || string.IsNullOrEmpty(e.id)) continue;
                var key=new Vector3Int(e.x,e.y,e.z);
                changed[key]=i;
                Index(i,new Vector2Int(e.x,e.z));
            }
            factory?.BindMining(this);
        }
        void Index(int i,Vector2Int key)
        {
            if(!columns.TryGetValue(key,out var list))columns[key]=list=new List<int>(2);
            list.Add(i);
        }
        internal uint Hash(int x,int z,int layer=0)
        {
            unchecked
            {
                uint n=(uint)x*0x9e3779b9U+(uint)z*0x85ebca6bU+seed*0x51ab3b6dU+(uint)layer*0xc2b2ae35U;
                n^=n>>16;n*=0x7feb352dU;n^=n>>15;n*=0x846ca68bU;n^=n>>16;
                return n;
            }
        }
        static float Fade(float f)=>f*f*(3f-2f*f);
        float Noise(int x,int z,int salt,int shift)
        {
            int i=x>>shift,j=z>>shift,n=1<<shift;
            float a=Fade((float)(x&(n-1))/n),b=Fade((float)(z&(n-1))/n);
            float lo=Mathf.LerpUnclamped(Hash(i,j,salt)>>8,Hash(i+1,j,salt)>>8,a);
            float hi=Mathf.LerpUnclamped(Hash(i,j+1,salt)>>8,Hash(i+1,j+1,salt)>>8,a);
            return Mathf.LerpUnclamped(lo,hi,b)*(1f/16777216f);
        }
        int RockHeight(int x,int z)
        {
            int dx=Math.Abs(x),dz=Math.Abs(z);
            if(dx<=8&&dz<=7)return 64;
            if(mine!=null&&dx<=15&&dz<=15)
            {
                if(dx>=10&&Math.Abs(z-3)<=3||Math.Abs(x-3)<=3&&Math.Abs(z+12)<=3)return 64;
                if(dx<=13&&dz<=12)return 64;
            }
            else if(dx<=15&&dz<=15)
                for(int i=7;i<Landing.Length;i++)
                {
                    var p=Landing[i];
                    int a=x-p.x,b=z-p.z;
                    if(a*a+b*b<=7)return 64;
                }
            float continental=Noise(x+17,z+49,101,5);
            float hills=Noise(x+5,z-11,307,4);
            float texture=Noise(x-6,z-9,811,3);
            float gully=Noise(x,z+11,131,6);
            float h=54f+continental*12f+hills*7f+texture*3.7f;
            float alpine=Mathf.Max(0,gully-.56f);
            h+=alpine*alpine*95f;
            float distance=Math.Max(dx-8,dz-7);
            float fade=Fade(Mathf.Clamp01(distance*(.075f+.115f*Noise(x+3,z-9,211,2))));
            return Mathf.RoundToInt(Mathf.LerpUnclamped(64,h,fade));
        }
        static string Kind(uint n,int y)
        {
            uint slot=n%100;
            if(slot<20)return "iron_ore";
            if(slot<37)return "copper_ore";
            if(slot<53)return "coal_ore";
            if(slot<63)return "tin_ore";
            if(slot<72)return "redstone_ore";
            if(slot<80)return "quartz_ore";
            if(slot<86)return "nickel_ore";
            if(slot<92)return "silver_ore";
            if(slot<97)return "gold_ore";
            return y<28 || (n&4)==0?"platinum_ore":"gold_ore";
        }
        string SurfaceAt(int x,int z,int h,uint bits,float wet)
        {
            if(mine!=null)
            {
                if(x>=-6&&x<=-2&&z>=-6&&z<=-3 || x==-5&&z==-7 || x==-1&&z==-5)return "stone";
                if(h<=Sea||h==Sea+1&&Noise(x+4,z-10,642,2)<.68f)return "sand";
                if(Math.Abs(x)<=15&&Math.Abs(z)<=15)return "grass";
                if(h>75||h>=71&&wet<.45f||wet<.39f&&(bits&31)==0)return "stone";
                return wet<.19f?"sand":"grass";
            }
            if(Math.Abs(x)<=15 && Math.Abs(z)<=15)
            {
                for(int i=0;i<Landing.Length;i++)
                {
                    var v=Landing[i];
                    int dx=x-v.x,dz=z-v.z,ax=Math.Abs(dx),az=Math.Abs(dz);
                    if(ax>2||az>2)continue;
                    // Every seam has a reliable core, a long axis and a few
                    // broken shoulders. Keep the two main drill pads aligned.
                    uint seam=Hash(v.x,v.z,125);
                    bool starter=i<2;
                    bool eastWest=starter||(seam&1)==0;
                    int along=eastWest?dx:dz,across=eastWest?dz:dx;
                    int a=Math.Abs(along),b=Math.Abs(across);
                    int bias=(seam&2)==0?1:-1;
                    int r2=ax*ax+az*az;
                    if(b==0&&a<=1)return v.id;
                    if(a==0&&b==1&&(starter||across==bias||(bits&7)<2))return v.id;
                    if(a==1&&b==1&&along*across==bias&&((bits>>5)&15)<(starter?11:5))
                        return v.id;
                    if(a==2&&b==0&&along==2*bias&&((seam>>7)&7)<(starter?4:2))return v.id;
                    if(r2<=5&&((bits>>17)&31)<(r2==2?7:3))return "stone";
                }
            }
            if(h<=Sea||h==Sea+1&&Noise(x+4,z-10,642,2)<.68f)return "sand";
            if(Math.Abs(x)>15||Math.Abs(z)>15)
            {
                uint n=Hash(x>>3,z>>3,551);
                int i=(x&7)-2-(int)(n&3),j=(z&7)-2-(int)((n>>2)&3);
                if(((n>>5)&7)<3&&i*i+j*j<=1+(int)((bits>>1)&3))return Kind(n>>9,h);
                if(h>75||h>=71&&wet<.45f)return "stone";
                if(wet<.19f)return "sand";
            }
            return "grass";
        }
        static bool IsLanding(int x,int z)
        {
            if(Math.Abs(x)>16||Math.Abs(z)>16)return false;
            if(Math.Abs(x)<=8&&Math.Abs(z)<=7)return true;
            for(int i=7;i<Landing.Length;i++)
            {
                if(Math.Abs(x-Landing[i].x)<=2&&Math.Abs(z-Landing[i].z)<=2)return true;
            }
            return false;
        }
        void Tree(ref Column c,int x,int z)
        {
            if(mine!=null&&Math.Abs(x)<=16&&Math.Abs(z)<=16)
            {
                foreach(var tree in Grove)
                {
                    int ax=Math.Abs(x-tree.x),az=Math.Abs(z-tree.z);
                    if(ax>1||az>1)continue;
                    uint crown=Hash(tree.x,tree.z,316);
                    if(ax+az==2&&((c.bits>>4)&3)==0)return;
                    c.TreeTrunk=ax+az==0;
                    c.treeHeart=67+(int)(crown&1);
                    c.treeBase=c.TreeTrunk?65:c.treeHeart;
                    c.treeTop=c.treeHeart+1+(c.TreeTrunk||ax+az==1&&(crown&8)!=0?1:0);
                    c.highest=Math.Max(c.highest,c.treeTop);
                    return;
                }
                return;
            }
            // One possible centre per 4x4 area with a one-cell margin for
            // the crown. Only the candidate itself decides whether it grows.
            int tileX=x>>2,tileZ=z>>2;
            uint n=Hash(tileX,tileZ,183);
            if((n&255)>139)return;
            int tx=tileX*4+1+(int)((n>>8)&1);
            int tz=tileZ*4+1+(int)((n>>9)&1);
            int dx=Math.Abs(x-tx),dz=Math.Abs(z-tz);
            if(dx>1||dz>1||IsLanding(tx,tz)||IsLanding(x,z))return;
            if(dx+dz==2&&(n&0x1000)==0)return;
            int h=RockHeight(tx,tz);
            if(h<=Sea+1 || h>=74)return;
            float moisture=Noise(tx-3,tz+7,747,4);
            if(moisture<.25f||SurfaceAt(tx,tz,h,Hash(tx,tz,31),moisture)!="grass")return;
            bool trunk=dx+dz==0;
            int height=3+(int)((n>>14)%3);
            c.TreeTrunk=trunk;
            c.treeHeart=h+height-1;
            c.treeBase=trunk?h+1:c.treeHeart;
            c.treeTop=h+height+(trunk?1:dx+dz==1&&(n&0x2000)!=0?1:0);
            c.highest=Math.Max(c.highest,c.treeTop);
        }
        Column GenerateColumn(int x,int z)
        {
            Column c=default;
            c.rockY=RockHeight(x,z);
            c.solidY=c.highest=Math.Max(Sea,c.rockY);
            c.moisture=Noise(x-3,z+7,747,4);
            c.bits=Hash(x,z,31);
            c.surface=SurfaceAt(x,z,c.rockY,c.bits,c.moisture);
            Tree(ref c,x,z);
            if(columns.TryGetValue(new Vector2Int(x,z),out var changes))
            {
                c.HasEdits=true;
                foreach(int i in changes)
                {
                    var e=edits[i];
                    if(e.id=="air")c.solidY=Math.Min(c.solidY,e.y-1);
                    else c.highest=Math.Max(c.highest,e.y);
                }
            }
            return c;
        }
        public Column Sample(int x,int z)
        {
            var page=new Vector2Int(x>>4,z>>4);
            if(!pages.TryGetValue(page,out Column[] array))
            {
                if(pages.Count>=512)pages.Remove(age.Dequeue());
                pages.Add(page,array=new Column[256]);age.Enqueue(page);
            }
            int slot=(x&15)|((z&15)<<4);
            if(array[slot].surface==null)array[slot]=GenerateColumn(x,z);
            return array[slot];
        }
        public int Land(int x,int z)=>Sample(x,z).rockY;
        public string Get(int x,int y,int z)
        {
            if((uint)y>255U)return "air";
            var c=Sample(x,z);
            return Block(in c,x,y,z);
        }
        public string Block(in Column c,int x,int y,int z)
        {
            if(y<0||y>c.highest)return "air";
            if(y==0)return "bedrock";
            if(c.HasEdits&&changed.TryGetValue(new Vector3Int(x,y,z),out int e))return edits[e].id;
            if(mine!=null&&y<=c.rockY)
            {
                var body=mine.OreAt(x,y,z);
                if(body!=null)return body.left>0?body.ore:"stone";
                if(y==c.rockY)return c.surface;
                if(y<c.rockY-2||c.surface=="stone")return "stone";
                return c.surface=="sand"?"sand":"dirt";
            }
            if(y==c.rockY)return c.surface;
            if(y>c.rockY)
            {
                if(y<=Sea)return "water";
                if(y<c.treeBase||y>c.treeTop)return "air";
                return c.TreeTrunk&&y<=c.treeHeart?"log":"leaves";
            }
            if(y>=c.rockY-2)
            {
                if(IsOre(c.surface))
                {
                    if(y==c.rockY-1 || (c.bits&3)!=0)return c.surface;
                    return "stone";
                }
                return c.surface=="sand"?"sand":c.surface=="stone"?"stone":"dirt";
            }
            // Tilt the seams so an axial section along a page boundary
            // cannot systematically miss all centres of the veins.
            int u=x+(y>>2),v=z+(x>>3)+(y>>3),w=y+(z>>3);
            uint n=Hash(u>>2,v>>2,(w>>2)+910);
            if((n&7)<5)return "stone";
            int dx=(u&3)-1-(int)((n>>3)&1),dz=(v&3)-1-(int)((n>>4)&1),dy=(w&3)-1-(int)((n>>5)&1);
            return dx*dx+dz*dz+dy*dy<=2+(int)((n>>6)&1)?Kind(n>>7,y):"stone";
        }
        public static bool IsOre(string id)=>id!=null&&id.EndsWith("_ore",StringComparison.Ordinal);
        public int Top(int x,int z,int ceiling)
        {
            var c=Sample(x,z);
            int y=Math.Min(ceiling,c.highest);
            while(y>=0&&Block(in c,x,y,z)=="air")--y;
            return y;
        }
        public bool Untouched(int x,int y,int z)=>!changed.ContainsKey(new Vector3Int(x,y,z));
        public string CanExcavate(int x,int y,int z,bool allowOre)
        {
            if(y<1)return "基岩受保护";
            if(y>255)return "超出世界范围";
            if(owner?.At(x,y,z)!=null)return "设备和线缆受保护";
            if(owner?.At(x,y+1,z) is Machine m&&m.id!="cable")return "这里支撑着上方设备";
            var id=Get(x,y,z);
            if(id=="air")return null;
            if(mine!=null&&Untouched(x,y,z)&&(!mine.Surveyed(x,y,z)||mine.UnchartedPocket(x,y,z)))
                return "此深度尚未测绘，请先完成区域勘探";
            if(!allowOre&&IsOre(id))return "矿石受保护，请单独批准回收";
            if(IsOre(id)&&owner!=null)return owner.CanDig(id);
            return null;
        }
        public void Set(int x,int y,int z,string id)
        {
            if(y<1||y>255)return;
            if(string.IsNullOrEmpty(id))id="air";
            if(Get(x,y,z)==id)return;
            var key=new Vector3Int(x,y,z);
            if(changed.TryGetValue(key,out int i))edits[i].id=id;
            else
            {
                mine?.SpendBlock(x,y,z);
                changed.Add(key,edits.Count);
                Index(edits.Count,new Vector2Int(x,z));
                edits.Add(new BlockEdit{x=x,y=y,z=z,id=id});
            }
            var page=new Vector2Int(x>>4,z>>4);
            if(pages.TryGetValue(page,out var data))data[(x&15)|((z&15)<<4)]=default;
        }
    }
}
