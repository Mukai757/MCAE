using System;
using UnityEngine;

namespace FullPower
{
    // Positions use 16 model units per voxel. Fixed parts are batched once;
    // moving parts and indicators are rebuilt without touching the simulation.
    internal sealed partial class PlantRenderer
    {
        static readonly Color jade=new Color(.30f,.86f,.63f);
        static readonly Color optic=new Color(.49f,.89f,1f);
        static readonly Color indigo=new Color(.27f,.21f,.55f);
        static readonly Color sulfur=new Color(.92f,.90f,.22f);
        static readonly Color porcelain=new Color(.91f,.925f,.88f);
        static readonly Color graphite=new Color(.22f,.25f,.28f);
        static readonly Color lilac=new Color(.89f,.69f,1f);

        static Color GradeTint(Machine m)=>m.grade switch
        {
            1=>new Color(.52f,.69f,.85f),2=>amber,3=>new Color(.99f,.37f,.20f),4=>mint,_=>violet
        };
        void Rim(float a,float b,float c,float p,float r,float thickness,Color tint,float fx=0)
        {
            mesh.Rim(x+a*U,y+b*U,z+c*U,(p-a)*U,(r-c)*U,thickness*U,tint,fx);
        }
        Vector3 Pt(float a,float b,float c)=>new Vector3(x+a*U,y+b*U,z+c*U);
        void Rotor(float a,float b,float c,float radius,float phase,Color tint,int count=5)
        {
            var centre=Pt(a,b,c);
            for(int i=0;i<count;i++)
            {
                float angle=phase+i*Mathf.PI*2/count;
                Vector3 d=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(radius*U);
                Vector3 n=new Vector3(-d.z,0,d.x);
                mesh.Face(centre+d*.18f,centre+d*.34f+n*.28f,centre+d*.91f+n*.31f,centre+d-n*.11f,
                    mesh.atlas.solid,tint);
            }
            float h=radius*.21f;
            Block(a-h,b-.1f,c-h,a+h,b+.68f,c+h,brass);
        }
        void Rising(float a,float b,float c,float speed,Color tint,float scale=1)
        {
            float f=Mathf.Repeat(speed,1);
            float size=(.62f+f*.88f)*scale;
            float left=a+f*f*1.8f,low=b+f*6.4f;
            Block(left,low,c,left+size,low+size,c+size,Color.Lerp(tint,baseSteel,f*.77f));
        }
        void FrameTrim(Machine m)
        {
            var paint=GradeTint(m);
            Block(.42f,.94f,.31f,15.58f,2.08f,1.4f,paint);
            for(int i=0;i<2;i++)
            {
                float a=.33f+i*14.16f;
                Block(a,1.8f,.38f,a+1.16f,12.6f,1.65f,paint);
                Block(a,2,14.2f,a+1.16f,13.4f,15.52f,paint);
                Lid(a,13.46f,14.23f,a+1.16f,15.43f,bright);
            }
            for(int i=0;i<m.grade;i++)
                Front(13.52f-i*1.42f,.75f,.19f,14.42f-i*1.42f,2.25f,i<(m.augments?.Count??0)?bright:dark);
        }
        void BayLights(Machine m,float level)
        {
            int n=m.Stations;
            float spacing=11f/n;
            Block(2.25f,level-.1f,.68f,13.75f,level+.4f,2.9f,baseSteel);
            for(int i=0;i<n;i++)
            {
                float a=2.51f+i*spacing,w=spacing-.16f;
                bool on=m.BayActive(i);
                var color=on?mint:m.BayProduct(i)!=""?amber:offline;
                Lid(a,level+.46f,.87f,a+w,2.7f,color,"",on?3:0);
                float progress=Mathf.Clamp01(m.BayProgress(i));
                if(progress>0)Lid(a,level+.53f,.87f,a+w,.87f+progress*1.83f,bright);
                Front(a,level,.58f,a+w,level+.45f,color);
            }
        }
        void Workshop(Machine m)
        {
            if(m.id=="workbench")
            {
                for(int i=0;i<2;i++)for(int j=0;j<2;j++)
                {
                    float a=1+i*11,c=1+j*11;
                    Block(a,0,c,a+3,9.5f,c+3,Color.white,"oak_log");
                }
                Block(2,2,2,14,4,14,bright,"plank");
                Block(1,5,2,15,10,14,Color.white,"dark_oak_planks");
                Front(1,4.2f,1.9f,15,10,Color.white,"crafting_table_front");
                Block(.4f,9.8f,.4f,15.6f,12,15.6f,Color.white,"plank");
                Lid(.45f,12.07f,.45f,15.55f,15.55f,bright,"crafting_table_top");
                Block(2,12.1f,4,2.87f,12.82f,11,brass);
                Block(1,12.12f,10,4.1f,13.48f,12.2f,housing);
                return;
            }
            Block(.3f,0,.3f,15.7f,2,15.7f,steel,"stone");
            Block(.6f,2,.6f,15.4f,11,15.4f,Color.white,"stone");
            Front(.6f,2,.55f,15.4f,11,bright,"furnace_front");
            Block(1,11,1,15,12.3f,15,Color.white,"smooth_stone");
            Lid(2,12.4f,2,8,9,dark);
            for(int i=0;i<3;i++)Block(2.25f+2*i,12.35f,2.1f,3+2*i,12.95f,8.9f,steel);
            Block(9,12.25f,9,14,15,14,Color.white,"brick");
            Lid(10,15.06f,10,13,13,dark);
        }

        // A common bolted base leaves room for connectors, including when
        // several adjacent machines face in different directions.
        void Bed(string tile,float h=7)
        {
            Block(.8f,3,.8f,15.2f,h,15.2f,housing,"iron_block");
            Front(1,3,.74f,15,h,Color.white,tile);
            Lid(1.5f,h+.06f,1.5f,14.5f,14.5f,steel);
        }
        void Tank(float a,float p,float top,Color tint,string tile="iron_block")
        {
            Block(a,4,4,p,top,13,tint,tile);
            Block(a-.32f,top,3.7f,p+.32f,top+.8f,13.3f,steel);
            Lid(a+.3f,top+.88f,4.4f,p-.3f,12.5f,bright);
            Lid(a+.9f,top+.95f,5.1f,p-.9f,11.8f,tint);
            Front(a+.45f,6,3.9f,p-.45f,top-1,dark);
        }
        void IndustrialBody(Machine m)
        {
            switch(m.id)
            {
                case "coal_generator":
                    Bed("coal_generator",11);
                    Block(1,11.1f,8,5,15.4f,14.2f,graphite,"grate");
                    Block(11,11.1f,8,15,15.4f,14.2f,graphite,"grate");
                    for(int i=0;i<2;i++)
                    {
                        float a=1+i*10;
                        Rim(a,15.47f,8,a+4,14.2f,.6f,brass);
                        Lid(a+.65f,15.5f,8.64f,a+3.35f,13.55f,dark);
                    }
                    Block(1.6f,11,1.65f,14.4f,11.9f,7.46f,dark);
                    for(int i=0;i<5;i++)Block(1.9f+i*2.52f,11.9f,1.8f,3.1f+i*2.52f,12.7f,7.3f,steel);
                    break;
                case "solar_panel":
                    Block(6,3,6,10,10,10,cool,"iron_block");
                    Block(1,7.8f,6,15,9.2f,10,steel);
                    SolarTile(.35f,.4f,15.65f,15.6f,cool,0);
                    Front(.35f,6.6f,.4f,15.65f,7.18f,steel);
                    break;
                case "energy_cell":
                    Block(1,3,1,15,13.25f,15,bright,"energy_cell");
                    Block(.8f,12.9f,.8f,15.2f,14,15.2f,steel);
                    Lid(1.5f,14.04f,1.5f,14.5f,14.5f,Color.white,"energy_cell7");
                    for(int side=0;side<2;side++)
                    {
                        float a=1+side*11;
                        Block(a,14,10,a+3,15.55f,13.7f,side==0?ruby:cool);
                    }
                    Lid(2,14.12f,2.3f,14,8,baseSteel);
                    Front(2,5,.94f,14,8,dark);
                    break;
                case "flux_sender":case "flux_receiver":case "exchange":
                    Bed(m.id,6.2f);
                    bool tx=m.id=="flux_sender";
                    var dye=tx?coral:m.id=="exchange"?mint:cyan;
                    Block(6,6,6,10,14.8f,10,bright,"iron_block");
                    for(int i=0;i<3;i++)
                    {
                        float b=7+i*2.6f,w=tx?5-i:3+i;
                        Block(8-w,b,8-w,8+w,b+1.1f,8+w,dye,"iron_block");
                        Lid(8-w+.6f,b+1.15f,8-w+.6f,8+w-.6f,8+w-.6f,baseSteel);
                    }
                    if(m.id=="exchange")
                    {
                        Block(3,13,7,13,14.4f,9,brass);
                        Block(7,13,3,9,14.4f,13,brass);
                    }
                    break;
                case "engineering":
                    Bed("engineering",6);
                    Block(2,6,10,14,9,14,amber);
                    for(int i=0;i<4;i++)Lid(3+3*i,9.1f,10.2f,4.3f+3*i,13.8f,dark);
                    Block(6,8,10,10,14.5f,14,steel);
                    Block(6.4f,13,1.5f,9.6f,15.2f,14,amber);
                    for(int i=0;i<3;i++)Lid(6.4f,15.3f,3+4*i,9.6f,4.2f+4*i,graphite);
                    Lid(1.8f,6.15f,1.5f,14.2f,9.5f,bright,"tiles");
                    break;
                case "me_drive":case "job_memory":case "coprocessor":
                    Block(.84f,3,.84f,15.16f,13,15.16f,cool,"drive_side");
                    Front(1,3,.77f,15,13,Color.white,m.id=="me_drive"?"drive_front":m.id);
                    Lid(.9f,13.05f,.9f,15.1f,15.1f,bright,"drive_top");
                    if(m.id=="me_drive")
                    {
                        Block(1.75f,13,1.75f,14.25f,13.7f,14.25f,baseSteel);
                        for(int row=0;row<5;row++)for(int col=0;col<2;col++)
                        {
                            float a=2.2f+6.2f*col,c=2.35f+2.35f*row;
                            Lid(a,13.76f,c,a+5.4f,c+1.78f,dark);
                        }
                    }
                    else if(m.id=="job_memory")
                    {
                        for(int i=0;i<3;i++)
                        {
                            Block(1.5f,13.1f,2+i*4,14.5f,14.5f,4.8f+i*4,indigo);
                            Lid(2,14.55f,2.5f+i*4,13.8f,4.3f+i*4,lilac,"storage_cell_64k");
                        }
                    }
                    else
                    {
                        Block(3,13,3,13,14,13,dark);
                        Lid(4,14.06f,4,12,12,bright,"material_calculation_processor");
                        for(int i=0;i<4;i++)for(int j=0;j<2;j++)
                            Lid(1+j*12,13.2f,3+i*3,3+j*12,4+i*3,brass);
                    }
                    break;
                case "pump":
                    Bed("pump",6);
                    Block(2,6,3,6,12,13,enamel,"iron_block");
                    Block(10,6,3,14,12,13,enamel,"iron_block");
                    Block(1,6,11,15,8.8f,14,brass);
                    Lid(6,6.2f,3.5f,10,10.5f,liquids[0]);
                    break;
                case "fluid_port":
                    Bed("fluid_port",6);
                    Tank(3,13,13,enamel);
                    Block(1,6,6,3,10,10,brass);Block(13,6,6,15,10,10,brass);
                    break;
                case "turbine":case "condenser":
                    Bed(m.id,9.3f);
                    if(m.id=="turbine")
                    {
                        Block(1.6f,9.3f,1.6f,14.4f,10.6f,14.4f,brass);
                        Lid(2,10.7f,2,14,14,dark);
                        Block(1,9.4f,13.5f,15,12.7f,15,steel);
                    }
                    else
                    {
                        for(int i=0;i<6;i++)
                        {
                            float a=1.4f+2.32f*i;
                            Block(a,9.4f,3,a+1.3f,13.4f,14,housing,"iron_block");
                            Lid(a,13.5f,3,a+1.3f,14,enamel);
                        }
                        Block(1,9.4f,1,15,11.5f,3,brass);
                    }
                    break;
                case "electrolyzer":case "chemical":
                    Bed(m.id,5);
                    Tank(1.4f,6.8f,13.6f,m.id=="chemical"?jade:liquids[3]);
                    Tank(9.2f,14.6f,13.6f,m.id=="chemical"?amber:liquids[4]);
                    Block(6.5f,10,9,9.5f,12.2f,11.5f,brass);
                    break;
                case "press":
                    Bed("press",5.6f);
                    Block(1,5.6f,5,3.2f,14.5f,14,cool,"iron_block");
                    Block(12.8f,5.6f,5,15,14.5f,14,cool,"iron_block");
                    Block(1,13,4,15,15.2f,14,graphite);
                    Block(3.5f,5.7f,2,12.5f,6.6f,13,brass);
                    for(int i=0;i<4;i++)Lid(1.4f+3.45f*i,15.27f,4.5f,3.2f+3.45f*i,13.5f,amber);
                    break;
                case "scanner":case "replicator":case "uu_maker":
                    Bed(m.id,7);
                    Color mark=m.id=="scanner"?cyan:m.id=="replicator"?mint:violet;
                    Rim(2,7.16f,2,14,14,1,mark);
                    Lid(3.1f,7.2f,3.1f,12.9f,12.9f,dark);
                    for(int i=0;i<2;i++)for(int j=0;j<2;j++)
                    {
                        float a=1.3f+11.3f*i,c=1.3f+11.3f*j;
                        Block(a,7,c,a+2.1f,13.8f,c+2.1f,steel);
                        Block(a,13.8f,c,a+2.1f,14.5f,c+2.1f,mark);
                    }
                    break;
                default:Block(1,3,1,15,12,15,Color.white,m.id);break;
            }
        }
        void IndustrialMotion(Machine m,Color signal,float pace)
        {
            int pulse=m.active?3:0;
            float light=6.25f;
            switch(m.id)
            {
                case "coal_generator":
                    light=11.6f;
                    if(m.fuelFlow>0)
                    {
                        for(int i=0;i<4;i++)Lid(3.2f+i*2.52f,12,2,4.36f+i*2.52f,7,coral,"",3);
                        Rising(2,15.6f,11,pace*.78f,offline);
                        Rising(12,15.6f,11,pace*.78f+.52f,offline);
                    }
                    break;
                case "solar_panel":
                    float solar=m.enabled?factory.DayPower/240f:0;
                    for(int i=0;i<3;i++)for(int j=0;j<3;j++)
                    {
                        float a=1+4.8f*i,c=1+4.8f*j;
                        Color tint=Color.Lerp(new Color(.10f,.16f,.24f),new Color(.11f,.40f,.80f),solar);
                        SolarTile(a,c,a+4.25f,c+4.25f,tint);
                        SolarTile(a+1.85f,c,a+2.23f,c+4.25f,Color.Lerp(steel,optic,solar),.09f);
                    }
                    Front(5,6.6f,.32f,11,7.2f,signal);
                    return;
                case "energy_cell":
                    light=14.25f;
                    float ratio=Mathf.Clamp01(m.stored/(float)Factory.CellEnergy);
                    Color flow=m.cellFlow>0?mint:m.cellFlow<0?amber:cyan;
                    for(int i=0;i<6;i++)Lid(2.4f+i*1.91f,14.23f,2.8f,3.87f+i*1.91f,7.47f,
                        ratio>i/6f?flow:steel,"",ratio>i/6f?pulse:0);
                    if(ratio>0)Front(2,5,.85f,2+12*ratio,8,flow,"",pulse);
                    break;
                case "flux_sender":case "flux_receiver":case "exchange":
                    var flare=m.id=="flux_sender"?coral:m.id=="exchange"?mint:cyan;
                    Block(6,14.7f,6,10,15.72f,10,m.online?flare:offline,"",pulse);
                    if(m.active)
                    {
                        float f=Mathf.Repeat(pace*.9f,1);
                        if(m.id=="flux_receiver")f=1-f;
                        float w=2+4.8f*f;
                        Rim(8-w,15.75f+1.6f*f,8-w,8+w,8+w,.52f,Color.Lerp(flare,dark,f*.63f),3);
                    }
                    break;
                case "engineering":
                    float pos=5+3*Mathf.Sin(pace*2.6f);
                    float reach=m.active?10+1.95f*Mathf.Sin(pace*4.6f):10;
                    Block(5.55f,13,pos,10.45f,15.65f,pos+2.38f,steel);
                    Block(7.35f,reach,pos+.45f,8.65f,13,pos+1.91f,bright);
                    Block(6.55f,reach-1.5f,pos,9.45f,reach,pos+2.4f,amber);
                    break;
                case "me_drive":
                    var subnet=factory.Subnet(m.uid);
                    if(subnet!=null)
                    {
                        for(int i=0;i<Math.Min(10,subnet.cells.Count);i++)
                        {
                            float a=2.2f+6.2f*(i%2),c=2.35f+2.35f*(i/2);
                            var led=subnet.cells[i] switch {"cell_1k"=>cyan,"cell_4k"=>mint,"cell_16k"=>amber,_=>violet};
                            Lid(a+.12f,13.83f,c+.13f,a+5.28f,c+1.63f,steel);
                            Lid(a+.44f,13.91f,c+.3f,a+1.7f,c+1.5f,subnet.Online?led:offline,"",pulse);
                            Lid(a+2,13.91f,c+.55f,a+4.7f,c+1.23f,housing);
                        }
                        if(subnet.Capacity>0)
                        {
                            float fraction=Mathf.Clamp01(subnet.Used/(float)subnet.Capacity);
                            if(fraction>0)Front(1.5f,3.2f,.66f,1.5f+13*fraction,4.15f,fraction>.92f?amber:mint);
                        }
                    }
                    light=13.22f;break;
                case "job_memory":case "coprocessor":
                    light=13.32f;
                    if(m.online)
                        for(int i=0;i<3;i++)Front(3+i*3.6f,5,.7f,4+i*3.6f,6.7f,m.connected?mint:amber,"",pulse);
                    break;
                case "pump":
                    float rod=m.active?10.1f+2.14f*Mathf.Sin(pace*4.3f):9.5f;
                    Block(6.6f,6,6,9.4f,rod,9,brass);
                    Block(5.4f,rod,4.3f,10.6f,rod+1.93f,10.4f,cool,"iron_block");
                    Lid(6.3f,rod+2,5,9.7f,9.64f,liquids[0],"",pulse);
                    break;
                case "fluid_port":
                    int port=Mathf.Clamp(m.unit?.port??0,0,liquids.Length-1);
                    Lid(5,14,5.5f,11,11.5f,liquids[port],"",pulse);
                    Front(4,6,3.75f,12,12,liquids[port],"",pulse);
                    Arrow(8,14.09f,8.5f,m.unit?.exporting==true,bright);
                    break;
                case "turbine":light=9.5f;Rotor(8,11,8,5.06f,pace*5f,optic,7);break;
                case "condenser":
                    light=11.6f;
                    if(m.active)for(int i=0;i<5;i++)Lid(2.85f+2.32f*i,11.75f,4,3.5f+2.32f*i,13,liquids[0],"",3);
                    break;
                case "electrolyzer":case "chemical":
                    for(int i=0;i<2;i++)
                    {
                        float a=2.3f+i*7.8f;
                        float f=.2f+.62f*(m.active?Mathf.Repeat(pace*.43f+i*.5f,1):.3f);
                        Color content=m.id=="chemical"?(i==0?jade:amber):liquids[3+i];
                        Front(a,6.25f,3.81f,a+3.6f,6.25f+6f*f,content,"",pulse);
                        if(m.active)Front(a+1.2f,7.5f+5*f,3.78f,a+2.02f,8.08f+5*f,bright);
                    }
                    light=5.3f;break;
                case "press":
                    float press=m.active?10.9f-2.6f*Mathf.Pow(Mathf.Sin(m.progress*Mathf.PI),4):11.2f;
                    Block(6,press,6,10,13,11,housing,"iron_block");
                    Block(3.48f,press-1.57f,3.2f,12.52f,press,12.6f,steel);
                    Front(4,press-1.44f,3.1f,12,press-.36f,amber);
                    light=5.8f;break;
                case "scanner":case "replicator":case "uu_maker":
                    Color hue=m.id=="scanner"?cyan:m.id=="replicator"?mint:violet;
                    string sample=m.unit?.sample;
                    if(m.id=="uu_maker")sample="uu";
                    if(!string.IsNullOrEmpty(sample))
                    {
                        float v=m.active?9.4f+Mathf.Sin(pace*2.5f)*.85f:8;
                        Block(5.5f,v,5.5f,10.5f,v+4.28f,10.5f,bright,sample);
                    }
                    if(m.active)
                    {
                        float layer=10.91f+3.16f*Mathf.Sin(pace*2.45f);
                        Rim(3.64f,layer,3.64f,12.36f,12.36f,.62f,hue,3);
                        Front(3.5f,layer,3.32f,12.5f,layer+.56f,hue,"",3);
                    }
                    light=7.35f;break;
            }
            Front(3,.55f,.3f,7,1.64f,signal);
            Lid(4.2f,light,.81f,11.8f,1.77f,signal,"",pulse);
            if(m.active&&m.progress>0)Lid(4.2f,light+.06f,.81f,4.2f+7.6f*Mathf.Clamp01(m.progress),1.77f,bright);
        }
        void SolarTile(float a,float c,float p,float r,Color color,float offset=.055f)
        {
            float low=7+c*.43f+offset,high=7+r*.43f+offset;
            mesh.Face(Pt(a,low,c),Pt(a,high,r),Pt(p,high,r),Pt(p,low,c),mesh.atlas.solid,color);
        }
        void Arrow(float a,float b,float c,bool outward,Color tint)
        {
            float dir=outward?-1:1;
            Lid(a-.55f,b,c-2.5f,a+.55f,c+2.5f,tint);
            for(int i=1;i<=2;i++)
            {
                float v=c+dir*(2.2f-i*.91f);
                Lid(a-i-.47f,b,v-.45f,a-i+.47f,v+.45f,tint);
                Lid(a+i-.47f,b,v-.45f,a+i+.47f,v+.45f,tint);
            }
        }
    }
}
