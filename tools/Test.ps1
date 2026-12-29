$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot)
try{
  & ./tools/Compile.ps1 -Name Loopback -Sources @('src/Session.cs','src/World.cs','src/Checkpoint.cs','tests/Loopback.cs') -Exe
  dotnet out/Loopback.dll
  if($LASTEXITCODE){throw 'Loopback failed'}
}finally{Pop-Location}
