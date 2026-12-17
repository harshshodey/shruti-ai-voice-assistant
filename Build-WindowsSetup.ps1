# From a clean, reviewed checkout, scan source and archives before publishing.
$ErrorActionPreference='Stop'
$archive=Join-Path $PSScriptRoot 'dist\Shruti-1.0.0-rc.3-source.zip'
& (Join-Path $PSScriptRoot 'package.ps1') -Version '1.0.0-rc.3'
$out=Join-Path $PSScriptRoot 'dist\Shruti-Setup-1.0.0-rc.3.exe'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /platform:x64 /target:winexe "/win32icon:$PSScriptRoot\shruti.ico" "/resource:$archive,source" "/out:$out" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll (Join-Path $PSScriptRoot 'tools\WindowsSetup.cs')
if($LASTEXITCODE){throw 'Installer build failed.'}
Get-FileHash -LiteralPath $out
