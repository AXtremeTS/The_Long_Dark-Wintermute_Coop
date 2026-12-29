$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot)
try{
  $compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
  if(!(Test-Path out/WintermuteCoop.wintermute.dll)){throw 'Compile the mod first'}
  & $compiler /nologo /optimize+ /platform:x64 /target:winexe /codepage:65001 /out:out\Installer.exe /resource:out\WintermuteCoop.wintermute.dll,WintermuteCoop.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll installer\Install.cs installer\Window.cs installer\LauncherIcon.cs
  if($LASTEXITCODE){throw 'Installer build failed'}
  $hash=Get-FileHash out/Installer.exe
  "$($hash.Hash.ToLowerInvariant())  Installer.exe" | Set-Content out/SHA256SUMS.txt -Encoding ASCII
  $hash
}finally{Pop-Location}
