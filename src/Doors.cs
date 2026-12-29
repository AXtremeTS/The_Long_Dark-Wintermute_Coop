#if wintermute
using System;
using System.Linq;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;
using UObject=UnityEngine.Object;
namespace WintermuteCoop;

public sealed partial class Mod {
    sealed class Door {
        public OpenClose Object;
        public bool Last;
        public bool? Target;
        public bool Snap;
    }
    readonly Dictionary<string,Door> visibleDoors=new();
    string doorScene;
    double scanDoorsAt;
    void InstallDoors(){
        world.ResolveDoor=ResolveDoor;
        world.DoorChanged+=(key,open)=>{
            if(visibleDoors.TryGetValue(key,out var d)){
                d.Target=open;
                d.Snap=false;
            }
        };
    }
    void ClearDoors(){
        visibleDoors.Clear();
        doorScene=null;
        scanDoorsAt=0;
    }
    static string DoorKey(OpenClose obj){
        if(!obj||obj.m_Safe||obj.GetComponent<Container>()||obj.GetComponent<LoadScene>())return null;
        string name=obj.name+" "+obj.m_OpenAudio+" "+obj.m_CloseAudio;
        if(!name.Contains("door",StringComparison.OrdinalIgnoreCase)&&
           !name.Contains("gate",StringComparison.OrdinalIgnoreCase))return null;
        var guid=obj.GetComponent<ObjectGuid>();
        string id=guid?guid.Get():null;
        if(string.IsNullOrWhiteSpace(id)){
            // Hierarchy remains stable while the hinge and its collider move.
            id=obj.name;
            for(var t=obj.transform;t;t=t.parent)id="/"+t.GetSiblingIndex()+id;
        }
        var key=obj.gameObject.scene.name+":"+id;
        return key.Length<=180?key:null;
    }
    void ScanDoors(){
        foreach(var obj in UObject.FindObjectsOfType<OpenClose>()){
            if(!obj.m_StartHasBeenCalled)continue;
            var key=DoorKey(obj);
            if(key==null || (visibleDoors.TryGetValue(key,out var old)&&old.Object==obj))continue;
            var door=new Door{Object=obj,Last=obj.IsOpen(),Snap=true};
            if(world.Doors.TryGetValue(key,out bool open))door.Target=open;
            visibleDoors[key]=door;
        }
    }
    bool? ResolveDoor(int peer,string key,bool open){
        if(!visibleDoors.TryGetValue(key,out var d)||!d.Object)return null;
        var obj=d.Object;
        if(!world.Others.TryGetValue(peer,out var pose)||pose.Scene!=doorScene||
            world.Now-world.LastSeen[peer]>3||!obj.isActiveAndEnabled||
            Vector3.Distance(obj.transform.position,new Vector3(pose.X,pose.Y,pose.Z))>8||
            (open&&obj.IsLocked()))return d.Target??obj.IsOpen();
        return open;
    }
    string probeDoor;
    bool sawOpen,closedByGuest,doorVerified;
    double doorDeadline;
    bool ProbeHangarDoor(){
        if(doorVerified || PartySize<2 || restoredAt!=0 || tryDeath)return true;
        if(doorDeadline==0)doorDeadline=world.Now+60;
        if(world.Now>doorDeadline)throw new InvalidOperationException("Hangar door change was not replicated");
        if(probeDoor==null){
            if(world.Host){
                var chosen=visibleDoors.Where(p=>p.Value.Object && !p.Value.Object.IsLocked() &&
                    !p.Value.Object.IsOpen() && p.Value.Object.name.Contains("HangarDoor"))
                    .OrderBy(p=>Vector3.Distance(p.Value.Object.transform.position,GameManager.GetPlayerTransform().position)).First();
                probeDoor=chosen.Key;
                chosen.Value.Object.Open(false);
                Log("Probe opened native hangar door "+probeDoor);
            }else{
                probeDoor=world.Doors.FirstOrDefault(p=>p.Value&&visibleDoors.ContainsKey(p.Key)).Key;
            }
            return false;
        }
        var obj=visibleDoors[probeDoor].Object;
        if(obj.m_Animating && obj.IsOpen())return false;
        if(obj.IsOpen()){
            sawOpen=true;
            if(!world.Host && !closedByGuest && world.Id==1){
                closedByGuest=true;
                Log("Probe guest closing native hangar door "+probeDoor);
                obj.Close(false);
            }
            return false;
        }
        if(!sawOpen || !world.Doors.TryGetValue(probeDoor,out bool open) || open)return false;
        doorVerified=true;
        if(world.Host)Log("PASS native hangar door round trip "+probeDoor);
        return true;
    }
    void DoorFrame(Pose local){
        if(doorScene!=local.Scene){ClearDoors();doorScene=local.Scene;}
        if(world.Now>=scanDoorsAt){
            ScanDoors();
            scanDoorsAt=world.Now+2;
        }
        foreach(var entry in visibleDoors){
            var d=entry.Value;
            var obj=d.Object;
            if(!obj||!obj.isActiveAndEnabled)continue;
            bool actual=obj.IsOpen();
            if(smoke && actual && probeDoor==entry.Key)sawOpen=true;
            if(d.Target is bool desired){
                if(actual!=desired){
                    if(obj.m_Animating||obj.m_IsBeingInteractedWith||(desired&&obj.IsLocked()))continue;
                    if(desired)obj.Open(d.Snap);else obj.Close(d.Snap);
                    actual=obj.IsOpen();
                    if(actual!=desired)continue;
                    Log("Applied door "+entry.Key+" open="+desired);
                }
                d.Last=actual;
                d.Target=null;
            }else if(d.Last!=actual){
                d.Last=actual;
                Log("Local door "+entry.Key+" open="+actual);
                world.SetDoor(entry.Key,actual);
            }
        }
    }
}
#endif
