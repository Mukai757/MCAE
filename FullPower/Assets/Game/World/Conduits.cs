using System;
using System.Collections.Generic;
using UnityEngine;

namespace FullPower
{
    internal sealed partial class PlantRenderer
    {
        // Persist no render-side network. An empty pipe can be disconnected,
        // connected-but-empty, or stopped; only live tank contents colour it.
        readonly Dictionary<Loop,int> loopColors=new Dictionary<Loop,int>();
        static readonly Color[] liquids={
            new Color(.17f,.65f,1f),new Color(.94f,.98f,1f),new Color(.59f,.70f,.74f),
            new Color(.83f,.47f,1f),new Color(.38f,.99f,.82f)
        };
        static readonly Color brass=new Color(.87f,.60f,.32f);
        static readonly Color enamel=new Color(.27f,.56f,.62f);
        static readonly Color deepBlue=new Color(.1f,.27f,.48f);
        static readonly Color ruby=new Color(.92f,.19f,.26f);

        bool Joins(int a,int b,int c,bool fluid)
        {
            var other=factory.At(a,b,c);
            if(other!=null&&!other.enabled)return false;
            string id=other?.id;
            if(id==null&&(Planned.Count==0||!Planned.TryGetValue(new Vector3Int(a,b,c),out id)))return false;
            if(fluid)
            {
                if(other!=null)return factory.PipeNode(other);
                return !Factory.Multi(id)&&(Factory.FluidDevice(id)||id=="chemical");
            }
            return id!="workbench"&&id!="kiln"&&id!="pipe"&&Catalog.IsMachine(id);
        }
        int Connections(Machine m,bool fluid)
        {
            if(!m.enabled)return 0;
            return (Joins(m.x-1,m.y,m.z,fluid)?1:0)|(Joins(m.x+1,m.y,m.z,fluid)?2:0)|
                   (Joins(m.x,m.y,m.z+1,fluid)?4:0)|(Joins(m.x,m.y,m.z-1,fluid)?8:0)|
                   (Joins(m.x,m.y+1,m.z,fluid)?16:0)|(Joins(m.x,m.y-1,m.z,fluid)?32:0);
        }
        void Pipe(Machine m)
        {
            int mask=Connections(m,true);
            bool west=(mask&1)!=0,east=(mask&2)!=0,north=(mask&4)!=0,south=(mask&8)!=0,
                up=(mask&16)!=0,down=(mask&32)!=0;
            if(west||east)
            {
                Block(west?0:8,4.6f,5.5f,east?16:8,9.4f,10.5f,enamel,"iron_block");
                if(!compact)
                {
                    if(west)Block(.3f,4.2f,5f,1.7f,9.8f,11f,brass);
                    if(east)Block(14.3f,4.2f,5f,15.7f,9.8f,11f,brass);
                }
            }
            if(north||south)
            {
                Block(5.5f,4.6f,south?0:8,10.5f,9.4f,north?16:8,enamel,"iron_block");
                if(!compact)
                {
                    if(south)Block(5,4.2f,.3f,11,9.8f,1.7f,brass);
                    if(north)Block(5,4.2f,14.3f,11,9.8f,15.7f,brass);
                }
            }
            if(up||down)
            {
                Block(5.5f,down?0:7,5.5f,10.5f,up?16:7,10.5f,enamel,"iron_block");
                if(up&&!compact)Block(5,14.3f,5,11,15.7f,11,brass);
                if(down&&!compact)Block(5,.3f,5,11,1.7f,11,brass);
            }
            if(!compact&&!down)
            {
                Block(5,0,5,11,1,11,baseSteel);
                Block(6,1,6,10,3.6f,10,steel);
            }
            Block(4.4f,3.5f,4.4f,11.6f,10.6f,11.6f,baseSteel);
            Lid(5,10.65f,5,11,11,brass);
            Lid(5.7f,10.71f,5.7f,10.3f,10.3f,dark);
        }

        // Inspect each local loop once per detail frame. Independent fluid channels
        // appear as separate stacked gauge marks when they share a segment.
        int PipeContents(Machine m)
        {
            var loop=m.unit?.loop;
            if(loop==null||!m.enabled)return 0;
            if(loopColors.TryGetValue(loop,out int colors))return colors;
            foreach(var station in loop.stations)
            {
                if(!station.enabled||station.unit?.tanks==null)continue;
                if(station.active)colors|=32;
                var tanks=station.unit.tanks;
                for(int i=0;i<tanks.Length&&i<liquids.Length;i++)if(tanks[i]>0)colors|=1<<i;
            }
            loopColors.Add(loop,colors);
            return colors;
        }
        void PipeFlow(Machine m)
        {
            int visual=PipeContents(m),colors=visual&31;
            if(colors==0)
            {
                Lid(6.2f,10.8f,6.2f,9.8f,9.8f,m.enabled?steel:dark);
                return;
            }
            bool active=(visual&32)!=0;
            int count=0,first=-1;
            for(int i=0;i<5;i++)if((colors&(1<<i))!=0){if(first<0)first=i;count++;}
            Color tint=liquids[first];
            float unit=4f/count;
            int order=0;
            for(int i=0;i<5;i++)
            {
                if((colors&(1<<i))==0)continue;
                float low=6+order*unit;
                Lid(low,10.82f,6,low+unit-.05f,10,liquids[i],"",active?3:0);
                if(!compact)Front(low,5,4.32f,low+unit-.05f,9,liquids[i],"",active?3:0);
                order++;
            }
            if(compact)return;
            int mask=Connections(m,true);
            int pulse=active?3:0;
            if((mask&1)!=0)Lid(1.7f,9.47f,7.25f,4.4f,8.75f,tint,"",pulse);
            if((mask&2)!=0)Lid(11.6f,9.47f,7.25f,14.3f,8.75f,tint,"",pulse);
            if((mask&4)!=0)Lid(7.25f,9.47f,11.6f,8.75f,14.3f,tint,"",pulse);
            if((mask&8)!=0)Lid(7.25f,9.47f,1.7f,8.75f,4.4f,tint,"",pulse);
            if((mask&16)!=0)Front(7.25f,10.6f,5.43f,8.75f,14.3f,tint,"",pulse);
            if((mask&32)!=0)Front(7.25f,1.7f,5.43f,8.75f,3.5f,tint,"",pulse);
        }
    }
}
