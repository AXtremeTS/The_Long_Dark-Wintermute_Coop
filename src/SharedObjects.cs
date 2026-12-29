#if wintermute
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using Il2Cpp;
using UnityEngine;
using UObject=UnityEngine.Object;
namespace WintermuteCoop;
public sealed partial class Mod {
    string pickedPath,objectScene;
    HashSet<string> picked;
    readonly Dictionary<string,GearItem> loose=new();
    readonly Dictionary<int,string> indices=new();
    readonly Dictionary<string,Vector3> origins=new();
    readonly Dictionary<string,(int peer,double until)> reserved=new();
    double scanObjects,requestEnd;
    string requestedItem,held;
    bool pickupReplay,equip,silent;
    void LoadPicked(){
        picked=File.Exists(pickedPath)?JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(pickedPath)):new();
    }
    void InstallObjects(string folder){
        pickedPath=Path.Combine(folder,"picked.json");
        LoadPicked();
        Patch(typeof(PlayerManager),"ProcessPickupItemInteraction",nameof(ReservePickup),null);
        Patch(typeof(PlayerManager),"AddItemToPlayerInventory",nameof(CheckPickup),nameof(FinishPickup));
        world.Story+=ObjectMessage;
        world.Departed+=peer=>{
            foreach(var k in reserved.Where(x=>x.Value.peer==peer).Select(x=>x.Key).ToArray())reserved.Remove(k);
        };
    }
    void ResetObjects(){
        indices.Clear();loose.Clear();origins.Clear();reserved.Clear();fires.Clear();
        requestedItem=held=objectScene=null;scanObjects=0;
    }
    static string Family(GearItem g){
        var name=g.name.Replace("(Clone)","").Trim();
        return name is "GEAR_Hardwood" or "GEAR_Softwood"?"firewood":name;
    }
    static string Site(string scene,string type,Vector3 v)=>$"{scene}/{type}/{Mathf.RoundToInt(v.x*100)}/{Mathf.RoundToInt(v.y*100)}/{Mathf.RoundToInt(v.z*100)}";
    string Match(string key){
        if(loose.ContainsKey(key)||picked.Contains(key))return key;
        var parts=key.Split('/');
        if(parts.Length!=5||parts[0]!=objectScene||!int.TryParse(parts[2],out int x)||
           !int.TryParse(parts[3],out int y)||!int.TryParse(parts[4],out int z))return null;
        Vector3 pos=new Vector3(x,y,z)*.01f;
        return origins.Where(p=>p.Key.StartsWith(parts[0]+"/"+parts[1]+"/",StringComparison.Ordinal)&&
            (p.Value-pos).sqrMagnitude<.009f).OrderBy(p=>(p.Value-pos).sqrMagnitude).Select(p=>p.Key).FirstOrDefault();
    }
    void ScanObjects(){
        foreach(var g in UObject.FindObjectsOfType<GearItem>()){
            if(!g||g.m_InPlayerInventory||g.m_InsideContainer||g.m_BeenInPlayerInventory||g.m_BeenInContainer||
               g.m_RequiredForMission||g.m_MissionObject||g.GetComponent<SendMissionEventObject>()||
               indices.ContainsKey(g.GetInstanceID())||!g.name.StartsWith("GEAR_"))continue;
            var pos=g.transform.position;
            string key=Site(objectScene,Family(g),pos);
            if(key.Length>160||loose.TryGetValue(key,out var other)&&other)continue;
            loose[key]=g;origins[key]=pos;indices[g.GetInstanceID()]=key;
            if(picked.Contains(key))g.gameObject.SetActive(false);
        }
        foreach(var f in UObject.FindObjectsOfType<Fire>()){
            if(!f.m_StartHasBeenCalled||f.m_IsPerpetual||f.m_Campfire)continue;
            var key=Site(objectScene,"stove",f.transform.position);
            if(!fires.TryGetValue(key,out var old)||old.Fire!=f)fires[key]=new Hearth{Fire=f,Lit=f.m_FireState==FireState.FullBurn,Max=f.m_MaxOnTODSeconds};
        }
    }
    void Taken(string key,bool mine){
        reserved.Remove(key);
        if(held==key)held=null;
        if(requestedItem==key)requestedItem=null;
        if(!picked.Add(key))return;
        if(!mine&&loose.TryGetValue(key,out var g)&&g&&!g.m_InPlayerInventory)g.gameObject.SetActive(false);
        File.WriteAllText(pickedPath+".tmp",JsonSerializer.Serialize(picked));
        File.Move(pickedPath+".tmp",pickedPath,true);
        Log("Shared pickup "+key+" local="+mine);
    }
    bool Available(string key,int peer)=>!picked.Contains(key)&&
        (!reserved.TryGetValue(key,out var r)||r.until<world.Now||r.peer==peer);
    bool Near(int peer,Vector3 v,float range)=>world.Others.TryGetValue(peer,out var p)&&p.Scene==objectScene&&
        world.Now-world.LastSeen[peer]<3 && Vector3.Distance(v,new Vector3(p.X,p.Y,p.Z))<range;
    static bool ReservePickup(GearItem __0,bool __1,bool __2,ref bool __result){
        var m=self;
        if(m.pickupReplay||!__0||!m.indices.TryGetValue(__0.GetInstanceID(),out var key)||__0.m_InPlayerInventory||__0.m_BeenInPlayerInventory)return true;
        __result=false;
        if(!m.world.Connected||!m.Available(key,m.world.Id))return false;
        if(m.world.Host){
            m.reserved[key]=(0,m.world.Now+30);m.held=key;return true;
        }
        if(m.requestedItem==null){
            m.requestedItem=key;m.equip=__1;m.silent=__2;m.requestEnd=m.world.Now+4;
            m.world.Signal("reserve",key);
        }
        return false;
    }
    static bool CheckPickup(GearItem __0,out string __state){
        __state=null;
        if(!__0||__0.m_InPlayerInventory||__0.m_BeenInPlayerInventory||!self.indices.TryGetValue(__0.GetInstanceID(),out var key))return true;
        if(!self.Available(key,self.world.Id))return false;
        __state=key;return true;
    }
    static void FinishPickup(GearItem __result,string __state){
        if(__state==null||!__result||!__result.m_InPlayerInventory)return;
        self.Taken(__state,true);
        self.world.Signal("taken",__state);
    }
    void ObjectMessage(int peer,Packet msg){
        if(msg.Kind=="story:stove"){ReceiveStove(peer,msg);return;}
        if(msg.Kind is not ("story:reserve" or "story:grantItem" or "story:taken" or "story:freeItem"))return;
        string key=Match(msg.Key);
        if(key==null)return;
        if(world.Host){
            if(msg.Kind=="story:freeItem"){
                if(reserved.TryGetValue(key,out var lease)&&lease.peer==peer)reserved.Remove(key);
                return;
            }
            if(!origins.TryGetValue(key,out var pos)||!Near(peer,pos,6)||!Available(key,peer))return;
            if(msg.Kind=="story:reserve"){
                reserved[key]=(peer,world.Now+30);world.Signal("grantItem",key,peer.ToString());
            }else if(msg.Kind=="story:taken"){
                Taken(key,false);world.Signal("taken",key);
            }
        }else if(msg.Kind=="story:taken")Taken(key,false);
        else if(msg.Kind=="story:grantItem"&&msg.Other==world.Id.ToString()&&requestedItem==key){
            requestedItem=null;
            if(!loose.TryGetValue(key,out var g)||!g||!g.gameObject.activeInHierarchy||!SceneReady()||
               Vector3.Distance(GameManager.GetPlayerTransform().position,origins[key])>6){world.Signal("freeItem",key);return;}
            held=key;pickupReplay=true;
            try{GameManager.GetPlayerManagerComponent().ProcessPickupItemInteraction(g,equip,silent);}
            finally{pickupReplay=false;}
        }
    }
    double probeAt;
    GearItem probeItem;
    bool probeLit;
    bool ProbeObjects(){
        var pm=GameManager.GetPlayerManagerComponent();
        if(probeAt==0){
            if(world.Others.Keys.Any(id=>!bodies.Solid(id)))return false;
            Log("PASS active player collider");
            probeAt=world.Now;
            Log("Testing "+loose.Count+" ground items and "+fires.Count+" stoves");
            probeItem=loose.Values.First(g=>g.name=="GEAR_Tinder"&&g.transform.position.x < -8.95f);
            if(!world.Host)pm.TeleportPlayer(new Vector3(-8,.25f,-8),Quaternion.identity);
        }
        if(testDiscovery!=0)return true;
        if(world.Now-probeAt>22)throw new Exception("Object sync timeout. Items="+picked.Count+" lit="+fires.Values.First().Fire.m_FireState);
        if(world.Now-probeAt<2)return false;
        var stove=fires.Values.First().Fire;
        if(!probeLit&&!world.Host){
            probeLit=true;
            Ignite(stove,loose.Values.First(g=>g.name=="GEAR_Softwood").GetComponent<FuelSourceItem>());
            Log("Testing guest pickup and stove "+stove.m_FireState+" "+StoveData(stove));
            pm.ProcessPickupItemInteraction(probeItem,false,false);
        }
        if(!world.Host&&held!=null&&world.Now-probeAt>3&&probeItem&&!probeItem.m_InPlayerInventory)
            pm.AddItemToPlayerInventory(probeItem,true,false);
        if(!picked.Any(x=>x.Contains("/GEAR_Tinder/"))||!stove.IsBurning()||!stove.m_HeatSource.IsTurnedOn())return false;
        if(world.Host&&probeItem&&probeItem.gameObject.activeInHierarchy)throw new Exception("Peer still has tinder");
        if(world.Now-probeAt<4)return false;
        if(trial==0){
            var fx=stove.m_FX;
            Log("PASS stove heat, burning and shared tinder pickup. FX="+fx.isInitialized+" full="+fx.stage04_Full?.gameObject.activeInHierarchy+" lighting="+fx.lighting?.gameObject.activeInHierarchy+" lights="+stove.GetComponentsInChildren<Light>(true).Count(l=>l.isActiveAndEnabled&&l.intensity>0));
        }
        return true;
    }
    double releaseItemAt;
    void ObjectFrame(Pose local){
        if(objectScene!=local.Scene){ResetObjects();objectScene=local.Scene;}
        if(world.Now>=scanObjects){ScanObjects();scanObjects=world.Now+3;}
        if(requestedItem!=null&&world.Now>requestEnd)requestedItem=null;
        if(held!=null){
            var pm=GameManager.GetPlayerManagerComponent();
            if(pm.m_InspectModeActive||pm.m_PickupGearItem||local.Busy)releaseItemAt=world.Now+1;
            else if(releaseItemAt==0)releaseItemAt=world.Now+1;
            else if(world.Now>releaseItemAt){
                if(world.Host)reserved.Remove(held);else world.Signal("freeItem",held);
                held=null;releaseItemAt=0;
            }
        }
        StoveFrame();
    }
}
#endif
