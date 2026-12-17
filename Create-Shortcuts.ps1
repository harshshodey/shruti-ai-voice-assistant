# Run from the installed Shruti folder. Current user only.
$ErrorActionPreference = 'Stop'
$exe=Join-Path $PSScriptRoot 'Shruti.exe'
if (!(Test-Path -LiteralPath $exe)) {throw 'Build Shruti before creating shortcuts.'}
$shell=New-Object -ComObject WScript.Shell
foreach ($folder in [Environment]::GetFolderPath('DesktopDirectory'),[Environment]::GetFolderPath('Programs')) {
    $path=Join-Path $folder 'Shruti AI Voice Assistant.lnk'
    $item=$shell.CreateShortcut($path)
    if ((Test-Path -LiteralPath $path) -and $item.TargetPath -ne $exe) {
        Write-Warning "Another installation owns $path. Its shortcut was left alone."
        continue
    }
    $item.TargetPath=$exe
    $item.Arguments=''
    $item.WorkingDirectory=$PSScriptRoot
    $item.IconLocation="$exe,0"
    $item.Description='Shruti AI Voice Assistant'
    $item.Save()
}
