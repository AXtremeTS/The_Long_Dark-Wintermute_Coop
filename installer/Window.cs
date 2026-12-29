using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Threading.Tasks;
using Microsoft.Win32;
[assembly:AssemblyTitle("WINTERMUTE Co-op Setup")]
[assembly:AssemblyProduct("WINTERMUTE Co-op Lab")]
[assembly:AssemblyVersion("0.2.2.0")]
[assembly:AssemblyCompany("AXtremeTS")]
namespace WintermuteSetup {
internal sealed class Window:Form {
    readonly Color ink=Color.FromArgb(16,30,41), panel=Color.FromArgb(35,55,68), ice=Color.FromArgb(157,222,223);
    TextBox folder,player,code;
    ComboBox count;
    Label status;
    Button primary;
    string game;
    readonly Guid room=Guid.NewGuid();
    [STAThread] static int Main(string[] args){
        try{
            if(args.Length==2 && args[0]=="--test-install"){
                string path=Path.GetFullPath(args[1]);
                Install.Run(path,Console.WriteLine);
                var launch=new System.Diagnostics.ProcessStartInfo(Path.Combine(path,LauncherIcon.Filename),"--test-launcher"){
                    UseShellExecute=false,WorkingDirectory=Path.GetTempPath(),CreateNoWindow=true
                };
                using(var p=System.Diagnostics.Process.Start(launch)){
                    if(!p.WaitForExit(30000)){p.Kill();return 6;}
                    if(p.ExitCode!=0)return 5;
                }
                var client=Install.Client(path);
                foreach(string marker in new[]{"ready.txt","stop.txt"}){
                    string file=Path.Combine(client,marker);
                    if(File.Exists(file))File.Delete(file);
                }
                using(var p=Install.Start(path,true,"127.0.0.1",1,Guid.NewGuid(),"Probe",true)){
                    for(int i=0;i<300;i++){
                        if(p.WaitForExit(1000))return 2;
                        if(!File.Exists(Path.Combine(client,"ready.txt")))continue;
                        File.WriteAllText(Path.Combine(client,"stop.txt"),"stop");
                        if(!p.WaitForExit(8000)){p.Kill();return 3;}
                        return p.ExitCode;
                    }
                    p.Kill();return 4;
                }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==1&&args[0]=="--test-launcher"){
                using(var w=new Window()){
                    var buttons=w.Controls.OfType<Button>().Select(b=>b.Text).ToArray();
                    return buttons.Contains("Host")&&buttons.Contains("Join")&&w.code.Text.Length>32?0:5;
                }
            }
            Application.Run(new Window());return 0;
        }catch(Exception e){
            if(args.Length==0)MessageBox.Show(e.Message,"WINTERMUTE Co-op");
            else File.WriteAllText(Path.Combine(Path.GetTempPath(),"Wintermute-install-error.log"),e.ToString());
            return 1;
        }
    }
    static string FindGame(){
        string here=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        string steam=(string)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath","");
        foreach(var p in new[]{here,Path.GetDirectoryName(here),Environment.CurrentDirectory,
            Path.Combine(steam??"","steamapps","common","TheLongDark"),@"C:\Games\TheLongDark"})
            if(Install.Valid(p))return Path.GetFullPath(p);
        return "";
    }
    Window(){
        Text="WINTERMUTE Co-op   /   0.2.2 preview";
        BackColor=ink;ForeColor=Color.White;Font=new Font("Segoe UI",10);
        AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(610,515);
        MaximizeBox=false;FormBorderStyle=FormBorderStyle.FixedSingle;StartPosition=FormStartPosition.CenterScreen;
        game=FindGame();
        if(Install.Installed(game)&&String.Equals(Application.ExecutablePath,Path.Combine(game,LauncherIcon.Filename),StringComparison.OrdinalIgnoreCase)){
            Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Lobby();
        }
        else Setup();
    }
    Label TextAt(string text,int y,int height,int size){
        var l=new Label{Left=30,Top=y,Width=550,Height=height,Text=text,ForeColor=size==10?Color.Gainsboro:ice,
            Font=new Font("Segoe UI",size,size>11?FontStyle.Bold:FontStyle.Regular),UseMnemonic=false};
        Controls.Add(l);return l;
    }
    TextBox Field(string value,int x,int y,int width){
        var t=new TextBox{Left=x,Top=y,Width=width,Text=value,BackColor=panel,ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle,Font=new Font("Segoe UI",12)};
        Controls.Add(t);return t;
    }
    Button ActionButton(string text,int x,int y,int w,EventHandler action){
        var b=new Button{Text=text,Left=x,Top=y,Width=w,Height=42,FlatStyle=FlatStyle.Flat,BackColor=ice,ForeColor=ink,Font=new Font("Segoe UI",10,FontStyle.Bold)};
        b.FlatAppearance.BorderSize=0;b.Click+=action;Controls.Add(b);return b;
    }
    void Setup(){
        TextAt("WINTERMUTE  /  CO-OP",24,50,23);
        TextAt("EARLY PREVIEW     /     EPISODE ONE     /     2–3 PLAYERS",82,30,11);
        TextAt("Select the folder containing The Long Dark and its tld_dlc folder.",133,35,10);
        folder=Field(game,30,177,427);
        ActionButton("Browse",468,171,112,delegate{
            using(var dlg=new FolderBrowserDialog()){
                dlg.Description="Select The Long Dark game folder";
                if(dlg.ShowDialog()==DialogResult.OK)folder.Text=dlg.SelectedPath;
            }
        });
        TextAt("Downloads the verified 13bit 1.2.0 package with MelonLoader 0.7.3 and a private .NET 6 runtime. First launch needs internet. Survival stays separate.",234,78,10);
        TextAt("Fresh test campaigns only. Story and world synchronization are incomplete.",309,56,10);
        status=TextAt("Requires the Windows WINTERMUTE 2.25 build.",378,60,10);
        primary=ActionButton("Install co-op",30,444,550,DoInstall);
    }
    async void DoInstall(object sender,EventArgs e){
        try{
            game=Path.GetFullPath(folder.Text.Trim().Trim('"'));
            foreach(Control c in Controls)if(c!=status)c.Enabled=false;
            ControlBox=false;
            await Task.Run(()=>Install.Run(game,s=>Invoke((Action)(()=>status.Text=s))));
            Lobby();
        }catch(Exception ex){
            status.Text="Installation failed. Check your game folder and internet connection.";
            MessageBox.Show(this,ex.Message,"Installation failed");
        }finally{ControlBox=true;foreach(Control c in Controls)c.Enabled=true;}
    }
    static string LocalIp(){
        try{return Dns.GetHostAddresses(Dns.GetHostName()).Where(a=>a.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork&&Private(a)).Select(a=>a.ToString()).FirstOrDefault()??"127.0.0.1";}catch{return "127.0.0.1";}
    }
    static bool Private(IPAddress ip){
        var b=ip.GetAddressBytes();
        return b.Length==4&&(b[0]==10||b[0]==127||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31);
    }
    void Lobby(){
        Controls.Clear();
        TextAt("WINTERMUTE  /  CO-OP",22,49,23);
        TextAt("EPISODE ONE     /     TRUSTED LAN ONLY",79,27,11);
        TextAt("Player name                                                         Group size",114,27,10);
        player=Field("Survivor",30,144,382);player.MaxLength=22;
        count=new ComboBox{Left=428,Top=144,Width=152,DropDownStyle=ComboBoxStyle.DropDownList};
        count.Items.AddRange(new object[]{"2 players","3 players"});count.SelectedIndex=0;Controls.Add(count);
        TextAt("Host a new game and share the room code, or paste your host's code.",192,40,10);
        code=Field("",30,235,550);
        Action refresh=()=>code.Text=LocalIp()+"|"+(count.SelectedIndex+2)+"|"+room.ToString("N");
        refresh();count.SelectedIndexChanged+=delegate{refresh();};
        ActionButton("Copy code",30,284,164,delegate{try{Clipboard.SetText(code.Text);}catch{code.SelectAll();}});
        ActionButton("Host",205,284,180,delegate{Launch(true);});
        ActionButton("Join",396,284,184,delegate{Launch(false);});
        status=TextAt("Click Ready in the game lobby. Only the host can start. First launch may take several minutes to prepare.",354,76,10);
        TextAt("Next time, open tld_Coop.exe beside tld.exe.",448,55,10);
    }
    void Launch(bool host){
        try{
            string[] parts=code.Text.Trim().Split('|');Guid key;int size;IPAddress ip;
            if(parts.Length!=3||!IPAddress.TryParse(parts[0],out ip)||!Private(ip)||!int.TryParse(parts[1],out size)||
               (size!=2&&size!=3)||!Guid.TryParseExact(parts[2],"N",out key)||key==Guid.Empty)
                throw new ArgumentException("Use a complete room code with a private IPv4 address, player count and campaign ID.");
            if(host&&key!=room)throw new ArgumentException("Use Join with another host's code. Change the group size to reset your own code.");
            string name=new string(player.Text.Where(c=>char.IsLetterOrDigit(c)||c==' '||c=='-').Take(22).ToArray()).Trim();
            if(name.Length==0)throw new ArgumentException("Enter a player name.");
            if(Directory.Exists(Path.Combine(Install.Client(game),"Campaigns",key.ToString("N"))))throw new IOException("Reopen the launcher for a fresh room. Resume is not available.");
            Install.Start(game,host,ip.ToString(),size,key,name,false);
            status.Text="Game launched. Keep this code for your guests. If the game exits, check client.log in the installed client folder.";
        }catch(Exception e){MessageBox.Show(this,e.Message,"Launch failed");}
    }
}
}
