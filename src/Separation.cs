using System;
using System.Linq;
using Il2Cpp;
using UnityEngine;
namespace WintermuteCoop;
public sealed partial class Mod {
    // Search only once when control returns. Never repeatedly pull a walking
    // player back into place. Falling back to close-range hiding is safer than
    // guessing a position on the other side of a wall.
    void Separate(PlayerManager pm,Transform t,string scene){
        if(world.Host){needSpace=false;return;}
        if(!world.Others.TryGetValue(0,out var host)||host.Scene!=scene||
           world.Now-world.LastSeen[0]>1.5 || host.Hidden)return;
        needSpace=false;
        Vector3 start=t.position;
        if(Vector3.Distance(start,new Vector3(host.X,host.Y,host.Z))>1.2f)return;
        var side=(world.Id%2==1)?1:-1;
        foreach(float angle in new float[]{100,140,60,180,-100,-140,-60,0}){
            var dir=Quaternion.Euler(0,host.Yaw+angle*side,0)*Vector3.forward;
            var end=start+dir*1.65f;
            if(!Physics.Raycast(end+Vector3.up*0.6f,Vector3.down,out RaycastHit hit,1.1f,-1,QueryTriggerInteraction.Ignore))continue;
            var floor=hit.point;
            if(hit.normal.y<0.9f || Math.Abs(floor.y-start.y)>0.4f)continue;
            var bottom=floor+Vector3.up*0.45f;
            var top=floor+Vector3.up*1.5f;
            if(Physics.CheckCapsule(bottom,top,0.38f,-1,QueryTriggerInteraction.Ignore))continue;
            var nearby=Physics.OverlapCapsule(bottom,top,0.38f,-1,QueryTriggerInteraction.Collide);
            if(nearby.Any(c=>c.isTrigger && !c.bounds.Contains(start+Vector3.up*0.9f)))continue;
            if(Physics.Linecast(start+Vector3.up*0.9f,floor+Vector3.up*0.9f,-1,QueryTriggerInteraction.Ignore))continue;
            if(world.Others.Values.Any(p=>p.Scene==scene && Vector3.Distance(new Vector3(p.X,p.Y,p.Z),floor)<1.15f))continue;
            pm.TeleportPlayer(floor+Vector3.up*0.1f,t.rotation);
            Log("Separated after cinematic at "+floor);
            return;
        }
        Log("No clear separation point. Near teammates will stay hidden until clear.");
    }
}
