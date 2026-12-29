#if wintermute
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Il2Cpp;
using UnityEngine;

namespace WintermuteCoop;

// Keep the 13bit fitting, skinning and layer rules. WINTERMUTE 2.25 stores
// models on local gear prefabs instead of Survival's Addressables catalog.
sealed class Wardrobe {
    const BindingFlags Flags=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    readonly MethodInfo attach,set,refresh,update;
    readonly FieldInfo worn,wanted,region,layer,gear;
    readonly Type item;
    readonly IDictionary gears;
    readonly Action<string> log;
    static object Read(object obj,string key)=>obj.GetType().GetField(key,Flags).GetValue(obj);
    public Wardrobe(Assembly library,HarmonyLib.Harmony harmony,Action<string> log){
        this.log=log;
        var type=library.GetType("TLDMultiplayer.Features.PlayerModel.Clothing",true);
        item=library.GetType("TLDMultiplayer.Network.OutfitItem",true);
        region=item.GetField("Region",Flags);layer=item.GetField("Layer",Flags);gear=item.GetField("Gear",Flags);
        attach=type.GetMethod("Attach",Flags);set=type.GetMethod("SetOutfit",Flags);
        refresh=type.GetMethod("Refresh",Flags);update=type.GetMethod("Update",Flags);
        worn=attach.ReturnType.GetField("Worn",Flags);wanted=attach.ReturnType.GetField("Wanted",Flags);
        gears=(IDictionary)Read(type.GetProperty("Table",Flags).GetValue(null),"Gears");
        // Story garments are unique meshes. Reuse a matching 13bit fit profile
        // while resolving the mesh and its materials by the original story name.
        Register("GEAR_WillPantsStart","GEAR_Jeans");
        Register("GEAR_WillShirtStart","GEAR_CottonShirt");
        Register("GEAR_WillSweaterStart","GEAR_FleeceSweater");
        Register("GEAR_WillBootsStart","GEAR_BasicBoots");
        Register("GEAR_LongUnderwearStart","GEAR_LongUnderwear");
        harmony.Patch(refresh,transpiler:new HarmonyMethod(typeof(Wardrobe),nameof(StoryRenderers)));
        harmony.Patch(type.GetMethod("Start",Flags),transpiler:new HarmonyMethod(typeof(Wardrobe),nameof(LocalModels)));
    }
    void Register(string story,string template){
        if(gears.Contains(story)||!gears.Contains(template))return;
        var source=gears[template];
        var clone=Activator.CreateInstance(source.GetType(),true);
        foreach(var field in source.GetType().GetFields(Flags))
            if(!field.IsStatic)field.SetValue(clone,field.Name=="Name"?story:field.GetValue(source));
        gears.Add(story,clone);
    }
    // MotionVectorRenderer belongs to the newer Survival build.
    static IEnumerable<CodeInstruction> StoryRenderers(IEnumerable<CodeInstruction> instructions){
        foreach(var ins in instructions){
            if(ins.opcode==OpCodes.Call && ins.operand is MethodInfo method &&
               method.Name=="TrackMotion" && method.DeclaringType.Name=="PlayerBodies"){
                ins.opcode=OpCodes.Pop;ins.operand=null;
            }
            yield return ins;
        }
    }
    static IEnumerable<CodeInstruction> LocalModels(IEnumerable<CodeInstruction> instructions){
        foreach(var ins in instructions){
            if(ins.opcode==OpCodes.Call && ins.operand is MethodInfo method && method.DeclaringType.Name=="Clothing"){
                if(method.Name=="LoadMesh"){
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    ins.operand=AccessTools.Method(typeof(Wardrobe),nameof(Model));
                }
                if(method.Name=="LoadMaterial")ins.operand=AccessTools.Method(typeof(Wardrobe),nameof(UsePrefabMaterial));
                if(method.Name=="SourceFromPrefabs")ins.operand=AccessTools.Method(typeof(Wardrobe),nameof(Garment));
            }
            yield return ins;
        }
    }
    static Material UsePrefabMaterial(string unused)=>null;
    static GameObject LocalGear(string name)=>Resources.Load<GameObject>(name)??Resources.Load<GameObject>("Gear/"+name);
    static Mesh Garment(string name,object entry,object fit,out Material[] materials){
        return MeshFrom(name,(bool)Read(entry,"Normal"),out materials,out _);
    }
    static Mesh Model(string key,out Material[] materials,out SkinnedMeshRenderer skin,string name){
        return MeshFrom(name,false,out materials,out skin);
    }
    static Mesh MeshFrom(string name,bool normal,out Material[] materials,out SkinnedMeshRenderer skin){
        materials=Array.Empty<Material>();skin=null;
        var obj=LocalGear(name);
        if(!obj)return null;
        var inspect=obj.GetComponent<Inspect>();
        var root=inspect?(normal?inspect.m_NormalMesh:inspect.m_InspectModeMesh):null;
        if(!root)root=obj;
        var mesh=root.GetComponentInChildren<MeshFilter>(true);
        if(mesh&&mesh.sharedMesh){
            var renderer=mesh.GetComponent<Renderer>();
            if(renderer)materials=renderer.sharedMaterials.ToArray();
            return mesh.sharedMesh;
        }
        skin=root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if(!skin)return null;
        materials=skin.sharedMaterials.ToArray();
        return skin.sharedMesh;
    }
    public object Attach(GameObject body,object sex)=>attach.Invoke(null,new[]{body,sex});
    public void Tick()=>update.Invoke(null,null);
    public static string Capture(PlayerManager player){
        var slots=new List<string>();
        for(int r=0;r<(int)ClothingRegion.NumRegions;r++){
            var region=(ClothingRegion)r;
            for(int l=0;l<PlayerManager.GetNumLayersForClothingRegion(region);l++){
                var obj=player.GetClothingInSlot(region,(ClothingLayer)l);
                if(!obj)continue;
                string name=obj.name.Replace("(Clone)","").Trim();
                if(!name.StartsWith("GEAR_"))name=obj.m_GearName;
                if(name!=null&&name.StartsWith("GEAR_"))slots.Add(r+":"+l+":"+name);
            }
        }
        return string.Join(";",slots);
    }
    string Zone(string key)=>gears.Contains(key)?(string)Read(gears[key],"Zone"):"";
    public void Dress(object wardrobe,string snapshot){
        var pieces=new List<object>();
        var zones=new HashSet<string>();
        void Add(byte r,byte l,string name){
            var part=Activator.CreateInstance(item);
            region.SetValue(part,r);layer.SetValue(part,l);gear.SetValue(part,name);
            pieces.Add(part);zones.Add(Zone(name));
        }
        foreach(string slot in snapshot.Split(';',StringSplitOptions.RemoveEmptyEntries)){
            var p=slot.Split(':');
            if(gears.Contains(p[2]) && LocalGear(p[2]))Add(byte.Parse(p[0]),byte.Parse(p[1]),p[2]);
        }
        // Visual base layers only. Never add equipment to the player's inventory.
        if(!zones.Contains("torso"))Add((byte)ClothingRegion.Chest,0,"GEAR_PlaidShirt");
        if(!zones.Contains("legs"))Add((byte)ClothingRegion.Legs,0,"GEAR_Jeans");
        var outfit=Array.CreateInstance(item,pieces.Count);
        for(int i=0;i<pieces.Count;i++)outfit.SetValue(pieces[i],i);
        set.Invoke(null,new object[]{wardrobe,outfit});
        log("Outfit requested "+snapshot+" fitted="+string.Join(",",(string[])wanted.GetValue(wardrobe)));
    }
    public bool Refresh(object wardrobe){
        refresh.Invoke(null,new[]{wardrobe});
        var clothes=(IDictionary)worn.GetValue(wardrobe);
        var zones=new HashSet<string>();
        foreach(DictionaryEntry piece in clothes){
            var obj=(GameObject)piece.Value;
            if(obj&&obj.GetComponent<SkinnedMeshRenderer>()?.sharedMesh!=null)zones.Add(Zone((string)piece.Key));
        }
        return zones.Contains("torso")&&zones.Contains("legs");
    }
    public string Visible(object wardrobe)=>string.Join(",",((IDictionary)worn.GetValue(wardrobe)).Keys.Cast<string>());
}
#endif
