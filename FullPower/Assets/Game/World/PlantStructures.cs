using System;
using UnityEngine;

namespace FullPower
{
    internal sealed partial class PlantRenderer
    {
        // Compute the block's local position from its saved controller, without
        // allocating construction plans or changing the simulation each frame.
        readonly struct Deck
        {
            public readonly Machine owner;
            public readonly int dx,dy,dz,half,depth,roof,rot;
            public bool Top=>dy==roof;
            public bool Centre=>Top&&dx==0&&dz==depth/2;
            public bool Edge=>Math.Abs(dx)==half||dz==0||dz==depth-1;
            public Deck(Machine part,Machine host)
            {
                owner=host;
                rot=(host?.rot??part.rot)&3;
                int a=part.x-(host?.x??part.x),c=part.z-(host?.z??part.z);
                for(int i=0;i<rot;i++){int tmp=a;a=-c;c=tmp;}
                dx=a;dz=c;dy=part.y-(host?.y??part.y);
                half=host?.id=="reactor"||host?.id=="fusion_plant"||host?.id=="launchpad"?2:1;
                depth=host?.id=="line_factory"?6:2*half+1;
                roof=host?.id switch{"high_furnace" or "reactor"=>3,"fusion_plant" or "dyson"=>4,"launchpad"=>0,_=>2};
            }
        }
        static Color Family(string id)=>id switch
        {
            "high_furnace"=>amber,"reactor"=>sulfur,"fusion_plant"=>cyan,"steam_boiler"=>optic,
            "line_factory"=>violet,"launchpad"=>coral,"dyson"=>brass,_=>housing
        };
        static Color Hatch(string id)=>id=="input_hatch"?mint:id=="output_hatch"?cyan:amber;
        static bool IsHatch(string id)=>id=="input_hatch"||id=="output_hatch"||id=="energy_hatch";
        Deck Part(Machine m)
        {
            var host=Factory.Multi(m.id)?m:factory.OwnerOf(m);
            return new Deck(m,host?.unit?.formed==true?host:null);
        }
        void Shell(Machine m)
        {
            var part=Part(m);
            int start=mesh.Count;
            string id=part.owner?.id;
            var accent=Family(id??m.id);
            bool ctrl=Factory.Multi(m.id),hatch=IsHatch(m.id),coil=m.id=="coil";
            bool pad=id=="launchpad";
            if(hatch)accent=Hatch(m.id);
            if(coil)
            {
                var metal=part.owner?.unit?.heat>=5400?violet:part.owner?.unit?.heat>=3600?bright:copper;
                Block(0,0,0,16,16,16,graphite,"iron_block");
                for(int i=0;i<(compact?1:3);i++)
                {
                    float b=compact?2:1+i*5;
                    Block(-.05f,b,-.05f,16.05f,b+(compact?12:3.8f),16.05f,metal,"coil");
                }
                if(part.owner==null)Lid(.4f,16.06f,.4f,15.6f,15.6f,bright,"coil");
            }
            else if(ctrl||hatch)
            {
                Block(0,0,0,16,16,16,Art.Classic||Art.Gemini?Color.white:baseSteel,Art.Classic?"machine_shell":Art.Gemini?"casing":"iron_block");
                Front(1,1,-.05f,15,15,bright,m.id);
                Front(1,13.7f,-.1f,15,15,accent);
                Lid(.5f,16.05f,.5f,15.5f,15.5f,cool,"casing");
                if(hatch)
                {
                    Lid(2.7f,16.12f,2.7f,13.3f,13.3f,dark);
                    Rim(2.7f,16.18f,2.7f,13.3f,13.3f,.88f,accent);
                    if(m.id=="energy_hatch")Lid(4,16.24f,4,12,12,bright,"energy_hatch");
                    else Arrow(8,16.26f,8,m.id=="output_hatch",accent);
                }
                else
                {
                    Lid(2,16.13f,2,14,14,bright,m.id);
                    Rim(1.2f,16.19f,1.2f,14.8f,14.8f,.82f,accent);
                }
            }
            else if(pad&&part.dy==1)
            {
                Block(0,0,0,16,3,16,steel);
                Block(3,3,2,13,15,14,amber,"grate");
                Block(2,14,1,14,16,15,graphite);
                Lid(3,16.08f,2,13,14,coral);
            }
            else
            {
                Color panel=id=="reactor"||id=="steam_boiler"?porcelain:id=="fusion_plant"||id=="dyson"?steel:housing;
                if(Art.Classic||Art.Gemini)panel=Color.white;
                Block(0,0,0,16,16,16,pad&&!Art.Classic?steel:panel,pad?"steel_floor":"casing");
                if(part.Top||part.owner==null)
                {
                    if(part.Edge)
                    {
                        if(part.dz==0)Lid(0,16.08f,1,16,2.2f,accent);
                        if(part.dz==part.depth-1)Lid(0,16.08f,13.8f,16,15,accent);
                        if(part.dx==-part.half)Lid(1,16.1f,0,2.2f,16,accent);
                        if(part.dx==part.half)Lid(13.8f,16.1f,0,15,16,accent);
                    }
                    if(!compact&&!pad&&(!Art.Classic||part.dx!=0&&part.dz%2==0))
                    {
                        Lid(3,16.06f,3,13,13,bright,"grate");
                        if(part.dx!=0)
                            for(int i=0;i<3;i++)Lid(4.2f,16.15f,4.2f+i*3f,11.8f,5.8f+i*3f,steel);
                    }
                }
                if(part.Edge&&part.Top&&!pad)
                {
                    Block(-.04f,12,-.04f,16.04f,13.5f,16.04f,accent);
                    Block(-.04f,13.5f,-.04f,16.04f,15,16.04f,graphite);
                }
                if(part.Top&&id=="line_factory"&&part.dx==0)
                {
                    Lid(2.4f,16.22f,0,13.6f,16,baseSteel);
                    for(int i=0;i<4;i++)Lid(2.9f,16.33f,.56f+i*4,13.1f,3.32f+i*4,steel);
                    Block(2,16,0,2.85f,17,16,brass);Block(13.15f,16,0,14,17,16,brass);
                }
                if(part.Centre)Roof(part);
                if(Art.Gemini&&part.Top&&part.Edge&&part.dz!=0&&part.dx!=0){
                    float a=part.dx<0?2:14;
                    Lid(a-.85f,16.38f,7,a+.85f,9,amber);
                    Lid(a-.52f,16.42f,7.48f,a+.52f,8.52f,violet,"",3);
                }
            }
            mesh.RotateY(start,part.rot,Pt(8,0,8));
        }
        void Roof(Deck deck)
        {
            var id=deck.owner.id;
            if(id=="line_factory")return;
            float w=deck.half==1?10.3f:18.35f;
            if(id=="launchpad")w=22;
            Lid(8-w,16.25f,8-w,8+w,8+w,baseSteel);
            Rim(8-w,16.34f,8-w,8+w,8+w,1.2f,Family(id));
            if(id=="launchpad")
            {
                Rim(-7,16.41f,-7,23,23,1.65f,bright);
                for(int i=0;i<4;i++)
                {
                    int k=mesh.Count;
                    Block(5,16.37f,-9,11,18.26f,-2,amber);
                    Lid(7,18.34f,-9,9,-2,dark);
                    mesh.RotateY(k,i,Pt(8,0,8));
                }
                return;
            }
            if(id=="reactor")
            {
                for(int i=0;i<4;i++)
                {
                    float a=-7+17*(i%2),c=-7+17*(i/2);
                    Block(a,16.28f,c,a+13,17.25f,c+13,steel);
                    Lid(a+1,17.33f,c+1,a+12,c+12,dark);
                }
                return;
            }
            if(id=="steam_boiler")
            {
                for(int i=0;i<2;i++)
                {
                    float a=i*9;
                    Block(a,16.34f,3,a+7,20,13,porcelain,"iron_block");
                    Block(a-.25f,19,2.75f,a+7.25f,20.4f,13.25f,brass);
                    Lid(a+.7f,20.5f,3.7f,a+6.3f,12.3f,dark);
                }
                return;
            }
            if(id=="fusion_plant"||id=="dyson")
            {
                float span=id=="fusion_plant"?13:7;
                for(int i=0;i<4;i++)
                {
                    int first=mesh.Count;
                    Block(8-span*.54f,16.29f,8-span-2,8+span*.54f,18.3f,8-span+2,steel,"iron_block");
                    Lid(8-span*.42f,18.38f,8-span-.85f,8+span*.42f,8-span+.85f,Family(id));
                    mesh.RotateY(first,i,Pt(8,0,8));
                }
                return;
            }
            Block(1,16.44f,1,15,18.44f,15,graphite);
            Lid(1.8f,18.51f,1.8f,14.2f,14.2f,dark);
            Rim(.5f,18.58f,.5f,15.5f,15.5f,.83f,brass);
        }

        void ShellDetail(Machine m,Color signal)
        {
            var part=Part(m);
            var host=part.owner;
            int first=mesh.Count;
            if(Factory.Multi(m.id))
            {
                if(host==null)signal=amber;
                Front(3,2,-.11f,13,3.3f,signal,"",m.active?3:0);
                if(host==null||host.id=="launchpad")Lid(4,16.27f,.4f,12,1.5f,signal);
            }
            else if(IsHatch(m.id))
            {
                bool card=m.unit?.card>0;
                var light=host==null?offline:!m.enabled||!m.online?coral:card?violet:Hatch(m.id);
                Front(2,1.6f,-.14f,14,3,light,"",host?.active==true?3:0);
                if(card)Lid(12.6f,16.33f,12.6f,15.4f,15.4f,violet,"",3);
            }
            else if(host!=null)
            {
                var unit=host.unit;
                bool hot=host.active||unit.ignited||unit.powerOut>0;
                if(m.id=="coil"&&hot)
                {
                    Color glow=host.id=="fusion_plant"?cyan:host.id=="reactor"?sulfur:host.id=="steam_boiler"?optic:coral;
                    Front(.1f,5.04f,-.12f,15.9f,5.87f,glow,"",3);
                    Front(.1f,10.04f,-.12f,15.9f,10.87f,glow,"",3);
                }
                if(part.Top&&host.id=="line_factory"&&part.dx==0)
                {
                    float slide=host.active?Mathf.Repeat(host.progress*4,1):0;
                    if(host.active)
                    {
                        float c=slide*16-2;
                        Block(4,16.4f,c,12,17.5f,c+5,steel);
                        Lid(4.4f,17.6f,c+.1f,11.6f,c+4.9f,bright,"advanced_circuit");
                    }
                    if(part.dz==2||part.dz==4)
                    {
                        float z0=5+(host.active?Mathf.Sin(clock*3)*2:0);
                        Block(1.1f,17,z0,14.9f,20,z0+2.3f,housing,"iron_block");
                        Lid(4,20.08f,z0,12,z0+2.3f,host.active?violet:offline);
                    }
                }
                else if(part.Centre)
                {
                    var dye=unit.wait>0?coral:!host.online?offline:hot?mint:Family(host.id);
                    Lid(3,16.55f,part.half==1?-2.1f:-10.1f,13,part.half==1?-1.1f:-9.1f,dye);
                    if(!cutaway&&ceiling>m.y&&factory.At(m.x,m.y+1,m.z)==null)Crown(host,hot);
                }
            }
            mesh.RotateY(first,part.rot,Pt(8,0,8));
        }
        void Crown(Machine host,bool hot)
        {
            var u=host.unit;
            switch(host.id)
            {
                case "high_furnace":
                    if(hot)
                    {
                        Lid(2,18.7f,2,14,14,coral,"glowstone",3);
                        Lid(4,18.8f,4,12,12,amber,"",3);
                        if(!compact)for(int i=0;i<4;i++)Rising(4+2*i,19,8,clock*.8f+.24f*i,amber);
                    }
                    break;
                case "steam_boiler":
                    if(hot&&!compact)for(int i=0;i<4;i++)
                        Rising(2+(i%2)*9,20.6f,7,clock*.66f+.25f*i,bright,1.75f);
                    break;
                case "reactor":
                    if(!compact)for(int i=0;i<4;i++)
                        Rotor(-.5f+17*(i%2),17.44f,-.5f+17*(i/2),5.05f,hot?clock*3:0,u.temperature>=900?coral:cool,6);
                    float heat=Mathf.Clamp01(u.temperature/1000f);
                    Lid(6,16.5f,-7,10,23,steel);
                    if(heat>0)Lid(6,16.54f,-7,10,-7+30*heat,Color.Lerp(cyan,coral,heat),"",3);
                    break;
                case "fusion_plant":
                    for(int i=0;i<12;i++)
                    {
                        float angle=i*Mathf.PI/6+(hot?clock*.82f:0);
                        float a=8+Mathf.Cos(angle)*11.5f,c=8+Mathf.Sin(angle)*11.5f;
                        Lid(a-1.6f,19,c-1.6f,a+1.6f,c+1.6f,hot?(i%3==0?bright:cyan):steel,"",hot?3:0);
                    }
                    Block(3,16.5f,3,13,19,13,hot?mint:deepBlue,"fluix_block",hot?3:0);
                    if(hot)Block(5,19,5,11,20.6f,11,bright,"",3);
                    break;
                case "launchpad":Launch(host);break;
                case "dyson":
                    int count=factory.space?.segments??0;
                    Block(4,17,4,12,23,12,hot||count>0?amber:brass,"glowstone",3);
                    for(int i=0;i<Factory.StarGoal;i++)
                    {
                        float angle=i*Mathf.PI*2/Factory.StarGoal+clock*.24f;
                        float a=8+Mathf.Cos(angle)*9,c=8+Mathf.Sin(angle)*9;
                        float b=21+Mathf.Sin(angle)*3.45f;
                        Block(a-1.64f,b,c-1.64f,a+1.64f,b+1.64f,c+1.64f,i<count?amber:steel,"",i<count?3:0);
                    }
                    break;
            }
        }

        // The transport follows the actual mission timer: ascent, remote
        // operation, then a return flight only for recoverable mining craft.
        void Launch(Machine m)
        {
            var u=m.unit;
            bool flight=u.mission>0;
            bool home=flight&&u.missionType>0&&m.progress>.87f;
            bool padReady=factory.creative||factory.Count("rocket")>0;
            if((flight&&(m.progress<.14f||home))||!flight&&padReady)
            {
                float stage=!flight?0:home?(1-m.progress)/.13f:m.progress/.14f;
                float lift=19+56*stage*stage;
                Block(3,lift,3,13,lift+5,13,steel);
                Block(2,lift+5,2,14,lift+28,14,porcelain,"iron_block");
                Block(1.87f,lift+20,1.87f,14.13f,lift+23,14.13f,coral);
                Block(3,lift+28,3,13,lift+32,13,bright);
                Block(4.5f,lift+32,4.5f,11.5f,lift+36,11.5f,coral);
                Block(6.4f,lift+36,6.4f,9.6f,lift+40,9.6f,coral);
                for(int i=0;i<2;i++)
                {
                    float a=i==0?-2:13;
                    Block(a,lift+1,5,a+5,lift+16,11,cool,"iron_block");
                    Block(a,lift+14,5,a+5,lift+16.5f,11,coral);
                    Block(a+1,lift-1,6,a+4,lift+2,10,graphite);
                }
                if(flight&&m.active)
                {
                    float flare=6+Mathf.Sin(clock*17)*1.5f;
                    Block(5,Mathf.Max(16.5f,lift-flare),5,11,lift,11,amber,"",3);
                    if(!compact)for(int i=0;i<4;i++)Rising(1+i*4,17,3,clock*1.74f+i*.33f,bright,2);
                }
            }
            if(flight||factory.space?.satellites>0)
            {
                float t=flight?m.progress*12.56f:clock*.5f;
                float a=8+Mathf.Cos(t)*19,c=8+Mathf.Sin(t)*19;
                float h=32+Mathf.Sin(t)*5;
                Block(a-2,h,c-2,a+2,h+3,c+2,bright);
                for(int i=0;i<2;i++)
                {
                    float sx=a-8+i*10;
                    Block(sx,h+1,c-2,sx+6,h+1.8f,c+2,deepBlue);
                    Lid(sx+2.66f,h+1.88f,c-2,sx+3.34f,c+2,optic);
                }
            }
        }
    }
}
