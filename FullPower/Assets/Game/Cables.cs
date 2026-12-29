using System;
using System.Collections.Generic;
using UnityEngine;
namespace FullPower {
    public sealed partial class GameApp {
        int cancelFrame=-1;
        bool routing,wireHeld,secondPoint;
        Vector3Int wireStart;
        readonly List<Vector3Int> route=new List<Vector3Int>();
        readonly List<string> wireIds=new List<string>();
        readonly List<int> wireTurns=new List<int>();
        bool PointAt(Vector3 pixel,out Vector3Int cell){
            if(!side)return view.Pick(pixel,out cell);
            var ray=cam.ScreenPointToRay(pixel);
            var pt=ray.origin+ray.direction*((slice+.5f-ray.origin.z)/ray.direction.z);
            cell=new Vector3Int(Mathf.FloorToInt(pt.x),Mathf.FloorToInt(pt.y),slice);
            return cell.y>=0&&cell.y<=255;
        }
        void EndRoute(){routing=wireHeld=secondPoint=false;route.Clear();}
        void OnApplicationFocus(bool active){if(!active){EndRoute();pan=dragging=false;}}
        // Input.mousePosition can already point to the end of a fast drag on the next Update.
        // Use the individual window events, including the mouse-up coordinate, for both endpoints.
        void WireInput(){
            if(qa||tool!="cable"||!Free||pan)return;
            var e=Event.current;
            if(e.button!=0 || e.type!=EventType.MouseDown&&e.type!=EventType.MouseUp)return;
            bool down=e.type==EventType.MouseDown;
            if(e.control||OverUI(e.mousePosition)){
                if(wireHeld||e.control)EndRoute();
                return;
            }
            if(!down&&!wireHeld)return;
            var screenPos=new Vector3(e.mousePosition.x*Scale+LeftEdge,Screen.height-e.mousePosition.y*Scale-TopEdge,0);
            if(!PointAt(screenPos,out var pos)){EndRoute();return;}
            if(!side&&(At(pos)==null||e.shift))pos.y++;
            if(down){
                secondPoint=routing;
                if(!routing){wireStart=pos;routing=true;}
                wireHeld=true;
            }else{
                wireHeld=false;
                if(!secondPoint&&pos==wireStart&&At(pos)!=null){
                    sound.Play("tap",.32f);
                }else{
                    FinishRoute(pos);
                    EndRoute();
                }
            }
            e.Use();
        }
        string Trace(Vector3Int goal){
            route.Clear();wireIds.Clear();wireTurns.Clear();
            if(!side)goal.y=wireStart.y;
            else goal.z=wireStart.z;
            var p=wireStart;
            if(Mathf.Abs(p.x-goal.x)+Mathf.Abs(p.y-goal.y)+Mathf.Abs(p.z-goal.z)>255)return "单段线路最多 256 格";
            string issue=null;
            while(true){
                // Adjacent devices already conduct. Their cells never consume new cable.
                if(At(p)==null){
                    route.Add(p);wireIds.Add("cable");wireTurns.Add(0);
                    if(p.y<1||p.y>255||Block(p)!="air"||F.ReservedCell(p.x,p.y,p.z))issue="路径被方块占用，请换向或清理地形";
                }
                if(p==goal)break;
                if(p.x!=goal.x&&((rotation&1)==0||p.y==goal.y&&p.z==goal.z))p.x+=Math.Sign(goal.x-p.x);
                else if(p.y!=goal.y)p.y+=Math.Sign(goal.y-p.y);
                else p.z+=Math.Sign(goal.z-p.z);
            }
            if(!F.creative&&F.Count("cable")<route.Count)return "还缺 "+(route.Count-F.Count("cable"))+" 根线缆";
            return issue;
        }
        void PreviewRoute(Vector3Int goal){
            reject=Trace(goal);
            if(route.Count==0)view.Preview(goal,"",0,reject==null);
            else view.PreviewBatch(route,wireIds,wireTurns,reject==null);
        }
        void FinishRoute(Vector3Int goal){
            string error=Trace(goal);
            if(error!=null){Toast(error,true);return;}
            if(route.Count==0)return;
            using(var batch=F.Batch()){
                for(int i=0;i<route.Count;i++){
                    if(Put(route[i],"cable",0,false))continue;
                    for(int j=i-1;j>=0;j--){var p=route[j];F.Remove(p.x,p.y,p.z);}
                    Toast("线路没有建成，物资已退回",true);return;
                }
            }
            sound.Play("switch",.46f);
            if(route.Count>1)Toast("铺设线缆   × "+route.Count);
        }
    }
}
