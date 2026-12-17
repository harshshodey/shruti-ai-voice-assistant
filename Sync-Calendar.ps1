param([switch]$SelfTest,[switch]$Watch,[switch]$ImportClient,[switch]$ConnectGmail)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
Add-Type -AssemblyName System.Security
Add-Type -AssemblyName System.Web
$root=Join-Path $env:LOCALAPPDATA Shruti
$scope='https://www.googleapis.com/auth/calendar.app.created'
$api='https://www.googleapis.com/calendar/v3/calendars'
$utf=[Text.Encoding]::UTF8
function Get-RandomUrlString {
    $bytes=New-Object byte[] 32
    $rng=[Security.Cryptography.RandomNumberGenerator]::Create()
    try {$rng.GetBytes($bytes)} finally {$rng.Dispose()}
    [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+','-').Replace('/','_')
}
function Get-HashBytes([string]$value) {
    $sha=[Security.Cryptography.SHA256]::Create()
    try {return ,$sha.ComputeHash($utf.GetBytes($value))} finally {$sha.Dispose()}
}
function Save-PrivateState($data) {
    $bytes=[Security.Cryptography.ProtectedData]::Protect($utf.GetBytes(($data | ConvertTo-Json -Compress)), $null,'CurrentUser')
    $temp=$statePath+'.'+[guid]::NewGuid()
    [IO.File]::WriteAllBytes($temp,$bytes)
    if([IO.File]::Exists($statePath)){[IO.File]::Replace($temp,$statePath,$temp+'.bak');[IO.File]::Delete($temp+'.bak')}
    else {[IO.File]::Move($temp,$statePath)}
}
function Read-PrivateFile($path) {
    $bytes=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($path),$null,'CurrentUser')
    $utf.GetString($bytes) | ConvertFrom-Json
}
function Get-Authorization {
    $nonce=Get-RandomUrlString
    $verifier=Get-RandomUrlString
    $challenge=[Convert]::ToBase64String((Get-HashBytes $verifier)).TrimEnd('=').Replace('+','-').Replace('/','_')
    $server=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
    $server.Start()
    try {
        $redirect="http://127.0.0.1:$($server.LocalEndpoint.Port)/"
        $query=[Web.HttpUtility]::ParseQueryString('')
        $query['client_id']=$client.client_id
        $query['redirect_uri']=$redirect
        $query['state']=$nonce
        $query['scope']=$scope
        $query['access_type']='offline'
        $query['prompt']='consent'
        $query['response_type']='code'
        $query['code_challenge_method']='S256'
        $query['code_challenge']=$challenge
        Start-Process ('https://accounts.google.com/o/oauth2/v2/auth?'+$query.ToString())
        $pending=$server.AcceptTcpClientAsync()
        if(!$pending.Wait(600000)){throw 'Timeout'}
        $connection=$pending.Result
        try {
            $stream=$connection.GetStream()
            $stream.ReadTimeout=5000
            $line=([IO.StreamReader]::new($stream)).ReadLine()
            if($line -notmatch '^GET /\?([^ ]+) HTTP/'){throw 'Callback'}
            $reply=[Web.HttpUtility]::ParseQueryString($Matches[1])
            $response=$utf.GetBytes("HTTP/1.1 200 OK`r`nContent-Type: text/plain`r`nCache-Control: no-store`r`nConnection: close`r`n`r`nReturn to the Shruti window to check sign-in.")
            $stream.Write($response,0,$response.Length)
            if($reply['state'] -cne $nonce -or !$reply['code']){throw 'Sign-in cancelled'}
        } finally {$connection.Dispose()}
    } finally {$server.Stop()}
    Request-Token @{grant_type='authorization_code';code=$reply['code'];code_verifier=$verifier;redirect_uri=$redirect}
}
function Request-Token($fields) {
    $fields.client_id=$client.client_id
    $fields.client_secret=$client.client_secret
    Invoke-RestMethod -Method Post -Uri 'https://oauth2.googleapis.com/token' -Body $fields -MaximumRedirection 0 -TimeoutSec 20
}
function New-CalendarPayload($entry) {
    $start=[DateTime]::new([long]$entry.Ticks,[DateTimeKind]::Local)
    $id=[BitConverter]::ToString((Get-HashBytes ("shruti:"+$entry.Ticks+":"+$entry.Title))).Replace('-','').ToLowerInvariant()
    @{id=$id;summary=$entry.Title;start=@{dateTime=$start.ToUniversalTime().ToString('o')};end=@{dateTime=$start.AddHours(1).ToUniversalTime().ToString('o')};reminders=@{useDefault=$false}}
}
function Get-Events($items,$now) {
    foreach($item in $items) {
        if($item.Group -eq 'calendar' -and [long]$item.Ticks -gt $now.Ticks){New-CalendarPayload $item}
    }
}
function Publish-Data($url,$data) {
    Invoke-RestMethod -Method Post -Uri $url -Headers $headers -Body ($utf.GetBytes(($data|ConvertTo-Json -Depth 5 -Compress))) -ContentType 'application/json; charset=utf-8' -MaximumRedirection 0 -TimeoutSec 20
}
if($SelfTest) {
    $now=Get-Date
    $sample=@(@{Group='calendar';Title='Test';Ticks=$now.AddDays(1).Ticks},@{Group='notes';Title='Secret';Ticks=$now.AddDays(2).Ticks},@{Group='calendar';Title='Old';Ticks=$now.AddDays(-1).Ticks})
    $events=@(Get-Events $sample $now)
    if($events.Count -ne 1 -or $events[0].summary -ne 'Test' -or $events[0].id -cnotmatch '^[a-f0-9]{64}$' -or $events[0].id -ne (New-CalendarPayload $sample[0]).id){throw 'Event filtering or duplicate protection failed'}
    if(([datetime]$events[0].end.dateTime - [datetime]$events[0].start.dateTime).TotalMinutes -ne 60){throw 'Duration'}
    if((Get-RandomUrlString).Length -ne 43){throw 'PKCE'}
    $statePath=Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString()+'.bin')
    try {
        Save-PrivateState @{sent=@();calendar='initial'}
        $private=Read-PrivateFile $statePath
        $private.calendar='updated'
        Save-PrivateState $private
        if((Read-PrivateFile $statePath).calendar -ne 'updated'){throw 'Encrypted storage'}
    } finally {if(Test-Path -LiteralPath $statePath){Remove-Item -LiteralPath $statePath}}
    Write-Output 'Offline event filter, duration, stable IDs, verifier length and encrypted storage passed.'
    return
}
$privateClient=Join-Path $root 'google-desktop.bin'
if($ImportClient) {
    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -AssemblyName System.Drawing
    $form=New-Object Windows.Forms.Form
    $form.Text='Shruti - Private Google desktop setup'
    $form.StartPosition='CenterScreen'
    $form.ClientSize=[Drawing.Size]::new(450,180)
    $boxes=foreach($i in 0,1) {
        $label=New-Object Windows.Forms.Label
        $label.Text=@('Desktop client ID','Desktop client secret')[$i]
        $label.SetBounds(12,(10+55*$i),420,20)
        $form.Controls.Add($label)
        $box=New-Object Windows.Forms.TextBox
        $box.UseSystemPasswordChar=$true
        $box.SetBounds(12,(31+55*$i),420,25)
        $box.TabIndex=$i
        $form.Controls.Add($box)
        $box
    }
    $save=New-Object Windows.Forms.Button
    $save.Text='Save encrypted on this PC'
    $save.SetBounds(90,128,270,36)
    $save.DialogResult='OK'
    $form.Controls.Add($save)
    $form.AcceptButton=$save
    try {
        if($form.ShowDialog() -ne 'OK'){return}
        if($boxes[0].Text -cnotmatch '^[a-z0-9-]+\.apps\.googleusercontent\.com$' -or $boxes[1].Text -cnotmatch '^[A-Za-z0-9_-]{20,200}$'){throw 'Invalid desktop credentials'}
        $statePath=$privateClient
        if(Test-Path -LiteralPath $statePath){throw 'Private configuration already exists'}
        Save-PrivateState @{client_id=$boxes[0].Text;client_secret=$boxes[1].Text}
        Write-Output 'Saved private configuration.'
    } finally {$form.Dispose()}
    return
}
$statePath=Join-Path $root 'google-calendar.bin'
$clientPath=Join-Path $root 'google-desktop.json'
if(!(Test-Path -LiteralPath $clientPath) -and !(Test-Path -LiteralPath $privateClient)){Write-Output 'Import the Google desktop client first.';exit 1}
$mutexName='Local\ShrutiCalendarSync'
if($ConnectGmail){
    $scope='https://www.googleapis.com/auth/gmail.readonly'
    $statePath=Join-Path $root 'google-inbox.bin'
    $mutexName='Local\ShrutiGmailSetup'
}
$guard=[Threading.Mutex]::new($false,$mutexName)
if(!$guard.WaitOne(0)){Write-Output 'Calendar sync is already running.';exit 1}
try {
    $client=if(Test-Path -LiteralPath $privateClient){Read-PrivateFile $privateClient}else{(Get-Content -LiteralPath $clientPath -Raw | ConvertFrom-Json).installed}
    if(!$client.client_secret -or $client.client_id -notmatch '^[a-z0-9-]+\.apps\.googleusercontent\.com$'){throw 'Client'}
    $step='Google sign-in'
    if($ConnectGmail){
        if(!(Test-Path -LiteralPath $privateClient)){throw 'Import the encrypted desktop client first'}
        $auth=Get-Authorization
        if(!$auth.refresh_token -or $auth.scope -cne $scope){throw 'Read-only consent required'}
        $step='Gmail API'
        $profile=Invoke-RestMethod -Uri 'https://gmail.googleapis.com/gmail/v1/users/me/profile?fields=emailAddress' -Headers @{Authorization="Bearer $($auth.access_token)"} -MaximumRedirection 0 -TimeoutSec 20
        if(!$profile.emailAddress){throw 'No mailbox'}
        Save-PrivateState @{client=$client.client_id;refresh=$auth.refresh_token;account=$profile.emailAddress}
        Write-Output 'Gmail connected for read-only use. Try saying check my unread emails.'
        return
    }
    if(Test-Path -LiteralPath $statePath) {
        $state=Read-PrivateFile $statePath
        if($state.client -ne $client.client_id){throw 'Changed OAuth app'}
    } else {
        $auth=Get-Authorization
        if(!$auth.refresh_token){throw 'No offline access'}
        $state=@{client=$client.client_id;refresh=$auth.refresh_token;calendar='';sent=@()}
        Save-PrivateState $state
    }
    $expires=[DateTime]::MinValue
    do {
        if((Get-Date) -ge $expires) {
            $step='Refreshing Google access'
            $access=Request-Token @{grant_type='refresh_token';refresh_token=$state.refresh}
            $headers=@{Authorization=('Bearer '+$access.access_token)}
            $expires=(Get-Date).AddSeconds([int]$access.expires_in-90)
        }
        if(!$state.calendar) {
            $step='Creating the Shruti calendar'
            $created=Publish-Data $api @{summary='Shruti'}
            if(!$created.id){throw 'Calendar'}
            $state.calendar=$created.id
            Save-PrivateState $state
        }
        $step='Reading local events'
        $file=Join-Path $root 'organizer.bin'
        if(Test-Path -LiteralPath $file) {
            $items=Read-PrivateFile $file
            $step='Adding events'
            foreach($eventData in (Get-Events $items (Get-Date))) {
                if($state.sent -contains $eventData.id){continue}
                try {
                    $saved=Publish-Data ($api+'/'+[uri]::EscapeDataString($state.calendar)+'/events') $eventData
                    if($saved.id -cne $eventData.id){throw 'Unverified insert'}
                } catch {
                    if([int]$_.Exception.Response.StatusCode -ne 409){throw}
                    $existing=Invoke-RestMethod -Uri ($api+'/'+[uri]::EscapeDataString($state.calendar)+'/events/'+$eventData.id) -Headers $headers -MaximumRedirection 0 -TimeoutSec 20
                    if($existing.id -cne $eventData.id -or $existing.status -eq 'cancelled'){throw 'Conflict'}
                }
                $state.sent=@($state.sent)+$eventData.id
                Save-PrivateState $state
                Write-Output 'Event present in Google Calendar.'
            }
        }
        if(!$Watch){break}
        Start-Sleep -Seconds 60
    } while($true)
    Write-Output 'Finished checking future events.'
} catch {
    Write-Output "$step failed. Check the Google account, requested API access and internet connection. HTTP status $([int]$_.Exception.Response.StatusCode)."
    exit 1
} finally {$guard.ReleaseMutex();$guard.Dispose()}
