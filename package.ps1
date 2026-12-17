# Packages only reviewed Git-index source. Dependencies, models and local logs never enter.
param([switch]$IncludeApplication, [ValidatePattern('^\d+\.\d+\.\d+(?:-[a-z0-9.-]+)?$')][string]$Version='1.0.0-rc.3')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root=[IO.Path]::GetFullPath($PSScriptRoot)
$files=@(& git -C $root ls-files)
if($LASTEXITCODE -ne 0 -or $files.Count -eq 0){throw 'Stage the reviewed source in Git before packaging.'}
$destination=Join-Path $root 'dist'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$kind=if($IncludeApplication){'windows-bootstrap'}else{'source'}
$archivePath=Join-Path $destination ('Shruti-'+$Version+'-'+$kind+'.zip')
$stream=[IO.File]::Open($archivePath,[IO.FileMode]::Create)
$archive=New-Object IO.Compression.ZipArchive($stream,[IO.Compression.ZipArchiveMode]::Create)
try{
    foreach($relative in $files){
        if($relative -match '(^|/)(work|models|runtime|dist|node_modules|\.git)/' -or $relative -match '\.(dll|exe|wav|mp3|gguf|log|secret|secrets)$' -or ([IO.Path]::GetFileName($relative) -like '.env*' -and [IO.Path]::GetFileName($relative) -ne '.env.example')){throw ('Forbidden package entry: '+$relative)}
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,(Join-Path $root $relative),('Shruti/'+$relative),[IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
    if($IncludeApplication){
        $executable=Join-Path $root 'Shruti.exe'
        if(-not (Test-Path -LiteralPath $executable)){throw 'Build the application first.'}
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$executable,'Shruti/Shruti.exe',[IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}finally{$archive.Dispose();$stream.Dispose()}
Write-Output ('Created '+$archivePath)
