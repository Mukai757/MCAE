using UnityEngine;

namespace FullPower {
    public static partial class UI {
        // IMGUI centres the requested em box. The visible strokes of Microsoft
        // YaHei UI sit lower in it, by different amounts for Han, digits and
        // standalone symbols. These are in logical ems, before GUI.matrix.
        internal static float BaselineShift(string value,int size) {
            if(value.Length==1){
                switch(value[0]){
                    case '‹':case '›':return .21875f*size;
                    case '×':case '−':case '+':case '∞':return .1875f*size;
                    case '←':case '→':case '↑':case '↓':return .09f*size;
                    case '°':return -.105f*size;
                }
            }
            for(int i=0;i<value.Length;i++)
                if(value[i]>=0x2e80)return .15f*size;
            return .12f*size;
        }
        static float smallWindowInset;
        static Rect InkRect(Rect r,string text,int size,TextAnchor align,bool wrap){
            if(align!=TextAnchor.MiddleCenter&&align!=TextAnchor.MiddleLeft&&align!=TextAnchor.MiddleRight)return r;
            // A fractional offset compensates for the renderer snapping down to the
            // next pixel, especially on odd-height controls and scaled windows.
            float lift=BaselineShift(text,size)+.38f;
            // A few small labels are only one em tall. Keep the clip symmetric
            // around the original line, so descenders and shadows are not lost.
            float extra=wrap?0:Mathf.Max(0,size*.75f-r.height*.5f);
            r.y-=lift+extra;
            r.height+=extra*2;
            if(align==TextAnchor.MiddleCenter){
                float bearing=(text[0]<128 || text.Length==1 && text[0]<0x2e80) ? .56f : 0;
                r.x+=bearing+smallWindowInset;
            }
            return r;
        }
        public static Rect AtCenter(Rect r,float w,float h){
            return new Rect(r.center.x-w*.5f,r.center.y-h*.5f,w,h);
        }
        public static void CenterIcon(Rect r,float size,string id)=>Icon(AtCenter(r,size,size),id);
        static readonly GUIContent measure=new GUIContent();
        internal static float CaptionWidth(string caption,int size,bool bold=false){
            measure.text=caption;
            return Mathf.Ceil(Style(size,bold).CalcSize(measure).x);
        }
        public static void CenterPair(Rect area,string title,int titleSize,Color titleInk,bool bold,string note,int noteSize,Color noteInk,float gap=12,bool keycap=false){
            if(Event.current.type!=EventType.Repaint)return;
            float first=CaptionWidth(title,titleSize,bold),pad=keycap?10:0;
            float second=Mathf.Max(keycap?22:0,CaptionWidth(note,noteSize)+pad);
            while(first+gap+second>area.width-4&&noteSize>11)second=CaptionWidth(note,--noteSize)+pad;
            float left=area.center.x-(first+gap+second)*.5f;
            Text(new Rect(left-2,area.y,first+4,area.height),title,titleSize,titleInk,TextAnchor.MiddleCenter,bold);
            var trailing=new Rect(left+first+gap,area.y,second,area.height);
            if(keycap){
                var chip=AtCenter(trailing,second,Mathf.Min(area.height-6,22));
                Box(chip,A(noteInk,.08f));
                Border(chip,A(noteInk,.36f));
            }
            Text(trailing,note,noteSize,noteInk,TextAnchor.MiddleCenter);
        }
        public static void IconCaption(Rect area,string id,string label,float side,int size,Color ink,bool bold=false,float gap=7){
            if(Event.current.type!=EventType.Repaint)return;
            float visible=Art.Current.VisibleWidth(id,side);
            float width=Mathf.Min(area.width-visible-gap,CaptionWidth(label,size,bold)+2);
            float left=area.center.x-(width+visible+gap)*.5f;
            CenterIcon(new Rect(left,area.y,visible,area.height),side,id);
            Text(new Rect(left+visible+gap,area.y,width,area.height),label,size,ink,TextAnchor.MiddleCenter,bold);
        }
    }
}
