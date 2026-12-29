using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace WintermuteSetup {
internal static class LauncherIcon {
    public const string Filename="tld_Coop.exe";
    const string Kernel="kernel32.dll";
    const int Icon=3, GroupIcon=14;
    delegate bool Visit(IntPtr module,IntPtr type,IntPtr name,IntPtr context);
    [DllImport(Kernel,CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr LoadLibraryEx(string file,IntPtr reserved,uint flags);
    [DllImport(Kernel)] static extern bool FreeLibrary(IntPtr module);
    [DllImport(Kernel,CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool EnumResourceNames(IntPtr module,IntPtr type,Visit callback,IntPtr context);
    [DllImport(Kernel,CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr FindResource(IntPtr module,IntPtr name,IntPtr type);
    [DllImport(Kernel,SetLastError=true)] static extern IntPtr LoadResource(IntPtr module,IntPtr resource);
    [DllImport(Kernel,SetLastError=true)] static extern uint SizeofResource(IntPtr module,IntPtr resource);
    [DllImport(Kernel)] static extern IntPtr LockResource(IntPtr resource);
    [DllImport(Kernel,CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr BeginUpdateResource(string file,bool remove);
    [DllImport(Kernel,CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool UpdateResource(IntPtr handle,IntPtr type,IntPtr name,ushort language,byte[] data,uint length);
    [DllImport(Kernel,CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool EndUpdateResource(IntPtr handle,bool discard);

    static IntPtr Check(IntPtr value){
        if(value==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
        return value;
    }
    static byte[] Read(IntPtr module,IntPtr resource){
        var size=SizeofResource(module,Check(resource));
        if(size==0||size>16777216)throw new InvalidDataException("Invalid game icon size.");
        var bytes=new byte[size];
        Marshal.Copy(Check(LockResource(Check(LoadResource(module,resource)))),bytes,0,bytes.Length);
        return bytes;
    }
    static void Write(IntPtr update,int type,int id,byte[] bytes){
        if(!UpdateResource(update,(IntPtr)type,(IntPtr)id,0,bytes,(uint)bytes.Length))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }
    static void CopyIcon(string source,string temp){
        // Map the player's executable as read-only resource data. Never execute it.
        var module=Check(LoadLibraryEx(source,IntPtr.Zero,0x02|0x20));
        try{
            IntPtr first=IntPtr.Zero;
            EnumResourceNames(module,(IntPtr)GroupIcon,delegate(IntPtr m,IntPtr t,IntPtr n,IntPtr context){
                first=FindResource(m,n,t);
                return false;
            },IntPtr.Zero);
            var group=Read(module,first);
            // A GRPICONDIR references one RT_ICON per resolution by resource ID.
            int count=group.Length>=6?BitConverter.ToUInt16(group,4):0;
            if(count==0||group.Length<6+14*count||BitConverter.ToUInt16(group,2)!=1)
                throw new InvalidDataException("Invalid game icon directory.");
            var update=Check(BeginUpdateResource(temp,false));
            try{
                for(int i=0;i<count;i++){
                    int id=BitConverter.ToUInt16(group,6+14*i+12);
                    Write(update,Icon,id,Read(module,FindResource(module,(IntPtr)id,(IntPtr)Icon)));
                }
                Write(update,GroupIcon,1,group);
            }catch{EndUpdateResource(update,true);throw;}
            if(!EndUpdateResource(update,false))throw new Win32Exception(Marshal.GetLastWin32Error());
        }finally{FreeLibrary(module);}
    }
    public static void Create(string game){
        var source=Path.Combine(game,"tld.exe");
        if(!File.Exists(source))source=Path.Combine(Install.Dlc(game),"tld.exe");
        var target=Path.Combine(game,Filename);
        var setup=Assembly.GetExecutingAssembly().Location;
        if(String.Equals(target,setup,StringComparison.OrdinalIgnoreCase))return;
        bool replace=File.Exists(target);
        if(replace){
            var info=FileVersionInfo.GetVersionInfo(target);
            if(info.CompanyName!="AXtremeTS"||info.ProductName!="WINTERMUTE Co-op Lab")
                throw new IOException("An unrelated tld_Coop.exe already exists. Move it before installing.");
        }
        var temp=Path.Combine(game,".tld_Coop-"+Guid.NewGuid().ToString("N")+".exe");
        File.Copy(setup,temp);
        try{
            CopyIcon(source,temp);
            AssemblyName.GetAssemblyName(temp);
            if(replace)File.Replace(temp,target,null);
            else File.Move(temp,target);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
}
