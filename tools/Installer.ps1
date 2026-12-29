$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot)
try{
  $compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
  if(!(Test-Path out/WintermuteCoop.wintermute.dll)){throw 'Compile the mod first'}
  & $compiler /nologo /optimize+ /platform:x64 /target:winexe /codepage:65001 /out:out\WintermuteCoop-Setup.exe /resource:out\WintermuteCoop.wintermute.dll,WintermuteCoop.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll installer\Install.cs installer\Window.cs
  if($LASTEXITCODE){throw 'Installer build failed'}
  Get-FileHash out/WintermuteCoop-Setup.exe
}finally{Pop-Location}
