using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace WintermuteSetup {
internal static class Install {
    const string ClientVersion="0.2.0";
    public const string Folder="WintermuteCoopRuntime";
    const string Build="52DA21CA34D91FD729C75DB5DE9E8C680979C0A962A2AC1AFEF3FE6B259A5B43";
    const string Url="https://github.com/13bitdev/13bit-Multiplayer/releases/download/v1.2.0/13bit-Multiplayer-package-windows-x64.";
    const string Package="D01270A0BA5F26962215042F847451F056E1B9AC28FD445B395B6A5D6920C3C0";
    const string Manifest="6C2DC41A4E7D47ECA838681361CFCCBDED3E2771376ABD50B6B4545AEC615B47";
    const string RuntimeUrl="https://builds.dotnet.microsoft.com/dotnet/Runtime/6.0.36/dotnet-runtime-6.0.36-win-x64.zip";
    const string RuntimeHash="935DB5C6CEE19F2C016E67168BFAE7B491044735DE76C673ABB3B125DD325FD5E779D7EFE12BA80178D46689AE70A25E558A3FA846417D44C5F4CA256E7F4BF2";
    internal static string Dlc(string game){return Path.Combine(game,"tld_dlc","wintermute");}
    public static string Root(string game){return Path.Combine(game,Folder);}
    public static bool Valid(string game){return !String.IsNullOrEmpty(game)&&File.Exists(Path.Combine(Dlc(game),"tld.exe"))&&Directory.Exists(Path.Combine(Dlc(game),"tld_Data"));}
    internal static void Verify(string f,string expected){
        using(HashAlgorithm a=expected.Length==128?(HashAlgorithm)SHA512.Create():SHA256.Create())
        using(var stream=File.OpenRead(f))
            if(!String.Equals(BitConverter.ToString(a.ComputeHash(stream)).Replace("-",""),expected,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unsupported or damaged file "+Path.GetFileName(f)+". Requires the verified Windows WINTERMUTE 2.25 build.");
    }
    static string Fetch(string cache,string file,string url,string hash){
        string path=Path.Combine(cache,file);
        if(File.Exists(path)){
            try{Verify(path,hash);return path;}catch(InvalidDataException){}
        }
        using(var web=new WebClient()){
            web.Headers[HttpRequestHeader.UserAgent]="WintermuteCoopSetup/"+Assembly.GetExecutingAssembly().GetName().Version;
            web.DownloadFile(url,path+".part");
        }
        Verify(path+".part",hash);
        Replace(path+".part",path);
        return path;
    }
    static void Replace(string temp,string dest){
        if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);
    }
    public static void ValidateGame(string game){
        if(!Valid(game))throw new IOException("Select The Long Dark folder containing tld_dlc\\wintermute.");
        Verify(Path.Combine(Dlc(game),"GameAssembly.dll"),Build);
    }
    public static string Client(string game){return Path.Combine(Root(game),"client-"+ClientVersion);}
    public static bool Installed(string game){
        return Valid(game)&&File.Exists(Path.Combine(Client(game),"installed"))&&File.Exists(Path.Combine(Client(game),"Mods","WintermuteCoop.dll"));
    }
    public static void Run(string game,Action<string> report){
        ValidateGame(game);
        RequireClosed(game);
        var root=Root(game);
        var dst=Client(game);
        var cache=Path.Combine(root,"downloads");
        Directory.CreateDirectory(cache);
        if(!Installed(game)){
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            report("Downloading 13bit 1.2.0 and MelonLoader 0.7.3");
            var manifest=Fetch(cache,"13bit.txt",Url+"txt",Manifest);
            var package=Fetch(cache,"13bit.bin",Url+"bin",Package);
            report("Verifying the private .NET 6 runtime");
            var runtime=Fetch(cache,"runtime.zip",RuntimeUrl,RuntimeHash);
            string temp=dst+"-"+Guid.NewGuid().ToString("N")+".tmp";
            Directory.CreateDirectory(temp);
            if(Directory.Exists(dst))throw new IOException("Incomplete previous installation. Preserve its saves and move "+dst+" before retrying.");
            report("Installing the isolated story client");
            ZipFile.ExtractToDirectory(runtime,Path.Combine(temp,"dotnet"));
            using(var r=new BinaryReader(File.OpenRead(package))){
                foreach(var line in File.ReadAllLines(manifest)){
                    if(!line.StartsWith("F "))continue;
                    var f=line.Split(new[]{' '},4);
                    byte[] bytes=r.ReadBytes(Int32.Parse(f[1]));
                    string name=f[3];
                    if(name=="Mods/TLDMultiplayer.dll")name="13bit/TLDMultiplayer.dll";
                    else if(!name.StartsWith("MelonLoader/")&&name!="winhttp.dll")continue;
                    string path=Path.GetFullPath(Path.Combine(temp,name));
                    if(!path.StartsWith(temp+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Invalid package path");
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path,bytes);
                    Verify(path,f[2]);
                }
            }
            foreach(string name in new[]{"tld.exe","GameAssembly.dll","baselib.dll","UnityPlayer.dll","UnityCrashHandler64.exe"})
                File.Copy(Path.Combine(Dlc(game),name),Path.Combine(temp,name));
            Directory.CreateDirectory(Path.Combine(temp,"Mods"));
            Directory.CreateDirectory(Path.Combine(temp,"UserData"));
            File.WriteAllText(Path.Combine(temp,"lab.profile"),"wintermute");
            File.WriteAllText(Path.Combine(temp,"UserData","Loader.cfg"),"[loader]\ndisable_start_screen = true\n[console]\nhide_console = true\n[unityengine]\nforce_offline_generation = false\n");
            var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe"),
                "-NoProfile -NonInteractive -Command \"New-Item -ItemType Junction -Path 'tld_Data' -Target $env:WMC_DATA -ErrorAction Stop | Out-Null\"");
            psi.WorkingDirectory=temp;psi.UseShellExecute=false;psi.CreateNoWindow=true;
            psi.EnvironmentVariables["WMC_DATA"]=Path.Combine(Dlc(game),"tld_Data");
            using(var p=Process.Start(psi)){p.WaitForExit();if(p.ExitCode!=0||!Directory.Exists(Path.Combine(temp,"tld_Data")))throw new IOException("Unable to link WINTERMUTE data. Install on an NTFS drive.");}
            Directory.Move(temp,dst);
        }
        var mod=Path.Combine(dst,"Mods","WintermuteCoop.dll");
        using(var payload=Assembly.GetExecutingAssembly().GetManifestResourceStream("WintermuteCoop.dll"))
        using(var stream=File.Create(mod+".new"))payload.CopyTo(stream);
        Replace(mod+".new",mod);
        report("Creating tld_Coop.exe with your game icon");
        LauncherIcon.Create(game);
        File.WriteAllText(Path.Combine(dst,"installed"),ClientVersion);
        report("Installed. First launch builds local game bindings.");
    }
    internal static void RequireClosed(string game){
        string exe=Path.Combine(Client(game),"tld.exe");
        foreach(var process in Process.GetProcessesByName("tld")){
            string path=null;try{path=process.MainModule.FileName;}catch{}
            if(String.Equals(path,exe,StringComparison.OrdinalIgnoreCase))throw new IOException("This client is already running.");
        }
    }
    public static Process Start(string game,bool test){
        ValidateGame(game);
        string dst=Client(game);
        string exe=Path.Combine(dst,"tld.exe");
        RequireClosed(game);
        string fx=Path.Combine(dst,"dotnet");
        string args="--melonloader.hostfxr \""+Path.Combine(fx,"host","fxr","6.0.36","hostfxr.dll")+"\" -logFile client.log";
        if(test)args+=" -batchmode -nographics";
        var info=new ProcessStartInfo(exe,args){WorkingDirectory=dst,UseShellExecute=false};
        if(test){info.CreateNoWindow=true;info.WindowStyle=ProcessWindowStyle.Hidden;}
        var env=info.EnvironmentVariables;
        env["DOTNET_ROOT"]=fx;env["DOTNET_MULTILEVEL_LOOKUP"]="0";
        env["WMC_DIR"]=dst;env["WMC_PLAYER"]="Survivor";env["WMC_CAMPAIGN"]=Guid.NewGuid().ToString("N");
        env["WMC_ROLE"]=test?"host":"menu";env["WMC_ADDRESS"]="127.0.0.1";env["WMC_PORT"]=test?"31868":"31854";
        env["WMC_PEERS"]="0";env.Remove("WMC_RESUME");env["WMC_SMOKE"]=test?"1":"0";env["WMC_STORY"]="0";
        return Process.Start(info);
    }
}
}
