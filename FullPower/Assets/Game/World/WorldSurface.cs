using System;
using UnityEngine;

namespace FullPower
{
    internal sealed class WorldSurface
    {
        readonly VoxelTerrain terrain;
        readonly VoxelMesh mesh;
        readonly TileAtlas tiles;
        readonly Column[] samples=new Column[18*18];
        readonly int[] tops=new int[18*18];
        static readonly Color warmGrass=new Color(.79f,.87f,.44f);
        static readonly Color wetGrass=new Color(.39f,.82f,.55f);
        static readonly Color coolLeaf=new Color(.31f,.78f,.51f);
        static readonly Color limeLeaf=new Color(.71f,.93f,.33f);
        static readonly Color shale=new Color(.89f,.91f,.98f);
        static readonly Color deepWater=new Color(.14f,.51f,.70f);
        static readonly Color surf=new Color(.30f,.79f,.82f);
        static readonly Color scanning=new Color(.35f,.43f,.49f);
        static readonly Color skyWhite=new Color(1f, .986f, .93f);
        public WorldSurface(VoxelTerrain terrain,VoxelMesh mesh)
        {
            this.terrain=terrain;
            this.mesh=mesh;
            tiles=mesh.atlas;
        }
        public static Color OreTint(string id)
        {
            switch(id)
            {
                case "iron_ore":return new Color(1f,.84f,.72f);
                case "copper_ore":return new Color(1f,.5f,.22f);
                case "coal_ore":return new Color(.28f,.31f,.38f);
                case "tin_ore":return new Color(.65f,.96f,1f);
                case "redstone_ore":return new Color(1f,.19f,.3f);
                case "quartz_ore":return new Color(.38f,.77f,1f);
                case "silver_ore":return new Color(.93f,.94f,1f);
                case "nickel_ore":return new Color(.85f,.91f,.46f);
                case "gold_ore":return new Color(1f,.81f,.16f);
                case "platinum_ore":return new Color(.56f,.67f,1f);
                case "diamond_ore":return new Color(.12f,1f,.91f);
                case "lapis_ore":return new Color(.23f,.41f,1f);
                case "emerald_ore":return new Color(.25f,1f,.54f);
                case "lead_ore":return new Color(.69f,.58f,.81f);
                case "aluminum_ore":return new Color(.91f,.81f,.76f);
                case "osmium_ore":return new Color(.41f,.79f,.91f);
                case "uranium_ore":return new Color(.72f,.96f,.19f);
                case "tungsten_ore":return new Color(.69f,.71f,.8f);
                case "iridium_ore":return new Color(1f,.6f,.93f);
                default:return Color.white;
            }
        }
        public static string Tex(string id,bool top)
        {
            switch(id)
            {
                case "grass":return top?"grass_block_top":"grass_block_side";
                case "log":return top?"oak_log_top":"oak_log";
                case "leaves":return "oak_leaves";
                case "water":return "water_still";
                case "wood":return "plank";
                default:return id;
            }
        }
        static Color Tint(in Column c,int y,string id,bool top)
        {
            var pack=Art.Current;
            if(pack.CustomCount>0&&pack.Replaced(Tex(id,top)))return Color.white;
            if(pack.gemini)return Color.white*(.94f+(c.bits&15)*.004f);
            if(pack.classic){
                if(id=="grass"&&top)return Color.Lerp(pack.grass,new Color(.42f,.73f,.32f),c.moisture*.7f);
                if(id=="leaves")return Color.Lerp(pack.leaves,pack.grass,c.moisture*.58f);
                if(id=="water")return Color.Lerp(new Color(.36f,.62f,1f),pack.water,(y-c.rockY-1)*.29f);
                return Color.white;
            }
            switch(id)
            {
                case "grass":
                    return top?Color.Lerp(warmGrass,wetGrass,c.moisture)*(.95f+(c.bits&15)*.005f):skyWhite;
                case "leaves":return Color.Lerp(limeLeaf,coolLeaf,c.moisture)*(.80f+((c.bits>>1)&15)*.018f);
                case "water":return Color.Lerp(surf,deepWater,(y-c.rockY-1)*.24f);
                case "stone":
                    int band=(y+(int)((c.bits>>17)&1))%13;
                    float shade=band<2?.88f:band<5?.96f:1f;
                    return shale*((.932f+((c.bits>>8)&15)*.0065f)*shade);
                case "sand":return new Color(.97f,.94f,.91f);
                case "dirt":return skyWhite;
                case "log":return new Color(1f,.93f,.84f);
                default:return Color.white;
            }
        }
        static float Corner(int a,int b,int c,int y)
        {
            int n=(a>y?1:0)+(b>y?1:0)+(c>y?1:0);
            return 1f-n*.115f;
        }
        // Only cells above the guaranteed solid interval can expose a face.
        // A fresh flat 16x16 page visits 256 cells, rather than 65536 blocks.
        public void TerrainChunk(DrawBatch batch,int startX,int startZ,int ceiling,bool oreScan)
        {
            for(int j=0,k=0;j<18;j++)for(int i=0;i<18;i++,k++)
            {
                int x=startX+i-1,z=startZ+j-1;
                var c=samples[k]=terrain.Sample(x,z);
                int top=Math.Min(ceiling,c.highest);
                while(top>c.solidY&&terrain.Block(in c,x,top,z)=="air")top--;
                tops[k]=top;
            }
            for(int j=1;j<=16;j++)for(int i=1;i<=16;i++)
            {
                int k=j*18+i,x=startX+i-1,z=startZ+j-1;
                ref Column c=ref samples[k];
                int low=Math.Min(c.solidY,ceiling);
                low=Math.Min(low,samples[k-1].solidY);
                low=Math.Min(low,samples[k+1].solidY);
                low=Math.Min(low,samples[k+18].solidY);
                low=Math.Min(low,samples[k-18].solidY);
                bool clear=true;
                for(int y=tops[k];y>=low;y--)
                {
                    string id=terrain.Block(in c,x,y,z);
                    if(id=="air"){clear=true; continue;}
                    bool ore=VoxelTerrain.IsOre(id);
                    float shade=oreScan&&!ore?.54f:1f;
                    if(clear)
                    {
                        Color tint=Tint(in c,y,id,true);
                        if(oreScan&&!ore)tint=Color.Lerp(tint,scanning,.6f)*shade;
                        if(y<tops[k])tint*=.65f;
                        if(tops[k-1]>y+1||tops[k+17]>y+1)tint*=.88f;
                        var tile=tiles[Tex(id,true)];
                        mesh.Top(x,y+1,z,1,1,tile,tint,id=="water"?2:1);
                        if(id!="water")mesh.TurnTile((int)(c.bits>>22)+y);
                        int w=tops[k-1],e=tops[k+1],n=tops[k+18],s=tops[k-18];
                        if(w>y||e>y||n>y||s>y||tops[k-19]>y||tops[k-17]>y||tops[k+17]>y||tops[k+19]>y)
                        {
                            mesh.LastTints(tint*Corner(w,s,tops[k-19],y),tint*Corner(w,n,tops[k+17],y),
                                tint*Corner(e,n,tops[k+19],y),tint*Corner(e,s,tops[k-17],y));
                        }
                        if(oreScan&&ore)
                        {
                            var signal=OreTint(id);
                            mesh.Rim(x+.02f,y+1.006f,z+.02f,.96f,.96f,.072f,signal,3);
                        }
                        if(id=="grass"&&!oreScan&&tops[k]==c.rockY&&y==c.rockY&&!c.HasEdits)
                            Meadow(x,y+1,z,c.bits);
                        if((id=="stone"||ore)&&!oreScan&&y==c.rockY&&(c.bits&7)<2&&!c.HasEdits)
                            Pebbles(x,y+1,z,c.bits,ore?OreTint(id):shale);
                        if(id=="water"&&(w>y||e>y||n>y||s>y))
                        {
                            var foam=new Color(.7f,.90f,.88f);
                            if(s>y)mesh.Flat(x,y+1.008f,z,1,.068f,foam);
                            if(n>y)mesh.Flat(x,y+1.008f,z+.932f,1,.068f,foam);
                            if(w>y)mesh.Flat(x,y+1.008f,z,.068f,1,foam);
                            if(e>y)mesh.Flat(x+.932f,y+1.008f,z,.068f,1,foam);
                        }
                    }
                    clear=false;
                    if(y==0)break;
                    Rect side=tiles[Tex(id,false)];
                    Color flank=Tint(in c,y,id,false)*shade;
                    if(Open(k-18,x,y,z-1))
                    {
                        mesh.Front(x,y,z,1,1,side,flank*.80f);
                        if(ore||id=="stone")mesh.TurnTile((int)(c.bits>>23)+y);
                    }
                    if(Open(k+18,x,y,z+1))mesh.Back(x,y,z+1,1,1,side,flank*.64f);
                    if(Open(k-1,x-1,y,z))mesh.Left(x,y,z,1,1,side,flank*.90f);
                    if(Open(k+1,x+1,y,z))mesh.Right(x+1,y,z,1,1,side,flank*.62f);
                    if(y>c.solidY+1&&terrain.Block(in c,x,y-1,z)=="air")
                        mesh.Bottom(x,y,z,1,1,side,flank*.46f);
                }
            }
            mesh.Commit(batch);
        }
        bool Open(int k,int x,int y,int z)
        {
            if(y>tops[k])return true;
            if(y<=samples[k].solidY)return false;
            return terrain.Block(in samples[k],x,y,z)=="air";
        }
        void Pebbles(int x,int y,int z,uint bits,Color light)
        {
            float a=x+.14f+((bits>>10)&15)*.03125f,b=z+.12f+((bits>>5)&7)*.0625f;
            mesh.Flat(a-.036f,y+.003f,b-.034f,.26f,.191f,new Color(.25f,.31f,.28f));
            mesh.Box(a,y,b,.188f,.09375f,.13f,Color.Lerp(light,shale,.24f)*.76f);
            mesh.Box(a+.2f,y,b+.16f,.087f,.061f,.083f,shale*.56f);
            if((bits&16)==0)mesh.Box(a-.09f,y,b+.1f,.056f,.042f,.078f,shale*.94f);
        }
        void Meadow(int x,int y,int z,uint bits)
        {
            // Low vegetation stays below the plinths of placed machines.
            int n=(int)((bits>>15)&255);
            if(n>69)return;
            if(n<10){Pebbles(x,y,z,bits,shale);return;}
            float a=x+.18f+((bits>>4)&15)*.033f,b=z+.18f+((bits>>9)&15)*.032f;
            var stem=new Color(.34f,.55f,.24f);
            mesh.Flat(a,y+.003f,b,.075f,.07f,stem);
            mesh.Flat(a+.12f,y+.003f,b+.06f,.07f,.12f,new Color(.67f,.77f,.31f));
            if(n<22)
            {
                var petals=(bits&2)==0?new Color(1f,.81f,.36f):new Color(.98f,.98f,.84f);
                if((bits&7)==0)petals=new Color(1f,.57f,.39f);
                mesh.Box(a+.17f,y,b+.19f,.095f,.118f,.095f,petals);
                mesh.Box(a,y,b+.095f,.078f,.078f,.078f,petals);
                mesh.Box(a+.13f,y,b+.137f,.067f,.065f,.073f,stem);
            }
            else if(n<38)
            {
                mesh.Box(a,y,b,.05f,.131f,.07f,new Color(.52f,.72f,.31f));
                mesh.Box(a+.08f,y,b+.04f,.051f,.076f,.054f,stem);
                mesh.Box(a+.16f,y,b+.12f,.055f,.108f,.061f,new Color(.68f,.81f,.33f));
            }
        }

        // Horizontal projection never sees top/bottom faces. Build a cross
        // section without scanning or uploading the occluded volume behind it.
        public void Section(DrawBatch batch,int minX,int maxX,int minY,int maxY,int z0,int depth,bool oreScan)
        {
            for(int x=minX;x<=maxX;x++)
            {
                int floor=minY;
                for(int z=z0;z<z0+depth&&floor<=maxY;z++)
                {
                    Column c=terrain.Sample(x,z);
                    int last=Math.Min(maxY,c.highest);
                    for(int y=floor;y<=last;y++)
                    {
                        string id=terrain.Block(in c,x,y,z);
                        if(id=="air")continue;
                        if(z>z0&&terrain.Get(x,y,z-1)!="air")continue;
                        bool ore=VoxelTerrain.IsOre(id);
                        var color=Tint(in c,y,id,false)*Mathf.Lerp(1f,.45f,(z-z0)*.12f);
                        if(oreScan&&!ore)color=Color.Lerp(color,scanning,.6f)*.54f;
                        mesh.Front(x,y,z,1,1,tiles[Tex(id,false)],color,4);
                        if(ore||id=="stone")mesh.TurnTile((int)(c.bits>>23)+y);
                        if(oreScan&&ore)
                        {
                            Color pulse=OreTint(id);
                            mesh.Front(x,y,z-.008f,1,.08f,tiles.solid,pulse,3);
                            mesh.Front(x,y+.92f,z-.008f,1,.08f,tiles.solid,pulse,3);
                        }
                    }
                    floor=Math.Max(floor,c.solidY+1);
                }
            }
            mesh.Commit(batch);
        }
    }
}
