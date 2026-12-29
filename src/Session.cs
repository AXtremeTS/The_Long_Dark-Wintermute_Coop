using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Linq.Expressions;
using System.Security.Cryptography;

namespace WintermuteCoop;

// Load the installed mod as a library. Its Survival patches must never run here.
public sealed class Session : IDisposable {
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    const byte Channel=201;
    readonly object inner;
    readonly Type session;
    readonly object message,reliable,unreliable;
    readonly MethodInfo sendAll,sendHost,poll,put,get;
    readonly Delegate write;
    string payload;
    public readonly Assembly Library;
    public Action<int,string> Received;
    public Action<int,string> Joined;
    public Action<int> Left;
    public int Id => (int)session.GetProperty("LocalPlayerId",F).GetValue(inner);
    public bool Connected => Id>=0;
    public void Poll()=>poll.Invoke(inner,null);
    public void Dispose()=>session.GetMethod("Stop",F).Invoke(inner,null);
    // Require a full decimal IPv4 address. TryParse alone also accepts
    // shortened, octal and hexadecimal addresses.
    public static bool ValidAddress(string value){
        if(!System.Net.IPAddress.TryParse(value,out var ip)||ip.ToString()!=value)return false;
        var bytes=ip.GetAddressBytes();
        return bytes.Length==4 && bytes[0]>0 && bytes[0]<224;
    }
    public bool Host(int port)=>(bool)session.GetMethod("StartHost",F).Invoke(inner,new object[]{port});
    public void Join(string address,int port)=>session.GetMethod("Connect",F).Invoke(inner,new object[]{address,port});
    static Delegate Adapt(Type type,Action<object[]> call){
        var args=type.GetMethod("Invoke").GetParameters().Select(p=>Expression.Parameter(p.ParameterType)).ToArray();
        return Expression.Lambda(type,Expression.Invoke(Expression.Constant(call),
            Expression.NewArrayInit(typeof(object),args.Select(a=>Expression.Convert(a,typeof(object))))),args).Compile();
    }
    void Listen(string name,Action<object[]> action){
        var e=session.GetEvent(name,F);
        e.GetAddMethod(true).Invoke(inner,new object[]{Adapt(e.EventHandlerType,action)});
    }
    public Session(string file,string profile,string name,Action<string> log,int capacity=3){
        byte[] data=File.ReadAllBytes(file);
        if(Convert.ToHexString(SHA256.HashData(data))!="D27DB43BFD1D0A388568B9471AD590F74C0E46B02EC06098C8E53F9C445EF965")
            throw new InvalidOperationException("Expected the verified 13bit 1.2.0 DLL.");
        Library=Assembly.Load(data);
        Type Net(string t)=>Library.GetType("TLDMultiplayer.Network."+t,true);
        session=Net("CoopSession");
        var h=Net("HelloInfo");
        var hello=Activator.CreateInstance(h,true);
        void Set(string k,object v)=>h.GetField(k,F).SetValue(hello,v);
        Set("ProtocolVersion",930001);
        Set("ModVersion","wm-"+profile);
        Set("GameVersion",profile.StartsWith("episode5-")?"2.56":"2.25");
        Set("PlayerName",name);
        inner=Activator.CreateInstance(session,F,null,new object[]{hello,log},null);
        session.GetField("MaxPlayers",F).SetValue(inner,Math.Clamp(capacity,2,3));
        poll=session.GetMethod("Poll",F);
        sendAll=session.GetMethod("SendToAll",F);
        sendHost=session.GetMethod("SendToHost",F);
        var ps=sendAll.GetParameters();
        message=Enum.ToObject(ps[0].ParameterType,Channel);
        reliable=Enum.Parse(ps[2].ParameterType,"ReliableOrdered");
        unreliable=Enum.Parse(ps[2].ParameterType,"Unreliable");
        var writer=ps[1].ParameterType;
        put=writer.GenericTypeArguments[0].GetMethod("Put",new[]{typeof(string),typeof(int)});
        write=Adapt(writer,a=>put.Invoke(a[0],new object[]{payload,4096}));
        get=Library.GetType("LiteNetLib.Utils.NetDataReader",true).GetMethod("GetString",new[]{typeof(int)});
        Listen("PlayerJoined",a=>Joined?.Invoke((int)a[0],(string)a[1]));
        Listen("PlayerLeft",a=>Left?.Invoke((int)a[0]));
        Listen("MessageReceived",a=>{
            if(!message.Equals(a[1]))return;
            var s=(string)get.Invoke(a[2],new object[]{4096});
            if(!string.IsNullOrEmpty(s))Received?.Invoke((int)a[0],s);
        });
    }
    public void Send(string text,bool fast=false){
        int id=Id;
        if(id<0)return;
        if(text.Length>4096)throw new ArgumentOutOfRangeException(nameof(text));
        payload=text;
        object delivery=fast?unreliable:reliable;
        if(id==0)sendAll.Invoke(inner,new object[]{message,write,delivery,-1});
        else sendHost.Invoke(inner,new object[]{message,write,delivery});
    }
}
