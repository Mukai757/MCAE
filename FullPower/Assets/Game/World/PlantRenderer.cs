using System;
using System.Collections.Generic;
using UnityEngine;

namespace FullPower
{
    // A single static body batch and a lighter moving-parts batch per viewport.
    // Device state belongs to Factory. Rebuilding a mesh never mutates a machine.
    internal sealed partial class PlantRenderer : IDisposable
    {
        readonly Factory factory;
        readonly VoxelMesh mesh;
        readonly DrawBatch shells,detail;
        readonly List<Machine> visible=new List<Machine>();
        public readonly Dictionary<Vector3Int,string> Planned=new Dictionary<Vector3Int,string>();
        readonly Machine ghost=new Machine();
        int previous=-1,lastStep=-1;
        bool styleChanged;
        public void ChangeStyle(){styleChanged=true;lastStep=-1;}
        public int RenderRevision=>previous;
        bool compact,cutaway;
        int ceiling=255;
        float x,y,z,clock;
        const float U=1f/16f;
        static Color baseSteel=>Art.Classic?new Color(.32f,.33f,.34f):Art.Gemini?new Color(.13f,.089f,.17f):new Color(.15f,.21f,.27f);
        static Color steel=>Art.Classic?new Color(.62f,.62f,.62f):Art.Gemini?new Color(.34f,.254f,.38f):new Color(.28f,.36f,.42f);
        static Color cool=>Art.Classic?Color.white:Art.Gemini?new Color(.94f,.84f,.98f):new Color(.78f,.91f,1f);
        static Color bright=>Art.Classic?Color.white:Art.Gemini?new Color(1f,.91f,.82f):new Color(.92f,.97f,.98f);
        static Color dark=>Art.Classic?new Color(.16f,.16f,.16f):Art.Gemini?Art.Current.bg:new Color(.085f,.125f,.165f);
        static Color mint=>Art.Classic?new Color(.38f,1f,.22f):Art.Gemini?new Color(.46f,1f,.8f):new Color(.29f,.99f,.79f);
        static Color violet=>Art.Gemini?Art.Current.accent:new Color(.73f,.48f,1f);
        static Color amber=>Art.Gemini?Art.Current.gold:new Color(1f,.66f,.20f);
        static Color cyan=>Art.Gemini?Art.Current.blue:new Color(.24f,.80f,1f);
        static Color coral=>Art.Gemini?Art.Current.red:new Color(1f,.34f,.18f);
        static readonly Color offline=new Color(.48f,.54f,.57f);
        static Color housing=>Art.Classic||Art.Gemini?Color.white:new Color(.70f,.86f,.92f);
        static Color copper=>Art.Gemini?Art.Current.wire:new Color(1f,.58f,.31f);

        public PlantRenderer(Transform root,VoxelMesh mesh,Factory factory)
        {
            this.factory=factory;this.mesh=mesh;
            shells=new DrawBatch(root,mesh.atlas,"设备与线缆");
            detail=new DrawBatch(root,mesh.atlas,"执行机构",true);
        }

        public void Frame(Camera camera,Vector3 target,float zoom,bool section,int slice,int depth,int cap,float t,bool scan)
        {
            cutaway=section;
            ceiling=section?255:cap;
            if(factory.machines.Count==0)
            {
                shells.Visible=detail.Visible=false;
                previous=-1;
                return;
            }
            var up=camera.transform.up;
            float w=zoom*camera.aspect+1.5f;
            int minX=Mathf.FloorToInt((target.x-w)/8)*8,maxX=Mathf.CeilToInt((target.x+w)/8)*8;
            int state=section?107:301;
            visible.Clear();
            foreach(var m in factory.machines)
            {
                if(m.x<minX || m.x>maxX)continue;
                if(section?(m.z<slice||m.z>=slice+depth):m.y>cap)continue;
                float h=(m.y+.5f-target.y)*up.y+(m.z+.5f-target.z)*up.z;
                if(Math.Abs(h)>zoom+3)continue;
                visible.Add(m);
                unchecked
                {
                    state=(state*397)^m.uid;
                    state=state*31+m.rot+(m.enabled?4:0)+(m.online?8:0)+(m.connected?16:0);
                    state=state*31+m.Stations*5+m.grade+(m.terminal?64:0)+(m.augments?.Count??0)*128;
                    if(m.unit!=null)
                    {
                        state=state*31+m.unit.parent+(m.unit.formed?1:0);
                        state=state*31+m.unit.heat;
                    }
                }
            }
            compact=zoom>18||visible.Count>340;
            unchecked
            {
                state=state*37+(compact?1:0)+(scan?2:0)+factory.nextUid*4+factory.machines.Count*8;
                state=state*31+ceiling;
            }
            bool dirty=styleChanged||state!=previous;
            styleChanged=false;
            if(dirty)
            {
                foreach(var m in visible)
                {
                    int start=mesh.Count;
                    Body(m);
                    if(scan)mesh.Tint(start,dark,.43f);
                    else if(!m.enabled)mesh.Tint(start,dark,.52f);
                }
                mesh.Commit(shells);
                previous=state;
            }
            int step=(int)(t*(compact?8:24));
            if(dirty||step!=lastStep)
            {
                clock=t;
                loopColors.Clear();
                foreach(var m in visible)Animate(m);
                mesh.Commit(detail);
                lastStep=step;
            }
        }

        public void Ghost(string id,Vector3Int p,int rot)
        {
            ghost.x=p.x;ghost.y=p.y;ghost.z=p.z;
            ghost.id=id;ghost.rot=rot;
            Body(ghost);Animate(ghost);
        }

        void Block(float a,float b,float c,float p,float q,float r,Color color,string tile="",float fx=0)
        {
            mesh.Box(x+a*U,y+b*U,z+c*U,(p-a)*U,(q-b)*U,(r-c)*U,color,tile,fx);
        }
        void Lid(float a,float b,float c,float p,float r,Color color,string tile="",float fx=0)
        {
            mesh.Top(x+a*U,y+b*U,z+c*U,(p-a)*U,(r-c)*U,mesh.atlas[tile],color,fx);
        }
        void Front(float a,float b,float c,float p,float q,Color color,string tile="",float fx=0)
        {
            mesh.Front(x+a*U,y+b*U,z+c*U,(p-a)*U,(q-b)*U,mesh.atlas[tile],color,fx);
        }
        void Location(Machine m){x=m.x;y=m.y;z=m.z;}
        void Turn(int first,Machine m)
        {
            mesh.RotateY(first,m.rot,new Vector3(x+.5f,y,z+.5f));
        }
        void Body(Machine m)
        {
            Location(m);
            if(m.id=="cable"){Cable(m);return;}
            if(m.id=="pipe"){Pipe(m);return;}
            if(Factory.ShellPart(m.id)||Factory.Multi(m.id)){Shell(m);return;}
            if(Art.Classic||Art.Gemini){PackBody(m);return;}
            int first=mesh.Count;
            if(compact)
            {
                Block(.25f,0,.25f,15.75f,12,15.75f,Color.white,m.id);
                switch(m.id)
                {
                    case "miner": Lid(1,12.1f,1,15,15,amber,"miner_top");break;
                    case "generator": Lid(1,12.1f,1,15,15,cyan,"generator_top");break;
                    case "terminal": Lid(3,12.1f,4,13,11,mint);break;
                    case "assembler": Lid(4,12.1f,4,12,11,violet);break;
                    case "furnace": Lid(4,12.1f,4,12,11,coral);break;
                    case "solar_panel":Lid(1,12.1f,1,15,15,Color.white,"solar_panel");break;
                    case "workbench":Lid(1,12.1f,1,15,15,Color.white,"crafting_table_top");break;
                }
                if(m.grade>0)Lid(.5f,12.18f,0,15.5f,1,GradeTint(m));
                Turn(first,m);return;
            }
            if(m.id=="workbench"||m.id=="kiln")
            {
                Workshop(m);Turn(first,m);return;
            }
            Lid(.1f,.035f,.2f,15.9f,15.95f,baseSteel);
            Block(.35f,.05f,.4f,15.65f,2.6f,15.6f,steel);
            Block(.55f,2.6f,.55f,15.45f,3.1f,15.45f,baseSteel);
            switch(m.id)
            {
                case "generator":
                    Block(1,3,1,15,12,15,housing,"iron_block");
                    Front(1,3,.96f,15,12,Color.white,"generator");
                    Lid(1,12.02f,1,15,15,Color.white,"generator_top");
                    Block(1,3,11,3,14,14.9f,bright,"cut_copper");
                    Block(13,3,11,15,14,14.9f,bright,"cut_copper");
                    Block(3.5f,12,3,12.5f,12.65f,12,steel);
                    Lid(4,12.72f,3.5f,12,11.5f,dark);
                    Block(1.4f,11.9f,1,2.9f,13.1f,10,cyan);
                    Block(13.1f,11.9f,1,14.6f,13.1f,10,cyan);
                    break;
                case "miner":
                    Block(1,3,1,15,6,15,cool,"miner_top");
                    Lid(3,6.1f,3,13,13,dark);
                    for(int j=0;j<2;j++)
                    {
                        float u=j==0?1:12.5f;
                        Block(u,6,2,u+2.5f,14,14,amber,"iron_block");
                        Block(u,13,2,u+2.5f,14.6f,14,amber);
                        for(int i=0;i<3;i++)Lid(u,14.66f,3+i*4,u+2.5f,4+i*4,dark);
                    }
                    Block(1,6,1,15,10,3,steel);
                    Front(1,2.9f,.95f,15,10,bright,"miner");
                    Block(3,10,12,13,13.3f,14,cool,"iron_block");
                    break;
                case "furnace":
                    Block(1,3,.8f,15,12.3f,15,bright,"furnace_side");
                    Lid(1,12.34f,1,15,15,Color.white,"furnace_top");
                    Front(1,3,.74f,15,12.3f,Color.white,"blast_furnace_front");
                    Block(2,11.9f,9,6,15.8f,14,Color.white,"iron_block");
                    Block(9,11.9f,10,14,14.4f,14,Color.white,"iron_block");
                    Lid(2.6f,15.84f,9.7f,5.4f,13.4f,dark);
                    Lid(9.7f,14.44f,10.7f,13.3f,13.3f,dark);
                    Block(1.8f,12.3f,1.8f,14.2f,13,8,dark);
                    for(int i=0;i<4;i++)Block(2.6f+i*3,13,2,3.8f+i*3,13.65f,7.8f,steel);
                    break;
                case "assembler":
                    Block(1,3,.8f,15,7.5f,15,bright,"molecular_assembler");
                    Lid(2,7.57f,2,14,14,Color.white,"interface");
                    Lid(4,7.65f,4,12,12,violet,"fluix_block");
                    for(int i=0;i<2;i++)
                    {
                        float a=i*12+1;
                        Block(a,7.5f,1,a+2,10.5f,15,steel);
                        Block(a,10.5f,1,a+2,11.5f,15,bright,"iron_block");
                    }
                    Block(1,7.4f,12.5f,15,9,14.5f,violet);
                    Block(1,7.4f,.7f,15,9,2.5f,steel);
                    break;
                case "terminal":
                    Block(1,3,.8f,15,7,15,bright,"drive_side");
                    Front(1,3,.76f,15,7,bright,"drive_front");
                    Lid(1,7.04f,.8f,15,15,cool,"drive_top");
                    Block(2,7,1,14,7.9f,6,steel);
                    for(int row=0;row<2;row++)for(int i=0;i<5;i++)
                        Lid(2.6f+i*2.25f,8,1.65f+row*1.9f,4.4f+i*2.25f,3.05f+row*1.9f,housing);
                    Block(5,7,9,11,10,13,baseSteel);
                    Block(1,8,7.4f,15,15,14.6f,baseSteel);
                    Lid(1.6f,15.04f,8,14.4f,14,bright,"terminal");
                    Front(1.6f,8.4f,7.35f,14.4f,14.6f,dark);
                    if(m.online)
                    {
                        Lid(3,15.12f,9,13,13,new Color(.14f,.52f,.52f));
                        Lid(4,15.16f,11,12,12,mint);
                        Lid(4,15.16f,9.5f,9,10.35f,mint);
                        Front(3,12,7.28f,13,13,mint);
                        Front(3,10,7.28f,9,11,mint);
                    }
                    break;
                case "controller":
                    Block(1,3,1,15,14,15,Color.white,m.online?"controller_powered":"controller");
                    for(int a=0;a<2;a++)for(int b=0;b<2;b++)
                    {
                        float u=1+11*a,v=1+11*b;
                        Block(u,3,v,u+3,15.5f,v+3,bright,"iron_block");
                    }
                    Lid(4,14.15f,4,12,12,Color.white,"quantum_link");
                    break;
                case "cpu":
                    Block(1,3,1,15,13.5f,15,Color.white,"cpu");
                    Front(2,4,.9f,14,12,Color.white,"drive_front");
                    for(int row=0;row<3;row++)
                    {
                        Block(1,4+row*3,1,2.1f,5.1f+row*3,15,bright,"iron_block");
                        Block(13.9f,4+row*3,1,15,5.1f+row*3,15,bright,"iron_block");
                    }
                    break;
                default:IndustrialBody(m);break;
            }
            if(m.grade>0||m.Stations>1)FrameTrim(m);
            Turn(first,m);
        }
        void Cable(Machine m)
        {
            int mask=Connections(m,false);
            bool left=(mask&1)!=0,right=(mask&2)!=0;
            bool north=(mask&4)!=0,south=(mask&8)!=0;
            bool above=(mask&16)!=0,below=(mask&32)!=0;
            var stripe=m.online?Art.Gemini||Art.Classic?Art.Current.wire:m.terminal?mint:amber:offline;
            if(left||right)
            {
                int lo=left?0:8,hi=right?16:8;
                Block(lo,1.4f,6,hi,4.7f,10,dark);
                Block(lo,2.1f,6.5f,hi,5.1f,9.5f,Color.white,"cable_skin");
                Lid(lo,5.15f,7.55f,hi,8.45f,stripe);
            }
            if(north||south)
            {
                int lo=south?0:8,hi=north?16:8;
                Block(6,1.4f,lo,10,4.7f,hi,dark);
                Block(6.5f,2.1f,lo,9.5f,5.1f,hi,Color.white,"cable_skin");
                Lid(7.55f,5.15f,lo,8.45f,hi,stripe);
            }
            if(above||below)
            {
                Block(6,below?0:3,6,10,above?16:6,10,Color.white,"cable_skin");
                Front(7.3f,below?0:3,5.94f,8.7f,above?16:6,stripe);
            }
            Lid(4,.04f,4,12,12,baseSteel);
            Block(4.8f,.1f,4.8f,11.2f,5.8f,11.2f,steel);
            Lid(5.6f,5.84f,5.6f,10.4f,10.4f,dark);
            Front(6,2,4.74f,10,4.5f,stripe);
        }

        void Animate(Machine m)
        {
            Location(m);
            var signal=!m.enabled?offline:!m.online?coral:
                (m.id=="cpu"||m.patterns.Count!=0)&&!m.connected?amber:m.active?mint:cyan;
            if(m.id=="cable")
            {
                Lid(6.25f,5.91f,6.25f,9.75f,9.75f,m.online?m.terminal?mint:amber:offline,"",m.online?3:0);
                return;
            }
            if(m.id=="pipe"){PipeFlow(m);return;}
            if(Factory.ShellPart(m.id)||Factory.Multi(m.id)){ShellDetail(m,signal);return;}
            if(Art.Classic||Art.Gemini){PackMotion(m,signal);return;}
            int start=mesh.Count;
            if(compact)
            {
                if(m.id=="workbench"||m.id=="kiln")return;
                Lid(3,12.35f,1,13,3,signal);
                Turn(start,m);
                return;
            }
            float pace=(m.uid%31)*.91f+(m.active?clock:0);
            if(m.id=="workbench")return;
            if(m.id=="kiln")
            {
                if(factory.kilnHeat>0)
                {
                    Front(4,3,.38f,12,6,coral,"",3);
                    Front(5,3,.31f,5+6*Mathf.Clamp01(factory.kilnHeat/7f),4.6f,amber,"",3);
                    Lid(10.2f,15.18f,10.2f,12.8f,12.8f,coral,"",3);
                }
                Turn(start,m);return;
            }
            switch(m.id)
            {
                case "generator":
                    for(int i=0;i<4;i++)
                    {
                        float a=pace*2.9f+i*Mathf.PI*.5f;
                        var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*U;
                        var n=new Vector3(-d.z,0,d.x);
                        var p=new Vector3(x+.5f,y+13*U,z+7.5f*U);
                        mesh.Face(p+d*.62f,p+d*1.1f+n*1.1f,p+d*3.45f+n*.91f,p+d*3.6f-n*.61f,mesh.atlas.solid,housing);
                    }
                    Block(7,13,6.5f,9,14,8.5f,m.online?amber:offline);
                    break;
                case "miner":
                    float phase=(m.active?Mathf.Sin(pace*4.7f):1);
                    float rod=10.6f+phase*1.4f;
                    Block(6,6,5,10,rod,10,steel);
                    Block(4.6f,rod,4,11.4f,rod+2.8f,11,bright,"iron_block");
                    Lid(5.9f,rod+2.86f,5.3f,10.1f,9.7f,WorldSurface.OreTint(m.ore));
                    Block(3.4f,rod,6,4.6f,rod+1.7f,9,amber);
                    Block(11.4f,rod,6,12.6f,rod+1.7f,9,amber);
                    break;
                case "assembler":
                    float position=7+3.7f*(m.active?Mathf.Sin(pace*2.3f):1);
                    Block(1.2f,11.55f,position,14.8f,13.8f,position+2.3f,bright,"iron_block");
                    float u=6f+(m.active?Mathf.Cos(pace*3f)*3f:0);
                    Block(u,10,position-.55f,u+4,15,position+2.85f,baseSteel);
                    Lid(u+.5f,15.1f,position,u+3.5f,position+2.3f,m.active?violet:steel,"",m.active?3:0);
                    break;
                case "furnace":
                    if(m.active)
                    {
                        Front(1,3,.68f,15,12.3f,bright,"furnace");
                        for(int i=0;i<3;i++)
                            Lid(3.8f+i*3,13.1f,2.3f,5.55f+i*3,7.4f,(i==1?amber:coral),"",3);
                        float f=Mathf.Repeat(pace,1f);
                        float size=.45f+f*.7f;
                        Block(3+f,16+f*6,10,3+f+size,16+f*6+size,10+size,Color.Lerp(amber,steel,f));
                    }
                    break;
                case "controller":
                    if(m.online)
                    {
                        Lid(4,14.23f,7,12,9,cyan,"",3);
                        Lid(7,14.25f,4,9,12,cyan,"",3);
                        float d=14.4f+Mathf.Sin(pace*3)*.41f;
                        Block(6.5f,d,6.5f,9.5f,d+1.1f,9.5f,mint);
                    }
                    break;
                case "terminal":case "cpu":break;
                default:
                    IndustrialMotion(m,signal,pace);
                    Turn(start,m);
                    return;
            }
            float level=m.id=="terminal"?8.25f:m.id=="assembler"?9.3f:m.id=="miner"?10.3f:
                m.id=="furnace"?12.7f:m.id=="controller"?14.4f:m.id=="cpu"?13.8f:12.4f;
            Lid(4,level,.8f,12,2.45f,dark);
            if(m.Stations>1)BayLights(m,level);
            else
            {
                Lid(4.4f,level+.1f,1.07f,11.6f,2.18f,signal,"",m.active?3:0);
                if(m.active&&m.progress>0)
                    Lid(4.4f,level+.2f,1.07f,4.4f+7.2f*Mathf.Min(1,m.progress),2.18f,bright);
            }
            Front(3,.6f,.32f,7,1.6f,signal);
            Turn(start,m);
        }
        public void Dispose(){shells.Dispose();detail.Dispose();}
    }
}
