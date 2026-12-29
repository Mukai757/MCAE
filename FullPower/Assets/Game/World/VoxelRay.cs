using System;
using UnityEngine;

namespace FullPower
{
    // Orthographic orbit is pitch-only. x stays constant, y decreases and z
    // increases. Traverse at cell boundaries without colliders or allocations.
    internal struct VoxelRay
    {
        public readonly int x;
        public int y,z;
        readonly float sy,sz,originY,dy;
        float nextY,nextZ;
        public bool Inside=>y>=0;
        public VoxelRay(Ray ray,int ceiling)
        {
            dy=-ray.direction.y;
            float dz=Mathf.Max(0,ray.direction.z);
            float enter=dy>.001f?Mathf.Max(0,(ray.origin.y-ceiling-1)/dy)+.00015f:0;
            var p=ray.GetPoint(enter);
            x=Mathf.FloorToInt(p.x);
            y=dy>.001f?Math.Min(ceiling,Mathf.FloorToInt(p.y)):-1;
            z=Mathf.FloorToInt(p.z);
            sy=dy>.001f?1/dy:0;
            sz=dz>.00001f?1/dz:float.PositiveInfinity;
            nextY=(p.y-y)*sy;
            nextZ=(z+1-p.z)*sz;
            originY=p.y;
        }
        public bool IntersectsHeight(float localHeight)
        {
            return originY-Mathf.Min(nextY,nextZ)*dy<=y+localHeight;
        }
        public void Advance()
        {
            if(nextY<nextZ){y--;nextY+=sy;}
            else{z++;nextZ+=sz;}
        }
    }
}
