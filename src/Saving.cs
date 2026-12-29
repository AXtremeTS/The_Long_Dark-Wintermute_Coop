using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using Il2Cpp;
using UnityEngine;

namespace WintermuteCoop;
public sealed partial class Mod {
    Checkpoints checkpoints;
    readonly HashSet<int> staged=new();
    string saving;
    double saveStarted,stableSince;
    DateTime oldWrite;
    bool localSaved;
    int PartySize=>int.Parse(Env("PEERS"))+1;
    void InstallSaving(){
        checkpoints=new Checkpoints(saves);
        world.Story+=SaveMessage;
    }
    void SaveMessage(int id,Packet p){
        if(world.Host){
            if(p.Kind=="story:staged" && p.Key==saving)staged.Add(id);
            return;
        }
        if(p.Kind=="story:save" && saving==null && !opening && SceneReady())BeginSave(p.Key);
        if(p.Kind=="story:commit" && p.Key==saving && localSaved)Commit();
        if(p.Kind=="story:abort" && p.Key==saving)saving=null;
        if(p.Kind=="story:restore" && checkpoints.Current==p.Key)Restore(p.Key);
    }
    void BeginSave(string id){
        if(SaveGameSystem.GetCurrentSaveName()!="story1"||!PersistentDataPath.m_Path.StartsWith(saves,StringComparison.OrdinalIgnoreCase))return;
        saving=id;saveStarted=world.Now;localSaved=false;staged.Clear();
        oldWrite=File.GetLastWriteTimeUtc(Path.Combine(saves,"story1"));
        GameManager.ForceSaveGame();
        Log("Saving group checkpoint "+id);
    }
    void Commit(){
        checkpoints.Commit(saving);Log("Committed group checkpoint "+saving);
        saving=null;
    }
    void Restore(string id){
        if(string.IsNullOrEmpty(id)||checkpoints.Current!=id || !PersistentDataPath.m_Path.StartsWith(saves,StringComparison.OrdinalIgnoreCase))return;
        saving=null;stableSince=0;pending.Clear();bodies.Hide();needSpace=true;showAfter=world.Now+5;
        down.Clear();helping.Clear();treating=-1;startAid=0;claim="";
        decisions.Clear();dialogue=null;
        if(SaveGameSystem.IsAsyncSavePending("story1"))throw new IOException("Reload blocked by incomplete save");
        checkpoints.Restore(id);
        delivered.Clear();delivered.UnionWith(JsonSerializer.Deserialize<string[]>(File.ReadAllText(receipt)));
#if wintermute
        ClearDoors();
#endif
        world.Restore();
        #if wintermute
        restoredAt=world.Now;
#endif
        Log("Loading shared checkpoint "+id);
        #if wintermute
        SaveGameSlotHelper.RefreshSaveSlots(SaveSlotType.STORY,true);
        var info=SaveGameSlotHelper.GetSaveSlotInfo(SaveSlotType.STORY,"story1");
        int version=info?.m_SaveChangelistVersion??GameManager.ExtractChangelistFromVersion(GameManager.GetVersionString());
        Log("Load story1 changelist "+version);
        if(!GameManager.LoadSaveGameSlot("story1",version))throw new IOException("Game refused checkpoint load");
#else
        GameManager.LoadActiveSaveGame();
#endif
    }
    void GroupReload(){
        if(!world.Host||checkpoints.Current==null)return;
        world.Signal("restore",checkpoints.Current);
        Restore(checkpoints.Current);
    }
    void CheckpointFrame(Pose local){
        bool ready=down.Count==0 && !local.Hidden && GameManager.GetPlayerManagerComponent().GetControlMode()==PlayerControlMode.Normal &&
            world.Others.Count==PartySize-1 && world.Others.All(x=>!x.Value.Hidden && world.Now-world.LastSeen[x.Key]<1.5);
        if(!ready)stableSince=0;
        else if(stableSince==0)stableSince=world.Now;
        if(saving==null){
            if(world.Host && ready && world.Now-stableSince>3.5 && (checkpoints.Current==null || Input.GetKeyDown(KeyCode.F6))){
                string id=Guid.NewGuid().ToString("N");
                BeginSave(id);
                if(saving!=null)world.Signal("save",id);
            }
            return;
        }
        if(world.Now-saveStarted>45){
            if(world.Host)world.Signal("abort",saving);
            Log("Checkpoint incomplete. Previous save retained.");saving=null;stableSince=0;return;
        }
        #if wintermute
        if(smoke && world.Now-saveStarted>2 && SaveGameSystem.IsWaitingForScreenshot())SaveGameSystem.AbortScreenshot();
#endif
        if(!localSaved && world.Now-saveStarted>1 && !SaveGameSystem.IsAsyncSavePending("story1") &&
            File.GetLastWriteTimeUtc(Path.Combine(saves,"story1"))>oldWrite){
            checkpoints.Stage(saving);localSaved=true;
            if(world.Host)staged.Add(0);
            else world.Signal("staged",saving);
        }
        if(world.Host && staged.Count==PartySize && ready){
            world.Signal("commit",saving);Commit();
        }
    }
}
