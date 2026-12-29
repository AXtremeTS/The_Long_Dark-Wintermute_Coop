$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
Push-Location $root
try{
    New-Item -ItemType Directory -Path out -Force | Out-Null
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip=Join-Path $root 'out\WintermuteCoop-source.zip'
    $stream=[IO.File]::Open($zip,[IO.FileMode]::Create)
    try{
        $archive=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create,$true)
        try{
            # Explicit allow list. Never ship local save data, game files or mod binaries.
            foreach($entry in Get-ChildItem -Path 'tools/*.ps1','tools/*.cs','src/*.cs','tests/*.cs','installer/*.cs','tools/builds.csv','.gitignore','.gitattributes','README.md','CHANGELOG.md','EPISODE1.md','Play Episode 1 Lab.cmd','Load Episode 1 Lab.cmd' -File){
                $name=$entry.FullName.Substring($root.Length+1).Replace('\','/')
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$entry.FullName,"WintermuteCoop/$name") | Out-Null
            }
        }finally{$archive.Dispose()}
    }finally{$stream.Dispose()}
    Get-Item $zip | Select-Object FullName,Length
}finally{Pop-Location}
