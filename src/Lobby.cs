#if wintermute
using System;
using System.Linq;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;
namespace WintermuteCoop;

public sealed partial class Mod {
    readonly HashSet<int> readyPlayers=new(), prepared=new();
    readonly Dictionary<int,string> roster=new();
    bool launch, released, videoReady, localReady, startClicked;
    double retryAt,videoSince;
    long lastTrace,releaseAt, offset, bestRtt=long.MaxValue, lastPing;
    string failure;
    double waitingSince, smokeReadyAt;
    int loadCount;
    long Clock=>Environment.TickCount64;
    bool CanStart=>world.Host && !launch && world.Connected && world.GuestCount+1==PartySize &&
        readyPlayers.Count==PartySize && roster.Keys.All(readyPlayers.Contains) &&
        world.Others.Count(p=>p.Value.Scene=="menu" && world.Now-world.LastSeen[p.Key]<2)==PartySize-1;
    bool hostGone;
    double heartbeat,quitAt;
    bool SessionEnded(){
        if(!launch)return false;
        if(world.Host){
            if(world.Now>=heartbeat){world.Signal("alive");heartbeat=world.Now+1;}
            return false;
        }
        if(heartbeat==0)heartbeat=world.Now;
        if(!hostGone&&world.Connected&&world.Now-heartbeat<20)return false;
        hostGone=true;
        if(quitAt==0){
            quitAt=world.Now+3;Log("Host disconnected. Ending co-op session.");
            bodies.Hide();ClearVotes();saving=null;
        }
        Time.timeScale=0;
        if(world.Now>=quitAt)Application.Quit();
        return true;
    }
    void InstallLobby(){
        world.Story+=LobbyMessage;
        world.Departed+=id=>{
            readyPlayers.Remove(id);roster.Remove(id);prepared.Remove(id);
            if(launch&&!world.Host&&id==0)hostGone=true;
            if(launch&&!released)FailLobby("Player disconnected. Restart the room.");
            if(!launch&&!world.Host && id==0){localReady=false;bestRtt=long.MaxValue;roster.Clear();readyPlayers.Clear();}
        };
        Patch(typeof(MoviePlayer),"Update",nameof(HoldIntro),null);
        Patch(typeof(MoviePlayer),"CheckForInterrupt",nameof(ProtectIntro),null);
        Patch(typeof(GameManager),"PauseWhenFocusLost",nameof(KeepSessionRunning),null);
    }
    static bool KeepSessionRunning(bool __0)=>!__0 || self?.started!=true || self.world?.Connected!=true;
    static bool MenuInput(Panel_MainMenu __instance)=>self.launch || (!self.choosing&&!self.started) ||
        !__instance.HasFadedIn() || self.smoke && Env("STORY")!="1";
    static bool ProtectIntro()=>!self.started || !self.opening || !self.requested;
    static bool HoldIntro(MoviePlayer __instance){
        if(!self.started || !self.requested || self.released)return true;
        var video=MoviePlayer.m_Player;
        if(!video || MoviePlayer.m_State!=MoviePlayer.State.Preparing)return true;
        if(!video.isPrepared)return false;
        if(!self.videoReady){
            self.videoReady=true;
            self.Log("Intro buffered locally "+MoviePlayer.m_Filename);
        }
        return false;
    }
    void FailLobby(string reason){
        if(failure!=null)return;
        failure=reason;Log(reason);
        if(world.Host)world.Signal("cancelStart");
    }
    void LobbyMessage(int peer,Packet p){
        if(!world.Host&&peer==0){
            heartbeat=world.Now;
            if(p.Kind=="story:ended")hostGone=true;
        }
        if(released)return;
        if(world.Host){
            switch(p.Kind){
                case "story:decline" when launch:FailLobby("Ready changed. Restart the room.");break;
                case "story:ready" when !launch:
                    if(p.Key=="1")readyPlayers.Add(peer);else readyPlayers.Remove(peer);
                    PublishRoster();break;
                case "story:ping":
                    world.Signal("pong",peer+"/"+p.Key,Clock.ToString());break;
                case "story:buffered" when launch:
                    prepared.Add(peer);world.Signal("progress",prepared.Count.ToString());break;
            }
            return;
        }
        if(peer!=0)return;
        switch(p.Kind){
            case "story:roster" when !launch:
                roster.Clear();readyPlayers.Clear();
                foreach(string entry in p.Key.Split(';')){
                    string[] f=entry.Split('/');
                    if(f.Length!=3||!int.TryParse(f[0],out int id))continue;
                    roster[id]=f[2];if(f[1]=="1")readyPlayers.Add(id);
                }
                break;
            case "story:pong":
                var fields=p.Key.Split('/');
                if(fields.Length==2 && fields[0]==world.Id.ToString() && long.TryParse(fields[1],out long sent) &&
                   long.TryParse(p.Other,out long server)){
                    long now=Clock;
                    if(now>=sent && now-sent<bestRtt){
                        bestRtt=now-sent;offset=server-sent-bestRtt/2;
                    }
                }
                break;
            case "story:begin":
                if(!localReady){world.Signal("decline");FailLobby("Ready changed. Restart the room.");}
                else launch=true;
                break;
            case "story:progress":int.TryParse(p.Key,out loadCount);break;
            case "story:play" when launch && videoReady && releaseAt==0:
                if(long.TryParse(p.Key,out long at))releaseAt=at-offset;
                break;
            case "story:cancelStart":FailLobby("Host cancelled. Restart the room.");break;
        }
    }
    void PublishRoster(){
        roster.Clear();roster[0]=playerName;
        foreach(var pair in world.Names)roster[pair.Key]=pair.Value;
        world.Signal("roster",string.Join(";",roster.Select(p=>p.Key+"/"+(readyPlayers.Contains(p.Key)?"1":"0")+"/"+Clean(p.Value))));
    }
    static string Clean(string s)=>new string((s??"Player").Where(c=>char.IsLetterOrDigit(c)||c==' '||c=='-').Take(22).ToArray());
    void ToggleReady(){
        if(launch || !world.Connected || menuSince==0 || world.Now-menuSince<4)return;
        localReady=!localReady;
        if(world.Host){
            if(localReady)readyPlayers.Add(0);else readyPlayers.Remove(0);
            PublishRoster();
        }else world.Signal("ready",localReady?"1":"0");
        Log("Ready toggle "+world.Id+" "+localReady);
    }
    // A fresh isolated profile starts in the day/night comparison. The lobby
    // covers that panel, so the player cannot dismiss it before OnNewEpisode.
    void FinishCalibration(){
        var options=InterfaceManager.GetPanel<Panel_OptionsMenu>();
        if(!options)return;
        if(options.m_State!=null && !options.m_State.m_DoneBrightnessAdjustment)
            options.m_State.m_DoneBrightnessAdjustment=true;
        if(options.m_IsShowingBrightnessCalibration || InterfaceManager.IsBrightnessCalibrationActive()){
            options.ToggleGameCameraForBrightness(false);
            options.m_IsShowingBrightnessCalibration=false;
            options.Enable(false);
            Log("Closed first-run brightness panel");
        }
        if(BrightnessCalibration.IsShowing())BrightnessCalibration.Show(false);
    }
    void StartParty(){
        if(failure!=null)return;
        if(!world.Connected){
            if(!world.Host && !net.Connected){
                if(retryAt==0)retryAt=world.Now+15;
                if(world.Now>=retryAt){net.Join(address,int.Parse(Env("PORT")));retryAt=world.Now+15;}
            }
            return;
        }
        retryAt=0;
        if(!GameManager.IsMainMenuActive())return;
        FinishCalibration();
        if(!smoke)BindMenu();
        if(menuSince==0)menuSince=world.Now;
        if(world.Now-menuSince<4)return;
        if(world.Now>=next){
            world.Move(new Pose("menu",0,0,0,0,true,false,++ticks));next=world.Now+0.25;
            if(world.Host)PublishRoster();
            else if(Clock-lastPing>350){lastPing=Clock;world.Signal("ping",Clock.ToString());}
        }
        if(smoke&&!localReady && (world.Host||bestRtt<long.MaxValue))ToggleReady();
        if(smoke && CanStart){
            if(smokeReadyAt==0)smokeReadyAt=world.Now;
            startClicked=world.Now-smokeReadyAt>.65;
        }
        if(world.Host && startClicked && CanStart){
            launch=true;world.Signal("begin");Log("Host started with "+readyPlayers.Count+" ready");
        }
        startClicked=false;
        if(!launch)return;
        var menu=InterfaceManager.GetPanel<Panel_Story>();
        if(!menu)return;
        requested=true;waitingSince=world.Now;
        GameManager.GetExperienceModeManagerComponent().SetExperienceModeType(ExperienceModeType.Story);
        SaveGameSystem.m_CurrentEpisode=Episode.One;
        if(resumeId==null)menu.OnNewEpisode("Wintermute Co-op Lab");
        else{
            SaveGameSlotHelper.RefreshSaveSlots(SaveSlotType.STORY,true);
            var info=SaveGameSlotHelper.GetSaveSlotInfo(SaveSlotType.STORY,"story1");
            Log("Opening shared checkpoint "+resumeId+" slot="+(info!=null));
            if(info==null||!menu.OnLoadStory(info))FailLobby("Unable to load this story save.");
        }
    }
    void WaitForIntro(){
        if(failure!=null)return;
        if(!world.Connected || world.Now-waitingSince>120){FailLobby("Loading timed out. Restart the room.");return;}
        if(smoke&&resumeId!=null&&Clock-lastTrace>2000){
            lastTrace=Clock;
            var bag=GameManager.GetInventoryComponent();
            Log("Resume scene="+UnityEngine.SceneManagement.SceneManager.GetActiveScene().name+" story="+GameManager.IsStoryMode()+" menu="+GameManager.IsMainMenuActive()+" screenReady="+SceneReady()+" slot="+SaveGameSystem.GetCurrentSaveName()+" pry="+(bag?bag.NumGearInInventory("GEAR_Prybar"):-1));
        }
        if(resumeId!=null&&!videoReady && loadedBag!=null && SceneReady() && world.Now>=showAfter &&
           !GameManager.IsMainMenuActive() && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name is not ("MainMenu" or "Empty") && SaveGameSystem.GetCurrentSaveName()=="story1"){
            try{CheckBag();}
            catch(Exception ex) when(!smoke){
                Log("Cannot restore local inventory "+ex);
                FailLobby("Inventory could not load. Try an earlier checkpoint.");
                return;
            }
            videoReady=true;opening=false;videoSince=world.Now;
            Log("Checkpoint ready "+resumeId);
        }
        if(resumeId==null&&!videoReady && Clock-lastTrace>2000){
            lastTrace=Clock;
            Log("Loading film state "+MoviePlayer.m_State+" file "+MoviePlayer.m_Filename+
                " buffered "+(MoviePlayer.m_Player && MoviePlayer.m_Player.isPrepared));
        }
        if(videoReady&&videoSince==0)videoSince=world.Now;
        // A deliberately slow guest in the integration test exercises the loading barrier.
        if(videoReady && (!smoke||world.Host||world.Now-videoSince>=3) && prepared.Add(world.Id)){
            if(!world.Host)world.Signal("buffered");
            else world.Signal("progress",prepared.Count.ToString());
        }
        if(world.Host && prepared.Count==PartySize && releaseAt==0){
            releaseAt=Clock+1500;world.Signal("play",releaseAt.ToString());
            Log("All participants buffered. Scheduled intro.");
        }
        if(videoReady && releaseAt>0 && Clock>=releaseAt){
            if(smoke && !world.Host && world.Now-videoSince<2.9 && PartySize>1)throw new InvalidOperationException("Premature movie release");
            if(resumeId!=null){
                checkpoints.Select(resumeId);showAfter=world.Now+1;needSpace=true;
            }
            released=true;
            Log("Intro released at host clock "+(Clock+offset)+" ms, target "+(releaseAt+offset));
        }
    }
    void DrawLobby(){
        if(!smoke&&(!launch||failure!=null)){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        BeginMenu(launch?(resumeId==null?"NEW GAME":"LOADING SAVE"):"EPISODE ONE",launch);
        if(failure!=null){
            Text(0,143,failure,16,630,true);
            if(Button(0,204,400,"EXIT"))Application.Quit();
        }else if(launch){
            int n=world.Host?prepared.Count:loadCount;
            Text(0,144,releaseAt>0?"STARTING TOGETHER":"LOADING    "+n+" / "+PartySize,25);
            Text(0,193,videoReady?"Waiting for players":resumeId!=null?"Restoring your character":"Preparing the opening movie",17,400,true);
        }else{
            Text(0,105,(world.Host?"HOST":"GUEST")+"    /    "+roster.Count+" OF "+PartySize+" PLAYERS",16,400,true);
            int i=0;
            foreach(var pair in roster.OrderBy(p=>p.Key)){
                int row=145+i++*35;
                Text(0,row,Clean(pair.Value)+(pair.Key==world.Id?"  (you)":""),18,235);
                Text(247,row,readyPlayers.Contains(pair.Key)?"READY":"WAITING",16,150,true);
            }
            if(!world.Connected)Text(0,157,"Connecting to the host...",19);
            if(world.Host){
                if(Button(0,251,390,"COPY ROOM CODE")){
                    try{GUIUtility.systemCopyBuffer=RoomCode;notice="Room code copied";}
                    catch(Exception){notice="Clipboard unavailable";}
                }
                Text(0,290,address+"|"+PartySize+"|"+campaignId,14,410,true);
                Text(0,309,resumeId==null?(notice==""?"Share the code privately":notice):"|"+resumeId,14,410,true);
                if(resumeId!=null&&notice!="")Text(0,387,notice,14,400,true);
            }
            bool canReady=world.Connected&&menuSince>0&&world.Now-menuSince>=4&&(world.Host||bestRtt<long.MaxValue);
            if(Button(0,342,160,localReady?"UNREADY":"READY",canReady))ToggleReady();
            if(world.Host&&Button(163,342,230,resumeId==null?"START GAME":"LOAD SAVE",CanStart))startClicked=true;
            if(!world.Host)Text(163,345,"Host starts the game",15,240,true);
            if(Button(0,421,400,"QUIT"))Application.Quit();
        }
        EndMenu();
    }
}
#endif
