using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using Il2Cpp;
using UnityEngine;
using UnityEngine.SceneManagement;
using UObject=UnityEngine.Object;
using Lock=Il2Cpp.Lock;
[assembly:MelonInfo(typeof(WintermuteCoop.Mod),"Wintermute Co-op Lab","0.5.0","WintermuteCoop")]
[assembly:MelonGame("Hinterland","TheLongDark")]
namespace WintermuteCoop;

public sealed partial class Mod:MelonMod {
    static Mod self;
    World world;
    Session net;
    string saves;
    bool smoke,started,loaded;
    bool verified;
    Lock fixture;
    const string DoorId="4460c765-95e2-41fe-9127-18cc50397214";
    Avatars bodies;
    long ticks;
    double next,showAfter;
#if wintermute
    double nextOutfit;
#endif
    bool needSpace=true,opening=true;
    string state="Starting";
    string profile,playerName,address,campaignId,resumeId;
#if wintermute
    bool choosing;
#endif
    static string Campaigns=>Path.Combine(Environment.CurrentDirectory,"Campaigns");
    void UsePath(string root){
        saves=Path.Combine(root,"character");
        Directory.CreateDirectory(saves);
        Directory.CreateDirectory(saves+"_NoSync");
        Paths();
    }
    void Log(string s)=>LoggerInstance.Msg(s);
    static string Env(string k)=>Environment.GetEnvironmentVariable("WMC_"+k);
    public override void OnInitializeMelon(){
        string dir=Path.GetFullPath(Environment.CurrentDirectory);
        if(Env("DIR")!=dir || !File.Exists(Path.Combine(dir,"lab.profile")))return;
        self=this;
        smoke=Env("SMOKE")=="1";
        try{
            profile=File.ReadAllText("lab.profile").Trim();
            Patch(typeof(PersistentDataPath),"Init",null,nameof(Paths));
#if wintermute
            Patch(typeof(Panel_MainMenu),"Update",nameof(MenuInput),null);
            if(Env("ROLE")=="menu"){
                UsePath(Path.Combine(dir,"FrontEnd"));
                choosing=true;
                Application.runInBackground=true;
                return;
            }
#endif
            StartSession(Env("ROLE")=="host",Env("ADDRESS"),Env("PLAYER"),Env("CAMPAIGN"),Env("RESUME"),int.Parse(Env("PEERS"))+1);
        }catch(Exception e){Fatal(e);}
    }
    void StartSession(bool host,string ip,string name,string campaign,string checkpoint,int count){
            if(!Guid.TryParseExact(campaign,"N",out _))throw new InvalidDataException("Campaign ID");
            partySize=count;playerName=name;address=ip;campaignId=campaign;
            resumeId=string.IsNullOrWhiteSpace(checkpoint)?null:checkpoint;
            string basePath=Path.Combine(Campaigns,campaign);
            UsePath(basePath);
            if(resumeId!=null){
                var book=new Checkpoints(saves);
                var slot=Checkpoints.List(Campaigns).FirstOrDefault(s=>s.Campaign==campaign&&s.Id==resumeId&&(s.Host==host||s.Scene=="Legacy save"&&!s.Host));
                if(slot==null || (slot.Scene!="Legacy save"&&slot.Count!=count))
                    throw new InvalidDataException("This PC needs the matching co-op checkpoint and role.");
                book.Validate(resumeId);
                if(File.Exists(Path.Combine(saves,"story1")))
                    File.Copy(Path.Combine(saves,"story1"),Path.Combine(basePath,"before-load.bak"),true);
                book.Restore(resumeId);
            }
#if wintermute
            if(choosing){
                SaveGameSlotHelper.ClearSaveSlotsLists();
                SaveGameSlots.ReInit();
                SaveGameSlots.LoadAllSavedGameFiles();
            }
#endif
            Patch(typeof(Lock),"IsLocked",nameof(CheckLock),null);
            Patch(typeof(Lock),"Deserialize",null,nameof(RestoreLock));
            #if wintermute
                Patch(typeof(Lock),"ForceLockBegin",nameof(BeginPry),null);
                Patch(typeof(Lock),"OnForceLockComplete",null,nameof(EndPry));
                Patch(typeof(Lock),"Cancel",null,nameof(CancelPry));
#else
                Patch(typeof(Lock),"FinishForceLock",null,nameof(EndFive));
#endif
            net=new Session(Path.GetFullPath(File.Exists("13bit/TLDMultiplayer.dll")?"13bit/TLDMultiplayer.dll":"../../../Mods/TLDMultiplayer.dll"),profile+"-6-"+(count-1)+"-"+(resumeId??campaign),playerName,Log,PartySize);
            world=new World(net,host,basePath,Log);
#if wintermute
            InstallLobby();
            InstallDoors();
            InstallObjects(basePath);
            InstallHangar();InstallEpisode();InstallTeam(basePath);
#endif
            InstallStory();
            InstallQuest(basePath);
            InstallSaving();
            InstallRescue();
            world.Granted+=Grant;
            world.Denied+=Deny;
            world.Unlocked+=Apply;
            bodies=new Avatars(net.Library,Log);
#if wintermute
            bodies.Clothes=new Wardrobe(net.Library,HarmonyInstance,Log);
            if(smoke)world.Story+=(peer,p)=>{
                if(world.Host && p.Kind=="story:shirt")shirtSeen.Add(peer);
                if(world.Host && p.Kind=="story:sweater")sweaterSeen.Add(peer);
            };
#endif
            int port=int.Parse(Env("PORT"));
            if(host){if(!net.Host(port))throw new IOException("Could not host");}
            else net.Join(address,port);
            Application.runInBackground=true;
            started=true;
#if wintermute
            choosing=false;
#endif
            Log("Ready "+profile+" / "+saves);
    }
    void Fatal(Exception e){
        started=false;
        LoggerInstance.Error(e.ToString());
        if(smoke || !loaded)Environment.Exit(1);
        bodies?.Hide();
        state="Session stopped. Exit this test instance.";
        net?.Dispose();
    }
    void Patch(Type t,string target,string before,string after){
        var original=AccessTools.Method(t,target)??throw new MissingMethodException(target);
        HarmonyMethod Get(string m)=>m==null?null:new HarmonyMethod(typeof(Mod),m);
        HarmonyInstance.Patch(original,Get(before),Get(after));
    }
    static void Paths(){
        PersistentDataPath.m_Path=self.saves+Path.DirectorySeparatorChar;
        PersistentDataPath.m_PathNoSync=self.saves+"_NoSync"+Path.DirectorySeparatorChar;
        self.Log("Character save root "+PersistentDataPath.m_Path);
    }
    static string Key(Lock l){
        if(!l)return null;
        var guid=l.GetComponent<ObjectGuid>();
        if(!guid)return null;
        var key=guid.Get();
        return string.IsNullOrWhiteSpace(key)?guid.m_Guid:key;
    }
    static bool Pry(Lock l){
        var item=l.m_GearPrefabToForceLock;
        return item && item.name.Contains("Prybar",StringComparison.OrdinalIgnoreCase);
    }
    static bool CheckLock(Lock __instance,ref bool __result){
        if(self?.world?.Connected!=true || !Pry(__instance) || !self.world.Open(Key(__instance)))return true;
        __result=false;
        return false;
    }
    static void RestoreLock(Lock __instance){
        if(self?.world?.Connected==true && Pry(__instance) && self.world.Open(Key(__instance)))
            __instance.SetLockState(LockState.Unlocked);
    }
    void Apply(string key){
        Log("Shared pry unlock "+key);
        pending.Remove(key);
        foreach(var l in UObject.FindObjectsOfType<Lock>())
            if(Key(l)==key && Pry(l))l.SetLockState(LockState.Unlocked);
    }
    readonly Dictionary<string,(Lock obj,object cb,double expires)> pending=new();
    #if wintermute
    bool granted;
    static bool BeginPry(Lock __instance,Lock.OnLockStateBroken __0){
        if(self.granted || !Pry(__instance))return true;
        string key=Key(__instance);
        if(string.IsNullOrEmpty(key))return true;
        if(self.world?.Connected!=true)return false;
        if(self.world.Open(key)){RestoreLock(__instance);return false;}
        self.pending[key]=(__instance,__0,self.world.Now+4);
        self.world.Ask(key);
        return false;
    }
    #endif
    void Grant(string key){
        if(smoke)return;
        if(!pending.Remove(key,out var p)||!p.obj||world.Now>p.expires){world.Cancel(key);return;}
#if wintermute
        try{
            granted=true;
            p.obj.ForceLockBegin((Lock.OnLockStateBroken)p.cb);
        }finally{granted=false;}
#else
        world.Complete(key,p.obj.m_CompanionLockGuid);
#endif
    }
    void Deny(string key){pending.Remove(key);Log("Lock is busy");}
    static void CancelPry(Lock __instance){
        var key=Key(__instance);
        if(!string.IsNullOrEmpty(key))self.world?.Cancel(key);
    }
    static void EndPry(Lock __instance,bool __0,bool __1){
        if(!Pry(__instance))return;
        if(__0 && !__1 && !__instance.IsLocked())self.world.Complete(Key(__instance),__instance.m_CompanionLockGuid);
        else CancelPry(__instance);
    }
    static void EndFive(Lock __instance,bool __0){
        if(!__0 || !Pry(__instance)||__instance.IsLocked())return;
        string k=Key(__instance);
        if(string.IsNullOrEmpty(k))return;
        self.pending[k]=(__instance,null,self.world.Now+4);
        self.world.Ask(k);
    }
    public override void OnSceneWasInitialized(int buildIndex,string sceneName){
        if(!started)return;
        Log("Scene "+sceneName);
#if wintermute
        if(objectScene!=null&&objectScene==UnityEngine.SceneManagement.SceneManager.GetActiveScene().name&&sceneName!=objectScene)return;
        ClearDoors();ResetObjects();timelines.Clear();
#endif
        if(sceneName=="Hangar")opening=false;
        showAfter=world.Now+2;
        bodies.Hide();
    }
    public override void OnUpdate(){
#if wintermute
        if(choosing){FrontUpdate();return;}
#endif
        if(!started)return;
        try{
            if(smoke&&File.Exists("stop.txt")){net.Dispose();Environment.Exit(0);}
            if(!Application.runInBackground)Application.runInBackground=true;
#if wintermute
            bodies.ResetLook();
#endif
            world.Poll();
#if wintermute
            if(SessionEnded())return;
            if(requested&&opening&&(BrightnessCalibration.IsShowing() || InterfaceManager.IsBrightnessCalibrationActive()))
                FinishCalibration();
            if(requested&&!released){
                WaitForIntro();
                if(resumeId!=null&&!released)return;
            }
#endif
            if(!loaded){
                loaded=true;
                Log("First frame after setup");
                if(smoke){
                    bodies.Probe();

                    var obj=new GameObject("WM test door");
                    obj.SetActive(false);
                    UObject.DontDestroyOnLoad(obj);
                    var guid=obj.AddComponent<ObjectGuid>();
                    guid.m_Guid=DoorId;
                    var tool=new GameObject("GEAR_Prybar");
                    tool.SetActive(false);
                    UObject.DontDestroyOnLoad(tool);
                    fixture=obj.AddComponent<Lock>();
                    fixture.m_GearPrefabToForceLock=tool.AddComponent<GearItem>();
                    fixture.m_LockState=LockState.Locked;
                    fixture.m_LockStateRolled=true;
                    Log("Fixture id "+Key(fixture)+" locked="+fixture.IsLocked());
                    if(string.IsNullOrEmpty(Key(fixture)))throw new Exception("No lock guid");
                }
            }
            if(smoke){
                if(File.Exists("stop.txt")){net.Dispose();Environment.Exit(0);}
                if(world.Connected && world.Others.Count>=int.Parse(Env("PEERS"))){
                    if(!verified){
                        verified=true;
                        Log("Testing lock "+Key(fixture)+" on "+world.Id);
                        if(!PersistentDataPath.m_Path.StartsWith(saves,StringComparison.OrdinalIgnoreCase))
                            throw new Exception("Unexpected game save path");
                        if(world.Host && !world.Open(Key(fixture))){
                            world.Granted+=k=>{if(k==Key(fixture))world.Complete(k,"");};
                            #if wintermute
                            fixture.ForceLockBegin(null);
#else
                            world.Ask(Key(fixture));
#endif
                        }
                    }
                    if(!world.Open(Key(fixture))){world.Move(new Pose("test",0,0,0,0,true,false,++ticks));return;}
                    if(fixture.IsLocked())throw new Exception("Lock override failed");
                    if(Env("STORY")=="1" && !StoryProbe())return;
                    if(!File.Exists("ready.txt")){Log("SMOKE READY "+world.Id);File.WriteAllText("ready.txt",world.Id.ToString());}
                    if(File.Exists("stop.txt")){net.Dispose();Environment.Exit(0);}
                }
                if(Env("STORY")=="1"&&File.Exists("ready.txt"))return;
                if(world.Now>=next){
                    next=world.Now+0.1;
                    world.Move(new Pose("test",0,0,0,0,true,false,++ticks));
                }
                return;
            }
#if wintermute
            if(!requested){StartParty();return;}
#endif
            Frame();
        }catch(Exception e){Fatal(e);}
    }
    #if episode5
    bool StoryProbe()=>throw new NotSupportedException("Episode One requires the wintermute build");
#else
    readonly HashSet<int> shirtSeen=new(),sweaterSeen=new();
    GearItem sweater;
    int outfitStep;
    double outfitDeadline;
    bool ProbeClothing(){
        if(PartySize==1||outfitStep==3||restoredAt!=0)return true;
        if(outfitDeadline==0)outfitDeadline=world.Now+60;
        if(world.Now>outfitDeadline)throw new Exception("No confirmed clothing change");
        if(world.Host){
            var pm=GameManager.GetPlayerManagerComponent();
            if(outfitStep==0){
                sweater=pm.GetClothingInSlot(ClothingRegion.Chest,(ClothingLayer)1);
                if(!sweater)throw new Exception("No starting sweater");
                pm.TakeOffClothingItem(sweater);outfitStep=1;
            }else if(outfitStep==1 && shirtSeen.Count==PartySize-1){
                pm.PutOnClothingItem(sweater,(ClothingLayer)1);outfitStep=2;
            }else if(outfitStep==2 && sweaterSeen.Count==PartySize-1){
                Log("PASS other players saw shirt then sweater");outfitStep=3;
            }
        }else if(outfitStep==0&&bodies.Shows(0,"GEAR_WillShirtStart")){
            world.Signal("shirt");outfitStep=1;
        }else if(outfitStep==1&&bodies.Shows(0,"GEAR_WillSweaterStart")){
            world.Signal("sweater");outfitStep=3;
        }
        return outfitStep==3;
    }
    double menuSince,probeLog;
    bool requested,saved,fastForward,tryDeath;
    double restoredAt;
    double saveAt;
    bool StoryProbe(){
        if(!requested){StartParty();return false;}
        if(resumeId!=null){
            Frame();
            if(trial>=6&&Env("GRAPHTEST")=="1")return ProbeTransition();
            if(!released||!SceneReady()||world.Now<showAfter+3)return false;
            if(SaveGameSystem.GetCurrentSaveName()!="story1")throw new InvalidDataException("Resume slot");
            int tools=GameManager.GetInventoryComponent().NumGearInInventory("GEAR_Prybar");
            if(world.Others.Keys.Any(id=>!bodies.Dressed(id)))return false;
            if(tools!=(world.Host?1:0))Log("Current inventory prybar="+GameManager.GetInventoryComponent().Serialize().Contains("Prybar"));
            if(tools!=(world.Host?1:0))throw new InvalidDataException("Resume inventory "+tools+" host="+world.Host);
            if(Env("TEAMTEST")=="1")return ProbeObjects()&&ProbeTeam();
            if(Env("OBJECTTEST")=="1"&&(!ProbeObjects()||!ProbeGate()))return false;
            if(!File.Exists("ready.txt"))Log("PASS resumed "+resumeId+" prybar="+tools);
            return true;
        }
        Frame();
        if(tryDeath && down.ContainsKey(0) && world.Now-saveAt>6){Log("Test give up");RequestAid("giveup",0);}
        if(released && !fastForward && Clock-releaseAt>3000 && MoviePlayer.IsPlaying() && MoviePlayer.GetCurrentMovieDurationSeconds()>120){
            fastForward=true;Log("Test only: seek near end of opening title");MoviePlayer.m_Player.time=119;
        }
        if(world.Now>probeLog){
            probeLog=world.Now+3;
            if(opening && SceneReady() && CinematicManager.s_IsCutsceneActive &&
                (BrightnessCalibration.IsShowing() || InterfaceManager.IsBrightnessCalibrationActive()))
                throw new InvalidOperationException("Brightness calibration leaked into the opening cinematic");
            Log("Movie="+MoviePlayer.IsPlaying()+" duration="+MoviePlayer.GetCurrentMovieDurationSeconds());
            Log("Story probe "+UnityEngine.SceneManagement.SceneManager.GetActiveScene().name+
                " slot="+SaveGameSystem.GetCurrentSaveName()+" story="+GameManager.IsStoryMode()+" menu="+GameManager.IsMainMenuActive()+" ready="+SceneReady()+" cinematic="+CinematicManager.s_IsCutsceneActive+" mode="+(GameManager.GetPlayerManagerComponent()?GameManager.GetPlayerManagerComponent().GetControlMode().ToString():"none"));
        }
        if(opening || !SceneReady() || string.IsNullOrEmpty(SaveGameSystem.GetCurrentSaveName()) ||
            InSequence(GameManager.GetPlayerManagerComponent()) || world.Now<showAfter+3)return false;
        if(!saved){
            saved=true;
            var t=GameManager.GetPlayerTransform();
            if(world.Host)GameManager.GetPlayerManagerComponent().InstantiateItemInPlayerInventory("GEAR_Prybar",false);
            Log("Test prybar count before save "+GameManager.GetInventoryComponent().NumGearInInventory("GEAR_Prybar"));
            Log("Free movement at "+t.position+" peers="+world.Others.Count+" distance="+string.Join(",",world.Others.Values.Select(p=>Vector3.Distance(t.position,new Vector3(p.X,p.Y,p.Z)))));
            saveAt=world.Now;return false;
        }
        if(world.Now<saveAt+4 || SaveGameSystem.IsAsyncSavePending(SaveGameSystem.GetCurrentSaveName()))return false;
        if(checkpoints.Current==null)return false;
        if(!ProbeClothing()||world.Now-saveAt<23||!ProbeHangarDoor())return false;
        if(!tryDeath && world.Host){
            tryDeath=true;
            GameManager.GetInventoryComponent().RemoveGearFromInventory("GEAR_Prybar",1);
            if(GameManager.GetInventoryComponent().NumGearInInventory("GEAR_Prybar")!=0)throw new Exception("Test must remove prybar first");
            Log("Test removed prybar before ordinary knockdown");
            GameManager.GetConditionComponent().PlayerDeath("");
            if(!down.ContainsKey(0))throw new Exception("Knockdown hook did not fire");
        }
        if(restoredAt==0 || world.Now-restoredAt<8)return false;
        int count=GameManager.GetInventoryComponent().NumGearInInventory("GEAR_Prybar");
        if(!File.Exists("ready.txt"))Log("Prybar count after group restore "+count);
        if(count!=(world.Host?1:0))throw new Exception("Incorrect personal inventory after restore");
        return true;
    }
    #endif
    static bool SceneReady()=>GameManager.IsStoryMode() && !GameManager.IsMainMenuActive()
        && !SaveGameSystem.IsSceneRestoreInProgress() && GameManager.GetPlayerManagerComponent()
        && GameManager.GetPlayerTransform();
    static bool InSequence(PlayerManager pm){
        var mode=pm.GetControlMode();
        return MoviePlayer.IsPlaying() || CinematicManager.s_IsCutsceneActive || pm.IsTeleportPending() ||
            mode==PlayerControlMode.InFPCinematic || mode==PlayerControlMode.InConversation ||
            mode==PlayerControlMode.Locked || mode==PlayerControlMode.Dead;
    }
    static bool HideForStory(PlayerManager pm)=>MoviePlayer.IsPlaying() ||
        #if wintermute
        (CinematicManager.s_IsCutsceneActive&&(self.opening||self.timelines.Count>0)) ||
#else
        CinematicManager.s_IsCutsceneActive ||
#endif
        pm.GetControlMode()==PlayerControlMode.Dead;
    void Frame(){
        double now=world.Now;
        state=world.Connected?$"Co-op    {1+world.Others.Count} / {PartySize}"+(world.Host?"    F6 Save":""):"Waiting for connection";
        if(!world.Connected || !SceneReady()){bodies.Hide();showAfter=now+1;return;}
        var player=GameManager.GetPlayerManagerComponent();
        if(opening||HideForStory(player)){
            showAfter=now+1;
            needSpace=true;
        }
        var t=GameManager.GetPlayerTransform();
        var v=t.position;
        string scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if(needSpace && now>=showAfter && player.GetControlMode()==PlayerControlMode.Normal)
            Separate(player,t,scene);
        var pose=new Pose(scene,v.x,v.y,v.z,t.eulerAngles.y,now<showAfter,player.PlayerIsCrouched(),++ticks){Sample=now,Busy=player.GetControlMode()!=PlayerControlMode.Normal||dialogue!=null};
#if wintermute
        EpisodeFrame();HangarFrame(pose);
        var eye=GameManager.GetMainCamera();
        if(eye)pose.Pitch=Mathf.Clamp(Mathf.DeltaAngle(0,eye.transform.eulerAngles.x),-85,85);
#endif
        if(now>=next){next=now+0.05;world.Move(pose);}
#if wintermute
        if(!opening){
            DoorFrame(pose);
            ObjectFrame(pose);TeamFrame();
            if(now>=nextOutfit && !pose.Hidden){
                nextOutfit=now+0.25;
                world.Wear(Wardrobe.Capture(player));
            }
        }
#endif
        RescueFrame(pose);
        if(down.Count==0)StoryFrame(pose);
        if(!pose.Hidden)QuestFrame();
        CheckpointFrame(pose);
        bodies.Frame(world,pose);
    }
    public override void OnLateUpdate(){
#if wintermute
        if(started)bodies.Look(world);
#endif
        if(started && (!SceneReady() || HideForStory(GameManager.GetPlayerManagerComponent())))bodies.Hide();
    }
    public override void OnGUI(){
        #if wintermute
        if(hostGone){
            GUI.depth=-10000;
            var rect=new Rect(0,0,Screen.width,Screen.height);
            GUI.color=Color.black;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=Color.white;
            GUI.Box(new Rect(Screen.width/2-210,Screen.height/2-34,420,68),"Host disconnected. Closing co-op.\nResume from your last group checkpoint.");
            return;
        }
        if(choosing){DrawFront();return;}
        if(started&&released){
            DrawVote();DrawTransition();DrawTeam();
            if(teamNoticeUntil>world.Now&&!MoviePlayer.IsPlaying()&&barriers.Count==0&&vote==null)
                GUI.Box(new Rect(15,55,395,32),teamNotice);
        }
        if(self!=null && started && (!requested||!released)){
            if(!smoke || Env("STORY")=="1")DrawLobby();
            return;
        }
#endif
        if(self!=null&&!smoke && (!opening||GameManager.IsMainMenuActive()) && dialogue==null && !MoviePlayer.IsPlaying() && !CinematicManager.s_IsCutsceneActive)GUI.Box(new Rect(15,15,330,32),state);
    }
    public override void OnApplicationQuit(){
        try{
            if(world?.Host==true&&world.Connected){world.Signal("ended");world.Poll();}
        }finally{net?.Dispose();}
    }
}
