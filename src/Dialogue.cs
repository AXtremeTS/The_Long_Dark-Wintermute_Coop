using System;
using System.Linq;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;

namespace WintermuteCoop;
public sealed partial class Mod {
    bool replay;
    string dialogue;
    int choiceIndex;
    readonly Queue<(string key,string data,double expiry)> decisions=new();
    void InstallStory(){
        Patch(typeof(DialogueModeRigFP),"OnChoiceSelected",nameof(Choose),null);
        Patch(typeof(DialogueModeRigFP),"OnPlayerStartedDialogue",nameof(DialogueStart),null);
        Patch(typeof(DialogueModeRigFP),"OnPlayerEndedDialogue",null,nameof(DialogueEnd));
        world.Story+=OnStory;
#if wintermute
        Patch(typeof(NPC),"ProcessInteraction",nameof(Interact),null);
#endif
    }
    static void DialogueStart(DialogueModeRigFP __instance){
        self.dialogue=__instance.m_NPC_MissionId ?? __instance.name;
        self.choiceIndex=0;
        self.bodies?.Hide();
    }
    static void DialogueEnd(){
        self.dialogue=null;self.decisions.Clear();
        self.showAfter=self.world.Now+1;
    }
    static bool Choose(int __0){
        if(self.replay)return true;
        if(!self.world.Connected||!self.world.Host)return false;
        self.world.Signal("choose",self.dialogue??"",$"{self.choiceIndex++}/{__0}");
        return true;
    }
    void OnStory(int id,Packet p){
        if(world.Host)return;
        if(p.Kind=="story:choose"&&decisions.Count<8)
            decisions.Enqueue((p.Key,p.Other,world.Now+30));
#if wintermute
        if(p.Kind=="story:wait")waiting=p.Key;
        if(p.Kind=="story:cancel")waiting=null;
        if(p.Kind=="story:talk"){
            waiting=null;
            var npc=NPC.GetFromGuid(p.Key);
            if(!npc||!SceneReady()){Log("NPC unavailable, cannot start shared dialogue");return;}
            Talk(npc);
        }
#endif
    }
    void StoryFrame(Pose local){
        if(!world.Host && decisions.TryPeek(out var d)){
            if(d.expiry<world.Now){decisions.Dequeue();Log("Expired dialogue decision");return;}
            var rig=DialogueModeRigFP.GetCurrent();
            if(rig && dialogue==d.key && rig.CanShowDialogueUI()){
                var parts=d.data.Split('/');
                if(parts.Length==2 && int.TryParse(parts[0],out int n) && n==choiceIndex &&
                    int.TryParse(parts[1],out int option) && option>=0 && option<32){
                    decisions.Dequeue();choiceIndex++;
                    try{replay=true;rig.OnChoiceSelected(option);}finally{replay=false;}
                }
            }
        }
#if wintermute
        if(waiting==null)return;
        if(!world.Host){state="Waiting for players | return to the host";return;}
        int ready=world.Others.Count(p=>world.Now-world.LastSeen[p.Key]<1.5 &&
            !p.Value.Hidden && local.Distance(p.Value)<=8);
        state=$"Waiting for players {ready+1}/{world.GuestCount+1} | Esc to cancel";
        if(!target || Input.GetKeyDown(KeyCode.Escape) || local.Scene!=gateScene ||
           Vector3.Distance(GameManager.GetPlayerTransform().position,gateOrigin)>3f ||
           world.Now>gateTimeout || world.GuestCount!=party){
            world.Signal("cancel");waiting=null;return;
        }
        if(ready!=party || local.Hidden)return;
        world.Signal("talk",waiting);
        waiting=null;
        Talk(target);
#endif
    }
#if wintermute
    NPC target;
    string waiting,gateScene;
    Vector3 gateOrigin;
    double gateTimeout;
    int party;
    static bool Interact(NPC __instance,ref bool __result){
        if(self.replay)return true;
        __result=false;
        if(!self.world.Connected||!self.world.Host||self.waiting!=null)return false;
        string key=__instance.m_Guid;
        if(string.IsNullOrEmpty(key))return false;
        self.waiting=key;
        self.gateOrigin=GameManager.GetPlayerTransform().position;
        self.gateScene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        self.gateTimeout=self.world.Now+90;
        self.party=self.world.GuestCount;
        self.target=__instance;
        self.world.Signal("wait",key);
        return false;
    }
    void Talk(NPC npc){
        bodies.Hide();showAfter=world.Now+1;
        try{replay=true;npc.ProcessInteraction();}finally{replay=false;}
    }
#endif
}
