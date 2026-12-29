$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot)
try{
  $compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
  if(!(Test-Path out/WintermuteCoop.wintermute.dll)){throw 'Compile the mod first'}
  & $compiler /nologo /optimize+ /platform:x64 /target:winexe /codepage:65001 /out:out\Installer.exe /resource:out\WintermuteCoop.wintermute.dll,WintermuteCoop.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll installer\Install.cs installer\Window.cs installer\LauncherIcon.cs installer\Updates.cs
  if($LASTEXITCODE){throw 'Installer build failed'}
  $version=([version](Get-Item out/Installer.exe).VersionInfo.FileVersion).ToString(3)
  $notes=Get-Content CHANGELOG.md -Raw
  if(!$notes.Contains("## $version ")){throw "Missing changelog for $version"}
  $zip="out/WintermuteCoop-v$version-Windows-x64.zip"
  Compress-Archive -Path out/Installer.exe,README.md,CHANGELOG.md,EPISODE1.md -DestinationPath $zip -Force
  $hashes=Get-FileHash -Path out/Installer.exe,$zip -Algorithm SHA256
  $hashes | ForEach-Object {"$($_.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_.Path))"} | Set-Content out/SHA256SUMS.txt -Encoding ASCII
  $hashes
}finally{Pop-Location}
