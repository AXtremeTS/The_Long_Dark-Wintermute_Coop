#if wintermute
using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppNodeCanvas.StateMachines;
using UnityEngine;
using Il2Cpp;

namespace WintermuteCoop;
public sealed partial class Mod {
    // The state names are native lookup keys. Verify a second, distinctive
    // state to disambiguate graphs with the same name in later episodes.
    static readonly Dictionary<string,(string anchor,string label)> boundaries=new(){
        ["Interact with Phone"]=("s0_g1_set_up","Answer the phone"),
        ["Cinematic - Flashback Airfield"]=("s0_g1_set_up","Airfield"),
        ["Cinematic - Flashback Plane Crash"]=("s0_g1_set_up","Board the plane"),
        ["Hangar Complete"]=("s0_g1_set_up","Leave the hangar"),
        ["Sleep on bed"]=("s0_g1_set_up","Use the hangar bed"),
        ["survival_bowl MISSIONS COMPLETE"]=("s1_g0_START","Leave the ravine"),
        ["s1_g1 complete"]=("Astrid Scarf Piece Seen","Reach Milton"),
        ["Play Cinematic - Tunnel Search"]=("Seen Burned School","Search the tunnel"),
        ["s1_g2 Complete"]=("Taken Lily's Rope","Leave Milton"),
        ["Entering Cave"]=("Jeremiah Bear Attack","Enter the cave"),
        ["Play Cinematic - Milton Exit Cave"]=("waiting (s1_g3_cinematics)","Cave exit"),
        ["Jeremiah Bear Attack"]=("s1_g3 Finished","Final encounter"),
        ["s1_g3 Finished"]=("Jeremiah Bear Attack","Finish Episode 1")
    };
    sealed class Transition {
        public FSM Graph;
        public FSMState Target;
        public HashSet<int> Players=new();
        public long At;
        public double Next;
        public int Count;
    }
    readonly Dictionary<string,Transition> barriers=new();
    bool entering;
    static string Label(string key)=>key=="caveSleep"?"Sleep in the cave":boundaries[key].label;
    void InstallEpisode(){
        Patch(typeof(FSM),"EnterState",nameof(BeforeState),nameof(RecordTeamState));
        Patch(typeof(FSM),"OnGraphUpdate",nameof(UpdateGraph),null);
        world.Story+=TransitionMessage;
        world.Departed+=id=>{foreach(var gate in barriers.Values)gate.Players.Remove(id);};
    }
    static bool UpdateGraph(FSM __instance)=>self.barriers.Count==0||!self.barriers.Values.Any(x=>x.Graph==__instance);
    static bool BeforeState(FSM __instance,FSMState __0,ref bool __result){
        var m=self;
        if(!m.started||m.entering||!m.released||__0==null||m.PartySize<2||!SceneReady())return true;
        var key=__0.name;
        if(string.IsNullOrEmpty(key)||!boundaries.TryGetValue(key,out var spec))return true;
        if(key=="Sleep on bed"&&__instance.GetStateWithName("s1_g0_START")!=null)key="caveSleep";
        else if(__instance.GetStateWithName(spec.anchor)==null)return true;
        if(!m.barriers.TryGetValue(key,out var gate))m.barriers[key]=gate=new();
        if(!gate.Graph){
            gate.Graph=__instance;gate.Target=__0;gate.Players.Add(m.world.Id);gate.Next=0;
            if(key=="Interact with Phone")m.answerDue=0;
            m.Log("Waiting at "+key);
        }
        __result=false;return false;
    }
    void TransitionMessage(int id,Packet p){
        if(p.Kind is not ("story:arrive" or "story:group" or "story:cross")||
            p.Key!="caveSleep"&&!boundaries.ContainsKey(p.Key))return;
        if(!barriers.TryGetValue(p.Key,out var gate))barriers[p.Key]=gate=new();
        if(world.Host){
            if(p.Kind=="story:arrive"&&gate.Players.Add(id))gate.Next=0;
        }else if(p.Kind=="story:group"&&int.TryParse(p.Other,out int n))gate.Count=n;
        else if(p.Kind=="story:cross"&&gate.Graph&&long.TryParse(p.Other,out long at))gate.At=at-offset;
    }
    void EpisodeFrame(){
        if(barriers.Count==0)return;
        foreach(var entry in barriers.ToArray()){
            var gate=entry.Value;string key=entry.Key;
            if(gate.At==0&&world.Now>=gate.Next){
                gate.Next=world.Now+2;
                if(world.Host){
                    gate.Count=gate.Players.Count;
                    world.Signal("group",key,gate.Count.ToString());
                    if(gate.Graph&&gate.Count==PartySize&&world.GuestCount==PartySize-1){
                        gate.At=Clock+1200;world.Signal("cross",key,gate.At.ToString());
                    }
                }else if(gate.Graph)world.Signal("arrive",key);
            }
            if(gate.At==0||Clock<gate.At)continue;
            barriers.Remove(key);
            if(!gate.Graph||gate.Target==null)continue;
            try{
                entering=true;
                bool result=gate.Graph.EnterState(gate.Target);
                Log("Episode transition "+key+" accepted="+result);
            }finally{entering=false;}
        }
    }
    void DrawTransition(){
        if(barriers.Count==0||vote!=null||groupAction!=null)return;
        var first=barriers.First();
        GUI.Box(new Rect(Screen.width/2-210,54,420,38),Label(first.Key)+"    "+first.Value.Count+" / "+PartySize+" ready");
    }
    double testPhoneAt,phoneReady;
    bool ProbeTransition(){
        if(trial==1){
            if(!world.Host&&world.Now-trialTime<3)return false;
            var graph=Resources.FindObjectsOfTypeAll<FSM>().FirstOrDefault(x=>x.isRunning&&x.GetStateWithName("s0_g1_set_up")!=null);
            if(!graph)throw new Exception("Missing live hangar graph");
            trial=6;
            if(graph.EnterState(graph.GetStateWithName("Sleep on bed"))||!barriers.ContainsKey("Sleep on bed"))throw new Exception("Missed scripted bed wait");
        }
        if(trial==6&&barriers.Count==0){
            if(world.Now-trialTime<3)throw new Exception("Scripted bed started early");
            if(!GameManager.GetRestComponent().IsSleeping())throw new Exception("No native sleep");
            Log("PASS scripted hangar sleep barrier");trial=7;testPhoneAt=world.Now;
        }
        if(trial>=7&&world.Now-testPhoneAt>60)throw new Exception("Phone test timed out "+trial+" vote="+vote);
        if(trial==7){
            var phone=Phone.GetPhone("hangar_phone");
            if(phone&&(phone.IsRinging()||phone.m_HasStartedRinging)&&!GameManager.GetRestComponent().IsSleeping()){
                Log("PASS post-sleep phone ringing");trial=8;phoneReady=world.Now;
                GameManager.GetPlayerManagerComponent().TeleportPlayer(phone.transform.position+Vector3.up*.1f,Quaternion.identity);
            }
        }
        if(trial==8&&world.Now-phoneReady>(world.Host?2:5)){
            trial=9;Phone.GetPhone("hangar_phone").ProcessInteraction();
        }
        if(trial==9&&MoviePlayer.IsPlaying()){Log("PASS shared phone movie");trial=10;}
        return trial==10;
    }
}
#endif
