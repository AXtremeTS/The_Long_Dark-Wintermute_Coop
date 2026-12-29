param([ValidateSet("wintermute","episode5")]$Build="wintermute",
 [ValidateRange(1,3)][int]$Count=1,[switch]$Smoke,[switch]$Story,[switch]$Play,

 [ValidateRange(-1,2)][int]$Seat=-1,
 [string]$Address='127.0.0.1',
 [Guid]$Campaign=[Guid]::Empty,[switch]$Resume,[switch]$Menu,[switch]$Objects,[switch]$Scripted,[switch]$Team,
 [ValidateRange(1024,65535)][int]$Port=31854)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$game=Split-Path $root
$source="$root\lab\$Build"
if($Scripted -and $Team){throw 'Choose one story scenario'}
if($Scripted -or $Team){$Objects=$true}
$env:WMC_TEAMTEST=if($Team){'1'}else{'0'}
$env:WMC_GRAPHTEST=if($Scripted){'1'}else{'0'}
if($Objects -and !($Smoke -and $Story -and $Menu -and $Resume -and $Count -eq 2)){throw "Use -Objects with -Smoke -Story -Menu -Resume -Count 2 and the disposable hangar campaign"}
$env:WMC_OBJECTTEST=if($Objects){'1'}else{'0'}
if($Smoke -eq $Play){throw 'Choose either -Smoke or -Play'}
if(($Play -or $Story) -and $Build -ne 'wintermute'){throw 'Episode 1 only for gameplay tests'}
if($Play -and $Story){throw "Use -Story only for smoke tests"}
if($Play -and $Count -lt 2){throw 'Specify -Count 2 or -Count 3'}
if($Seat -ge 0 -and (!$Play -or $Seat -ge $Count)){throw 'Seat requires -Play and must be less than the number of players'}
if($Seat -gt 0 -and $Campaign -eq [Guid]::Empty){throw 'Supply the host campaign ID using -Campaign'}
$ip=$null
if(![Net.IPAddress]::TryParse($Address,[ref]$ip) -or $ip.AddressFamily -ne 'InterNetwork' -or
    $ip.ToString() -ne $Address -or $ip.GetAddressBytes()[0] -notin (1..223)){throw 'Use the host LAN or VPN IPv4 address without a port.'}
if($Resume -and $Campaign -eq [Guid]::Empty){throw "Supply -Campaign to resume"}
if($Campaign -eq [Guid]::Empty){$Campaign=[Guid]::NewGuid()}
$env:WMC_RESUME=$null
if($Resume){
 $env:WMC_RESUME=(Get-Content "$root\lab\$Build-p0\Campaigns\$($Campaign.ToString('N'))\Checkpoints\current" -Raw).Trim()
 foreach($n in 0..($Count-1)){
  $local=Get-Content "$root\lab\$Build-p$n\Campaigns\$($Campaign.ToString('N'))\Checkpoints\current" -Raw
  if($local.Trim() -ne $env:WMC_RESUME){throw 'Checkpoints do not match'}
 }
}
if($Seat -eq 0){Write-Output "Waiting for peers with campaign ID $Campaign"}
$expected=(Import-Csv "$root\tools\builds.csv" | Where-Object {$_.Path.EndsWith("tld_dlc\$Build\GameAssembly.dll")}).Hash
if((Get-FileHash "$game\tld_dlc\$Build\GameAssembly.dll").Hash -ne $expected -or (Get-FileHash "$source\GameAssembly.dll").Hash -ne $expected){throw "Story game changed. Rebuild the isolated lab."}
$processes=@()
$folders=@()
try {
 for($i=0;$i -lt $Count;$i++){
    if($Seat -ge 0 -and $i -ne $Seat){continue}
    $dst="$root\lab\$Build-p$i"
    if(!$Resume -and (Test-Path "$dst\Campaigns\$($Campaign.ToString('N'))")){throw 'This test campaign already exists. Choose a fresh campaign.'}
    if(Get-Process tld -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq "$dst\tld.exe"}){throw "Already running $dst"}
    if(!(Test-Path "$dst\tld.exe")){
        New-Item -ItemType Directory -Path "$dst\Mods","$dst\UserData" -Force | Out-Null
        Copy-Item "$source\*.dll","$source\*.exe" -Destination $dst
        New-Item -ItemType Junction -Path "$dst\tld_Data" -Target "$game\tld_dlc\$Build\tld_Data" | Out-Null
        robocopy "$source\MelonLoader" "$dst\MelonLoader" /E /XD Logs cpp2il_out /XF Latest.log /R:1 /W:1 /NFL /NDL /NJH /NJS | Out-Null
        if($LASTEXITCODE -ge 8){throw 'Loader copy failed'}
        Copy-Item "$source\UserData\Loader.cfg" "$dst\UserData"
    }
    $Build | Set-Content "$dst\lab.profile" -Encoding ASCII
    Copy-Item "$root\out\WintermuteCoop.$Build.dll" "$dst\Mods" -Force
    foreach($marker in 'ready.txt','stop.txt'){if(Test-Path "$dst\$marker"){Remove-Item -LiteralPath "$dst\$marker"}}
    $env:WMC_DIR=$dst
    $env:WMC_ROLE=if($Menu){'menu'}elseif($i -eq 0){'host'}else{'guest'}

    $env:WMC_CAMPAIGN=$Campaign.ToString('N')
    $env:WMC_PLAYER="Player$i"
    $env:WMC_SEAT="$i"
    $env:WMC_PORT="$Port"
    $env:WMC_ADDRESS=$Address
    $env:WMC_SMOKE=if($Smoke){'1'}else{'0'}
    $env:WMC_STORY=if($Story){'1'}else{'0'}
    $env:WMC_PEERS="$($Count-1)"
    $flags=if($Story){"-batchmode -force-d3d11 -screen-fullscreen 0 -screen-width 640 -screen-height 480 -logFile test.log"}else{"-batchmode -nographics -logFile test.log"}
    if($Play){
        $flags="-force-d3d11 -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile play.log"
        Start-Process "$dst\tld.exe" -WorkingDirectory $dst -ArgumentList $flags -WindowStyle Normal
        if($i -eq 0){Start-Sleep -Seconds 2}
        continue
    }
    $p=Start-Process "$dst\tld.exe" -WorkingDirectory $dst -ArgumentList $flags -WindowStyle Hidden -PassThru
    $processes+=$p
    $folders+=$dst
    if($i -eq 0){Start-Sleep -Seconds 2}
 }
 if($Play){
    if($Menu){Write-Output 'Choose Host or Load in the first window, then Join in the other window.'}
    else{Write-Output "Episode 1 lab session $Campaign"}
    return
 }
 $end=(Get-Date).AddSeconds($(if($Story){420}else{85}))
 do {
    Start-Sleep -Milliseconds 500
    foreach($p in $processes){if($p.HasExited){throw "Game process $($p.Id) exited $($p.ExitCode)"}}
    if(@($folders | Where-Object {!(Test-Path "$_\ready.txt")}).Count -eq 0){
        if($Objects){
            'stop' | Set-Content "$($folders[0])\stop.txt"
            if(!$processes[1].WaitForExit(32000) -or !(Select-String -Quiet -SimpleMatch 'Host disconnected. Ending co-op session.' -Path "$($folders[1])\MelonLoader\Latest.log")){throw "Guest did not exit after host loss"}
            Write-Output 'PASS guest ended after host exit'
            break
        }
        Write-Output "PASS $Build x$Count"
        foreach($dst in $folders){'stop' | Set-Content "$dst\stop.txt"}
        break
    }
    if((Get-Date) -gt $end){throw 'No ready marker'}
 }while($true)
} finally {
 foreach($p in $processes){if(!$p.WaitForExit(3000)){$p.Kill()}}
 foreach($dst in $folders){Get-Content "$dst\MelonLoader\Latest.log" -Tail 15}
}
