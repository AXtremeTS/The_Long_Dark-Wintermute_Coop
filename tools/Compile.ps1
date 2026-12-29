param([string]$Name,[string[]]$Sources,[string[]]$Extra=@(),[switch]$Exe)
$ErrorActionPreference="Stop"
$root=Split-Path $PSScriptRoot
$dotnet=Split-Path (Get-Command dotnet.exe).Source
$csc=Join-Path $dotnet "sdk\$(dotnet --version)\Roslyn\bincore\csc.dll"
$fx=Get-ChildItem "$dotnet\shared\Microsoft.NETCore.App\6.*" -Directory | Sort-Object {[version]$_.Name} | Select-Object -Last 1
if(!$fx){throw "Install .NET 6 runtime for MelonLoader"}
$refs=Get-ChildItem "$fx\*.dll" | Where-Object {$_.Name -match '^(System\.|System.dll|netstandard|mscorlib|Microsoft.CSharp)' -and $_.Name -notmatch 'Native'} | ForEach-Object FullName
$target=if($Exe){"exe"}else{"library"}
New-Item -ItemType Directory -Force "$root\out" | Out-Null
$argsFile="$root\out\$Name.rsp"
@("-nostdlib","-nologo","-langversion:10","-define:$(($Name.Split('.'))[-1])","-target:$target","-optimize+","-out:""$root\out\$Name.dll""") + @(($refs+$Extra) | ForEach-Object {"-r:""$_"""}) + @($Sources | ForEach-Object {"""$_"""}) | Set-Content $argsFile -Encoding UTF8
& dotnet $csc -noconfig "@$argsFile"
if($LASTEXITCODE){throw "Build failed"}
if($Exe){'{"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":"6.0.0"}}}' | Set-Content "$root\out\$Name.runtimeconfig.json" -Encoding ASCII}
