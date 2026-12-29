#if wintermute
using System;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using Il2Cpp;
using UnityEngine;
namespace WintermuteCoop;
public sealed partial class Mod {
    sealed class Hearth {
        public Fire Fire;
        public bool Lit;
        public float Max;
        public double Next;
    }
    readonly Dictionary<string,Hearth> fires=new();
    static string StoveData(Fire f){
        if(f.m_FireState!=FireState.FullBurn)return "off";
        var heat=f.m_HeatSource;
        return FormattableString.Invariant($"{f.m_MaxOnTODSeconds-f.m_ElapsedOnTODSeconds}/{f.m_FuelHeatIncrease}/{heat.m_MaxTempIncrease}/{heat.m_TempIncrease}");
    }
    void StoveFrame(){
        foreach(var entry in fires){
            var h=entry.Value;var f=h.Fire;
            if(!f||!f.m_HeatSource)continue;
            bool lit=f.m_FireState==FireState.FullBurn;
            if(!lit && f.m_FireState is not (FireState.Off or FireState.Blownout))continue;
            if(h.Lit!=lit || lit&&(f.m_MaxOnTODSeconds>h.Max+.5f || world.Host&&world.Now>=h.Next)){
                if(lit||world.Host)world.Signal("stove",entry.Key,StoveData(f));
                h.Lit=lit;h.Max=f.m_MaxOnTODSeconds;h.Next=world.Now+4;
            }
        }
    }
    static void Ignite(Fire fire,FuelSourceItem fuel){
        fire.TurnOn(fuel,false);
        fire.FireStateSet(FireState.FullBurn);
        fire.m_HeatSource.TurnOn();
        if(fire.m_FX)fire.m_FX.TriggerStage(FireState.FullBurn,true,true);
    }
    void ReceiveStove(int peer,Packet msg){
        if(!fires.TryGetValue(msg.Key,out var h)||!h.Fire)return;
        var f=h.Fire;
        if(!f.m_HeatSource || world.Host&&!Near(peer,f.transform.position,7))return;
        if(msg.Other=="off"){
            if(world.Host)return;
            if(h.Lit)f.TurnOff();
            h.Lit=false;return;
        }
        string[] fields=msg.Other.Split('/');
        var values=new float[4];
        if(fields.Length!=4)return;
        for(int i=0;i<4;i++)
            if(!float.TryParse(fields[i],NumberStyles.Float,CultureInfo.InvariantCulture,out values[i])||
               !float.IsFinite(values[i])||values[i]<0||values[i]>(i==0?86400:200))return;
        if(world.Host && h.Lit && values[0]<f.m_MaxOnTODSeconds-f.m_ElapsedOnTODSeconds)return;
        if(f.m_FireState!=FireState.FullBurn){
            var prefab=Resources.Load<GameObject>("GEAR_Softwood")??Resources.Load<GameObject>("Gear/GEAR_Softwood");
            var fuel=prefab?prefab.GetComponent<FuelSourceItem>():f.m_FuelPrefabIfLit;
            if(!fuel){Log("No local stove fuel template");return;}
            Ignite(f,fuel);
            Log("Applied shared fire "+msg.Key+" state="+f.m_FireState);
        }
        h.Lit=true;
        h.Max=f.m_MaxOnTODSeconds=f.m_ElapsedOnTODSeconds+values[0];
        f.m_FuelHeatIncrease=values[1];f.m_HeatSource.m_MaxTempIncrease=values[2];f.m_HeatSource.m_TempIncrease=values[3];
        if(world.Host){world.Signal("stove",msg.Key,StoveData(f));h.Next=world.Now+4;}
    }
}
#endif
