param([string]$DependencyDirectory = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
$DependencyDirectory = [IO.Path]::GetFullPath($DependencyDirectory)
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$speechPath = Get-ChildItem (Join-Path $env:WINDIR 'Microsoft.NET/assembly/GAC_MSIL/System.Speech') -Filter System.Speech.dll -Recurse | Select-Object -First 1 -ExpandProperty FullName
if (-not $speechPath) { throw 'Windows System.Speech is unavailable on this computer.' }
$outputPath = Join-Path $PSScriptRoot 'Shruti.exe'
$sourcePath = Join-Path $PSScriptRoot 'Program.cs'
$sessionPath = Join-Path $PSScriptRoot 'CompanionSession.cs'
$brainPath = Join-Path $PSScriptRoot 'LocalBrain.cs'
$geminiPath = Join-Path $PSScriptRoot 'GeminiProvider.cs'
$openRouterPath = Join-Path $PSScriptRoot 'OpenRouterProvider.cs'
$offlinePath = Join-Path $PSScriptRoot 'OfflineSpeech.cs'
$diagnosticPath = Join-Path $PSScriptRoot 'Diagnostics.cs'
$providerDiagnosticPath = Join-Path $PSScriptRoot 'ProviderDiagnostics.cs'
$streamingPath = Join-Path $PSScriptRoot 'StreamingSpeech.cs'
$orbPath = Join-Path $PSScriptRoot 'AssistantOrb.cs'
$overlayPath = Join-Path $PSScriptRoot 'OrbOverlay.cs'
$lifecyclePath = Join-Path $PSScriptRoot 'ConversationLifecycle.cs'
$keyboardPath = Join-Path $PSScriptRoot 'LeftAltHook.cs'
$frameworkPath = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$audioCore = Join-Path $DependencyDirectory 'NAudio.Core.dll'
$audioWinmm = Join-Path $DependencyDirectory 'NAudio.WinMM.dll'
$audioWasapi = Join-Path $DependencyDirectory 'NAudio.Wasapi.dll'
foreach($dependency in @($audioCore,$audioWinmm,$audioWasapi)){if(-not (Test-Path -LiteralPath $dependency)){throw 'Audio dependencies are missing. Run setup.ps1 first.'}}
& $compilerPath /nologo /target:winexe /platform:x64 "/out:$outputPath" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll "/reference:$speechPath" "/reference:$frameworkPath/netstandard.dll" "/reference:$audioCore" "/reference:$audioWinmm" "/reference:$audioWasapi" $sourcePath $sessionPath $brainPath $geminiPath $openRouterPath $offlinePath $diagnosticPath $providerDiagnosticPath $streamingPath $orbPath $overlayPath $keyboardPath $lifecyclePath
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Output 'Built Shruti.exe. Double-click it to start.'


