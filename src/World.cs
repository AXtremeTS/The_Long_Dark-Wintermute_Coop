using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;

namespace WintermuteCoop;

public sealed class Pose {
    public string Scene {get;set;}
    public float X {get;set;}
    public float Y {get;set;}
    public float Z {get;set;}
    public float Yaw {get;set;}
    public float Pitch {get;set;}
    public double Sample {get;set;}
    public bool Busy {get;set;}
    public bool Hidden {get;set;}
    public bool Crouched {get;set;}
    public long Tick {get;set;}
    public Pose(string scene,float x,float y,float z,float yaw,bool hidden,bool crouched,long tick){
        Scene=scene;X=x;Y=y;Z=z;Yaw=yaw;Hidden=hidden;Crouched=crouched;Tick=tick;
    }
    public bool Valid => Scene!=null && Scene.Length<=150 && double.IsFinite(Sample) && float.IsFinite(X+Y+Z+Yaw+Pitch) && Math.Abs(Pitch)<=90 &&
        Math.Max(Math.Max(Math.Abs(X),Math.Abs(Y)),Math.Abs(Z))<100000;
    public float Distance(Pose p)=>Scene!=p.Scene?float.PositiveInfinity:
        MathF.Sqrt(MathF.Pow(X-p.X,2)+MathF.Pow(Y-p.Y,2)+MathF.Pow(Z-p.Z,2));
}
public sealed class Packet {
    public string Kind {get;set;}
    public string Key {get;set;}
    public string Other {get;set;}
    public int Player {get;set;}
    public Pose Position {get;set;}
    public Packet(string Kind,string Key="",string Other="",int Player=0,Pose Position=null){
        this.Kind=Kind;this.Key=Key;this.Other=Other;this.Player=Player;this.Position=Position;
    }
}
public sealed class World : IDisposable {
    readonly Session net;
    readonly string file;
    readonly Action<string> log;
    readonly Dictionary<string,(int owner,double end)> leases=new();
    readonly HashSet<string> opened=new();
    readonly HashSet<string> quest=new();
    readonly string questFile,doorFile;
    readonly Dictionary<string,bool> doors=new();
    public IReadOnlyDictionary<string,bool> Doors=>doors;
    // Validate a guest's request against the host's live door before broadcasting.
    public Func<int,string,bool,bool?> ResolveDoor;
    public event Action<string,bool> DoorChanged;
    void LoadDoors(){
        doors.Clear();
        if(!Host || !File.Exists(doorFile))return;
        foreach(var pair in JsonSerializer.Deserialize<Dictionary<string,bool>>(File.ReadAllText(doorFile))){
            if(!Valid(pair.Key))throw new InvalidDataException("Invalid door key");
            doors.Add(pair.Key,pair.Value);
        }
    }
    void SendDoors(){
        foreach(var pair in doors)Queue(new("door",pair.Key,pair.Value?"1":"0"));
    }
    public IEnumerable<string> Quest=>quest;
    public event Action<string> QuestAdded;
    readonly Queue<(Packet,bool)> outgoing=new();
    readonly HashSet<int> guests=new();
    public readonly Dictionary<int,Pose> Others=new();
    public readonly Dictionary<int,string> Outfits=new();
    public static bool ValidClothes(string text){
        if(text==null||text.Length>1500)return false;
        if(text=="")return true;
        var used=new HashSet<string>();
        foreach(string slot in text.Split(';')){
            if(slot.Length<10||slot.Length>68||slot[0]<'0'||slot[0]>'7'||slot[1]!=':'||
                slot[2]<'0'||slot[2]>'3'||!slot.AsSpan(3).StartsWith(":GEAR_")||
                !used.Add(slot.Substring(0,3))||!slot.Skip(9).All(c=>c=='_'||c>='0'&&c<='9'||c>='A'&&c<='Z'||c>='a'&&c<='z'))return false;
        }
        return true;
    }
    public void Wear(string snapshot){
        if(!Connected||!ValidClothes(snapshot)||Outfits.TryGetValue(Id,out var previous)&&previous==snapshot)return;
        Outfits[Id]=snapshot;
        Queue(new("outfit",snapshot,Player:Id));
    }
    public readonly Dictionary<int,double> LastSeen=new();
    public event Action<int,Packet> Story;
    public int GuestCount=>guests.Count;
    public readonly Dictionary<int,string> Names=new();
    public event Action<int> Departed;
    public void Signal(string command,string key="",string other=""){
        if(Connected)Queue(new Packet("story:"+command,key,other));
    }
    public event Action<string> Unlocked;
    public event Action<string> Granted;
    public event Action<string> Denied;
    public bool Host {get;}
    public int Id=>net.Id;
    public bool Ready {get;private set;}
    public bool Connected=>Ready && net.Connected;
    public double Now=>Environment.TickCount64/1000d;
    public bool Open(string key)=>opened.Contains(key);
    public World(Session network,bool host,string directory,Action<string> log){
        net=network;Host=host;this.log=log;
        Directory.CreateDirectory(directory);
        file=Path.Combine(directory,"unlocked.json");
        questFile=Path.Combine(directory,"quest.json");
        doorFile=Path.Combine(directory,"doors.json");
        LoadDoors();
        if(host && File.Exists(questFile)){
            quest.UnionWith(JsonSerializer.Deserialize<string[]>(File.ReadAllText(questFile)));
            if(quest.Any(k=>!Valid(k)))throw new InvalidDataException("Bad quest record");
        }
        if(host && File.Exists(file)){
            opened.UnionWith(JsonSerializer.Deserialize<string[]>(File.ReadAllText(file)));
            if(opened.Any(k=>!Valid(k)))throw new InvalidDataException("Bad door record");
        }
        Ready=host;
        net.Joined=(id,name)=>{
            log($"Player {id} joined");Names[id]=name;
            if(!Host)return;
            guests.Add(id);
            foreach(var pair in Outfits)Queue(new("outfit",pair.Value,Player:pair.Key));
            foreach(string key in opened)Queue(new("open",key));
            foreach(string key in quest)Queue(new("quest",key));
            SendDoors();
            Queue(new("ready",Player:id));
        };
        net.Left=id=>{
            Outfits.Remove(id);guests.Remove(id);Names.Remove(id);Departed?.Invoke(id);Others.Remove(id);LastSeen.Remove(id);
            foreach(var k in leases.Where(p=>p.Value.owner==id).Select(p=>p.Key).ToArray())leases.Remove(k);
            if(!Host && id==0)Reset();
        };
        net.Received=(peer,json)=>{
            Packet msg;
            try{msg=JsonSerializer.Deserialize<Packet>(json);}catch(JsonException){return;}
            if(msg==null || (!Host && peer!=0) || (Host && !guests.Contains(peer)))return;
            if(msg.Kind?.StartsWith("story:",StringComparison.Ordinal)==true){
                if(msg.Key!=null && msg.Other!=null && msg.Key.Length<=180 && msg.Other.Length<=180)
                    Story?.Invoke(peer,msg);
            }else if(msg.Kind=="outfit" && ValidClothes(msg.Key)){
                int id=Host?peer:msg.Player;
                if(id<0||id==Id)return;
                Outfits[id]=msg.Key;
                if(Host)Queue(new("outfit",msg.Key,Player:id));
            }else if(msg.Kind=="pose"){
                var id=Host?peer:msg.Player;
                if(id==Id || id<0 || msg.Position==null || !msg.Position.Valid)return;
                if(Others.TryGetValue(id,out var old) && old.Tick>=msg.Position.Tick)return;
                Others[id]=msg.Position;LastSeen[id]=Now;
                if(Host){msg.Player=id;Queue(msg,true);}
            }else if(Host)Authority(peer,msg);
            else Receive(msg);
        };
    }
    public void Restore(){
        Outfits.Clear();leases.Clear();opened.Clear();quest.Clear();LoadDoors();
        SendDoors();
        if(Host){
            opened.UnionWith(JsonSerializer.Deserialize<string[]>(File.ReadAllText(file)));
            quest.UnionWith(JsonSerializer.Deserialize<string[]>(File.ReadAllText(questFile)));
            foreach(var k in opened)Queue(new("open",k));
            foreach(var k in quest)Queue(new("quest",k));
        }
    }
    void Reset(){Ready=false;Outfits.Clear();Others.Clear();LastSeen.Clear();opened.Clear();quest.Clear();doors.Clear();outgoing.Clear();}
    static bool Valid(string k)=>!string.IsNullOrWhiteSpace(k)&&k.Length<=180&&!k.Any(char.IsControl);
    void Queue(Packet p,bool fast=false)=>outgoing.Enqueue((p,fast));
    void Announce(Packet msg){Queue(msg);Receive(msg);}
    void Receive(Packet msg){
        if(msg.Kind=="door" && Valid(msg.Key) && msg.Other is "1" or "0"){
            doors[msg.Key]=msg.Other=="1";
            DoorChanged?.Invoke(msg.Key,doors[msg.Key]);
        }else if(msg.Kind=="quest" && Valid(msg.Key)){
            if(quest.Add(msg.Key))QuestAdded?.Invoke(msg.Key);
        }else if(msg.Kind=="open" && Valid(msg.Key)){
            if(opened.Add(msg.Key))Unlocked?.Invoke(msg.Key);
        }else if(msg.Player==Id){
            if(msg.Kind=="ready")Ready=true;
            if(msg.Kind=="grant")Granted?.Invoke(msg.Key);
            if(msg.Kind=="deny")Denied?.Invoke(msg.Key);
        }
    }
    void Authority(int id,Packet p){
        if(!Valid(p.Key))return;
        bool active=leases.TryGetValue(p.Key,out var lease)&&lease.end>Now;
        switch(p.Kind){
        case "turnDoor" when p.Other is "1" or "0":
            bool? accepted=id==0?p.Other=="1":ResolveDoor?.Invoke(id,p.Key,p.Other=="1");
            if(!accepted.HasValue)return;
            if(!doors.TryGetValue(p.Key,out var previous) || previous!=accepted.Value){
                var snapshot=new Dictionary<string,bool>(doors){[p.Key]=accepted.Value};
                File.WriteAllText(doorFile+".new",JsonSerializer.Serialize(snapshot));
                File.Move(doorFile+".new",doorFile,true);
            }
            // Repeat the authoritative state even for equal requests to correct prediction.
            Announce(new("door",p.Key,accepted.Value?"1":"0"));
            break;
        case "collect":
            if(!quest.Contains(p.Key)){
                File.WriteAllText(questFile+".new",JsonSerializer.Serialize(quest.Append(p.Key).ToArray()));
                File.Move(questFile+".new",questFile,true);
                Announce(new("quest",p.Key));
            }
            break;
        case "ask":
            if(opened.Contains(p.Key)){Announce(new("open",p.Key));return;}
            if(active&&lease.owner!=id){Announce(new("deny",p.Key,Player:id));return;}
            leases[p.Key]=(id,Now+180);
            Announce(new("grant",p.Key,Player:id));
            break;
        case "cancel":
            if(active&&lease.owner==id)leases.Remove(p.Key);
            break;
        case "done":
            if(!active||lease.owner!=id)return;
            var keys=new[]{p.Key,p.Other}.Where(Valid).Where(k=>!opened.Contains(k)).Distinct().ToArray();
            if(keys.Length>0){
                var snapshot=opened.Concat(keys).OrderBy(x=>x).ToArray();
                File.WriteAllText(file+".new",JsonSerializer.Serialize(snapshot));
                File.Move(file+".new",file,true);
                foreach(var key in keys){leases.Remove(key);Announce(new("open",key));}
            }
            break;
        }
    }
    void Request(Packet p){if(!Connected)return;if(Host)Authority(0,p);else Queue(p);}
    public void SetDoor(string key,bool open)=>Request(new("turnDoor",key,open?"1":"0"));
    public void Collect(string key)=>Request(new("collect",key));
    public void Ask(string key)=>Request(new("ask",key));
    public void Cancel(string key)=>Request(new("cancel",key));
    public void Complete(string key,string companion)=>Request(new("done",key,companion));
    public void Move(Pose p){if(Connected)Queue(new("pose",Position:p),true);}
    public void Poll(){
        net.Poll();
        if(!net.Connected){if(!Host&&Ready)Reset();return;}
        for(int i=0;i<64&&outgoing.TryDequeue(out var next);i++)
            net.Send(JsonSerializer.Serialize(next.Item1),next.Item2);
    }
    public void Dispose()=>net.Dispose();
}
