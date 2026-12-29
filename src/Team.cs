#if wintermute
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using Il2Cpp;
using Il2CppNodeCanvas.StateMachines;
using Il2CppNodeCanvas.Tasks.Conditions;
using Il2CppNodeCanvas.Tasks.Actions;
using UnityEngine;
namespace WintermuteCoop;
public sealed partial class Mod {
    // The personal "InteractedWith..." flags belong to the VO graph. Only
    // credit the distinct actions that lead into its tracking increment.
    static readonly string[] discoveries={
        "Interact With Plane","Interact With Map","Interact With Poster","Interact With Photo Family",
        "Interact With Photo Astrid","Interact With Sink","Interact With Hot Plate","Interact with Parka",
        "Tutorial - Food","Pot is On Stove","Tutorial - First Aid"
    };
    static readonly string[] milestones=discoveries.Concat(new[]{"Stove is Lit","cave fire burning","Need a Nap"}).ToArray();
    string teamFile;
    HashSet<string> credit=new();
    readonly Dictionary<string,int> amounts=new();
    readonly Dictionary<(int,string),int> shares=new();
    readonly Dictionary<string,int> totals=new();
    readonly HashSet<string> watch=new();
    readonly Dictionary<string,int> sentAmounts=new();
    double nextCounts,teamNoticeUntil;
    string teamNotice;
    int exploreCount;
    readonly HashSet<string> localActions=new(),pendingFire=new();
    readonly HashSet<IntPtr> timelines=new();
    static void TimelineStart(Action_PlayTimeline __instance)=>self.timelines.Add(__instance.Pointer);
    static void TimelineEnd(Action_PlayTimeline __instance)=>self.timelines.Remove(__instance.Pointer);
    HashSet<string> traced=new();
    void Trace(string s){if(smoke&&traced.Add(s))Log("Team trace "+s);}
    void InstallTeam(string dir){
        teamFile=Path.Combine(dir,"team.json");
        LoadTeam();
        Patch(typeof(Action_PlayTimeline),"OnExecute",nameof(TimelineStart),null);
        Patch(typeof(Action_PlayTimeline),"OnTimelineStopped",null,nameof(TimelineEnd));
        Patch(typeof(CheckInt),"OnCheck",null,nameof(TeamInt));
        Patch(typeof(CheckFloat),"OnCheck",null,nameof(TeamFloat));
        Patch(typeof(Condition_PlayerHasInventoryItems),"OnCheck",null,nameof(TeamItems));
        Patch(typeof(TLD_CheckContainerContains),"OnCheck",null,nameof(TeamCargo));
        world.Story+=TeamMessage;
        world.Departed+=id=>{
            foreach(var k in shares.Keys.Where(k=>k.Item1==id).ToArray()){shares.Remove(k);Sum(k.Item2);}
        };
    }
    void LoadTeam(){
        credit=File.Exists(teamFile)?JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(teamFile)):new();
        exploreCount=discoveries.Count(credit.Contains);
        localActions.Clear();pendingFire.Clear();
        shares.Clear();amounts.Clear();totals.Clear();sentAmounts.Clear();watch.Clear();
        watch.UnionWith(new[]{"i/GEAR_Hardwood","i/GEAR_Softwood","i/GEAR_ReclaimedWoodB","i/GEAR_ReclaimedWood","i/GEAR_Tinder"});
        nextCounts=0;teamNoticeUntil=0;
    }
    void Credit(string key){
        if(!credit.Add(key))return;
        File.WriteAllText(teamFile+".new",JsonSerializer.Serialize(credit));
        File.Move(teamFile+".new",teamFile,true);
        exploreCount=discoveries.Count(credit.Contains);
        teamNotice=discoveries.Contains(key)?"Team exploration   "+exploreCount+"   /   "+key:"Team   /   "+key;
        teamNoticeUntil=world.Now+4;
        Log("Team milestone "+key+" discoveries="+exploreCount);
    }
    static void RecordTeamState(FSM __instance,FSMState __0,bool __result){
        var m=self;
        if(!__result||!m.started||!m.released||__0==null)return;
        string key=__0.name;
        if(!milestones.Contains(key))return;
        m.localActions.Add(key);
        if(m.smoke)m.Log("Personal action "+key);
        if(m.credit.Contains(key))return;
        if(discoveries.Contains(key)&&__instance.GetStateWithName("set tracking variable")==null)return;
        if(m.world.Host)m.Credit(key);
        m.world.Signal("credit",key);
    }
    // Only mission condition checks receive combined counts. Never change
    // Inventory queries used by crafting, trading, survival or consumption.
    bool TeamActive=>started&&released&&world.Connected&&SceneReady();
    static int Value(Il2CppNodeCanvas.Framework.BBParameter<int> field)=>field._varRef?.objectValue?.Unbox<int>()??field._value;
    static float Value(Il2CppNodeCanvas.Framework.BBParameter<float> field)=>field._varRef?.objectValue?.Unbox<float>()??field._value;
    static void TeamInt(CheckInt __instance,ref bool __result){
        var m=self;
        if(!m.TeamActive||__instance.valueA==null||__instance.valueB==null)return;
        string key=__instance.valueA.name;
        if(key=="hangarInteractionsDone"&&__instance.valueB.name=="hangarInteractionsNeeded"){
            int needed=Value(__instance.valueB);
            if(m.smoke)m.Trace("threshold "+needed+" local "+Value(__instance.valueA));
            if(needed>0&&m.exploreCount>=needed||m.credit.Contains("Need a Nap"))__result=true;
        }else if(key=="GMSupplies_pantry"&&__instance.valueB.name=="GMSupplies_pantry_Full"){
            m.amounts["calories"]=Math.Max(0,Value(__instance.valueA));
            __result|=m.totals.GetValueOrDefault("calories")>=Value(__instance.valueB);
        }
    }
    static void TeamFloat(CheckFloat __instance,ref bool __result){
        var m=self;
        if(!m.TeamActive||__instance.valueA?.name!="GMFuel_woodbin"||__instance.valueB?.name!="GMFuel_woodBin_Full")return;
        m.amounts["fuel"]=Math.Max(0,Mathf.RoundToInt(Value(__instance.valueA)*1000));
        __result|=m.totals.GetValueOrDefault("fuel")>=Mathf.CeilToInt(Value(__instance.valueB)*1000);
    }
    static void TeamItems(Condition_PlayerHasInventoryItems __instance,ref bool __result){
        if(!self.TeamActive)return;
        __result|=self.ConditionsMet(__instance.requiredItemsList?._value,__instance.mustHaveAll,false);
    }
    static void TeamCargo(TLD_CheckContainerContains __instance,ref bool __result){
        if(!self.TeamActive||__instance.containerName!="hangar_cargoHold")return;
        __result|=self.ConditionsMet(__instance.requiredItemsList?._value,__instance.mustHaveAll,true);
    }
    bool ConditionsMet(Il2CppSystem.Collections.Generic.List<Il2CppMissionTypes.InventoryItemRequirement> list,bool all,bool cargo){
        if(list==null||list.Count==0)return false;
        int met=0;
        for(int i=0;i<list.Count;i++){
            var r=list[i];
            if(r==null||!r.item||r.amount<1||r.testMeasurableAmount||!string.IsNullOrEmpty(r.optionGroupTag)||
                !string.IsNullOrEmpty(r.requirementCondition))return false;
            string name=r.item.name.Replace("(Clone)","").Trim();
            if(!name.StartsWith("GEAR_")||name.Length>80)return false;
            string key=(cargo?"c/":"i/")+name;
            watch.Add(key);
            if(totals.GetValueOrDefault(key)>=r.amount)met++;
        }
        return all?met==list.Count:met>0;
    }
    void Sum(string key){
        if(!world.Host)return;
        int total=shares.Where(x=>x.Key.Item2==key).Sum(x=>x.Value);
        if(totals.TryGetValue(key,out int prev)&&prev==total)return;
        UpdateTotal(key,total);world.Signal("total",key,total.ToString());
    }
    void TeamMessage(int id,Packet p){
        if(p.Kind=="story:credit"&&milestones.Contains(p.Key)){
            if(world.Host)world.Signal("credit",p.Key);
            if(!credit.Contains(p.Key)&&(p.Key=="Stove is Lit"||p.Key=="cave fire burning"))pendingFire.Add(p.Key);
            Credit(p.Key);
        }
        if(p.Kind is not ("story:share" or "story:total")||!int.TryParse(p.Other,out int n)||n<0||n>30000000)return;
        if(p.Key!="fuel"&&p.Key!="calories"&&!(p.Key.Length<=82&&(p.Key.StartsWith("i/GEAR_")||p.Key.StartsWith("c/GEAR_"))))return;
        if(world.Host&&p.Kind=="story:share"&&n<=10000000&&(shares.Count<512||shares.ContainsKey((id,p.Key)))){
            shares[(id,p.Key)]=n;Sum(p.Key);
        }else if(!world.Host&&p.Kind=="story:total")UpdateTotal(p.Key,n);
    }
    static readonly string[] wood={"i/GEAR_Hardwood","i/GEAR_Softwood","i/GEAR_ReclaimedWoodB","i/GEAR_ReclaimedWood"};
    int Wood=>wood.Sum(k=>totals.GetValueOrDefault(k));
    void UpdateTotal(string key,int total){
        int delta=total-totals.GetValueOrDefault(key);
        totals[key]=total;
        if(wood.Contains(key)&&delta!=0){
            teamNotice="Team firewood carried    "+Wood;
            teamNoticeUntil=world.Now+3;
        }
    }
    void DrawTeam(){
        if(!Input.GetKey(KeyCode.F7)||MoviePlayer.IsPlaying()||!SceneReady())return;
        string status="TEAM OBJECTIVES   /   "+exploreCount+" hangar discoveries"+
            "\nWood carried    "+Wood+"      Tinder    "+totals.GetValueOrDefault("i/GEAR_Tinder")+
            "\nHangar fire    "+(credit.Contains("Stove is Lit")?"Complete":"Pending")+"       Nap    "+(credit.Contains("Need a Nap")?"Unlocked":"Pending")+
            "\nMilton    "+(totals.GetValueOrDefault("fuel")*.001f).ToString("0.0")+" fuel hours    "+totals.GetValueOrDefault("calories")+" calories";
        GUI.Box(new Rect(15,95,395,105),status);
    }
    double testDiscovery;
    double nextTest,teamPassed;
    bool ProbeTeam(){
        if(testDiscovery==0){
            testDiscovery=world.Now;
            var manager=GameManager.GetPlayerManagerComponent();
            for(int i=0;i<(world.Host?1:2);i++)manager.InstantiateItemInPlayerInventory("GEAR_Softwood",false);
            return false;
        }
        if(world.Now-testDiscovery>110)throw new Exception("Team timeout "+string.Join(",",credit));
        if(world.Now-testDiscovery<23)return false;
        if(Wood!=3)throw new Exception("Bad team wood total "+Wood);
        if(!File.Exists("ready.txt")&&world.Others.Keys.Any(id=>!bodies.Visible(id)))
            throw new Exception("Avatar inactive. Control="+GameManager.GetPlayerManagerComponent().GetControlMode()+" timelines="+timelines.Count+" hidden="+string.Join(",",world.Others.Values.Select(p=>p.Scene+"/"+p.Hidden)));
        if(localActions.Contains("Need a Nap")&&localActions.Contains("Interact With Poster")&&localActions.Contains("Interact With Map")){
            if(teamPassed==0)teamPassed=world.Now;
            if(world.Now-teamPassed<5)return false;
            if(!File.Exists("ready.txt"))Log("PASS team nap, avatar visibility, both personal voices, pooled wood="+Wood+" discoveries="+exploreCount);
            return true;
        }
        if(world.Now<nextTest)return false;
        nextTest=world.Now+2;
        var route=world.Host?new[]{2,1,5,3,7}:new[]{1,2,6,0,4};
        var events=new[]{"Plane","Map","Poster","Photo","Photo2","Sink","HotPlate","Parka"};
        foreach(int item in route){
            if(localActions.Contains(discoveries[item]))continue;
            GameManager.GetMissionServicesManager().BroadcastMissionEvent("event_hangar"+events[item]);
            break;
        }
        return false;
    }
    void TeamFrame(){
        if(world.Now<nextCounts)return;
        nextCounts=world.Now+.4;
        var bag=GameManager.GetInventoryComponent();
        if(!bag)return;
        if(objectScene=="Hangar"&&!credit.Contains("Stove is Lit")&&fires.Values.Any(h=>h.Fire&&h.Fire.m_FireState==FireState.FullBurn))
            pendingFire.Add("Stove is Lit");
        foreach(string key in pendingFire.ToArray()){
            if(localActions.Contains(key)){pendingFire.Remove(key);continue;}
            var graph=Resources.FindObjectsOfTypeAll<FSM>().FirstOrDefault(x=>x.isRunning&&x.currentStateName=="waiting (s0_g1)"&&x.GetStateWithName(key)!=null);
            if(graph&&graph.EnterState(graph.GetStateWithName(key)))pendingFire.Remove(key);
        }
        Container hold=null;
        if(objectScene=="Hangar"){
                var obj=MissionServicesManager.GetMissionObject("hangar_cargoHold");
            if(obj)hold=obj.GetComponent<Container>();
        }
        foreach(var key in watch.ToArray()){
            if(key.StartsWith("c/")){
                if(hold)amounts[key]=hold.GetNumGearWithName(key.Substring(2));
            }else amounts[key]=bag.NumGearInInventory(key.Substring(2));
        }
        foreach(var p in amounts){
            if(sentAmounts.TryGetValue(p.Key,out int prev)&&prev==p.Value)continue;
            sentAmounts[p.Key]=p.Value;
            if(world.Host){shares[(0,p.Key)]=p.Value;Sum(p.Key);}
            else world.Signal("share",p.Key,p.Value.ToString());
        }
    }
}
#endif
