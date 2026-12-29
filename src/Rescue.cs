using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using UnityEngine;
namespace WintermuteCoop;
public sealed partial class Mod {
    const int RescueWindow=250;
    const double HoldSeconds=6;
    const float Range=3;
    readonly Dictionary<int,double> down=new();
    readonly Dictionary<int,(int who,double since)> helping=new();
    int treating=-1;
    double startAid;
    Pose here;
    bool wasInvulnerable;
    string claim="";
    void InstallRescue(){
        Patch(typeof(Condition),"PlayerDeath",nameof(Death),null);
        world.Story+=RescueMessage;
    }
    static bool Death(Condition __instance){
        if(self==null || !self.started || self.opening || self.checkpoints?.Current==null || !self.world.Connected)return true;
        if(self.down.ContainsKey(self.world.Id))return false;
        var pm=GameManager.GetPlayerManagerComponent();
        if(!pm || InSequence(pm) || self.dialogue!=null)return true;
        self.wasInvulnerable=__instance.m_Invulnerable;
        __instance.m_CurrentHP=1;
        __instance.m_Invulnerable=true;
        pm.SetControlMode(PlayerControlMode.Locked);
        self.MarkDown(self.world.Id);
        if(!self.world.Host)self.world.Signal("fallen");
        return false;
    }
    void MarkDown(int id){
        if(!down.TryAdd(id,world.Now+RescueWindow))return;
        if(world.Host)world.Signal("down",id.ToString());
    }
    void Recover(int id){
        down.Remove(id);helping.Remove(id);
        if(treating==id)treating=-1;
        if(id!=world.Id)return;
        var c=GameManager.GetConditionComponent();
        c.m_CurrentHP=c.m_MaxHP*.2f;c.m_Invulnerable=wasInvulnerable;
        GameManager.GetPlayerManagerComponent().SetControlMode(PlayerControlMode.Normal);
    }
    Pose At(int id)=>id==world.Id?here:world.Others.TryGetValue(id,out var p)&&world.Now-world.LastSeen[id]<1.5?p:null;
    bool Near(int helper,int victim)=>!down.ContainsKey(helper)&&down.ContainsKey(victim)&&
        At(helper) is Pose a && !a.Hidden && At(victim) is Pose b && a.Distance(b)<=Range;
    void RequestAid(string kind,int victim,string token=""){
        if(world.Host)RescueMessage(0,new Packet("story:"+kind,victim.ToString(),token));
        else world.Signal(kind,victim.ToString(),token);
    }
    void RescueMessage(int peer,Packet msg){
        if(world.Host && msg.Kind=="story:fallen"){MarkDown(peer);return;}
        if(!int.TryParse(msg.Key,out var id))return;
        if(!world.Host){
            if(msg.Kind=="story:down")MarkDown(id);
            if(msg.Kind=="story:up")Recover(id);
            if(msg.Kind=="story:pay" && msg.Other.StartsWith(world.Id+"/") && treating==id && Near(world.Id,id) && Supplies(true)){
                treating=-1;
                RequestAid("paid",id,msg.Other);
            }
            return;
        }
        if(msg.Kind=="story:giveup" && down.ContainsKey(peer)){GroupReload();return;}
        if(msg.Kind=="story:cancelAid" && helping.TryGetValue(id,out var a) && a.who==peer){helping.Remove(id);return;}
        if(!Near(peer,id))return;
        if(msg.Kind=="story:aid")helping.TryAdd(id,(peer,world.Now));
        if(!helping.TryGetValue(id,out var action)||action.who!=peer)return;
        if(msg.Kind=="story:finish" && world.Now-action.since>=HoldSeconds-.15 && claim==""){
            claim=peer+"/"+Guid.NewGuid().ToString("N");
            if(peer==0){
                if(Supplies(true)){world.Signal("up",id.ToString());Recover(id);}
                claim="";
            }else world.Signal("pay",id.ToString(),claim);
        }else if(msg.Kind=="story:paid" && msg.Other==claim && claim.StartsWith(peer+"/")){
            claim="";world.Signal("up",id.ToString());Recover(id);
        }
    }
    static bool Supplies(bool spend){
        var inv=GameManager.GetInventoryComponent();
        var costs=new Dictionary<string,int>();
        bool Reserve(int needed,params string[] names){
            foreach(var name in names){
#if wintermute
                int units=inv.NumGearInInventory(name);
#else
                int units=inv.NumGearInInventory(name,true);
#endif
                int take=Math.Min(needed,units);
                if(take>0){costs[name]=take;needed-=take;}
                if(needed==0)return true;
            }
            return false;
        }
        if(!Reserve(2,"GEAR_HeavyBandage","GEAR_OldMansBeardDressing") ||
           !Reserve(1,"GEAR_BottlePainKillers","GEAR_BottlePainKillers_Vintage"))return false;
        if(spend)foreach(var (name,count) in costs){
#if wintermute
            inv.RemoveGearFromInventory(name,count);
#else
            inv.RemoveGearFromInventory(name,count,true);
#endif
        }
        return true;
    }
    void RescueFrame(Pose local){
        here=local;
        if(down.Count==0)return;
        if(world.Host){
            if(down.Count>=world.GuestCount+1 || down.Values.Any(end=>end<=world.Now)){GroupReload();return;}
            foreach(var (id,act) in helping.ToArray())
                if(!Near(act.who,id)||world.Now-act.since>12){helping.Remove(id);claim="";}
        }
        if(down.TryGetValue(world.Id,out var endTime)){
            state=$"Down | {Math.Ceiling(Math.Max(0,endTime-world.Now))}s left | hold K to give up";
            if(Input.GetKey(KeyCode.K)){
                if(startAid==0)startAid=world.Now;
                if(world.Now-startAid>3)RequestAid("giveup",world.Id);
            }else startAid=0;
            return;
        }
        int target=down.Keys.FirstOrDefault(id=>Near(world.Id,id),-1);
        if(treating>=0 && (target!=treating || !Input.GetKey(KeyCode.R))){
            RequestAid("cancelAid",treating);treating=-1;
        }
        if(target<0){state="Teammate down | get within 3 m";return;}
        if(!Supplies(false)){state="Need 2 dressings and 1 painkiller";return;}
        state="Hold R for 6 seconds to revive";
        if(!Input.GetKey(KeyCode.R))return;
        if(treating<0){treating=target;startAid=world.Now;RequestAid("aid",target);}
        state=$"Reviving | {Math.Max(0,HoldSeconds-world.Now+startAid):F1}s";
        if(world.Now-startAid>=HoldSeconds){
            RequestAid("finish",target);
            startAid=world.Now;
        }
    }
}
