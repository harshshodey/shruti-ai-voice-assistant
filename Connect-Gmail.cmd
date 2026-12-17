@echo off
echo Connecting Gmail for read-only inbox previews. Shruti cannot send mail through this permission.
powershell.exe -NoProfile -File "%~dp0Sync-Calendar.ps1" -ConnectGmail
pause
