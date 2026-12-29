using System;
using System.IO;
using System.Text.Json;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace WintermuteCoop;
// A participant's native save and its mod state always travel together.
// Each process writes only its own isolated campaign directory.
internal sealed class Checkpoints {
    readonly string folder,root,game;
    readonly string[] extras={"delivered.json","unlocked.json","quest.json","doors.json","picked.json","team.json"};
    public Checkpoints(string character){
        game=Path.GetFullPath(character);
        root=Directory.GetParent(game).FullName;
        folder=Path.Combine(root,"Checkpoints");
        Directory.CreateDirectory(folder);
    }
    public string Current=>File.Exists(Path.Combine(folder,"current"))?File.ReadAllText(Path.Combine(folder,"current")):null;
    string Dir(string id){
        if(!Guid.TryParseExact(id,"N",out _))throw new InvalidDataException("Invalid checkpoint");
        return Path.Combine(folder,id);
    }
    string Target(string key)=>extras.Contains(key)?Path.Combine(root,key):Path.Combine(game,"story1");
    IEnumerable<string> Names()=>extras.Append("story1");
    string Digest(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    public void Stage(string id){
        string dir=Dir(id);
        Directory.CreateDirectory(dir);
        var hashes=new Dictionary<string,string>();
        foreach(var key in Names()){
            var path=Target(key);
            if(!File.Exists(path) && key!="story1")continue;
            var copy=Path.Combine(dir,key);
            File.Copy(path,copy);
            if(new FileInfo(copy).Length==0)throw new InvalidDataException("Empty save");
            hashes.Add(key,Digest(copy));
        }
        File.WriteAllText(Path.Combine(dir,"manifest.json"),JsonSerializer.Serialize(hashes));
    }
    Dictionary<string,string> Verify(string id){
        var dir=Dir(id);
        var hashes=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(dir,"manifest.json")));
        if(hashes==null||!hashes.ContainsKey("story1"))throw new InvalidDataException("No native slot");
        foreach(var pair in hashes)
            if(!Names().Contains(pair.Key)||Digest(Path.Combine(dir,pair.Key))!=pair.Value)
                throw new InvalidDataException("Checkpoint integrity check failed");
        return hashes;
    }
    public sealed class Slot {
        public string Campaign {get;}
        public string Id {get;}
        public string Scene {get;}
        public int Count {get;}
        public bool Host {get;}
        public DateTime Time {get;}
        public Slot(string campaign,string id,string scene,int count,bool host,DateTime time){
            Campaign=campaign;Id=id;Scene=scene;Count=count;Host=host;Time=time;
        }
    }
    public static List<Slot> List(string root){
        var slots=new List<Slot>();
        if(!Directory.Exists(root))return slots;
        foreach(var campaign in Directory.EnumerateDirectories(root)){
            string code=Path.GetFileName(campaign);
            if(!Guid.TryParseExact(code,"N",out _)||!Directory.Exists(Path.Combine(campaign,"Checkpoints")))continue;
            var book=new Checkpoints(Path.Combine(campaign,"character"));
            foreach(var path in Directory.EnumerateDirectories(book.folder)){
                string id=Path.GetFileName(path);
                try{
                    if(!Guid.TryParseExact(id,"N",out _)||!File.Exists(Path.Combine(path,"manifest.json")))continue;
                    string marker=Path.Combine(path,"committed.json");
                    if(File.Exists(marker)){
                        var slot=JsonSerializer.Deserialize<Slot>(File.ReadAllText(marker));
                        if(slot!=null&&slot.Id==id&&slot.Campaign==code&&slot.Count>=2&&slot.Count<=3)slots.Add(slot);
                    }else if(book.Current==id){
                        // 0.2 builds only marked their most recent successful checkpoint.
                        slots.Add(new Slot(code,id,"Legacy save",2,File.Exists(Path.Combine(path,"unlocked.json")),
                            File.GetLastWriteTimeUtc(Path.Combine(path,"story1"))));
                    }
                }catch(Exception ex) when(ex is IOException or JsonException or UnauthorizedAccessException){}
            }
        }
        return slots.OrderByDescending(s=>s.Time).ToList();
    }
    public static string MissingItems(string snapshot,IEnumerable<string> live){
        var json=System.Text.Json.Nodes.JsonNode.Parse(snapshot);
        var items=json["m_SerializedItems"].AsArray();
        var remaining=new Dictionary<string,int>();
        foreach(var key in live)remaining[key]=remaining.GetValueOrDefault(key)+1;
        for(int i=items.Count-1;i>=0;i--){
            string name=items[i]["m_PrefabName"].GetValue<string>();
            if(remaining.TryGetValue(name,out int count)&&count>0){
                remaining[name]=count-1;
                items.RemoveAt(i);
            }
        }
        return items.Count==0?null:json.ToJsonString();
    }
    public void Validate(string id)=>Verify(id);
    public void Commit(string id,string scene="Episode 1",int count=2,bool host=true){
        Verify(id);
        var marker=Path.Combine(Dir(id),"committed.json");
        if(!File.Exists(marker)){
            var slot=new Slot(Path.GetFileName(root),id,scene,count,host,DateTime.UtcNow);
            File.WriteAllText(marker+".tmp",JsonSerializer.Serialize(slot));
            File.Move(marker+".tmp",marker);
        }
        Select(id);
    }
    public void Select(string id){
        Verify(id);
        string file=Path.Combine(folder,"current");
        File.WriteAllText(file+".pending",id);File.Move(file+".pending",file,true);
    }
    public void Restore(string id){
        var hashes=Verify(id);
        foreach(var name in Names()){
            var target=Target(name);
            if(!hashes.ContainsKey(name)){
                File.WriteAllText(target+".restore",name=="doors.json"?"{}":"[]");
            }else File.Copy(Path.Combine(Dir(id),name),target+".restore",true);
        }
        foreach(var name in Names())File.Move(Target(name)+".restore",Target(name),true);
    }
}
