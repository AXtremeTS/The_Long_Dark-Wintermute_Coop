$ErrorActionPreference="Stop"
$root=Split-Path $PSScriptRoot
$game=Split-Path $root
if(!(Test-Path "$root\reports\baseline.csv")){
    foreach($item in Import-Csv "$root\tools\builds.csv"){
        if($item.Path -like 'tld_dlc\episode5\*' -and !(Test-Path "$game\tld_dlc\episode5")){continue}
        if((Get-FileHash -LiteralPath "$game\$($item.Path)").Hash -ne $item.Hash){throw "Unsupported version of $($item.Path)"}
    }
    Write-Output "Verified developer dependencies. No private baseline available to compare saves."
    return
}
foreach($item in Import-Csv "$root\reports\baseline.csv"){
    if((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash){throw "Changed: $($item.Path)"}
}
$original="$env:LOCALAPPDATA\Hinterland\TheLongDark"
$backup="$root\lab\save-backup"
foreach($item in Get-ChildItem $backup -Recurse -File){
    $target=Join-Path $original $item.FullName.Substring($backup.Length+1)
    if((Get-FileHash -LiteralPath $item.FullName).Hash -ne (Get-FileHash -LiteralPath $target).Hash){throw "Changed: $target"}
}
Write-Output "Verified original game and loader hashes, 13bit and backed-up local save files."
