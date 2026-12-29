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
    readonly string[] extras={"delivered.json","unlocked.json","quest.json","doors.json"};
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
    public void Commit(string id){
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
