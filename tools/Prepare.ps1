param([switch]$AllBuilds)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$game=Split-Path $root
Push-Location $root
try{
    foreach($entry in Import-Csv "$root\tools\builds.csv"){
        $rel=$entry.Path
        if(!$AllBuilds -and $rel.StartsWith("tld_dlc\episode5")){continue}
        if((Get-FileHash -LiteralPath "$game\$rel").Hash -ne $entry.Hash){throw "Unsupported build: $rel"}
    }
    $builds=if($AllBuilds){@("wintermute","episode5")}else{@("wintermute")}
    foreach($build in $builds){
        if(!(Test-Path "$root\lab\$build\MelonLoader\Il2CppAssemblies\Assembly-CSharp.dll")){
            & ./tools/Lab.ps1 -Build $build
        }
        & ./tools/Build.ps1 -Build $build
    }
}finally{Pop-Location}
