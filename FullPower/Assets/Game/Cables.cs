using System;
using System.Collections.Generic;
using UnityEngine;
namespace FullPower {
    public sealed partial class GameApp {
        int cancelFrame=-1;
        bool routing,wireHeld,secondPoint;
        Vector3Int wireStart;
        readonly CablePath wirePath=new CablePath();
        List<Vector3Int> route=>wirePath.cells;
        Func<Vector3Int,string> wireBlock;
        readonly List<string> wireIds=new List<string>();
        readonly List<int> wireTurns=new List<int>();
        bool PointAt(Vector3 pixel,out Vector3Int cell){
            if(!side)return view.Pick(pixel,out cell);
            var ray=cam.ScreenPointToRay(pixel);
            var pt=ray.origin+ray.direction*((slice+.5f-ray.origin.z)/ray.direction.z);
            cell=new Vector3Int(Mathf.FloorToInt(pt.x),Mathf.FloorToInt(pt.y),slice);
            return cell.y>=0&&cell.y<=255;
        }
        void EndRoute(){routing=wireHeld=secondPoint=false;wirePath.Clear();}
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
                if(!routing){
                    string issue=CablePath.ContactIssue(At(pos));
                    if(issue!=null){Toast(issue,true);e.Use();return;}
                    wireStart=pos;routing=true;
                }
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
            string issue=wirePath.Plan(F,wireBlock??=Block,wireStart,goal,side,(rotation&1)==0);
            wireIds.Clear();wireTurns.Clear();
            for(int i=0;i<route.Count;i++){wireIds.Add("cable");wireTurns.Add(0);}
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
            if(route.Count>1||wirePath.turned)Toast((wirePath.turned?"已自动换向   ·   ":"")+"铺设线缆   × "+route.Count);
        }
    }
}
