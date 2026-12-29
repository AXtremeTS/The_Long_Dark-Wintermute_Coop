using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UObject=UnityEngine.Object;

namespace WintermuteCoop;
sealed class Avatars {
    readonly MethodInfo prefab;
    readonly object sex;
    readonly Action<string> log;
    sealed class Body {
        public GameObject Root;
        public Animator Motion;
        public CapsuleCollider Solid;
        public Vector3 Velocity,SamplePosition,From;
        public Quaternion FromYaw;
        public double Arrival;
        public float Duration;
        public double SampleTime;
        public float Forward,Side;
#if wintermute
        public object Clothes;
        public string Outfit;
        public Transform Head;
        public Quaternion Original;
        public bool Rotated,Ready;
        public float Pitch;
        public double Changed;
#endif
    }
    readonly Dictionary<int,Body> models=new();
    public Avatars(Assembly library,Action<string> log){
        this.log=log;
        var type=library.GetType("TLDMultiplayer.Features.PlayerModel.PlayerBodies",true);
        prefab=type.GetMethod("Prefab",BindingFlags.NonPublic|BindingFlags.Static);
        sex=Enum.Parse(prefab.GetParameters()[0].ParameterType,"Male");
    }
    Body Create(){
        var source=(GameObject)prefab.Invoke(null,new[]{sex});
        if(!source)throw new InvalidOperationException("Missing 13bit model");
        var go=UObject.Instantiate(source);
        go.SetActive(false);
        foreach(var c in go.GetComponentsInChildren<Collider>(true))c.enabled=false;
        var animator=go.GetComponentInChildren<Animator>(true);
        if(animator)animator.applyRootMotion=false;
        log("13bit avatar created, animator "+(animator!=null));
        var block=new GameObject("Co-op player");
        block.transform.SetParent(go.transform,false);
        var solid=block.AddComponent<CapsuleCollider>();
        solid.radius=.32f;
        solid.height=1.75f;
        solid.center=Vector3.up*.875f;
        var body=new Body{Root=go,Motion=animator,Solid=solid};
#if wintermute
        body.Clothes=Clothes.Attach(go,sex);
        body.Head=go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name.EndsWith("Head",StringComparison.OrdinalIgnoreCase));
#endif
        return body;
    }
#if wintermute
    public Wardrobe Clothes;
#endif
    public void Probe(){var obj=Create();UObject.Destroy(obj.Root);}
    public void Hide(){foreach(var b in models.Values)if(b.Root&&b.Root.activeSelf)b.Root.SetActive(false);}
#if wintermute
    public void Look(World world){
        foreach(var pair in models){
            var b=pair.Value;
            if(!b.Root||!b.Root.activeSelf||!b.Head||!world.Others.TryGetValue(pair.Key,out var remote))continue;
            b.Original=b.Head.localRotation;
            b.Pitch=Mathf.Lerp(b.Pitch,Mathf.Clamp(remote.Pitch,-45,45),1-Mathf.Exp(-15*Time.unscaledDeltaTime));
            b.Head.rotation=Quaternion.AngleAxis(b.Pitch,b.Root.transform.right)*b.Head.rotation;
            b.Rotated=true;
        }
    }
    public void ResetLook(){
        foreach(var b in models.Values)if(b.Rotated&&b.Head){b.Head.localRotation=b.Original;b.Rotated=false;}
    }
    public bool Shows(int id,string gear)=>models.TryGetValue(id,out var b)&&b.Root&&b.Ready&&Clothes.Visible(b.Clothes).Split(',').Contains(gear);
    public bool Visible(int id)=>models.TryGetValue(id,out var b)&&b.Root&&b.Root.activeInHierarchy;
    public bool Solid(int id)=>models.TryGetValue(id,out var b)&&b.Root&&b.Root.activeInHierarchy&&b.Solid.enabled&&b.Solid.bounds.size.y>1;
    public bool Dressed(int id)=>models.TryGetValue(id,out var b)&&b.Ready;
#endif
    public void Frame(World world,Pose local){
#if wintermute
        Clothes.Tick();
#endif
        foreach(int id in models.Keys.Where(i=>!world.Others.ContainsKey(i)).ToArray()){
            if(models[id].Root)UObject.Destroy(models[id].Root);
            models.Remove(id);
        }
        foreach(var (id,p) in world.Others){
            models.TryGetValue(id,out var b);
            if(local.Hidden || p.Hidden || local.Scene!=p.Scene || world.Now-world.LastSeen[id]>8){
                if(b!=null&&b.Root)b.Root.SetActive(false);
                continue;
            }
            if(b==null||!b.Root)b=models[id]=Create();
#if wintermute
            if(!world.Outfits.TryGetValue(id,out var outfit)){b.Root.SetActive(false);continue;}
            if(b.Outfit!=outfit){
                b.Outfit=outfit;b.Changed=world.Now;b.Ready=false;
                Clothes.Dress(b.Clothes,outfit);
            }
            if(!Clothes.Refresh(b.Clothes)){
                b.Root.SetActive(false);
                if(world.Now-b.Changed>5){
                    Clothes.Dress(b.Clothes,"");b.Changed=world.Now;
                }
                continue;
            }
            if(!b.Ready)log("Dressed peer "+id+" head="+b.Head?.name+" clothes="+Clothes.Visible(b.Clothes));
            b.Ready=true;
#endif
            var t=b.Root.transform;
            var to=new Vector3(p.X,p.Y,p.Z);
            var turn=Quaternion.Euler(0,p.Yaw,0);
            bool snap=!b.Root.activeSelf || (to-t.position).sqrMagnitude>25f;
            float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
            // Estimate ground speed once per sender sample, independent of render FPS.
            if(snap || p.Sample!=b.SampleTime){
                double interval=p.Sample-b.SampleTime;
                var delta=to-b.SamplePosition;delta.y=0;
                var speed=!snap && interval>.005 && interval<.35 && delta.sqrMagnitude<4
                    ?Vector3.ClampMagnitude(delta/(float)interval,7):Vector3.zero;
                b.Velocity=snap?Vector3.zero:Vector3.Lerp(b.Velocity,speed,1-Mathf.Exp(-14f*Mathf.Max(.01f,(float)interval)));
                b.From=snap?to:t.position;
                b.FromYaw=snap?turn:t.rotation;
                b.Arrival=world.Now;
                b.Duration=Mathf.Clamp((float)interval,.04f,.12f);
                b.SampleTime=p.Sample;b.SamplePosition=to;
            }
            if(world.Now-world.LastSeen[id]>.18)b.Velocity=Vector3.zero;
            float alpha=snap?1:Mathf.Clamp01((float)(world.Now-b.Arrival)/b.Duration+dt/b.Duration);
            t.position=Vector3.Lerp(b.From,to,alpha);
            t.rotation=Quaternion.Slerp(b.FromYaw,turn,alpha);
            var gait=t.InverseTransformDirection(b.Velocity);
            float blend=1-Mathf.Exp(-12f*dt);
            b.Forward=Mathf.Lerp(b.Forward,gait.z,blend);
            b.Side=Mathf.Lerp(b.Side,gait.x,blend);
            b.Solid.enabled=!p.Busy && !local.Busy && world.Now-world.LastSeen[id]<1;
            float height=p.Crouched?1.15f:1.75f;
            b.Solid.height=height;b.Solid.center=Vector3.up*(height*.5f);
            if(!b.Root.activeSelf)b.Root.SetActive(true);
            if(b.Motion){
                // Speed drives the transition out of idle. VelX/Z alone only
                // select the directional blend inside the locomotion state.
                float pace=Mathf.Sqrt(b.Side*b.Side+b.Forward*b.Forward);
                b.Motion.SetFloat("Speed",pace<.08f?0:pace);
                b.Motion.SetFloat("VelX",b.Side);
                b.Motion.SetFloat("VelZ",b.Forward);
                b.Motion.SetBool("Crouched",p.Crouched);
            }
        }
    }
}
