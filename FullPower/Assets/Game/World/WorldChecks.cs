#if FULLPOWER_WORLD_TESTS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace FullPower
{
    // Compiled by Tools/WorldTests along with the simulation and Unity's
    // math library. No editor, assets or player save files required.
    internal static class WorldChecks
    {
        static void Require(bool condition,string fail)
        {
            if(!condition)throw new InvalidOperationException(fail);
        }
        static void Main()
        {
            var elapsed=Stopwatch.StartNew();
            foreach(int angle in new[]{35,40,50,60,65,70,80,90})
            {
                float a=angle*Mathf.Deg2Rad;
                var d=new Vector3(0,-Mathf.Sin(a),Mathf.Cos(a));
                foreach(int ceiling in new[]{0,17,63,64,65,255})
                foreach(int z in new[]{-160,-16,-1,0,15,16,180,99990})
                {
                    int top=Math.Min(64,ceiling);
                    var p=new Vector3(-15.5f,top+1,z+.5f);
                    var ray=new VoxelRay(new Ray(p-512*d,d),ceiling);
                    int steps=0;
                    while(ray.y>top)
                    {
                        Require(++steps<670,"voxel traversal termination");
                        if(angle>=50&&ray.z==z-1&&ray.y==top+1)
                            Require(!ray.IntersectsHeight(.39f),"low wire incorrectly blocks target");
                        ray.Advance();
                    }
                    Require(ray.x==-16&&ray.z==z&&ray.y==top,"ray traversal");
                }
            }
            var edits=new List<BlockEdit>();
            var distinct=new HashSet<int>();
            var anchors=new (int x,int z,string id)[]{
                (-4,0,"iron_ore"),(4,0,"copper_ore"),(-1,5,"coal_ore"),
                (-6,5,"quartz_ore"),(6,5,"redstone_ore"),(-6,-5,"tin_ore"),
                (5,-5,"gold_ore"),(12,-3,"silver_ore"),(-12,4,"nickel_ore"),(9,-12,"platinum_ore")
            };
            for(int i=0;i<128;i++)
            {
                int seed=i==0?0:i==1?int.MaxValue:i==2?int.MinValue:unchecked(373*10971*i);
                var terrain=new VoxelTerrain(seed,edits);
                var replay=new VoxelTerrain(seed,edits);
                for(int x=-8;x<=8;x++)for(int z=-7;z<=7;z++)
                    Require(terrain.Top(x,z,255)==64,"starter land");
                foreach(var a in anchors)
                {
                    Require(terrain.Get(a.x,64,a.z)==a.id,a.id+" at anchor");
                    Require(terrain.Top(a.x,a.z,255)==64,a.id+" access");
                }
                Require(terrain.Get(-5,64,0)=="iron_ore","second iron drill");
                Require(terrain.Get(5,64,0)=="copper_ore","second copper drill");
                int result=0;
                for(int n=0;n<75;n++)
                {
                    int x=16*(n%7-3)-1,z=2*n-71;
                    int h=terrain.Top(x,z,255);
                    Require(h==replay.Top(x,z,255),"determinism");
                    Require(terrain.Get(x,h,z)==replay.Get(x,h,z),"material determinism");
                    Require(terrain.Get(x,h+1,z)=="air","exposure");
                    Require(terrain.Get(x,0,z)=="bedrock","bottom");
                    Require(terrain.Get(x,256,z)=="air"&&terrain.Get(x,-1,z)=="air","bounds");
                    result=unchecked(result*31+h);
                }
                distinct.Add(result);
            }
            Require(distinct.Count==128,"world variation");
            var w=new VoxelTerrain(123,edits);
            for(int y=1;y<256;y++)w.Set(-16,y,-17,"stone");
            Require(w.Top(-16,-17,255)==255,"highest layer");
            for(int y=255;y>=1;y--)
            {
                Require(w.Get(-16,y,-17)=="stone","written column");
                w.Set(-16,y,-17,"air");
                Require(w.Top(-16,-17,255)==y-1,"excavation");
            }
            w.Set(-16,0,-17,"air");
            Require(edits.Count<=255,"duplicate edits");
            Require(new VoxelTerrain(123,edits).Top(-16,-17,255)==0,"save restore");
            var subterranean=new HashSet<string>();
            for(int x=-36;x<36;x++)for(int z=-36;z<36;z++)for(int y=1;y<=50;y++)
            {
                var id=w.Get(x,y,z);
                if(VoxelTerrain.IsOre(id))subterranean.Add(id);
            }
            Require(subterranean.Count==10,"subterranean ore distribution");
            for(int i=0;i<800;i++)w.Top(i*17,-i*19,255);
            Require(w.Top(-16,-17,255)==0,"persistence across page eviction");
            Console.WriteLine("PASS | 384 camera rays | 128 seeds | 10 surface + 10 underground ores | 256 layers | edit reload and eviction | "+elapsed.ElapsedMilliseconds+" ms");
            ModernWorldChecks.Run();
            BeneficiationChecks.Run();
        }
    }
}
#endif
