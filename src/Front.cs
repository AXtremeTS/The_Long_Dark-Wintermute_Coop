#if wintermute
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Net;
using Il2Cpp;
using UnityEngine;

namespace WintermuteCoop;

public sealed partial class Mod {
    enum Page { Home, New, Join, Load, Host }
    Page page;
    List<Checkpoints.Slot> records;
    Checkpoints.Slot selected;
    string nick="Survivor",invite="",notice="",localIp;
    int size=2,first;
    bool frontReady,enterRoom;
    Font gameFont;
    static bool DefaultLanAddress(string value){
        if(!IPAddress.TryParse(value,out var ip))return false;
        var b=ip.GetAddressBytes();
        return b.Length==4&&(b[0]==10||b[0]==127||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31);
    }
    static string LanAddress(){
        try{
            return Dns.GetHostAddresses(Dns.GetHostName()).Select(a=>a.ToString()).FirstOrDefault(a=>DefaultLanAddress(a)&&!a.StartsWith("127."))??"127.0.0.1";
        }catch{return "127.0.0.1";}
    }
    void BindMenu(){
        var main=InterfaceManager.GetPanel<Panel_MainMenu>();
        if(!main)return;
        if(!gameFont){
            foreach(var label in main.GetComponentsInChildren<UILabel>(true))
                if(label.trueTypeFont){gameFont=label.trueTypeFont;break;}
        }
        if(main.m_MainWindow && main.m_MainWindow.activeSelf)main.m_MainWindow.SetActive(false);
        if(main.m_MainPanel)main.m_MainPanel.alpha=0;
        if(!frontReady)foreach(var c in main.GetComponentsInChildren<Collider>(true))c.enabled=false;
        frontReady=true;
    }
    void FrontUpdate(){
        if(!GameManager.IsMainMenuActive())return;
        FinishCalibration();BindMenu();
        Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        if(records==null){
            records=Checkpoints.List(Campaigns).Where(s=>s.Host||s.Scene=="Legacy save").ToList();
            localIp=LanAddress();
            Log("Co-op menu ready. Host checkpoints "+records.Count+" font "+gameFont?.name);
        }
        if(smoke&&!enterRoom&&net==null){
            var checkpoint=Env("RESUME");
            var campaign=Env("CAMPAIGN");
            nick=Env("PLAYER");size=PartySize;
            localIp=Env("ADDRESS");
            if(Env("SEAT")=="0"){
                if(string.IsNullOrEmpty(checkpoint))page=Page.New;
                else ChooseSave(records.Single(s=>s.Campaign==campaign&&s.Id==checkpoint));
            }else{
                page=Page.Join;invite=localIp+"|"+size+"|"+campaign+(string.IsNullOrEmpty(checkpoint)?"":"|"+checkpoint);
            }
            enterRoom=true;
        }
        if(!enterRoom)return;
        enterRoom=false;
        try{
            var clean=Clean(nick).Trim();
            if(clean.Length==0)throw new InvalidDataException("Enter your player name.");
            bool host=page!=Page.Join;
            string id=selected?.Campaign??(smoke?Env("CAMPAIGN"):Guid.NewGuid().ToString("N"));
            string checkpoint=selected?.Id;
            string ip=localIp.Trim();
            if(host){
                if(!Session.ValidAddress(ip))throw new InvalidDataException("Enter your LAN or VPN IPv4 address without a port.");
                localIp=ip;
            }else{
                var parts=invite.Trim().Split('|');
                if(parts.Length<3 || parts.Length>4 || !Session.ValidAddress(parts[0]) ||
                   !int.TryParse(parts[1],out size)||size<2||size>3||
                   !Guid.TryParseExact(parts[2],"N",out _)||
                   parts.Length==4&&!Guid.TryParseExact(parts[3],"N",out _))
                    throw new InvalidDataException("Paste the complete room code from your host.");
                ip=parts[0];id=parts[2];checkpoint=parts.Length==4?parts[3]:null;
                if(checkpoint==null&&Directory.Exists(Path.Combine(Campaigns,id)))
                    throw new InvalidDataException("This campaign exists. Ask the host to use Resume.");
            }
            StartSession(host,ip,clean,id,checkpoint,size);
            notice="";
        }catch(Exception ex){
            Log("Unable to enter room "+ex);
            if(smoke)Environment.Exit(1);
            notice=ex.Message;
            if(net!=null){net.Dispose();notice="Room unavailable. Close the game and retry."; }
        }
    }
    string RoomCode=>address+"|"+PartySize+"|"+campaignId+(resumeId==null?"":"|"+resumeId);
    void ChooseSave(Checkpoints.Slot slot){
        selected=slot;size=slot.Count;page=Page.Host;notice="";
    }
    float scale,left,top;
    GUIStyle normal,plain;
    Color oldColor;
    int oldDepth;
    static readonly Color ice=new(0.65f,0.86f,0.94f);
    Rect Box(float x,float y,float w,float h)=>new(left+x*scale,top+y*scale,w*scale,h*scale);
    void Fill(Rect r,Color c){GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;}
    void Text(float x,float y,string text,int points=19,float width=410,bool accent=false){
        normal.fontSize=(int)(points*scale);normal.normal.textColor=accent?ice:Color.white;
        GUI.Label(Box(x,y,width,points+12),text,normal);
    }
    bool Button(float x,float y,float width,string text,bool enabled=true){
        var rect=Box(x,y,width,39);
        bool over=enabled&&rect.Contains(Event.current.mousePosition);
        if(over)Fill(rect,new Color(.85f,.93f,1,.95f));
        normal.normal.textColor=over?Color.black:enabled?Color.white:new Color(.45f,.5f,.53f);
        normal.fontSize=(int)(21*scale);
        GUI.Label(Box(x+10,y,width-10,39),text,normal);
        return enabled&&GUI.Button(rect,"",plain);
    }
    string Paste(string original){
        try{return GUIUtility.systemCopyBuffer??original;}
        catch(Exception){notice="Clipboard unavailable. Type the value instead.";return original;}
    }
    int focus;
    bool replace;
    string Field(float y,string value,int max){
        Fill(Box(0,y,400,37),new Color(0,0,0,.5f));
        Fill(Box(0,y+36,400,1),ice);
        // This game's IL2CPP build strips GUI.DoTextField. Use Unity's
        // keyboard events and draw the text with the installed menu font.
        int id=(int)y;
        if(GUI.Button(Box(0,y,400,37),"",plain)){focus=id;replace=true;}
        var e=Event.current;
        if(focus==id && e.type==EventType.KeyDown){
            if(e.control&&e.keyCode==KeyCode.V){value=Paste(value);replace=false;}
            else if(e.control&&e.keyCode==KeyCode.A)replace=true;
            else if(e.keyCode==KeyCode.Backspace){
                value=replace||value.Length==0?"":value[..^1];replace=false;
            }else if(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.Escape)focus=0;
            else if(!char.IsControl(e.character)){
                if(replace)value="";
                replace=false;
                if(value.Length<max)value+=e.character;
            }
            e.Use();
        }
        if(value.Length>max)value=value.Substring(0,max);
        if(focus==id&&replace)Fill(Box(0,y,400,37),new Color(.25f,.52f,.68f,.5f));
        Text(8,y+3,(value.Length>40?"..."+value[^37..]:value)+(focus==id&&Clock%1000<500?"|":""),18,385);
        return value;
    }
    void BeginMenu(string title,bool black=false){
        oldColor=GUI.color;oldDepth=GUI.depth;GUI.depth=-10000;
        scale=Math.Min(Screen.width/790f,Screen.height/530f);
        left=Mathf.Max(30*scale,Screen.width*.09f);top=(Screen.height-470*scale)/2;
        Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.015f,.035f,.06f,black?1:.42f));
        if(!black){
            float end=Mathf.Round(left+416*scale);
            Fill(new Rect(0,0,end,Screen.height),new Color(.026f,.062f,.088f,1));
            for(int i=0;i<80;i++){
                float a=Mathf.Round(i*1.75f*scale),b=Mathf.Round((i+1)*1.75f*scale);
                if(b>a)Fill(new Rect(end+a,0,b-a,Screen.height),new Color(.026f,.062f,.088f,Mathf.SmoothStep(1,0,i/80f)));
            }
        }
        normal=new GUIStyle{alignment=TextAnchor.MiddleLeft,richText=false,clipping=TextClipping.Clip};
        if(gameFont)normal.font=gameFont;
        plain=new GUIStyle();
        Text(0,2,"WINTERMUTE     /     CO-OP",17,400,true);
        Text(0,31,title,37);
        Fill(Box(0,87,400,1),new Color(.8f,.87f,.9f,.6f));
    }
    void EndMenu(){
        GUI.color=oldColor;GUI.depth=oldDepth;
    }
    void DrawFront(){
        if(!frontReady||records==null)return;
        BeginMenu(page switch{Page.Home=>"EPISODE ONE",Page.Load=>"LOAD GAME",Page.Join=>"JOIN GAME",Page.Host=>"RESUME GAME",_=>"NEW GAME"});
        if(page==Page.Home){
            if(Button(0,117,399,"RESUME",records.Count>0))ChooseSave(records[0]);
            if(Button(0,161,399,"HOST NEW GAME")){selected=null;size=2;page=Page.New;}
            if(Button(0,205,399,"LOAD GAME")){first=0;page=Page.Load;}
            if(Button(0,249,399,"JOIN GAME")){selected=null;page=Page.Join;}
            if(Button(0,330,399,"QUIT"))Application.Quit();
            Text(0,432,"LAN OR VPN     /     2–3 PLAYERS     /     0.3.1",14,410,true);
        }else if(page==Page.Load){
            if(records.Count==0)Text(0,127,"No committed host saves on this PC.",17);
            for(int i=0;i<6&&i+first<records.Count;i++){
                var slot=records[i+first];
                string date=slot.Time.ToLocalTime().ToString("dd MMM  HH:mm:ss");
                if(Button(0,101+i*41,400,date+"   "+slot.Scene+"   "+slot.Campaign.Substring(0,5)))ChooseSave(slot);
            }
            if(Button(0,354,190,"PREVIOUS",first>0))first-=6;
            if(Button(203,354,195,"NEXT",first+6<records.Count))first+=6;
        }else{
            Text(0,96,"PLAYER NAME",15,400,true);
            nick=Field(123,nick,22);
            if(page==Page.Join){
                Text(0,195,"ROOM CODE",15,400,true);
                invite=Field(225,invite,110);
                if(Button(0,266,399,"PASTE CODE"))invite=Paste(invite);
            }else{
                Text(0,166,selected==null?"GROUP SIZE":selected.Scene+"   /   "+selected.Time.ToLocalTime().ToString("dd MMM yyyy  HH:mm"),16,400,true);
                if(Button(0,193,398,size+" PLAYERS"+(selected==null?"     >":""),selected==null||selected.Scene=="Legacy save"))size=size==2?3:2;
                Text(0,238,"HOST IP    /    LAN OR VPN",15,400,true);
                localIp=Field(265,localIp,40);
            }
            if(Button(0,315,398,page==Page.Join?"JOIN":"HOST GAME",net==null))enterRoom=true;
            if(notice!="")Text(0,369,notice,14,600,true);
        }
        if(page!=Page.Home&&Button(0,422,180,"BACK")){page=Page.Home;notice="";focus=0;}
        EndMenu();
    }
}
#endif
