using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace FullPower {
    [Serializable] public sealed class Options {
        public float angle=60,volume=.55f,ambience=.32f;
        public bool grid=true,hints=true,fastZoom=false;
        public int autosave=180;
        public string texturePack="factory";
        public bool noOverlays;
        public List<string> keys=new List<string>();
    }
    [Serializable] public class Marker {
        public int x,z;
        public string name;
    }
    [Serializable] public class SaveGame {
        public int format=1,seed;
        public string name,key,dimension="main",tracked="";
        public long lastWrite;
        public float x=.5f,z=.5f,zoom=9.5f,pitch=60f;
        public int ceiling=255;
        public bool showHints=true,finished=false,sideView=false,sawStar=false,showcase=false;
        public Factory factory=new Factory();
        public List<BlockEdit> edits=new List<BlockEdit>();
        public List<Stamp> stamps=new List<Stamp>();
        public List<Marker> marks=new List<Marker>();
        public string[] hotbar={"generator","miner","furnace","cable","assembler","terminal","cpu","controller","stone"};
        public string check="FP-01";
        public SitePlan earthworks=new SitePlan();
        public static SaveGame New(string title,int seed,bool creative,float pitch,bool classic=false,bool legacy=false){
            var s=new SaveGame {name=title.Trim(),key=Guid.NewGuid().ToString("N"),seed=seed,pitch=pitch};
            s.factory.Initialize(creative,classic&&!creative);
            if(!legacy){
                s.factory.modern=true;
                s.factory.InitMining(seed);
            }
            if(s.factory.classic){s.hotbar[6]="workbench";s.hotbar[7]="kiln";}
            return s;
        }
        public void Restore(){
            if(format!=1 || factory==null || dimension!="main" || string.IsNullOrWhiteSpace(name) || check!="FP-01"||hotbar==null||hotbar.Length!=9)
                throw new InvalidDataException("不兼容的存档");
            ceiling=Mathf.Clamp(ceiling,0,255);pitch=Mathf.Clamp(pitch,35,90);zoom=Mathf.Clamp(zoom,4,30);
            marks??=new List<Marker>();stamps??=new List<Stamp>();edits??=new List<BlockEdit>();
            earthworks??=new SitePlan();
            factory.AfterLoad();
        }
    }
    public sealed class SaveInfo {
        public string key,name,time;
        public int devices,seed,level,ticks;
        public bool bad,backup,creative,classic,showcase,hasPrevious;
        public string archiveId="";
        public SaveInfo(string id){key=id;bad=true;name="存档无法读取";}
        public SaveInfo(SaveGame src,bool fromBackup){
            key=src.key;name=src.name;backup=fromBackup;
            creative=src.factory.creative;classic=src.factory.classic;showcase=src.showcase;devices=src.factory.machines.Count;
            seed=src.seed;ticks=src.factory.ticks;level=src.factory.claimed.Count;
            time=new DateTime(src.lastWrite,DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd  HH:mm");
        }
    }
    public sealed class Storage {
        readonly string root;
        readonly HashSet<string> recovered=new HashSet<string>();
        public string Root=>root;
        string Settings=>Path.Combine(root,"settings.json");
        public Storage(string path){
            root=path;Directory.CreateDirectory(path);
            Directory.CreateDirectory(Path.Combine(root,"Worlds"));
        }
        string Filename(string key){
            if(!Guid.TryParseExact(key,"N",out _))throw new ArgumentException("无效的世界编号");
            return Path.Combine(root,"Worlds",key+".json");
        }
        public string PreviewPath(string key)=>Path.ChangeExtension(Filename(key),".png");
        public static int ParseSeed(string input) {
            if(string.IsNullOrWhiteSpace(input))return Guid.NewGuid().GetHashCode()&int.MaxValue;
            if(int.TryParse(input.Trim(),out int n))return n;
            int seed=17;
            unchecked { foreach(char c in input.Trim()) seed=seed*31+c; }
            return seed;
        }
        public Options Preferences(){
            try{if(File.Exists(Settings))return JsonUtility.FromJson<Options>(File.ReadAllText(Settings))??new Options();}
            catch(Exception ex){Debug.LogWarning(ex.Message);}return new Options();
        }
        public void WriteOptions(Options settings){Atomic(Settings,JsonUtility.ToJson(settings,true));}
        static void Atomic(string path,string json,bool keepBackup=false) {
            var tmp=path+".new";
            using(var stream=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){
                var data=Encoding.UTF8.GetBytes(json);
                stream.Write(data,0,data.Length);stream.Flush(true);
            }
            if(!File.Exists(path))File.Move(tmp,path);
            else File.Replace(tmp,path,keepBackup?null:path+".bak",true);
        }
        string ArchiveFolder(string id) {
            if(string.IsNullOrEmpty(id)||id.Length>19||id.Any(c=>c<'0'||c>'9'))
                throw new InvalidDataException("无效的归档编号");
            return Path.Combine(root,"Archive",id);
        }
        string SourcePath(SaveInfo row){
            string source=Filename(row.key);
            return string.IsNullOrEmpty(row.archiveId)?source:Path.Combine(ArchiveFolder(row.archiveId),Path.GetFileName(source));
        }
        public string Thumbnail(SaveInfo row)=>Path.ChangeExtension(SourcePath(row),".png");
        public List<SaveInfo> Scan(bool archives=false){
            var rows=new List<SaveInfo>();
            void Group(string directory,string id){
                // Allow a .json.bak on its own, including after interrupted file moves.
                var candidates=Directory.EnumerateFiles(directory,"*.json*")
                    .Where(f=>f.EndsWith(".json")||f.EndsWith(".json.bak"))
                    .Select(f=>f.EndsWith(".bak")?f.Substring(0,f.Length-4):f)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(p=>File.GetLastWriteTimeUtc(File.Exists(p)?p:p+".bak"));
                foreach(string path in candidates){
                    var key=Path.GetFileNameWithoutExtension(path);
                    if(!Guid.TryParseExact(key,"N",out _))continue;
                    SaveInfo info;
                    try{
                        var s=ReadWithBackup(path,key,out var backup);
                        info=new SaveInfo(s,backup){hasPrevious=!backup&&File.Exists(path+".bak")};
                    }catch(Exception e){Debug.LogWarning(e.Message);info=new SaveInfo(key);}
                    info.archiveId=id;rows.Add(info);
                }
            }
            if(!archives)Group(Path.Combine(root,"Worlds"),"");
            else{
                string folder=Path.Combine(root,"Archive");
                if(Directory.Exists(folder))
                    foreach(var d in Directory.GetDirectories(folder).OrderByDescending(d=>d,StringComparer.Ordinal)){
                        string id=Path.GetFileName(d);
                        if(id.Length<=19&&id.All(c=>c>='0'&&c<='9'))Group(d,id);
                    }
            }
            return rows;
        }
        public void Save(SaveGame game){
            game.lastWrite=DateTime.UtcNow.Ticks;
            string json=JsonUtility.ToJson(game,false);
            string path=Filename(game.key);
            if(json.Length<100 || !json.EndsWith("}"))throw new InvalidDataException("写入内容不完整");
            Atomic(path,json,recovered.Contains(game.key));
            recovered.Remove(game.key);
        }
        static SaveGame Read(string file,string key) {
            var data=JsonUtility.FromJson<SaveGame>(File.ReadAllText(file,Encoding.UTF8));
            if(data==null || data.key!=key)throw new InvalidDataException("世界标识不一致");
            data.Restore();return data;
        }
        static SaveGame ReadWithBackup(string path,string key,out bool backup) {
            backup=false;
            try{return Read(path,key);}
            catch(Exception e){
                Debug.LogWarning("读取备份 "+e.Message);
                var game=Read(path+".bak",key);backup=true;
                return game;
            }
        }
        public SaveGame Load(string key,out bool backup) {
            var game=ReadWithBackup(Filename(key),key,out backup);
            if(backup)recovered.Add(key);else recovered.Remove(key);
            return game;
        }
        public string Fork(SaveInfo row,bool previous=false){
            string path=SourcePath(row);
            if(previous&&!row.hasPrevious)throw new InvalidDataException("此世界没有上一版");
            var copy=previous?Read(path+".bak",row.key):ReadWithBackup(path,row.key,out _);
            string suffix=previous?" · 上一版":row.archiveId!=""?" · 恢复":" · 副本";
            int limit=Math.Min(copy.name.Length,24-suffix.Length);
            if(limit>0&&char.IsHighSurrogate(copy.name[limit-1]))limit--;
            copy.name=copy.name.Substring(0,limit).TrimEnd()+suffix;
            do{copy.key=Guid.NewGuid().ToString("N");}while(File.Exists(Filename(copy.key)));
            Save(copy);
            // No thumbnail from a newer state should be shown on a prior revision.
            if(!previous&&!row.backup)try{
                string thumb=Thumbnail(row);
                if(File.Exists(thumb))File.Copy(thumb,PreviewPath(copy.key),false);
            }catch(Exception e){Debug.LogWarning("未能复制缩略图 "+e.Message);}
            return copy.key;
        }
        public void Rename(string key,string title){
            var s=Load(key,out _);s.name=title.Trim();Save(s);
        }
        public void Archive(string key){
            string path=Filename(key);
            if(!File.Exists(path)&&!File.Exists(path+".bak"))throw new FileNotFoundException("未找到世界文件");
            long id=DateTime.UtcNow.Ticks;
            while(Directory.Exists(ArchiveFolder(id.ToString())))id++;
            string dir=ArchiveFolder(id.ToString());
            Directory.CreateDirectory(dir);
            var moved=new Stack<string>();
            try{
                foreach(string src in new[]{PreviewPath(key),path+".bak",path})
                    if(File.Exists(src)){
                        File.Move(src,Path.Combine(dir,Path.GetFileName(src)));
                        moved.Push(src);
                    }
                recovered.Remove(key);
            }catch{
                foreach(var src in moved)try{File.Move(Path.Combine(dir,Path.GetFileName(src)),src);}
                    catch(Exception e){Debug.LogWarning("无法复原归档文件 "+e.Message);}
                throw;
            }
        }
    }
}
