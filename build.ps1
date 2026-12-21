$ErrorActionPreference = 'Stop'
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /reference:System.Windows.Forms.dll "/out:$PSScriptRoot\EndfieldSteam.exe" "$PSScriptRoot\EndfieldSteamDirect.cs" "$PSScriptRoot\PortablePaths.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
