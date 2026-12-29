using System;
using System.Collections.Generic;

namespace FullPower
{
    [Serializable]
    public sealed class TransferRule
    {
        public string item;
        public bool export;
        public int keep, ceiling, batch;
        public bool enabled = true;
        [NonSerialized] public int movedLastSecond;
    }

    [Serializable]
    public sealed class StorageNetwork
    {
        public int uid;
        public string name;
        public List<string> cells = new List<string>();
        public List<Stack> items = new List<Stack>();
        public List<TransferRule> rules = new List<TransferRule>();
        [NonSerialized] public Machine drive;
        public int Capacity { get { int n=0; foreach(var id in cells)n+=Factory.CellCapacity(id);return n; } }
        public int Used { get { int n=0; foreach(var it in items)n+=it.count; return n; } }
        public int Free => Math.Max(0,Capacity-Used);
        public bool Online => drive!=null && drive.enabled && drive.online && drive.rate>=.999f;
        public int Count(string id) { foreach(var x in items) if(x.id==id)return x.count; return 0; }
    }

    public sealed partial class Factory
    {
        public List<StorageNetwork> subnets = new List<StorageNetwork>();
        public static readonly string[] CellIds={"cell_1k","cell_4k","cell_16k","cell_64k"};
        public static int CellCapacity(string id){
            int i=Array.IndexOf(CellIds,id);
            return i<0?0:1024<<(i*2);
        }
        public StorageNetwork Subnet(int uid) {
            if(uid<=0 || subnets==null)return null;
            foreach(var net in subnets) if(net.uid==uid) return net;
            return null;
        }
        public string NetName(int uid)=>uid==0?"主仓":Subnet(uid)?.name??"离线子网 #"+uid;
        void BindDrive(Machine m){
            StorageNetwork net=Subnet(m.uid);
            if(net==null){net=new StorageNetwork{uid=m.uid,name="子网 "+m.uid};subnets.Add(net);}
            net.items??=new List<Stack>();net.cells??=new List<string>();net.rules??=new List<TransferRule>();
            net.drive=m;
        }
        public string RenameNet(int uid,string name){
            var net=Subnet(uid);if(net==null)return "请选择子网";
            name=name?.Trim();
            if(string.IsNullOrEmpty(name)||name.Length>12||name=="主仓")return "请输入 1 至 12 个字符的子网名称";
            foreach(var n in subnets)if(n!=net&&n.name==name)return "已存在同名子网";
            net.name=name;return null;
        }
        public string InstallCell(int uid,string id){
            var net=Subnet(uid);
            if(net==null||CellCapacity(id)==0)return "该存储元件不受支持";
            if(net.cells.Count>=10)return "驱动器只有 10 个存储槽";
            if(!Unlocked(id))return "请先研究独立存储网络";
            if(!creative&&Count(id)==0)return "缺少 "+Catalog.Name(id);
            if(!creative)Add(id,-1);
            net.cells.Add(id);return null;
        }
        public string EjectCell(int uid,int index){
            var net=Subnet(uid);
            if(net==null||index<0||index>=net.cells.Count)return "此槽没有存储元件";
            string id=net.cells[index];
            if(net.Capacity-CellCapacity(id)<net.Used)return "剩余容量不足，请先抽走库存";
            if(!creative&&Count(id)==int.MaxValue)return "请为存储元件腾出空间";
            net.cells.RemoveAt(index);if(!creative)Add(id,1);return null;
        }
        public bool HasCardSlot(Machine m)=>m!=null && (m.id=="input_hatch"||m.id=="output_hatch"||m.id=="fluid_port"||m.id=="press"||m.id=="chemical");
        public string SetCard(Machine m,int uid)=>BindCard(m,uid,false);
        string BindCard(Machine m,int uid,bool redirect){
            if(!Valid(m)||!HasCardSlot(m)||m.unit==null)return "此设备没有网络卡槽";
            if(uid!=0&&Subnet(uid)==null)return "驱动器已拆除";
            int old=m.unit.card;
            if(old==uid)return null;
            var host=OwnerOf(m)??m;
            if(!string.IsNullOrEmpty(host.product)||host.job!=0||host.unit?.activeRecipe?.Length>0||(!redirect&&host.unit?.mission>0))
                return "请先结束当前批次，再更换网络";
            if(uid!=0){
                if(!HasTech("subnets"))return "请研究独立存储网络";
                if(!creative&&old==0&&Count("ae_card")<1)return "缺少网络身份卡";
            }
            if(!creative&&uid==0&&Count("ae_card")==int.MaxValue)return "请为身份卡腾出空间";
            if(!creative&&((uid==0)!=(old==0))) Add("ae_card",uid==0?1:-1);
            m.unit.card=uid;
            Rewire();
            return null;
        }
        public int StockIn(int uid,string item)=>uid==0?Count(item):Subnet(uid)?.Count(item)??0;
        int FreeIn(int uid,string item)=>uid==0?int.MaxValue-Count(item):Subnet(uid)?.Free??0;
        bool CanReach(int uid)=>uid==0||Subnet(uid)?.Online==true;
        void StockChange(int uid,string item,int amount){
            if(uid==0)Add(item,amount);
            else Change(Subnet(uid).items,item,amount);
        }
        static bool Transferable(string id)=>Catalog.Item(id)!=null;
        public string Transfer(int uid,string item,bool export,int amount){
            var net=Subnet(uid);
            if(net==null)return "请选择驱动器";
            if(!Transferable(item)||amount<=0)return "请选择物资和正数数量";
            if(!net.Online)return "驱动器离线或供电不足";
            int from=export?uid:0,to=export?0:uid;
            // Stock already excludes order reservations. Never take directly from Order.held.
            if(StockIn(from,item)<amount)return NetName(from)+"可用库存不足";
            if(FreeIn(to,item)<amount)return NetName(to)+"剩余容量不足";
            StockChange(from,item,-amount);StockChange(to,item,amount);
            return null;
        }
        public string PutRule(int uid,string item,bool export,int keep,int ceiling,int batch){
            var net=Subnet(uid);
            if(net==null||!Transferable(item))return "请选择驱动器和物资";
            if(keep<0||ceiling<0||batch<=0||batch>4096)return "数量范围无效，每秒最多传输 4,096 单位";
            foreach(var rule in net.rules){
                if(rule.item!=item)continue;
                if(rule.export!=export)return "同一种物资只能设一个方向，请先移除反向规则";
                rule.keep=keep;rule.ceiling=ceiling;rule.batch=batch;rule.enabled=true;rule.movedLastSecond=0;return null;
            }
            if(net.rules.Count>=32)return "已达到 32 条过滤规则";
            net.rules.Add(new TransferRule{item=item,export=export,keep=keep,ceiling=ceiling,batch=batch});
            return null;
        }
        // The drive panel and the simulation share the exact same transfer limits.
        public int RuleAmount(StorageNetwork net,TransferRule rule,out string state){
            if(!rule.enabled){state="已暂停";return 0;}
            if(!net.Online){state="驱动器离线";return 0;}
            if(!Transferable(rule.item)){state="物资已失效";return 0;}
            int src=rule.export?net.uid:0,dst=rule.export?0:net.uid;
            int limit=rule.ceiling>0?rule.ceiling-StockIn(dst,rule.item):int.MaxValue;
            if(limit<=0){state="目标库存已达标";return 0;}
            int free=FreeIn(dst,rule.item);
            if(free<=0){state=rule.export?"主仓已满":net.Capacity==0?"请安装存储元件":"子网已满";return 0;}
            int n=StockIn(src,rule.item);
            if(n<=rule.keep){state=n==0?"等待来源补货":"已到保留量";return 0;}
            state="可调拨";
            return Math.Min(Math.Min(rule.batch,limit),Math.Min(free,n-rule.keep));
        }
        void TickRules(){
            if(ticks%10!=0)return;
            foreach(var net in subnets){
                foreach(var rule in net.rules){
                    int n=RuleAmount(net,rule,out _);
                    rule.movedLastSecond=n>0&&Transfer(net.uid,rule.item,rule.export,n)==null?n:0;
                }
            }
        }
    }
}
