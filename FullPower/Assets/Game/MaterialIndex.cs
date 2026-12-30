using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static FullPower.UI;

namespace FullPower {
    // One key may be an inventory icon, a world face, or a 9-slice. Show the actual
    // runtime asset used by each pack. Do not expose someone else's source files.
    internal sealed class MaterialEntry {
        public readonly string id,title,group;
        public string FileName=>id+".png";
        public bool Skin=>id.StartsWith("skin_",StringComparison.Ordinal);
        public string Layer=>Skin?id.Substring(5):"";
        MaterialEntry(string key,string caption,string category){id=key;title=caption;group=category;}
        static MaterialEntry[] entries;
        public static MaterialEntry[] All=>entries??=CreateEntries();
        static MaterialEntry[] CreateEntries(){
            var names=new Dictionary<string,MaterialEntry>(StringComparer.Ordinal);
            foreach(var item in Catalog.Items)names.Add(item.id,new MaterialEntry(item.id,item.name,item.category));
            void Register(string category,string map){
                foreach(string pair in map.Split(new[]{' ','\t','\n','\r'},StringSplitOptions.RemoveEmptyEntries)){
                    var split=pair.Split('=');
                    names[split[0]]=new MaterialEntry(split[0],split[1],category);
                }
            }
            Register("地形",@"
                bedrock=基岩 grass_block_side=草方块侧面 grass_block_top=草方块顶面
                gravel=沙砾 oak_leaves=橡树叶 oak_log=原木侧面 oak_log_top=原木端面 water=水 water_still=水面
                cut_copper=切制铜块 dark_oak_planks=深色木板 iron_block=铁块 obsidian=黑曜石
                redstone_block=红石块 smooth_stone=平滑石头 glowstone=荧石");
            Register("机身",@"
                blast_furnace_front=高炉前面板 cable_skin=线缆外皮 chest_face=箱子正面
                controller_powered=控制器通电面板 crafting_table_front=工作台侧面 crafting_table_top=工作台顶面
                drive_front=驱动器正面 drive_side=驱动器侧面 drive_top=驱动器顶面 energy_acceptor=能源接收器
                energy_cell7=储能单元指示 fluix_block=福鲁伊克斯块 furnace_front=炉体正面 furnace_side=炉体侧面
                furnace_top=炉体顶面 generator_top=发电机顶面 inscriber=压印器 interface=接口
                miner_top=采矿机顶面 molecular_assembler=分子装配室 quantum_link=量子链路");
            Register("界面",@"
                skin_panel=窗口容器 skin_button=普通按钮 skin_active=选中按钮 skin_slot=物品槽 skin_tab=页签 skin_well=输入框
                badge_atom=原子徽记 badge_factory=工厂徽记 badge_orbit=轨道徽记 badge_ore=矿物徽记 badge_sun=恒星徽记
                glyph_back=返回 glyph_clear=清空 glyph_craft=合成 glyph_grid=网格 glyph_list=列表
                glyph_pin=固定 glyph_queue=队列 glyph_search=搜索 helios_mark=恒星环标记 pointer=指针");
            Register("图标",@"
                blueprint=工程蓝图 book=任务书 capacitor=电容 certus_quartz_wrench=石英扳手 channel=频道
                clock=时钟 comparator=比较器 compass=指南针 diamond_pickaxe=钻石镐图标 electric=电力
                filled_map=地图图标 gear=齿轮 iron_axe=铁斧 iron_pickaxe=铁镐图标 iron_shovel=铁锹
                knowledge_book=操作指南 ladder_icon=梯子 leveling=整地 map=地图 material_blank_pattern=空白样板
                material_calculation_processor=运算处理器 material_logic_processor=逻辑处理器 paper=纸张
                portable_cell=便携存储单元 spyglass=望远镜 storage_cell_64k=存储元件图标 survey=勘探
                torch_icon=火把 upgrade=升级 writable_book=书与笔");
            var rows=Resources.LoadAll<TextAsset>("MCAE").Select(a=>names.TryGetValue(a.name,out var entry)?
                entry:new MaterialEntry(a.name,Catalog.Name(a.name),"图标"));
            int Sort(MaterialEntry e)=>e.group switch{"设备"=>0,"矿物"=>1,"地形"=>2,"材料"=>3,"零件"=>4,
                "工具"=>5,"流体"=>6,"机身"=>7,"界面" when e.Skin=>8,"界面"=>9,_=>10};
            return rows.OrderBy(Sort).ThenBy(e=>e.id,StringComparer.Ordinal).ToArray();
        }
        public bool Matches(int filter,string query){
            if(filter==1&&group!="矿物"||filter==2&&group!="设备"&&group!="机身"||
                filter==3&&group!="地形"||filter==4&&group!="界面"||filter==5&&!Personal)return false;
            if(query.Length==0)return true;
            return title.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||
                FileName.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||group.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
        }
        public bool Personal {
            get{
                foreach(var p in Art.All)if(p.Replaced(id)||p.Invalid(id))return true;
                return false;
            }
        }
        public string TipText {
            get{
                switch(id){
                    case "grass":return "世界里的草方块还使用 grass_block_top 和 grass_block_side 两张表面贴图。";
                    case "log":return "世界里的原木还使用 oak_log 和 oak_log_top。";
                    case "leaves":return "树冠表面使用 oak_leaves。";
                    case "water":return "水面使用 water_still。";
                    default:return Skin?"界面贴图固定为 32 × 32。边缘各留 5 像素，窗口缩放时保留四角。":
                        "使用边长 16、32、64 或 128 的正方形 PNG，单张文件不超过 512 KiB。";
                }
            }
        }
        public static void WriteGuide(string root){
            foreach(var p in Art.All)Directory.CreateDirectory(p.DirectoryName);
            var path=Path.Combine(root,"texture-ids.txt");
            if(File.Exists(path))return;
            // Only create the initial reference. An existing file can contain player notes.
            using var output=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write),new System.Text.UTF8Encoding(true));
            output.WriteLine("MCAE  材质索引");
            output.WriteLine("能量全满用 factory，经典方块用 classic，星穹曜石用 gemini。");
            output.WriteLine("例如 classic/iron_ore.png 只替换经典方块的铁矿石。放好图片后在材质包中点「重新加载」。");
            output.WriteLine("正方形 PNG，边长 16、32、64 或 128。skin_ 界面图为 32 × 32，边缘各留 5 像素。每张不超过 512 KiB。");
            output.WriteLine("本表只供参考。文件名\t分类\t名称");
            foreach(var e in All)output.WriteLine(e.FileName+"\t"+e.group+"\t"+e.title);
        }
    }

    public sealed partial class GameApp {
        const int MaterialRows=9;
        bool materialBook;
        int materialPage,materialFilter;
        string materialSearch="";
        MaterialEntry materialDetail;
        readonly List<MaterialEntry> materialMatches=new List<MaterialEntry>();
        static readonly string[] materialTabs={"全部","矿物","设备","地形","界面","覆盖"};
        void OpenMaterialBook(){
            if(materialDetail==null)materialDetail=Array.Find(MaterialEntry.All,e=>e.id=="coal_generator");
            materialBook=true;focusClear=true;
            FilterMaterials();
        }
        void CloseMaterialBook(){materialBook=false;focusClear=true;}
        void FilterMaterials(){
            string query=materialSearch.Trim();
            materialMatches.Clear();
            foreach(var row in MaterialEntry.All)if(row.Matches(materialFilter,query))materialMatches.Add(row);
            int n=materialMatches.IndexOf(materialDetail);
            if(n<0){n=0;materialDetail=materialMatches.Count>0?materialMatches[0]:null;}
            materialPage=n/MaterialRows;
        }
        void MaterialPage(int pageNumber){
            pageNumber=Math.Max(0,pageNumber);
            int start=pageNumber*MaterialRows;
            if(start>=materialMatches.Count)return;
            materialPage=pageNumber;materialDetail=materialMatches[start];
        }
        void MaterialList(){
            const int x=122;
            string query=UI.Input(new Rect(x,137,369,43),materialSearch,"搜索中文名、分类或文件名",48);
            if(Btn(new Rect(x+376,137,48,43),"清空",false,query!="",14)){query="";focusClear=true;}
            if(query!=materialSearch){materialSearch=query;FilterMaterials();}
            for(int i=0;i<materialTabs.Length;i++){
                if(Btn(new Rect(x+i*72,190,64,35),materialTabs[i],i==materialFilter,true,15,
                    i==5?"每套风格的有效覆盖和未能读取的 PNG 都会列在此处。":null)){
                    materialFilter=i;FilterMaterials();focusClear=true;
                }
            }
            int pageCount=Math.Max(1,(materialMatches.Count+MaterialRows-1)/MaterialRows);
            var e=Event.current;
            if(Hover(new Rect(x,232,424,420))&&e.type==EventType.ScrollWheel){
                int next=Mathf.Clamp(materialPage+Math.Sign(e.delta.y),0,pageCount-1);
                if(next!=materialPage)MaterialPage(next);
                e.Use();
            }
            if(materialMatches.Count==0){
                Skin(new Rect(x,235,424,406),"well");
                Text(new Rect(x+8,379,408,48),materialSearch.Length==0&&materialFilter==5?
                    opt.noOverlays?"自定义覆盖已关闭":"还没有添加自定义材质":"没有找到匹配材质",17,Ink,Mid,true);
                if(Btn(new Rect(x+105,447,214,40),"查看所有材质")){
                    materialSearch="";materialFilter=0;FilterMaterials();focusClear=true;
                }
            }
            for(int i=0;i<MaterialRows;i++){
                int at=materialPage*MaterialRows+i;
                if(at>=materialMatches.Count)break;
                var entry=materialMatches[at];
                bool sel=entry==materialDetail;
                float y=235+i*46;
                var rect=new Rect(x,y,424,42);
                Box(rect,sel?A(Accent,.16f):Hover(rect)?Raised:A(Panel,.91f));
                if(sel){Border(rect,Accent);Box(new Rect(x,y,4,42),Accent);}
                if(entry.Skin)Skin(new Rect(x+9,y+5,32,32),entry.Layer);
                else Icon(new Rect(x+9,y+5,32,32),entry.id);
                Text(new Rect(x+53,y,290,42),entry.title,16,sel?Accent:Ink,Left,sel);
                Text(new Rect(x+314,y,96,42),entry.Personal?"个人文件":entry.group,14,entry.Personal?Gold:Muted,Right);
                if(Hover(rect))Tip(entry.FileName);
                if(Hit(rect)){materialDetail=entry;focusClear=true;}
            }
            if(Btn(new Rect(x,663,105,43),"上一页",false,materialPage>0,15))MaterialPage(materialPage-1);
            Text(new Rect(x+110,663,204,43),$"{materialPage+1} / {pageCount}     ·     {materialMatches.Count} 项",15,Muted,Mid);
            if(Btn(new Rect(x+319,663,105,43),"下一页",false,materialPage+1<pageCount,15))MaterialPage(materialPage+1);
        }
        void MaterialCard(int index,MaterialEntry entry){
            TexturePack pack=Art.All[index];
            float x=574+252*index;
            bool active=pack==Art.Current;
            var bounds=new Rect(x,225,240,327);
            if(Event.current.type==EventType.Repaint){
                Box(bounds,pack.bg);
                PackSkin(pack,new Rect(x+4,229,232,46),"panel");
                Text(new Rect(x+16,233,192,36),pack.name,18,pack.ink,Left,true);
                Text(new Rect(x+156,234,68,34),"0"+(index+1),14,pack.accent,Right,true);
                var tile=pack.Tile(entry.id);
                var imageArea=new Rect(x+40,286,160,160);
                if(entry.Skin){
                    PackSkin(pack,imageArea,entry.Layer);
                    if(entry.Layer=="button"||entry.Layer=="active"||entry.Layer=="tab")
                        Text(imageArea,"Aa  确认",17,entry.Layer=="active"?pack.accent:pack.ink,Mid,true);
                }else{
                    for(int i=0;i<10;i++)for(int j=0;j<10;j++)
                        if((i+j)%2==0)Box(new Rect(x+40+i*16,286+j*16,16,16),A(pack.ink,.055f));
                    pack.Icon(imageArea,entry.id);
                }
                bool containerArt=pack.classic&&Art.Local&&(entry.id=="skin_panel"||entry.id=="skin_slot");
                string src=pack.Invalid(entry.id)?"无效，已回退":pack.Replaced(entry.id)?"个人覆盖":
                    pack.LocalTile(entry.id)||containerArt?"本机素材":"内置";
                Text(new Rect(x+6,450,228,38),tile.width+" × "+tile.height+"    /    "+src,14,
                    pack.Invalid(entry.id)?pack.red:pack.Replaced(entry.id)?pack.gold:pack.muted,Mid);
                PackSkin(pack,new Rect(x+10,495,220,44),active?"active":"button");
                Text(new Rect(x+11,497,218,39),active?"当前风格":"使用这套风格",16,active?pack.accent:pack.ink,Mid,true);
                Border(bounds,active?Accent:Hover(bounds)?Gold:Edge,active?3:1);
            }
            if(Hover(bounds))Tip("对所有世界使用「"+pack.name+"」。自定义图片只覆盖对应目录。");
            if(Hit(bounds)){SelectPack(pack);focusClear=true;}
        }
        void MaterialBook(){
            Window(94,55,1252,680,"材质图鉴","三套风格并排对照    /    滚轮翻页    ·    Esc 返回材质包");
            MaterialList();
            Box(new Rect(559,137,1,569),Edge);
            if(materialDetail!=null){
                var entry=materialDetail;
                Text(new Rect(574,130,495,45),entry.title,23,Ink,Left,true);
                Text(new Rect(575,173,510,35),entry.group+"    /    "+entry.FileName,16,Muted);
                if(Btn(new Rect(1118,151,200,43),"复制文件名",false,true,16,"只复制文件名，不会更改你的材质。")){
                    GUIUtility.systemCopyBuffer=entry.FileName;Toast("已复制   "+entry.FileName);
                }
                for(int i=0;i<3;i++)MaterialCard(i,entry);
                Text(new Rect(575,566,742,36),"替换当前风格    /    "+Art.Current.id+"/"+entry.FileName,16,Accent,Left,true);
                Text(new Rect(575,606,742,33),entry.TipText,15,Muted);
            }else{
                Text(new Rect(575,311,742,55),"在左边选择一项材质",23,Ink,Mid,true);
                Text(new Rect(575,367,742,43),"放入 PNG 后点击「重新加载」，可在「覆盖」中检查替换结果。",16,Muted,Mid);
            }
            if(Btn(new Rect(574,663,227,43),"打开当前风格目录"))OpenTextureFolder(true);
            if(Btn(new Rect(810,663,205,43),"重新加载",false,!opt.noOverlays)){ReloadPacks();FilterMaterials();}
            if(Btn(new Rect(1024,663,294,43),"返回材质包    Esc",true))CloseMaterialBook();
        }
    }
}
