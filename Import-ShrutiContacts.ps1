# Import names only from a Google Contacts CSV; no phone numbers are retained.
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory=$true)][string]$CsvPath,
    [string]$StoreDirectory = (Join-Path $env:LOCALAPPDATA 'Shruti')
)
$ErrorActionPreference = 'Stop'
$rows = @(Import-Csv -LiteralPath $CsvPath -Encoding UTF8)
if ($rows.Count -eq 0) { throw 'The contacts CSV is empty.' }
$columns = @($rows[0].PSObject.Properties.Name)
if (-not ($columns -contains 'Name' -or $columns -contains 'Full Name' -or $columns -contains 'First Name' -or $columns -contains 'Given Name')) {
    throw 'Export Google Contacts as Google CSV. Expected Name, Full Name, First Name or Given Name columns.'
}
$path = Join-Path $StoreDirectory 'whatsapp-contacts.json'
$aliases = @{}
if (Test-Path -LiteralPath $path) {
    $existing = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    foreach ($property in $existing.PSObject.Properties) { $aliases[$property.Name] = [string]$property.Value }
}
$added=0; $skipped=0
foreach ($row in $rows) {
    $name = [string]$row.Name
    if ([string]::IsNullOrWhiteSpace($name)) { $name = [string]$row.'Full Name' }
    if ([string]::IsNullOrWhiteSpace($name)) {
        if ($columns -contains 'First Name') { $parts=@($row.'First Name',$row.'Middle Name',$row.'Last Name') }
        else { $parts=@($row.'Given Name',$row.'Additional Name',$row.'Family Name') }
        $name=($parts | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }) -join ' '
    }
    $name=([regex]::Replace($name,'\s+',' ')).Trim()
    # Keep the same validation as the app. Never strip meaningful decorations
    # and silently map them to another person.
    if ($name.Length -lt 2 -or $name.Length -gt 80 -or $name -notmatch "^[\p{L} .'-]+$") { $skipped++; continue }
    $key=$name.ToLowerInvariant()
    if ($aliases.ContainsKey($key)) { $skipped++; continue }
    $aliases[$key]=$name; $added++
}
if ($PSCmdlet.ShouldProcess('Local Shruti contact-name map','Merge imported names without overwriting existing aliases')) {
    [IO.Directory]::CreateDirectory($StoreDirectory) | Out-Null
    $temporary=$path+'.'+[Guid]::NewGuid().ToString('N')+'.tmp'
    try {
        [IO.File]::WriteAllText($temporary,($aliases | ConvertTo-Json),[Text.UTF8Encoding]::new($false))
        if(Test-Path -LiteralPath $path) { [IO.File]::Replace($temporary,$path,($path+'.backup-'+[Guid]::NewGuid().ToString('N'))) }
        else { [IO.File]::Move($temporary,$path) }
    } finally { if(Test-Path -LiteralPath $temporary){Remove-Item -LiteralPath $temporary} }
    Write-Output "Imported $added names; skipped $skipped existing or unsupported entries. No calls were placed. Phone numbers and other CSV fields were not retained."
}
