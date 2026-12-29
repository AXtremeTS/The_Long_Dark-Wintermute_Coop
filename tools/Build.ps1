param([ValidateSet("wintermute","episode5","both")]$Build="both")
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
Push-Location $root
try{
foreach($b in @("wintermute","episode5")){
 if($Build -ne 'both' -and $Build -ne $b){continue}
 $m="$root\lab\$b\MelonLoader"
 $il="$m\Il2CppAssemblies"
 $refs=@("$m\net6\MelonLoader.dll","$m\net6\0Harmony.dll","$m\net6\Il2CppInterop.Runtime.dll")
 $refs+=@("Il2Cppmscorlib","Assembly-CSharp","UnityEngine.CoreModule","UnityEngine.IMGUIModule","UnityEngine.VideoModule","UnityEngine.TextRenderingModule","UnityEngine.AnimationModule","UnityEngine.InputLegacyModule","UnityEngine.PhysicsModule","Il2CppSystem") | ForEach-Object {"$il\$_.dll"}
 if(Test-Path "$il\Il2CppTLD.PDID.dll"){$refs+="$il\Il2CppTLD.PDID.dll"}
 & ./tools/Compile.ps1 -Name "WintermuteCoop.$b" -Sources (Get-ChildItem src/*.cs | ForEach-Object FullName) -Extra $refs
}
}finally{Pop-Location}
