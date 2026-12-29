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
        public List<string> keys=new List<string>();
    }
    [Serializable] public class PlanTile {
        public int dx,dy,dz,rot,target;
        public string id,recipe;
        public List<string> patterns=new List<string>();
    }
    [Serializable] public class Stamp {
        public string name;
        public List<PlanTile> tiles=new List<PlanTile>();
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
        public bool showHints=true,finished=false,sideView=false,sawStar=false;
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
        public bool bad,backup,creative,classic;
        public SaveInfo(string id){key=id;bad=true;name="存档无法读取";}
        public SaveInfo(SaveGame src,bool fromBackup){
            key=src.key;name=src.name;backup=fromBackup;
            creative=src.factory.creative;classic=src.factory.classic;devices=src.factory.machines.Count;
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
        public List<SaveInfo> Scan(){
            var rows=new List<SaveInfo>();
            foreach(string path in Directory.GetFiles(Path.Combine(root,"Worlds"),"*.json").OrderByDescending(File.GetLastWriteTimeUtc)){
                var key=Path.GetFileNameWithoutExtension(path);
                if(!Guid.TryParseExact(key,"N",out _))continue;
                try{var s=Load(key,out var backup);rows.Add(new SaveInfo(s,backup));}
                catch(Exception e){Debug.LogWarning(e.Message);rows.Add(new SaveInfo(key));}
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
        public SaveGame Load(string key,out bool backup) {
            string path=Filename(key);
            backup=false;
            try{var s=Read(path,key);recovered.Remove(key);return s;}
            catch(Exception e){
                Debug.LogWarning("读取备份 "+e.Message);
                var game=Read(path+".bak",key);backup=true;recovered.Add(key);
                return game;
            }
        }
        public void Rename(string key,string title){
            var s=Load(key,out _);s.name=title.Trim();Save(s);
        }
        public void Archive(string key){
            string path=Filename(key);
            string dir=Path.Combine(root,"Archive",DateTime.UtcNow.Ticks.ToString());
            Directory.CreateDirectory(dir);
            foreach(string src in new[]{path,path+".bak",PreviewPath(key)})
                if(File.Exists(src)) File.Move(src,Path.Combine(dir,Path.GetFileName(src)));
        }
    }
}
