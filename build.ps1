param([string]$DependencyDirectory = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
$DependencyDirectory = [IO.Path]::GetFullPath($DependencyDirectory)
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$speechPath = Get-ChildItem (Join-Path $env:WINDIR 'Microsoft.NET/assembly/GAC_MSIL/System.Speech') -Filter System.Speech.dll -Recurse | Select-Object -First 1 -ExpandProperty FullName
if (-not $speechPath) { throw 'Windows System.Speech is unavailable on this computer.' }
$outputPath = Join-Path $PSScriptRoot 'Shruti.exe'
$sourcePath = @((Join-Path $PSScriptRoot 'Program.cs'), (Join-Path $PSScriptRoot 'TaskContext.cs'), (Join-Path $PSScriptRoot 'LocalIntent.cs'), (Join-Path $PSScriptRoot 'WindowsControls.cs'), (Join-Path $PSScriptRoot 'WebResearch.cs'), '/reference:System.Management.dll')
$sourcePath += (Join-Path $PSScriptRoot 'ScreenReader.cs')
foreach($namespace in 'Foundation','Media','Graphics','Globalization','Storage') {
    $sourcePath += "/reference:$env:WINDIR\System32\WinMetadata\Windows.$namespace.winmd"
}
$sourcePath += '/reference:System.Runtime.dll','/reference:System.Runtime.InteropServices.WindowsRuntime.dll'
$sourcePath += (Join-Path $PSScriptRoot 'ShrutiStyle.cs')
$sourcePath += (Join-Path $PSScriptRoot 'DailyBriefing.cs')
$sourcePath += (Join-Path $PSScriptRoot 'BrowserControls.cs')
$sourcePath += (Join-Path $PSScriptRoot 'StudyWorkspace.cs')
$sourcePath += (Join-Path $PSScriptRoot 'DesktopProductivity.cs')
$sourcePath += (Join-Path $PSScriptRoot 'DocumentCreator.cs')
$sourcePath += (Join-Path $PSScriptRoot 'PastPapers.cs')
$sourcePath += (Join-Path $PSScriptRoot 'ExamSimulator.cs')
$sourcePath += (Join-Path $PSScriptRoot 'NimcetBank.cs')
$sourcePath += (Join-Path $PSScriptRoot 'MathTutor.cs')
$sourcePath += (Join-Path $PSScriptRoot 'CodingTutor.cs')
$sourcePath += (Join-Path $PSScriptRoot 'CodingBoard.cs')
$sourcePath += (Join-Path $PSScriptRoot 'WordProblem.cs')
$sourcePath += (Join-Path $PSScriptRoot 'PdfQuestion.cs')
$sourcePath += (Join-Path $PSScriptRoot 'MathBoard.cs')
$sourcePath += (Join-Path $PSScriptRoot 'EquationScan.cs')
$sourcePath += (Join-Path $PSScriptRoot 'ExamHistory.cs')
$sourcePath += (Join-Path $PSScriptRoot 'StudyCoach.cs')
$sourcePath += (Join-Path $PSScriptRoot 'StudyPlanner.cs')
$sourcePath += (Join-Path $PSScriptRoot 'QuizHistory.cs')
$sourcePath += (Join-Path $PSScriptRoot 'StudyQuiz.cs')
$sourcePath += (Join-Path $PSScriptRoot 'PdfStudy.cs')
$sourcePath += (Join-Path $PSScriptRoot 'LocalFiles.cs')
$sourcePath += (Join-Path $PSScriptRoot 'Inbox.cs')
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
$wakePath = Join-Path $PSScriptRoot 'WakeListening.cs'
$wakeDiagnosticPath = Join-Path $PSScriptRoot 'WakeDiagnostics.cs'
$conversationDiagnosticPath = Join-Path $PSScriptRoot 'ConversationDiagnostics.cs'
$echoPath = Join-Path $PSScriptRoot 'PlaybackEchoReference.cs'
$quantityPath = Join-Path $PSScriptRoot 'QuantityFacts.cs'
$frameworkPath = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$audioCore = Join-Path $DependencyDirectory 'NAudio.Core.dll'
$audioWinmm = Join-Path $DependencyDirectory 'NAudio.WinMM.dll'
$audioWasapi = Join-Path $DependencyDirectory 'NAudio.Wasapi.dll'
foreach($dependency in @($audioCore,$audioWinmm,$audioWasapi)){if(-not (Test-Path -LiteralPath $dependency)){throw 'Audio dependencies are missing. Run setup.ps1 first.'}}
& $compilerPath /nologo "/win32icon:$PSScriptRoot/shruti.ico" /target:winexe /platform:x64 "/out:$outputPath" "/reference:$frameworkPath/WPF/UIAutomationClient.dll" "/reference:$frameworkPath/WPF/UIAutomationTypes.dll" "/reference:$frameworkPath/WPF/WindowsBase.dll" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll /reference:System.Security.dll "/reference:$speechPath" "/reference:$frameworkPath/netstandard.dll" "/reference:$audioCore" "/reference:$audioWinmm" "/reference:$audioWasapi" $sourcePath $sessionPath $brainPath $geminiPath $openRouterPath $offlinePath $diagnosticPath $providerDiagnosticPath $streamingPath $orbPath $overlayPath $keyboardPath $lifecyclePath $wakePath $wakeDiagnosticPath $conversationDiagnosticPath $echoPath $quantityPath (Join-Path $PSScriptRoot 'LocalReminders.cs') (Join-Path $PSScriptRoot 'ProactiveAlerts.cs') (Join-Path $PSScriptRoot 'LocalAlarms.cs') (Join-Path $PSScriptRoot 'CalendarSkill.cs') (Join-Path $PSScriptRoot 'Organizer.cs') (Join-Path $PSScriptRoot 'Everyday.cs') (Join-Path $PSScriptRoot 'Routines.cs') (Join-Path $PSScriptRoot 'Messaging.cs') "/reference:$frameworkPath/System.Runtime.WindowsRuntime.dll" (Join-Path $PSScriptRoot 'FinalSpeech.cs') (Join-Path $PSScriptRoot 'WhatsAppCalling.cs') (Join-Path $PSScriptRoot 'TimerAlarm.cs') (Join-Path $PSScriptRoot 'VoiceTimer.cs') (Join-Path $PSScriptRoot 'WeatherSkill.cs') (Join-Path $PSScriptRoot 'PersonalMemory.cs') (Join-Path $PSScriptRoot 'MusicSkill.cs')
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Output 'Built Shruti.exe. Double-click it to start.'


