@echo off
echo This copies future local event names and times to your Google account.
echo Leave this window open to check every minute. Close it to stop.
echo Local cancellations do not delete Google copies.
powershell.exe -NoProfile -File "%~dp0Sync-Calendar.ps1" -Watch
if errorlevel 1 pause
