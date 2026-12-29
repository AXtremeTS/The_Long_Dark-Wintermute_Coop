using System;
using System.Threading;
using System.IO;
using WintermuteCoop;
class Loopback {
 static void Main(){
    foreach(string ip in new[]{"26.1.2.3","10.0.0.7","192.168.0.1","127.0.0.1","100.64.1.2","172.16.5.4"})
        if(!Session.ValidAddress(ip))throw new Exception("Rejected address "+ip);
    foreach(string ip in new[]{"","0.0.0.0","::1","localhost","26.1.2","26.1.2.256","26.1.2.3:31854","1.2.3.4|2","224.0.0.1","255.255.255.255","127.01.0.1"})
        if(Session.ValidAddress(ip))throw new Exception("Accepted invalid address "+ip);
    Console.WriteLine("PASS manual IPv4 addresses for LAN and VPN rooms");
    Session Make(string name)=>new Session("../Mods/TLDMultiplayer.dll","test",name,Console.WriteLine);
    using var host=Make("Host"); using var one=Make("One"); using var two=Make("Two");
    if(!host.Host(31853))throw new Exception("Port busy");
    one.Join("127.0.0.1",31853); two.Join("127.0.0.1",31853);
    void Wait(Func<bool> ok){
        for(int i=0;i<500;i++){
            host.Poll(); one.Poll(); two.Poll();
            if(ok())return;
            Thread.Sleep(10);
        }
        throw new Exception("timeout");
    }
    Wait(()=>one.Connected&&two.Connected);
    bool got=false,a=false,b=false;
    host.Received=(i,s)=>got=i==one.Id&&s=="pry";
    one.Received=(i,s)=>a=i==0&&s=="opened";
    two.Received=(i,s)=>b=i==0&&s=="opened";
    one.Send("pry"); Wait(()=>got);
    host.Send("opened"); Wait(()=>a&&b);
    Console.WriteLine("PASS 13bit 3-player loopback");
    one.Dispose(); two.Dispose(); host.Dispose();
    string root=Path.Combine("out",Guid.NewGuid().ToString("N"));
    using var server=Make("Host");
    using var alice=Make("Alice");
    using var bob=Make("Bob");
    using var h=new World(server,true,root,Console.WriteLine);
    using var x=new World(alice,false,root+"/a",Console.WriteLine);
    using var y=new World(bob,false,root+"/b",Console.WriteLine);
    if(!server.Host(31855))throw new Exception("Cannot host");
    alice.Join("127.0.0.1",31855);bob.Join("127.0.0.1",31855);
    void Until(Func<bool> ok){
        for(int i=0;i<500;i++){
            h.Poll();x.Poll();y.Poll();
            if(ok())return;
            Thread.Sleep(5);
        }
        throw new Exception("World timeout");
    }
    Until(()=>x.Connected&&y.Connected);
    int granted=0,denied=0,changes=0;
    x.Granted+=k=>granted++;y.Denied+=k=>denied++;y.Unlocked+=k=>changes++;
    x.Ask("door");Until(()=>granted==1);
    y.Ask("door");Until(()=>denied==1);
    y.Complete("door","other");
    x.Cancel("door");x.Ask("door");Until(()=>granted==2);
    if(h.Open("door"))throw new Exception("Invalid unlock");
    x.Complete("door","other");x.Complete("door","other");
    Until(()=>x.Open("door")&&y.Open("door")&&y.Open("other"));
    if(changes!=2)throw new Exception("Duplicate unlock");
    x.Move(new Pose("Milton",1,2,3,45,false,false,12));
    Until(()=>y.Others.ContainsKey(x.Id));
    x.Move(new Pose("Interior",4,5,6,75,true,false,13));
    Until(()=>y.Others[x.Id].Scene=="Interior");
    const string outfit="4:1:GEAR_WillSweaterStart;5:2:GEAR_WillPantsStart";
    x.Wear(outfit);
    Until(()=>h.Outfits.ContainsKey(x.Id)&&y.Outfits.ContainsKey(x.Id));
    if(y.Outfits[x.Id]!=outfit||y.Outfits.ContainsKey(y.Id))throw new Exception("Clothes crossed characters");
    y.Wear("4:1:GEAR_A;4:1:GEAR_B");
    if(World.ValidClothes("4:1:GEAR_../foo")||y.Outfits.ContainsKey(y.Id))throw new Exception("Accepted invalid outfit");
    x.Wear("");Until(()=>y.Outfits[x.Id]=="");
    x.Move(new Pose("Hangar",1,2,3,4,false,false,15){Pitch=-34});
    Until(()=>y.Others[x.Id].Pitch==-34);
    Console.WriteLine("PASS outfit changes, removal, validation and head pitch");
    const string room="Hangar/office";
    h.ResolveDoor=(peer,key,open)=>key==room ? open : null;
    x.SetDoor("other-scene",true);
    x.SetDoor(room,true);
    Until(()=>y.Doors.TryGetValue(room,out bool open)&&open&&x.Doors.ContainsKey(room));
    if(h.Doors.Count!=1||h.Open(room))throw new Exception("Unexpected door or lock state");
    y.SetDoor(room,false);
    Until(()=>!x.Doors[room]&&!y.Doors[room]);
    h.SetDoor(room,true);
    Until(()=>x.Doors[room]&&y.Doors[room]);
    h.ResolveDoor=(peer,key,open)=>true;
    int corrections=0;
    x.DoorChanged+=(key,open)=>{if(key==room&&open)corrections++;};
    x.SetDoor(room,false);Until(()=>corrections>0);
    if(!h.Doors[room]||!y.Doors[room])throw new Exception("Invalid door change");
    Console.WriteLine("PASS door open, close, rejection, independent lock state");
    x.Collect("quest-a");y.Collect("quest-a");
    Until(()=>System.Linq.Enumerable.Contains(x.Quest,"quest-a")&&System.Linq.Enumerable.Contains(y.Quest,"quest-a"));
    if(System.Linq.Enumerable.Count(h.Quest)!=1)throw new Exception("Duplicate quest");
    Directory.CreateDirectory(Path.Combine(root,"character"));
    var native=Path.Combine(root,"character","story1");
    File.WriteAllText(native,"character-a");
    var save=new Checkpoints(Path.Combine(root,"character"));
    var id=Guid.NewGuid().ToString("N");
    var collection=Path.GetDirectoryName(root);
    bool Listed(string key)=>Checkpoints.List(collection).Exists(slot=>slot.Id==key);
    string team=Path.Combine(root,"team.json");
    File.WriteAllText(team,"[\"Interact With Poster\"]");
    save.Stage(id);
    File.WriteAllText(team,"[]");
    if(Listed(id))throw new Exception("Uncommitted checkpoint shown");
    save.Commit(id,"Hangar",2,true);
    var newer=Guid.NewGuid().ToString("N");
    save.Stage(newer); save.Commit(newer);
    save.Select(id);
    if(!Listed(newer)||!Listed(id)||save.Current!=id)throw new Exception("Checkpoint selection failed");
    const string bag="{\"m_SerializedItems\":[{\"m_PrefabName\":\"A\"},{\"m_PrefabName\":\"A\"},{\"m_PrefabName\":\"B\"}]}";
    if(Checkpoints.MissingItems(bag,new[]{"A","B"})!="{\"m_SerializedItems\":[{\"m_PrefabName\":\"A\"}]}"||
       Checkpoints.MissingItems(bag,new[]{"A","B","A"})!=null)throw new Exception("Duplicated inventory restore");
    Console.WriteLine("PASS multiple committed checkpoints and duplicate-safe item recovery");
    h.SetDoor(room,false);
    Until(()=>!x.Doors[room]);
    File.WriteAllText(native,"changed");
    save.Restore(save.Current);
    if(File.ReadAllText(team)!="[\"Interact With Poster\"]")throw new Exception("Lost team milestones");
    Console.WriteLine("PASS team discovery checkpoint rollback");
    h.Restore();Until(()=>x.Doors[room]&&y.Doors[room]);
    if(!h.Doors[room])throw new Exception("Door checkpoint failed");
    if(File.ReadAllText(native)!="character-a")throw new Exception("Did not restore save");
    File.WriteAllText(Path.Combine(root,"Checkpoints",id,"story1"),"corrupt");
    try{save.Restore(id);throw new Exception("Accepted corrupt save");}catch(InvalidDataException){}
    if(File.ReadAllText(native)!="character-a")throw new Exception("Damaged live slot");
    Console.WriteLine("PASS shared quest ownership, restoration and corruption rejection");
    using var restored=new World(Make("Host"),true,root,Console.WriteLine);
    if(!restored.Open("door")||!restored.Open("other"))throw new Exception("Reload failed");
    bob.Dispose();
    Until(()=>h.GuestCount==1);
    using var reconnect=Make("Bob");
    using var fresh=new World(reconnect,false,root+"/b",Console.WriteLine);
    reconnect.Join("127.0.0.1",31855);
    Until(()=>{fresh.Poll();return fresh.Connected;});
    if(!fresh.Doors[room]||!fresh.Open("door")||!fresh.Open("other")||!System.Linq.Enumerable.Contains(fresh.Quest,"quest-a"))
        throw new Exception("Incomplete reconnect snapshot");
    Console.WriteLine("PASS late peer received shared unlock and quest state");
    Console.WriteLine("PASS contested unlock, cancellation, duplicate, companion, persistence, pose forwarding");
 }
}
