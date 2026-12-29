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
        return new Body{Root=go,Motion=animator};
    }
    public void Probe(){var obj=Create();UObject.Destroy(obj.Root);}
    public void Hide(){foreach(var b in models.Values)if(b.Root&&b.Root.activeSelf)b.Root.SetActive(false);}
    public void Frame(World world,Pose local){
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
