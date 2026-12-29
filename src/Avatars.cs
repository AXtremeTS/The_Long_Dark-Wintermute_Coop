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
        var body=new Body{Root=go,Motion=animator};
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
            if(local.Hidden || p.Hidden || local.Scene!=p.Scene || local.Distance(p)<0.85f || world.Now-world.LastSeen[id]>2){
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
            float alpha=snap?1:1-Mathf.Exp(-16f*Time.unscaledDeltaTime);
            var speed=snap?Vector3.zero:t.InverseTransformDirection((to-t.position)*12f);
            t.position=Vector3.Lerp(t.position,to,alpha);
            t.rotation=Quaternion.Slerp(t.rotation,turn,alpha);
            b.Root.SetActive(true);
            if(b.Motion){
                b.Motion.SetFloat("VelX",speed.x);
                b.Motion.SetFloat("VelZ",speed.z);
                b.Motion.SetBool("Crouched",p.Crouched);
            }
        }
    }
}
