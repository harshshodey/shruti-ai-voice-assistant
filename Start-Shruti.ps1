# This launcher supplies provider credentials only to the separate Node backend.
# It never saves them. The Windows desktop process does not receive provider keys.
param([string]$DiagnosticMode, [string]$DiagnosticReport)
$ErrorActionPreference = 'Stop'
$backendProcess = $null
try {
    do {
    $ready = $false
    $health = $null
    try {
        $health = Invoke-RestMethod 'http://127.0.0.1:17861/health' -TimeoutSec 2
    } catch { $health = $null } # PowerShell 5 and 7 use different network exception types.
    if($health){
        if ($health.service -ne 'shruti-tts') { throw 'Port 17861 is used by another application.' }
        throw 'A Shruti companion is already running. Exit the existing Shruti tray instance before opening another launcher.'
    }
    if (-not $ready) {
        $sessionCredential = [Guid]::NewGuid().ToString('N')
        $nodePath = Join-Path $PSScriptRoot 'runtime\node-v24.24.0-win-x64\node.exe'
        if (!(Test-Path -LiteralPath $nodePath)) { $nodePath = (Get-Command node -CommandType Application -ErrorAction Stop).Source }
        # Read the saved user setting even when the launching tool has a stale environment.
        $providerCredential = [Environment]::GetEnvironmentVariable('INWORLD_API_KEY', 'User')
        if ([string]::IsNullOrWhiteSpace($providerCredential)) {
            $providerCredential = [Environment]::GetEnvironmentVariable('INWORLD_API_KEY', 'Process')
        }
        # Missing keys are reported through the optional tray error view after a speech request.
        $backendInfo = New-Object Diagnostics.ProcessStartInfo
        $backendInfo.FileName = $nodePath
        $backendInfo.Arguments = '"' + (Join-Path $PSScriptRoot 'server/server.mjs') + '"'
        $backendInfo.WorkingDirectory = $PSScriptRoot
        $backendInfo.UseShellExecute = $false
        $backendInfo.CreateNoWindow = $true
        $backendInfo.EnvironmentVariables['INWORLD_API_KEY'] = $providerCredential
        $geminiCredential = [Environment]::GetEnvironmentVariable('GEMINI_API_KEY', 'User')
        if ([string]::IsNullOrWhiteSpace($geminiCredential)) { $geminiCredential = [Environment]::GetEnvironmentVariable('GEMINI_API_KEY', 'Process') }
        $backendInfo.EnvironmentVariables['GEMINI_API_KEY'] = $geminiCredential
        $openRouterCredential = [Environment]::GetEnvironmentVariable('OPENROUTER_API_KEY', 'User')
        if ([string]::IsNullOrWhiteSpace($openRouterCredential)) { $openRouterCredential = [Environment]::GetEnvironmentVariable('OPENROUTER_API_KEY', 'Process') }
        $backendInfo.EnvironmentVariables['OPENROUTER_API_KEY'] = $openRouterCredential
        $backendInfo.EnvironmentVariables['SHRUTI_SESSION_TOKEN'] = $sessionCredential
        $backendProcess = [Diagnostics.Process]::Start($backendInfo)
        $backendInfo.EnvironmentVariables.Remove('INWORLD_API_KEY')
        $backendInfo.EnvironmentVariables.Remove('GEMINI_API_KEY')
        $backendInfo.EnvironmentVariables.Remove('OPENROUTER_API_KEY')
        $backendInfo.EnvironmentVariables.Remove('SHRUTI_SESSION_TOKEN')
        $openRouterCredential = $null
        $geminiCredential = $null
        $providerCredential = $null
        for ($attempt = 0; $attempt -lt 30; $attempt++) {
            if ($backendProcess.HasExited) { throw 'The local speech server could not start.' }
            try {
                $health = Invoke-RestMethod 'http://127.0.0.1:17861/health' -TimeoutSec 1
                if ($health.service -eq 'shruti-tts') { $ready = $true; break }
            } catch { }
            Start-Sleep -Milliseconds 200
        }
        if (-not $ready) { throw 'The local speech server did not become ready.' }
    }
    $desktopInfo = New-Object Diagnostics.ProcessStartInfo
    $desktopInfo.FileName = Join-Path $PSScriptRoot 'Shruti.exe'
    $desktopInfo.WorkingDirectory = $PSScriptRoot
    $desktopInfo.UseShellExecute = $false
    $desktopInfo.EnvironmentVariables.Remove('INWORLD_API_KEY')
    $desktopInfo.EnvironmentVariables.Remove('GEMINI_API_KEY')
    $desktopInfo.EnvironmentVariables.Remove('OPENROUTER_API_KEY')
    $desktopInfo.EnvironmentVariables['SHRUTI_SESSION_TOKEN'] = $sessionCredential
    if($DiagnosticMode){
        if($DiagnosticMode -notmatch '^--[a-z0-9-]+$' -or [string]::IsNullOrWhiteSpace($DiagnosticReport) -or $DiagnosticReport.Contains('"')){throw 'Use a diagnostic mode and an existing writable report directory.'}
        $desktopInfo.Arguments = $DiagnosticMode + ' "' + [IO.Path]::GetFullPath($DiagnosticReport) + '"'
    }
        $desktopProcess = [Diagnostics.Process]::Start($desktopInfo)
        $desktopInfo.EnvironmentVariables.Remove('SHRUTI_SESSION_TOKEN')
        $sessionCredential = $null
        # Only process IDs and booleans: no credential value, fragment, hash, or command line.
        $statusDirectory = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Shruti'
        [IO.Directory]::CreateDirectory($statusDirectory) | Out-Null
        [ordered]@{ launcherPid=$PID; backendPid=$health.pid; desktopPid=$desktopProcess.Id; backendConfigured=[bool]$health.configured; geminiConfigured=[bool]$health.geminiConfigured; openRouterConfigured=[bool]$health.openRouterConfigured; desktopReceivesInworldKey=$false; desktopReceivesGeminiKey=$false; desktopReceivesOpenRouterKey=$false; checkedUtc=[DateTime]::UtcNow.ToString('o') } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $statusDirectory 'launch-status.json')
        $desktopProcess.WaitForExit()
        $desktopExitCode = $desktopProcess.ExitCode
        $restartRequested = $desktopExitCode -eq 42
        $desktopProcess.Dispose()
        if ($restartRequested -and $backendProcess) {
            if (-not $backendProcess.HasExited) { $backendProcess.Kill(); $backendProcess.WaitForExit() }
            $backendProcess.Dispose(); $backendProcess=$null
        }
    } while ($restartRequested)
    if($DiagnosticMode -and $desktopExitCode -ne 0){throw 'The diagnostic failed. Inspect the specified report without sharing credentials.'}
} catch {
    if($DiagnosticMode){throw}
    Add-Type -AssemblyName System.Windows.Forms
    [System.Windows.Forms.MessageBox]::Show(('Could not launch Shruti: ' + $_.Exception.Message), 'Shruti') | Out-Null
} finally {
    $providerCredential = $null
    $geminiCredential = $null
    $openRouterCredential = $null
    $sessionCredential = $null
    if ($backendProcess) {
        if (-not $backendProcess.HasExited) { $backendProcess.Kill(); $backendProcess.WaitForExit() }
        $backendProcess.Dispose()
    }
}


