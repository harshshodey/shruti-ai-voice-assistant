@echo off
setlocal
set "PSModulePath=%SystemRoot%\System32\WindowsPowerShell\v1.0\Modules"
cd /d "%~dp0" || exit /b 1
echo Shruti AI Voice Assistant ^| Windows x64 source setup
echo This builds Shruti here and downloads several GB of models and dependencies.
echo Keep this folder after setup. Launching Shruti enables microphone listening.
echo Requires Python 3.12 x64, Node.js 22+ and .NET Framework 4.8.
pause
node -e "process.exit(+process.versions.node.split('.')[0]>=22?0:1)" || goto failed
python -I -c "import sys;sys.exit(0 if sys.version_info[:2]==(3,12) and sys.maxsize>2**32 else 1)" || goto failed
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\setup.ps1" || goto failed
python -I tools\setup_heart.py || goto failed
runtime\kokoro-python\Scripts\python.exe -I -m pip install --only-binary=:all: --no-deps --target runtime/pdf-reader pypdf==7.3.1 pypdfium2==5.15.2 || goto failed
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\Setup-Documents.ps1" || goto failed
if /i "%~1"=="--no-shortcuts" exit /b 0
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\Create-Shortcuts.ps1" || goto failed
echo Setup finished. Open Shruti AI Voice Assistant from Start or your desktop.
pause
exit /b 0
:failed
echo Setup stopped. Check the error above and docs\SETUP.md before trying again.
pause
exit /b 1
