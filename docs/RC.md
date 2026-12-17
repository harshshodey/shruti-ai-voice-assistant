# Shruti AI Voice Assistant 1.0.0-rc.3

## Windows online setup

Download **Shruti-Setup-1.0.0-rc.3.exe** for a new installation. This unsigned preview requires Windows 10 or 11 x64, .NET Framework 4.8, built-in Windows PowerShell and tar, 8 GB free and internet. Keep Windows security protections enabled. If the file is blocked, use the source option below.

1. Open setup and click **Install**. Setup downloads verified models and private copies of Node.js and Python. No system installation of either is needed.
2. Open **Shruti AI Voice Assistant** from Start. Complete or skip the three-step tutorial. Wake listening starts after the guide.
3. Tap Left Alt and say "Set a timer for ten seconds." Use the tray icon to stop, disable wake listening or reopen Getting started.

See [installation and removal](https://github.com/harshshodey/shruti-ai-voice-assistant/blob/main/docs/SETUP.md). Existing folders are not overwritten. This is an internet installer, not a Microsoft Store package.

## Alternative source build

1. Install Node.js 22 or newer and Python 3.12 x64 on Windows 10 or 11 x64 with .NET Framework 4.8. Close any other Shruti instance before launching.
2. Extract the source ZIP. Open PowerShell in the folder containing setup.ps1. Review the scripts and allow several GB for model and runtime files.
3. Run the following commands in order. If a command fails, stop and see [troubleshooting](TROUBLESHOOTING.md).

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\setup.ps1
python -I tools/setup_heart.py
.\Start-Shruti.vbs
```

4. Shruti starts listening on launch. Disable wake listening from the tray if you prefer Left Alt only. Try “Set a timer for ten seconds.” Press any key to silence the alarm.
5. Try “What is my father's name?” and give his name when asked. Save his calling label separately with “My father's WhatsApp contact is Dad.” Check it with “What is my father's WhatsApp contact?” An explicit call or send command can contact a real person immediately. Email stays in draft for review.

## What changed since 0.1

- Local Heart voice, wake verification, family memory, alarms, reminders and multi-step routines.
- Browser and desktop controls, document tools and study coaching. See the [feature checklist](FEATURE_CHECKLIST.md) for limitations.
- Default CPU recognition uses Whisper base.en with Vosk. The optional GPU configuration requires separate dependencies. Whole-utterance quotation marks from Whisper are removed before routing.

## Verification and limits

Windows setup was tested in a separate folder on a development PC with cached large model downloads. Checks covered private runtime installation, local speech generation, Qwen, wake recognition with synthetic speech, PDF tools, tutorial navigation and backend tests. The shortcut step was tested separately. A new Windows machine, physical microphone accuracy, human audibility and real calls or messages were not verified in this release. Optional hosted providers may charge for use.
