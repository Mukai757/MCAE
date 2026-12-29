using UnityEngine;
using static FullPower.UI;

namespace FullPower
{
    public sealed partial class GameApp
    {
        int routeIndex;
        void RoutePanel(){
            Window(102,46,1236,718,"工程路线","自动记录首次达成时间    /    允许并行推进    /    "+F.CompletedProjects+" 项已达成");
            int chapter=routeIndex/Factory.GoalsPerChapter;
            for(int i=0;i<Factory.ChapterNames.Length;i++){
                float x=126+i*239;
                int begin=i*Factory.GoalsPerChapter,done=0,first=-1;
                for(int q=0;q<Factory.GoalsPerChapter;q++){
                    if(F.ProjectComplete(begin+q))done++;
                    else if(first<0)first=begin+q;
                }
                Rect tab=new Rect(x,128,229,69);
                Skin(tab,i==chapter?"active":Hover(tab)?"button":"panel");
                Icon(new Rect(x+15,143,36,36),Factory.ChapterBadges[i]);
                Text(new Rect(x+63,131,160,40),Factory.ChapterNames[i],17,Ink,Left,true);
                for(int q=0;q<Factory.GoalsPerChapter;q++)
                    Box(new Rect(x+64+q*37,174,32,5),F.ProjectComplete(begin+q)?Accent:Edge);
                if(Hover(tab))Tip("阶段 "+(i+1)+"    已达成 "+done+" / "+Factory.GoalsPerChapter);
                if(Hit(tab)){routeIndex=first<0?begin:first;return;}
            }
            Skin(new Rect(126,214,415,451),"panel");
            for(int row=0;row<Factory.GoalsPerChapter;row++){
                int i=chapter*Factory.GoalsPerChapter+row;
                var goal=Factory.Projects[i];bool complete=F.ProjectComplete(i);
                float y=228+107*row;
                Rect r=new Rect(140,y,387,100);
                Skin(r,routeIndex==i?"active":Hover(r)?"button":"slot");
                Icon(new Rect(155,y+22,52,52),goal.icon);
                Text(new Rect(222,y+11,280,30),(i+1).ToString("00")+"    "+goal.name,18,Ink,Left,true);
                Text(new Rect(222,y+41,280,28),complete?"已达成     "+TimeText(F.projectTicks[i]):"进度    "+F.ProjectProgress(i)+" / "+goal.target,15,complete?Accent:Muted);
                Bar(new Rect(222,y+76,279,5),F.ProjectProgress(i)/(float)goal.target,complete?Accent:Gold);
                if(Hit(r)){routeIndex=i;return;}
            }
            var chosen=Factory.Projects[routeIndex];
            Skin(new Rect(556,214,752,451),"panel");
            Skin(new Rect(581,239,78,78),"slot");
            Icon(new Rect(590,248,60,60),chosen.icon);
            Text(new Rect(678,234,554,55),chosen.name,24,Ink,Left,true);
            Text(new Rect(679,282,555,32),F.ProjectComplete(routeIndex)?"首次达成    "+TimeText(F.projectTicks[routeIndex]):"建议路径    /    "+Factory.ChapterNames[chapter],16,F.ProjectComplete(routeIndex)?Accent:Gold);
            Box(new Rect(582,337,697,2),Edge);
            Text(new Rect(582,357,697,108),chosen.how,19,Ink,TextAnchor.UpperLeft,false,true);
            var recipe=Catalog.Recipe(chosen.product);
            Text(new Rect(582,467,697,27),"关键配方     "+Catalog.Name(chosen.product)+(recipe!=null?"     /     "+Catalog.Name(recipe.machine):""),16,Muted,Left,true);
            if(recipe!=null)for(int i=0;i<recipe.cost.Count;i++){
                var c=recipe.cost[i];float x=582+i*137;
                Rect slot=new Rect(x,501,130,59);
                Skin(slot,Hover(slot)?"button":"slot");
                Icon(new Rect(x+8,514,32,32),c.id);
                Text(new Rect(x+46,505,84,24),Catalog.Name(c.id),13,Ink,Left,true);
                Text(new Rect(x+46,529,82,22),Brief(F.Count(c.id))+" / "+c.count,13,F.Count(c.id)>=c.count?Accent:Gold);
                if(Hover(slot))Tip(Catalog.Name(c.id)+"    "+F.Count(c.id)+" / "+c.count+"    点击查看配方");
                if(Hit(slot)){panels.BrowseRecipe(c.id);return;}
            }
            if(Btn(new Rect(582,591,217,45),chosen.tech==""?"基础工艺":Catalog.Name(chosen.tech),false,chosen.tech!="",16))
                panels.ResearchItem(chosen.tech);
            if(Btn(new Rect(813,591,217,45),"查看配方",false,true,16))panels.BrowseRecipe(chosen.product);
            if(Btn(new Rect(1044,591,235,45),"在终端规划",true,true,16))panels.OrderItem(chosen.product);
            if(Btn(new Rect(126,687,148,46),"基础任务书"))Open("quests");
            if(Btn(new Rect(284,687,154,46),"工业调度"))Open("industry");
            if(Btn(new Rect(449,687,195,46),"下个未完成目标",false,F.CompletedProjects<Factory.Projects.Length))routeIndex=F.NextProject();
            if(F.space.complete&&Btn(new Rect(850,687,228,46),"恒星环纪念页",true))Open("victory");
            if(Btn(new Rect(1088,687,220,46),"返回地图    Esc"))Open("");
        }
    }
}
