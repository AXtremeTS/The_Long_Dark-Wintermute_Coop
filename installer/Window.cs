using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Threading.Tasks;
using Microsoft.Win32;
[assembly:AssemblyTitle("WINTERMUTE Co-op Setup")]
[assembly:AssemblyProduct("WINTERMUTE Co-op Lab")]
[assembly:AssemblyVersion("0.4.0.0")]
[assembly:AssemblyCompany("AXtremeTS")]
namespace WintermuteSetup {
internal sealed class Window:Form {
    readonly Color ink=Color.FromArgb(16,30,41), panel=Color.FromArgb(35,55,68), ice=Color.FromArgb(157,222,223);
    TextBox folder;
    Label status;
    Button primary;
    string game;

    [STAThread] static int Main(string[] args){
        try{
            if(args.Length==2&&args[0]=="--test-download"){Updates.Test(args[1]);return 0;}
            if(args.Length==3&&args[0]=="--apply-update"){Updates.Apply(args[2],Int32.Parse(args[1]));return 0;}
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
                using(var p=Install.Start(path,true)){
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
            string game=FindGame();
            bool launcher=Install.Installed(game)&&String.Equals(Application.ExecutablePath,Path.Combine(game,LauncherIcon.Filename),StringComparison.OrdinalIgnoreCase);
            if(args.Length==1&&args[0]=="--test-launcher")return launcher?0:5;
            if(launcher){Install.RequireClosed(game);if(!Updates.Check(game))Install.Start(game,false);return 0;}
            Application.Run(new Window());return 0;
        }catch(Exception e){
            if(args.Length==0||args[0]=="--apply-update")MessageBox.Show(e.Message,"WINTERMUTE Co-op");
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
        Text="WINTERMUTE Co-op   /   0.4.0 preview";
        BackColor=ink;ForeColor=Color.White;Font=new Font("Segoe UI",10);
        AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(610,515);
        MaximizeBox=false;FormBorderStyle=FormBorderStyle.FixedSingle;StartPosition=FormStartPosition.CenterScreen;
        game=FindGame();
        Setup();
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
        TextAt("Use test campaigns. Resume requires each player’s local checkpoint. Story and world synchronization are incomplete.",309,56,10);
        status=TextAt("Requires the Windows WINTERMUTE 2.25 build.",378,60,10);
        primary=ActionButton("Install co-op",30,444,550,DoInstall);
    }
    async void DoInstall(object sender,EventArgs e){
        try{
            game=Path.GetFullPath(folder.Text.Trim().Trim('"'));
            foreach(Control c in Controls)if(c!=status)c.Enabled=false;
            ControlBox=false;
            await Task.Run(()=>Install.Run(game,s=>Invoke((Action)(()=>status.Text=s))));
            status.Text="Installed. Next time, open tld_Coop.exe beside tld.exe.";
            Install.Start(game,false);
            Close();
        }catch(Exception ex){
            status.Text="Installation failed. Check your game folder and internet connection.";
            MessageBox.Show(this,ex.Message,"Installation failed");
        }finally{if(!IsDisposed){ControlBox=true;foreach(Control c in Controls)c.Enabled=true;}}
    }
}
}
