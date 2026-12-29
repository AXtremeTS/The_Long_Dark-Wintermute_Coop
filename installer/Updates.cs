using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace WintermuteSetup {
internal static class Updates {
    const string Repo="https://github.com/AXtremeTS/The_Long_Dark-Wintermute_Coop/releases/";
    static Version Latest(){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var request=(HttpWebRequest)WebRequest.Create(Repo+"latest");
        request.UserAgent="WintermuteCoopLauncher";
        request.AllowAutoRedirect=false;
        request.Timeout=3500;
        using(var response=(HttpWebResponse)request.GetResponse()){
            var url=new Uri(request.RequestUri,response.Headers["Location"]);
            string prefix=Repo+"tag/v";
            if(!url.AbsoluteUri.StartsWith(prefix,StringComparison.Ordinal))throw new InvalidDataException("Unexpected release URL");
            string tag=url.AbsoluteUri.Substring(prefix.Length);
            if(!Regex.IsMatch(tag,@"^\d+\.\d+\.\d+$"))throw new InvalidDataException("Unknown version");
            return new Version(tag+".0");
        }
    }
    static string Download(Version version,string folder){
        Directory.CreateDirectory(folder);
        string url=Repo+"download/v"+version.ToString(3)+"/";
        string path=Path.Combine(folder,"Installer-"+version.ToString(3)+".exe");
        using(var web=new WebClient()){
            web.Headers[HttpRequestHeader.UserAgent]="WintermuteCoopLauncher";
            string sums=web.DownloadString(url+"SHA256SUMS.txt");
            var match=Regex.Match(sums,@"(?m)^([a-fA-F0-9]{64})  Installer\.exe\r?$");
            if(!match.Success)throw new InvalidDataException("Missing installer checksum.");
            string partial=path+"."+Guid.NewGuid().ToString("N")+".part";
            try{
                web.DownloadFile(url+"Installer.exe",partial);
                Install.Verify(partial,match.Groups[1].Value);
                if(AssemblyName.GetAssemblyName(partial).Version!=version)throw new InvalidDataException("Installer version mismatch.");
                if(File.Exists(path))File.Replace(partial,path,null);else File.Move(partial,path);
            }finally{if(File.Exists(partial))File.Delete(partial);}
        }
        return path;
    }
    internal static void Test(string folder){Download(Latest(),folder);}
    internal static bool Check(string game){
        Version version;
        try{version=Latest();}catch{return false;}
        if(version<=Assembly.GetExecutingAssembly().GetName().Version)return false;
        if(MessageBox.Show("WINTERMUTE Co-op "+version.ToString(3)+" is available. Download, install and play now?",
            "WINTERMUTE Co-op",MessageBoxButtons.YesNo)!=DialogResult.Yes)return false;
        try{
            string file=Download(version,Path.Combine(Install.Root(game),"downloads"));
            var info=new ProcessStartInfo(file,"--apply-update "+Process.GetCurrentProcess().Id+" \""+game+"\""){
                UseShellExecute=false,WorkingDirectory=game
            };
            Process.Start(info);
            return true;
        }catch(Exception ex){
            MessageBox.Show("Update failed. Starting the current version.\n"+ex.Message,"WINTERMUTE Co-op");
            return false;
        }
    }
    internal static void Apply(string game,int parent){
        try{
            using(var p=Process.GetProcessById(parent)){
                if(!p.WaitForExit(10000))throw new IOException("Close the launcher before updating.");
            }
        }catch(ArgumentException){}
        if(!Install.Installed(game))throw new IOException("Co-op installation missing.");
        Install.Run(game,delegate{});
        Install.Start(game,false);
    }
}
}
