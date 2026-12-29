using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using Il2Cpp;
using UnityEngine;

namespace WintermuteCoop;
public sealed partial class Mod {
    // A consumed quest object must not be recreated on re-entry. Each local
    // character therefore acknowledges each unique delivery exactly once.
    readonly HashSet<string> delivered=new();
    string receipt;
    double scanAt;
    bool delivering;
    void InstallQuest(string folder){
        receipt=Path.Combine(folder,"delivered.json");
        if(File.Exists(receipt))delivered.UnionWith(JsonSerializer.Deserialize<string[]>(File.ReadAllText(receipt)));
        Patch(typeof(PlayerManager),"AddItemToPlayerInventory",null,nameof(Pickup));
        world.QuestAdded+=id=>{scanAt=0;Log("Campaign quest item "+id);};
    }
    static string QuestKey(GearItem item){
        if(!item)return null;
        var tag=item.m_MissionObject;
        if(!tag || !tag.m_IsUnique || tag.IsBlankId())return null;
#if wintermute
        if(!item.m_RequiredForMission)return null;
#else
        if(!tag.m_DestroyAfterMission)return null;
#endif
        return tag.m_Id;
    }
    static void Pickup(GearItem __result){
        if(self.delivering || self.world?.Connected!=true || !__result || !__result.m_InPlayerInventory)return;
        string id=QuestKey(__result);
        if(string.IsNullOrEmpty(id))return;
        self.Record(id);
        self.world.Collect(id);
    }
    void Record(string id){
        if(!delivered.Add(id))return;
        File.WriteAllText(receipt+".new",JsonSerializer.Serialize(delivered.ToArray()));
        File.Move(receipt+".new",receipt,true);
    }
    void QuestFrame(){
        if(world.Now<scanAt)return;
        scanAt=world.Now+3;
        var outstanding=world.Quest.Where(k=>!delivered.Contains(k)).ToHashSet();
        if(outstanding.Count==0)return;
        // Only a locally existing mission prop can satisfy the network request.
        // Never instantiate an arbitrary gear prefab supplied by another player.
        foreach(var gear in UnityEngine.Object.FindObjectsOfType<GearItem>()){
            string key=QuestKey(gear);
            if(key==null || !outstanding.Contains(key))continue;
            try{
                delivering=true;
                var result=gear.m_InPlayerInventory?gear:
                    GameManager.GetPlayerManagerComponent().AddItemToPlayerInventory(gear,false,true);
                if(result && result.m_InPlayerInventory){
                    Record(key);outstanding.Remove(key);
                }
            }finally{delivering=false;}
        }
    }
}
