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
    void InstallLobby(){
        world.Story+=LobbyMessage;
        world.Departed+=id=>{
            readyPlayers.Remove(id);roster.Remove(id);prepared.Remove(id);
            if(launch&&!released)FailLobby("Player disconnected. Restart the room.");
            if(!launch&&!world.Host && id==0){localReady=false;bestRtt=long.MaxValue;roster.Clear();readyPlayers.Clear();}
        };
        Patch(typeof(MoviePlayer),"Update",nameof(HoldIntro),null);
        Patch(typeof(MoviePlayer),"CheckForInterrupt",nameof(ProtectIntro),null);
        Patch(typeof(GameManager),"PauseWhenFocusLost",nameof(KeepSessionRunning),null);
        Patch(typeof(Panel_MainMenu),"Update",nameof(MenuInput),null);
    }
    static bool KeepSessionRunning(bool __0)=>!__0 || self?.started!=true || self.world?.Connected!=true;
    static bool MenuInput()=>self.launch || !self.started || self.menuSince==0 || self.smoke && Env("STORY")!="1";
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
        roster.Clear();roster[0]=Env("PLAYER");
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
                if(world.Now>=retryAt){net.Join(Env("ADDRESS"),int.Parse(Env("PORT")));retryAt=world.Now+15;}
            }
            return;
        }
        retryAt=0;
        if(!GameManager.IsMainMenuActive())return;
        FinishCalibration();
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
        menu.OnNewEpisode("Wintermute Co-op Lab");
    }
    void WaitForIntro(){
        if(failure!=null)return;
        if(!world.Connected || world.Now-waitingSince>120){FailLobby("Loading timed out. Restart the room.");return;}
        if(!videoReady && Clock-lastTrace>2000){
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
            released=true;
            Log("Intro released at host clock "+(Clock+offset)+" ms, target "+(releaseAt+offset));
        }
    }
    void DrawLobby(){
        if(!smoke && !launch){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        int depth=GUI.depth;GUI.depth=-10000;
        var original=GUI.color;
        GUI.color=Color.black;
        GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
        GUI.color=Color.white;
        float w=Math.Min(Screen.width-20,540), x=(Screen.width-w)/2, y=Math.Max(4,(Screen.height-370)/2);
        var style=new GUIStyle(GUI.skin.label){fontSize=17,alignment=TextAnchor.MiddleCenter,richText=false};
        void Label(float dy,string text,int size=17){
            style.fontSize=size;GUI.Label(new Rect(x,y+dy,w,37),text,style);
        }
        Label(0,"WINTERMUTE   /   EPISODE ONE",22);
        if(failure!=null){Label(135,failure);if(GUI.Button(new Rect(x+100,y+210,w-200,42),"Exit"))Application.Quit();}
        else if(launch){
            int n=world.Host?prepared.Count:loadCount;
            Label(132,releaseAt>0?"Starting together...":"Loading   "+n+" / "+PartySize);
            Label(175,videoReady?"Waiting for the group":"Preparing the opening movie",14);
        }else{
            Label(45,(world.Host?"HOST":"GUEST")+"    /    "+roster.Count+" of "+PartySize+" players",15);
            int i=0;
            foreach(var pair in roster.OrderBy(p=>p.Key)){
                Label(94+i++*37,Clean(pair.Value)+(pair.Key==world.Id?" (you)":"")+
                    (pair.Key==0?"   Host":"")+"     "+(readyPlayers.Contains(pair.Key)?"Ready":"Waiting"));
            }
            if(!world.Connected)Label(128,"Waiting for connection...");
            var enabled=GUI.enabled;
            GUI.enabled=world.Connected && menuSince>0 && world.Now-menuSince>=4 && (world.Host||bestRtt<long.MaxValue);
            if(GUI.Button(new Rect(x+28,y+232,w/2-36,48),localReady?"Unready":"Ready"))ToggleReady();
            GUI.enabled=CanStart;
            if(GUI.Button(new Rect(x+w/2+8,y+232,w/2-36,48),world.Host?"Start game":"Host starts"))startClicked=true;
            GUI.enabled=enabled;
            Label(285,"Everyone must be ready before the host can start.",14);
            if(GUI.Button(new Rect(x+w/2-72,y+330,144,30),"Leave room"))Application.Quit();
        }
        GUI.color=original;GUI.depth=depth;
    }
}
#endif
