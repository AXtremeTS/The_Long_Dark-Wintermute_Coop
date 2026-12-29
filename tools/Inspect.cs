using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
class Inspect {
 static void Main(string[] args){
    var game=ModuleDefinition.ReadModule(args[0]);
    var mod=ModuleDefinition.ReadModule("../Mods/TLDMultiplayer.dll");
    if(args.Length>1){
        foreach(var t in game.GetTypes().Concat(mod.GetTypes()).Where(t=>args.Skip(1).Contains(t.Name))){
            Console.WriteLine(t.FullName+" : "+t.BaseType);
            if(args.Contains("--props")){foreach(var p in t.Properties)Console.WriteLine(p.PropertyType.Name+" "+p.Name);continue;}
            foreach(var m in t.Methods.Where(m=>!m.IsSpecialName && !m.Name.StartsWith("Native")))Console.WriteLine((m.IsStatic?"static ":"")+m.ReturnType.Name+" "+m.Name+"("+string.Join(", ",m.Parameters.Select(p=>p.ParameterType.Name+" "+p.Name))+")");
            Console.WriteLine(string.Join(" ", t.Properties.Select(p=>p.Name).Concat(t.Fields.Where(f=>!f.Name.StartsWith("Native")).Select(f=>f.Name))));
        }
        return;
    }
    var types=game.GetTypes().ToDictionary(x=>x.FullName);
    var refs=mod.GetTypeReferences().Where(t=>t.Scope.Name==game.Assembly.Name.Name).ToArray();
    var members=mod.GetMemberReferences().Where(t=>t.DeclaringType.Scope.Name==game.Assembly.Name.Name).ToArray();
    Console.WriteLine($"Checking {refs.Length} referenced types, {members.Length} members in {game.Name}");
    foreach(var t in refs)if(!types.ContainsKey(t.FullName))Console.WriteLine("Missing type "+t.FullName);
    foreach(var m in members){
       if(!types.TryGetValue(m.DeclaringType.FullName,out var t)) continue;
       if(!t.Methods.Any(x=>x.FullName==m.FullName)&&!t.Fields.Any(x=>x.FullName==m.FullName))Console.WriteLine("Check "+m.FullName);
    }
 }
}
