using System;
using System.Collections.Generic;
using UnityEngine;
using static FullPower.UI;
namespace FullPower
{
    public sealed partial class GameApp
    {
        bool resetDrive=true,transferOut;
        int driveTab,networkPage,rulePage,linkedPage;
        readonly List<Machine> linkedCards=new List<Machine>();
        string netSearch="",pickedSupply="iron_ingot",netName="",transferCount="16",keepText="0",ceilText="128",batchText="16";
        readonly List<ItemDef> netCatalog=new List<ItemDef>();
        void DrivePanel(Machine m){
            var net=F.Subnet(m.uid);
            if(net==null){SubTitle(435,206,796,"驱动器离线","请重新选择驱动器");return;}
            if(resetDrive){
                netName=net.name;netSearch="";networkPage=linkedPage=rulePage=driveTab=0;resetDrive=false;
                transferOut=false;transferCount="16";keepText="0";ceilText="128";batchText="16";
                pickedSupply=net.items.Count>0?net.items[0].id:"iron_ingot";
            }
            Icon(new Rect(431,196,45,45),"me_drive");
            netName=UI.Input(new Rect(493,199,187,38),netName,"子网名称",12);
            if(Btn(new Rect(689,199,81,38),"改名",false,netName!=net.name,15))Report(F.RenameNet(net.uid,netName),"名称已更新");
            Text(new Rect(792,194,351,26),(net.Online?"在线":"离线")+"    "+net.Used.ToString("N0")+" / "+net.Capacity.ToString("N0")+"    ·    "+net.items.Count+" 种",15,net.Online?Ink:Gold);
            Bar(new Rect(792,224,345,7),net.Used/(float)Math.Max(1,net.Capacity));
            if(Btn(new Rect(1154,198,151,39),"定位 #"+net.uid)){Focus(m);return;}
            linkedCards.Clear();
            foreach(var port in F.Facilities)if(port.unit.card==net.uid)linkedCards.Add(port);
            string[] nav={"驱动器与容量","库存与传输","输入输出规则","已接仓口  "+linkedCards.Count};
            for(int i=0;i<4;i++)if(Btn(new Rect(432+i*220,255,213,38),nav[i],driveTab==i))driveTab=i;
            if(driveTab==0){
                SubTitle(434,309,852,"存储槽   "+net.cells.Count+" / 10","物品与流体共用容量。每件物品或每单位流体消耗一格容量。点击已装入的元件可以取出。");
                for(int i=0;i<10;i++){
                    var r=new Rect(434+i*88,379,80,85);
                    bool has=i<net.cells.Count;Skin(r,has?"active":"slot");
                    if(has){
                        string id=net.cells[i];Icon(new Rect(r.center.x-22,r.y+10,44,44),id);
                        Text(new Rect(r.x+4,r.y+54,72,23),(Factory.CellCapacity(id)/1024)+"K",14,Ink,Mid);
                        if(Hit(r)){Report(F.EjectCell(net.uid,i),"已移出存储元件");return;}
                    }else Text(r,(i+1).ToString("00"),16,Muted,Mid);
                }
                for(int i=0;i<4;i++){
                    var id=Factory.CellIds[i];
                    int n=F.Count(id);float x=433+i*220;
                    LayoutName(x,495,214,id,"  × "+n,14);
                    if(Btn(new Rect(x,541,96,39),"装入",true,n>0||F.creative,15))Report(F.InstallCell(net.uid,id),"已扩展容量");
                    if(Btn(new Rect(x+104,541,103,39),"合成",false,true,15))panels.OrderItem(id);
                }
                Text(new Rect(436,600,840,73),"在设备的输入仓或输出仓装入网络身份卡，就可以从指定仓取料或回库。主仓保持全图共享。子网停电或库存不足时，绑定设备会等待。",16,Muted,Left,false,true);
                if(Btn(new Rect(436,674,207,38),"制作网络身份卡"))panels.OrderItem("ae_card");
                if(Btn(new Rect(651,674,152,38),m.enabled?"关闭驱动器":"开启驱动器"))Report(F.Toggle(m),"驱动器已切换");
                if(Btn(new Rect(812,674,156,38),"供电优先级"))OpenUpgrade(m,2);
                return;
            }
            if(driveTab==3)CardList(net);
            else if(driveTab==2)RuleList(net);
            else TransferPanel(net);
        }

        void TransferPanel(StorageNetwork net){
            string next=UI.Input(new Rect(433,315,302,37),netSearch,"物品、矿石或流体",28);
            if(next!=netSearch){networkPage=0;netSearch=next;}
            netCatalog.Clear();
            foreach(var d in Catalog.Items){
                if(netSearch!=""&&d.name.IndexOf(netSearch,StringComparison.OrdinalIgnoreCase)<0&&d.id.IndexOf(netSearch,StringComparison.OrdinalIgnoreCase)<0)continue;
                netCatalog.Add(d);
            }
            netCatalog.Sort((a,b)=>{
                int rank(ItemDef d)=>net.Count(d.id)>0?0:F.Count(d.id)>0?1:2;
                int c=rank(a).CompareTo(rank(b));return c!=0?c:string.CompareOrdinal(a.id,b.id);
            });
            Pager(750,316,netCatalog.Count,40,ref networkPage);
            for(int i=0;i<40&&i+40*networkPage<netCatalog.Count;i++){
                var d=netCatalog[i+40*networkPage];int n=net.Count(d.id);
                var r=new Rect(433+i%8*61,369+i/8*62,57,58);
                Skin(r,d.id==pickedSupply?"active":"slot");
                Icon(new Rect(r.x+10,r.y+5,36,36),d.id);
                Text(new Rect(r.x,r.y+36,r.width,21),n>0?Brief(n):F.Count(d.id)>0?"·":"",14,n>0?Accent:Muted,Mid,true);
                if(Hover(r))Tip(d.name+"    子网 "+n+"   /   主仓 "+F.Count(d.id));
                if(Hit(r))pickedSupply=d.id;
            }
            Text(new Rect(435,686,486,29),"格内为子网数量，圆点表示仅主仓有货。",14,Muted);
            Box(new Rect(935,313,1,402),Edge);
            string key=pickedSupply;
            LayoutName(956,313,342,key);
            Text(new Rect(957,352,342,27),"主仓 "+F.Count(key)+"    ·    子网 "+net.Count(key),16,Ink);
            if(Btn(new Rect(956,389,169,36),"主仓 → 子网",!transferOut,true,15))transferOut=false;
            if(Btn(new Rect(1134,389,169,36),"子网 → 主仓",transferOut,true,15))transferOut=true;
            transferCount=UI.Number(new Rect(956,440,112,38),transferCount,"数量",7);
            if(Btn(new Rect(1080,440,113,38),"转移",false,true,15))Report(F.Transfer(net.uid,key,transferOut,IntBox(transferCount,1,9999999)),"已转移");
            if(Btn(new Rect(1201,440,102,38),"全部",false,true,15)){
                int n=transferOut?net.Count(key):Math.Min(net.Free,F.Count(key));
                Report(F.Transfer(net.uid,key,transferOut,n),"已转移 "+n+" 份");
            }
            Text(new Rect(957,490,340,34),"持续调拨    /    目标 0 表示不限",15,Gold);
            void Field(int y,string label,ref string val){
                Text(new Rect(958,y,185,32),label,15,Muted);val=UI.Number(new Rect(1168,y,134,33),val,"0",7);
            }
            Field(531,"来源最低保留",ref keepText);Field(573,"目标库存上限",ref ceilText);Field(615,"每秒至多",ref batchText);
            if(Btn(new Rect(956,667,347,42),"保存为调拨规则",true)){
                string error=F.PutRule(net.uid,key,transferOut,IntBox(keepText,0,9999999,-1),IntBox(ceilText,0,9999999,-1),IntBox(batchText,1,4096));
                Report(error,"调拨规则已保存");
                if(error==null){driveTab=2;rulePage=Math.Max(0,net.rules.FindIndex(r=>r.item==key))/5;}
            }
        }
        void RuleList(StorageNetwork net){
            Text(new Rect(433,313,678,33),"每游戏秒结算一次    /    不动用工单预留材料",16,Muted);
            Pager(1132,311,net.rules.Count,5,ref rulePage);
            if(net.rules.Count==0){
                SubTitle(433,372,800,"还没有调拨规则","在「库存与传输」中选择物资和方向，设置保留、目标和传输速度。");
            }
            for(int i=0;i<5&&rulePage*5+i<net.rules.Count;i++){
                var r=net.rules[rulePage*5+i];float y=357+i*62;
                Skin(new Rect(431,y,875,59),"slot");
                LayoutName(442,y+8,183,r.item,"",14);
                Text(new Rect(621,y,107,46),r.export?"子网 → 主仓":"主仓 → 子网",14,r.export?Gold:Accent);
                Text(new Rect(738,y,260,36),$"留 {Brief(r.keep)}   至 {(r.ceiling==0?"∞":Brief(r.ceiling))}   {r.batch}/秒",14,Muted);
                int n=F.RuleAmount(net,r,out var state);
                string detail=n>0?"下秒最多 "+n:state;
                Text(new Rect(621,y+34,378,23),"上秒 "+r.movedLastSecond+"    ·    "+detail,13,n>0?Accent:Muted);
                if(Hover(new Rect(433,y,564,59)))Tip(Catalog.Name(r.item)+"    主仓 "+F.Count(r.item)+"    子网 "+net.Count(r.item)+
                    "\n来源保留 "+r.keep+"    目标 "+(r.ceiling==0?"不限":r.ceiling.ToString())+"    每秒至多 "+r.batch);
                if(Btn(new Rect(1002,y+6,93,34),r.enabled?"已启用":"已暂停",r.enabled,true,14))r.enabled=!r.enabled;
                if(Btn(new Rect(1103,y+6,91,34),"编辑",false,true,14)){
                    pickedSupply=r.item;keepText=r.keep.ToString();ceilText=r.ceiling.ToString();
                    batchText=r.batch.ToString();transferOut=r.export;driveTab=1;return;
                }
                if(Btn(new Rect(1202,y+6,94,34),"移除",false,true,14)){net.rules.Remove(r);return;}
            }
            if(Btn(new Rect(432,678,252,39),"添加规则",true))driveTab=1;
        }

        void CardList(StorageNetwork net){
            Text(new Rect(434,312,691,35),"每张卡只绑定一个子网。点击「查看」检查设备与仓口设置。",15,Muted);
            Pager(1132,311,linkedCards.Count,5,ref linkedPage);
            if(linkedCards.Count==0)
                SubTitle(433,373,826,"还没有绑定的设备","在输入仓、输出仓、流体接口、精密冲压机或化学反应器中选择这个子网，消耗一张网络身份卡。");
            for(int i=0;i<5&&linkedPage*5+i<linkedCards.Count;i++){
                var card=linkedCards[linkedPage*5+i];
                var host=F.OwnerOf(card)??card;float y=357+i*62;
                Skin(new Rect(431,y,875,59),"slot");
                LayoutName(442,y+6,250,host.id," #"+host.uid,15);
                Text(new Rect(480,y+32,296,24),$"X {card.x}     Y {card.y}     Z {card.z}",13,Muted);
                bool fluid=card.id=="fluid_port";
                string how=card.id=="input_hatch"?"子网 → 输入仓":card.id=="output_hatch"?"输出仓 → 子网":
                    fluid?(card.unit.exporting?"管网 → 子网":"子网 → 管网"):"进出同仓";
                Text(new Rect(712,y+3,358,28),how+(fluid?"    "+Catalog.Name(Factory.FluidIds[card.unit.port]):""),15,Accent);
                Text(new Rect(712,y+30,356,24),!net.Online?"驱动器离线，等待供电":host.status,14,net.Online&&host.online?Muted:Gold);
                if(Btn(new Rect(1078,y+10,94,38),"定位",false,true,15)){Focus(card);return;}
                if(Btn(new Rect(1180,y+10,113,38),"查看",true,true,15)){Open("machine",card);return;}
            }
            if(Btn(new Rect(433,676,238,40),"制作网络身份卡"))panels.OrderItem("ae_card");
            Text(new Rect(696,675,605,40),"进入对应设备拔卡后即可解除绑定。驱动器有库存或绑定时不能拆除。",14,Muted);
        }

        void PortSet(Machine port,float y,bool input){
            if(port==null)return;
            LayoutName(438,y,213,port.id,"  #"+port.uid);
            Text(new Rect(640,y,313,31),input?"仅从所选仓取原料":"成品交给所选仓",15,Muted);
            int uid=port.unit.card;
            var binding=new Rect(955,y,346,31);
            Text(binding,F.NetName(uid)+(uid==0?"":F.Subnet(uid)?.Online==true?"    查看 ›":"    离线 ›"),16,uid==0?Ink:F.Subnet(uid)?.Online==true?Accent:Gold,Right,true);
            if(uid!=0&&F.Subnet(uid)?.drive is Machine drive&&Hit(binding)){Open("machine",drive);return;}
            if(Btn(new Rect(437,y+39,157,37),"主仓 · 拔卡",uid==0,true,14))Report(F.SetCard(port,0),"已接入主仓");
            for(int i=0;i<4&&i+4*shellNetPage<F.subnets.Count;i++){
                var n=F.subnets[4*shellNetPage+i];
                if(Btn(new Rect(604+i*176,y+39,167,37),n.name.Length>10?n.name.Substring(0,10)+"…":n.name,n.uid==uid,true,14,n.name+"    剩余容量 "+n.Free+"   "+(n.Online?"已通电":"离线")))Report(F.SetCard(port,n.uid),"已绑定 "+n.name);
            }
        }
        void PortsPanel(Machine host){
            var u=host.unit;
            Text(new Rect(437,318,650,32),"备用网络身份卡 × "+F.Count("ae_card")+"    ·    空槽用主仓，插卡后严格隔离",16,Muted);
            Pager(1137,318,F.subnets.Count,4,ref shellNetPage);
            PortSet(u.input,370,true);PortSet(u.output,462,false);
            var power=u.receiver;
            if(power==null)return;
            LayoutName(437,559,241,"energy_hatch","  #"+power.uid);
            Text(new Rect(656,559,373,32),power.fluxMode==0?"本地电网":"无线接收 · "+(string.IsNullOrWhiteSpace(power.fluxName)?"主网":power.fluxName),16,Gold);
            if(Btn(new Rect(1084,554,219,41),"选择供电频道",true))OpenUpgrade(power,2);
            Text(new Rect(437,603,850,42),"插卡后使用常驻配方，暂停接收主网自动工单。原料、流体与成品均按仓口配置结算。",15,Muted);
        }
    }
}
