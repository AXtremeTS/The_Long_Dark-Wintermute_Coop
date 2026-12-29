using System;
using System.Threading;
using System.IO;
using WintermuteCoop;
class Loopback {
 static void Main(){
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
    x.Collect("quest-a");y.Collect("quest-a");
    Until(()=>System.Linq.Enumerable.Contains(x.Quest,"quest-a")&&System.Linq.Enumerable.Contains(y.Quest,"quest-a"));
    if(System.Linq.Enumerable.Count(h.Quest)!=1)throw new Exception("Duplicate quest");
    Directory.CreateDirectory(Path.Combine(root,"character"));
    var native=Path.Combine(root,"character","story1");
    File.WriteAllText(native,"character-a");
    var save=new Checkpoints(Path.Combine(root,"character"));
    var id=Guid.NewGuid().ToString("N");
    save.Stage(id);save.Commit(id);
    File.WriteAllText(native,"changed");
    save.Restore(save.Current);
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
    if(!fresh.Open("door")||!fresh.Open("other")||!System.Linq.Enumerable.Contains(fresh.Quest,"quest-a"))
        throw new Exception("Incomplete reconnect snapshot");
    Console.WriteLine("PASS late peer received shared unlock and quest state");
    Console.WriteLine("PASS contested unlock, cancellation, duplicate, companion, persistence, pose forwarding");
 }
}
