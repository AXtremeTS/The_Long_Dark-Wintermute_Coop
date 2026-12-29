#if wintermute
using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;
using SceneManager=UnityEngine.SceneManagement.SceneManager;
namespace WintermuteCoop;
public sealed partial class Mod {
    // Each player must reach the native action. Never force another player's
    // mission graph forward by giving them a phone or unlocking their bed.
    readonly Dictionary<int,string> votes=new();
    Action pendingAction;
    Func<bool> validAction;
    string vote,groupAction;
    bool executing;
    long performAt;
    int voteCount;
    double voteUntil;
    bool GateActive=>!entering&&!executing&&PartySize>1&&released&&SceneManager.GetActiveScene().name=="Hangar";
    void InstallHangar(){
        Patch(typeof(Panel_Rest),"DoRest",nameof(WaitForBed),null);
        Patch(typeof(Phone),"ProcessInteraction",nameof(WaitForPhone),null);
        Patch(typeof(Panel_Rest),"OnCancel",nameof(CancelRest),null);
        foreach(var m in typeof(Rest).GetMethods().Where(m=>m.Name=="BeginSleeping")){
            int count=m.GetParameters().Length;
            if(count==3||count==6)HarmonyInstance.Patch(m,prefix:new HarmonyMethod(typeof(Mod),count==3?nameof(Sleep):nameof(SleepLong)));
        }
        world.Story+=VotePacket;
        world.Departed+=id=>ClearVotes();
    }
    static void CancelRest(){
        if(self.performAt==0&&self.vote?.StartsWith("sleep")==true)self.Withdraw();
    }
    static bool WaitForBed(Panel_Rest __instance,int __0,bool __1){
        if(!self.GateActive)return true;
        self.EnqueueVote("sleep/"+__0,()=>__instance.DoRest(__0,__1),()=>__instance&&__instance.m_Bed);
        return false;
    }
    static bool Sleep(Rest __instance,Bed __0,int __1,int __2){
        if(!self.GateActive)return true;
        self.EnqueueVote("sleep/"+__1,()=>__instance.BeginSleeping(__0,__1,__2),()=>__instance&&__0);
        return false;
    }
    static bool SleepLong(Rest __instance,Bed __0,int __1,int __2,float __3,Rest.PassTimeOptions __4,Il2CppSystem.Action __5){
        if(!self.GateActive)return true;
        self.EnqueueVote("sleep/"+__1,()=>__instance.BeginSleeping(__0,__1,__2,__3,__4,__5),()=>__instance&&__0);
        return false;
    }
    static bool WaitForPhone(Phone __instance,ref bool __result){
        if(!self.GateActive||__instance.IsInConversation())return true;
        __result=false;
        if(__instance.m_HasStartedRinging||__instance.IsRinging())
            self.EnqueueVote("phone",()=>self.Answer(__instance),()=>__instance&&__instance.gameObject.activeInHierarchy&&
                (__instance.m_HasStartedRinging||__instance.IsRinging())&&Vector3.Distance(GameManager.GetPlayerTransform().position,__instance.transform.position)<4);
        return false;
    }
    double answerDue;
    void Answer(Phone phone){
        bool pickedUp=phone.ProcessInteraction();
        Log("Hangar phone pickup "+pickedUp);
        answerDue=world.Now+3;
    }
    void CheckAnswer(){
        if(answerDue==0||world.Now<answerDue)return;
        answerDue=0;
        if(!GateActive||barriers.ContainsKey("Interact with Phone"))return;
        var graph=Resources.FindObjectsOfTypeAll<Il2CppNodeCanvas.StateMachines.FSM>()
            .FirstOrDefault(x=>x.isRunning&&x.GetStateWithName("s0_g1_set_up")!=null);
        if(!graph||graph.currentStateName!="waiting (s0_g1)")return;
        Log("Delivering missing coordinated hangar phone event");
        GameManager.GetMissionServicesManager().BroadcastMissionEvent("event_hangarPhoneRinging");
    }
    void ClearVotes(){
        votes.Clear();pendingAction=null;validAction=null;performAt=0;voteCount=0;vote=groupAction=null;
    }
    void EnqueueVote(string action,Action run,Func<bool> valid){
        if(performAt!=0||!world.Connected||vote==action)return;
        pendingAction=run;validAction=valid;vote=action;voteUntil=world.Now+180;
        Log("Hangar ready "+action);
        if(world.Host)CountVote(0,action);else world.Signal("vote",action);
    }
    void Withdraw(){
        vote=null;pendingAction=null;validAction=null;
        if(world.Host)CountVote(0,"");else world.Signal("vote","");
    }
    void CountVote(int id,string action){
        if(performAt!=0)return;
        if(action=="")votes.Remove(id);else votes[id]=action;
        groupAction=votes.GetValueOrDefault(0)??votes.Values.FirstOrDefault();
        voteCount=votes.Values.Count(s=>s==groupAction);
        world.Signal("votes",groupAction??"",voteCount.ToString());
    }
    void VotePacket(int peer,Packet p){
        if(!GateActive)return;
        if(world.Host){
            if(p.Kind=="story:vote"&&(p.Key==""||p.Key=="phone"||
                p.Key.StartsWith("sleep/")&&int.TryParse(p.Key.Substring(6),out int hours)&&hours>=0&&hours<=24))
                CountVote(peer,p.Key);
        }else if(p.Kind=="story:votes"&&int.TryParse(p.Other,out int count)){
            groupAction=count==0?null:p.Key;voteCount=count;
        }else if(p.Kind=="story:perform"&&vote!=null&&p.Key==vote&&long.TryParse(p.Other,out long when)){
            performAt=when-offset;
        }
    }
    void HangarFrame(Pose local){
        CheckAnswer();
        if(groupAction==null&&vote==null)return;
        if(local.Scene!="Hangar"||down.Count!=0){ClearVotes();return;}
        if(performAt==0&&vote!=null&&(!validAction()||world.Now>voteUntil||Input.GetKeyDown(KeyCode.F8))){
            Withdraw();return;
        }
        if(vote!=null)local.Busy=true;
        if(world.Host&&performAt==0&&vote!=null&&voteCount==PartySize&&world.GuestCount==PartySize-1&&
           world.Others.Count==PartySize-1&&world.Others.All(x=>x.Value.Scene==local.Scene&&world.Now-world.LastSeen[x.Key]<1.5&&votes.GetValueOrDefault(x.Key)==vote)){
            performAt=Clock+1200;
            world.Signal("perform",vote,performAt.ToString());
        }
        if(performAt==0||Clock<performAt)return;
        var run=pendingAction;
        Log("Hangar starting "+vote+" at "+(Clock+offset));
        ClearVotes();
        try{executing=true;run();}finally{executing=false;}
    }
    int trial;
    double trialTime;
    bool ProbeGate(){
        if(trial==0){
            trial=1;trialTime=world.Now;
        }
        if(world.Now-trialTime>22)throw new Exception("Hangar wait timed out");
        if(Env("GRAPHTEST")=="1")return ProbeTransition();
        if(trial==1&&(world.Host||world.Now-trialTime>3)){
            trial=2;
            EnqueueVote("phone",()=>{
                if(world.Now-trialTime<3)throw new Exception("Early phone release");
                Log("PASS delayed phone vote");trial=3;
            },()=>true);
        }
        if(trial==3){
            trial=4;
            var bed=UnityEngine.Object.FindObjectsOfType<Bed>().First();
            GameManager.GetRestComponent().BeginSleeping(bed,1,1);
            if(vote==null||GameManager.GetRestComponent().IsSleeping())throw new Exception("Sleep bypassed vote");
        }
        if(trial==4&&GameManager.GetRestComponent().IsSleeping()){
            Log("PASS native sleep started after group vote");trial=5;
        }
        return trial==5;
    }
    void DrawVote(){
        if(groupAction==null&&vote==null)return;
        string step=groupAction??vote;
        string action=step=="phone"?"Answer the phone":"Sleep "+step.Substring(6)+" h";
        string message=performAt!=0?"Starting together...":vote==step?"Waiting for group   (F8 to cancel)":action+" when ready";
        float w=Mathf.Min(470,Screen.width-16);
        GUI.depth=-9000;
        GUI.Box(new Rect((Screen.width-w)/2,50,w,52),action+"     "+voteCount+" / "+PartySize+" ready\n"+message);
    }
}
#endif
