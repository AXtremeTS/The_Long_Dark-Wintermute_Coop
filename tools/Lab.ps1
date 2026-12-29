param([ValidateSet('wintermute','episode5')]$Build='wintermute')
$ErrorActionPreference="Stop"
$root=Split-Path $PSScriptRoot
$game=Split-Path $root
$dst="$root\lab\$Build"
if(Test-Path "$dst\tld.exe"){throw "Already staged $Build"}
& "$PSScriptRoot\Compile.ps1" -Name Probe -Sources "$PSScriptRoot\Probe.cs" -Extra "$game\MelonLoader\net6\MelonLoader.dll"
New-Item -ItemType Directory -Path "$dst\Mods","$dst\UserData" -Force | Out-Null
Copy-Item "$game\tld_dlc\$Build\*.dll","$game\tld_dlc\$Build\*.exe","$game\winhttp.dll" -Destination $dst
# No copies or modifications of large game assets. Unity reads the original data.
New-Item -ItemType Junction -Path "$dst\tld_Data" -Target "$game\tld_dlc\$Build\tld_Data" | Out-Null
robocopy "$game\MelonLoader" "$dst\MelonLoader" /E /XD Logs Il2CppAssemblies cpp2il_out /XF Latest.log /R:1 /W:1 /NFL /NDL /NJH /NJS | Out-Null
if ($LASTEXITCODE -ge 8){throw "Loader staging failed"}
(Get-Content "$game\UserData\Loader.cfg").Replace('hide_console = false','hide_console = true').Replace('disable_start_screen = false','disable_start_screen = true').Replace('force_offline_generation = false','force_offline_generation = true') | Set-Content "$dst\UserData\Loader.cfg" -Encoding ASCII
Copy-Item "$root\out\Probe.dll" "$dst\Mods"
$p=Start-Process "$dst\tld.exe" -WorkingDirectory $dst -WindowStyle Hidden -ArgumentList '-batchmode -nographics -logFile probe.log' -PassThru
if(!$p.WaitForExit(180000)){ $p.Kill(); throw 'Probe timeout' }
Get-Content "$dst\MelonLoader\Latest.log" -Tail 12
