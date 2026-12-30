using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FullPower {
    public sealed partial class GameApp {
        // Exercise the actual player font at the active scale. Each word is
        // rendered once in each weight. Leave enough room to measure its ink.
        static readonly int[] sampleSizes={12,13,14,15,16,17,18,19,20,21,22,23,24};
        static readonly string[] sampleWords={
            "首页","完成","电网","矿石","设置","999","Tab","ME","2×","×4","F5","关闭",
            "−","+","×","∞","II","‹","›","→","0","°","J","钢锭",
            "20%","10°","启动","格","装配","确认","帮助","取消","合成","终端","发电","熔炉"};
        const int SampleCols=12;
        // Include real controls with even and odd dimensions. The inputs
        // exercise the same IMGUI text field and padding as the live panels.
        static readonly (Rect area,string caption,int limit)[] proofControls={
            (new Rect(598,166,244,43),"材质包",0),
            (new Rect(344,166,244,43),"显示与声音",0),
            (new Rect(852,166,244,43),"快捷键",0),
            (new Rect(602,656,494,46),"完成",0),
            (new Rect(875,259,78,36),"1",3),
            (new Rect(875,315,78,36),"999",3),
            (new Rect(968,362,87,35),"123456",6),
            (new Rect(941,406,87,34),"7777777",7),
            (new Rect(1076,406,87,34),"9999999",7)};
        bool testingControls;
        bool qaMeasuring,lightMatte;
        int qaSample;
        TexturePack sampledPack;
        Color32[] darkMatte;
        readonly List<float> deviationsX=new List<float>(),deviationsY=new List<float>();

        IEnumerator LayoutProof(){
            string root=checks;
            var observer=UI.checkLabel;
            UI.checkLabel=null;
            checks=Path.Combine(Path.GetDirectoryName(root),"Alignment",$"{Screen.width}x{Screen.height}");
            Directory.CreateDirectory(checks);
            qaMeasuring=true;
            for(qaSample=0;qaSample<sampleWords.Length*2/SampleCols;qaSample++)
                yield return Shot("grid-"+qaSample);
            int words=ReportAlignment("text",sampleSizes.Length*sampleWords.Length*2,2,1.5f);
            testingControls=true;
            yield return Shot("controls");
            testingControls=false;
            int controls=ReportAlignment("controls",proofControls.Length,2,1.6f);
            int icons=0,expected=Array.FindAll(MaterialEntry.All,e=>!e.Skin).Length;
            foreach(var pack in Art.All){
                sampledPack=pack;
                lightMatte=false;
                yield return Shot("icons-"+pack.id+"-dark");
                lightMatte=true;
                yield return Shot("icons-"+pack.id+"-light");
                icons+=ReportAlignment(pack.id,expected,1,1);
            }
            sampledPack=null;
            qaMeasuring=false;
            UI.checkLabel=observer;
            checks=root;
            Debug.Log($"QA_ALIGNED {Screen.width}x{Screen.height} text={words} icons={icons} controls={controls}");
        }
        static Rect WordCell(int row,int col)=>new Rect(col*120,9+row*44,120,44);
        static Rect ImageCell(int i)=>new Rect(i%24*60,45+i/24*72,60,72);
        void AlignmentGrid(){
            if(testingControls){
                UI.Box(Full,Color.black);
                foreach(var control in proofControls){
                    if(control.limit>0)UI.Number(control.area,control.caption,"",control.limit);
                    else UI.Btn(control.area,control.caption,true);
                }
                return;
            }
            if(Event.current.type!=EventType.Repaint)return;
            if(sampledPack==null){
                UI.Box(Full,Color.black);
                for(int row=0;row<sampleSizes.Length;row++)
                    for(int col=0;col<SampleCols;col++){
                        var text=sampleWords[(qaSample/2)*SampleCols+col];
                        UI.Text(WordCell(row,col),text,sampleSizes[row],Color.white,TextAnchor.MiddleCenter,(qaSample&1)==1);
                    }
                return;
            }
            // Two mattes isolate the visible pixels without assuming a
            // particular colour, including pure black and white icons.
            UI.Box(Full,lightMatte?Color.white:Color.black);
            int i=0;
            foreach(var tile in MaterialEntry.All)
                if(!tile.Skin)sampledPack.Icon(UI.AtCenter(ImageCell(i++),32,32),tile.id);
        }
        void ReadAlignment(Texture2D image){
            var pixels=image.GetPixels32();
            if(testingControls){
                foreach(var control in proofControls){
                    Rect clip=control.area;
                    clip.xMin+=4;clip.xMax-=4;
                    clip.yMin+=4;clip.yMax-=4;
                    float ink=ReadMark(pixels,image.width,image.height,clip);
                    if(control.limit>0&&control.limit==control.caption.Length&&control.limit>=6)
                        Expect(ink>=(control.limit-1)*10+5,"complete digits in input "+control.caption);
                }
            }else if(sampledPack==null){
                for(int row=0;row<sampleSizes.Length;row++)
                    for(int col=0;col<SampleCols;col++)
                        ReadMark(pixels,image.width,image.height,WordCell(row,col));
            }else if(!lightMatte)darkMatte=pixels;
            else{
                int i=0;
                foreach(var tile in MaterialEntry.All)
                    if(!tile.Skin)ReadMark(pixels,image.width,image.height,ImageCell(i++),tile.id);
                darkMatte=null;
            }
        }
        float ReadMark(Color32[] pixels,int width,int height,Rect cell,string id=null){
            float s=Scale,x=LeftEdge+cell.x*s,y=TopEdge+cell.y*s;
            int left=Math.Max(0,Mathf.RoundToInt(x)),right=Math.Min(width,Mathf.RoundToInt(x+cell.width*s));
            int top=Math.Max(0,Mathf.RoundToInt(y)),bottom=Math.Min(height,Mathf.RoundToInt(y+cell.height*s));
            int x0=right,y0=bottom,x1=-1,y1=-1;
            for(int v=top;v<bottom;v++){
                int line=(height-1-v)*width;
                for(int u=left;u<right;u++){
                    int index=line+u;
                    if(id==null?pixels[index].g<(testingControls?132:96):pixels[index].g-darkMatte[index].g>191)continue;
                    if(u<x0)x0=u;if(u>x1)x1=u;
                    if(v<y0)y0=v;if(v>y1)y1=v;
                }
            }
            if(x1<0){Debug.LogWarning("QA_EMPTY "+(id??"sample "+qaSample+" "+cell));return 0;}
            float dx=Mathf.Abs((x1+x0+1)*.5f-x-cell.width*s*.5f);
            float dy=Mathf.Abs((y1+y0+1)*.5f-y-cell.height*s*.5f);
            deviationsX.Add(dx);deviationsY.Add(dy);
            if(id!=null&&Mathf.Max(dx,dy)>1.5f*Mathf.Max(1,s))Debug.LogWarning($"QA_OFFSET {sampledPack.id}/{id} {dx:F2} {dy:F2}");
            return (x1-x0+1)/s;
        }
        int ReportAlignment(string category,int expected,float xLimit,float yLimit){
            deviationsX.Sort();deviationsY.Sort();
            int n=deviationsX.Count,idx=Mathf.CeilToInt(n*.95f)-1;
            float px=n==0?float.PositiveInfinity:deviationsX[idx],py=n==0?float.PositiveInfinity:deviationsY[idx];
            float tolerance=Mathf.Max(1,Scale);
            if(n>0)Debug.Log(FormattableString.Invariant($"QA_CENTER {category} samples={n} p95x={px:F2} p95y={py:F2} maxX={deviationsX[n-1]:F2} maxY={deviationsY[n-1]:F2}"));
            Expect(n==expected&&px<=xLimit*tolerance&&py<=yLimit*tolerance&&
                deviationsX[n-1]<=3*tolerance&&deviationsY[n-1]<=2*tolerance,"visible bounds centered "+category);
            deviationsX.Clear();deviationsY.Clear();
            return n;
        }
    }
}
