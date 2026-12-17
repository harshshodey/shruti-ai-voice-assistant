# Shruti AI Voice Assistant 1.0.0-rc.2

This preview adds a three-step first-run tutorial, pink orb window icons, named Windows shortcuts and a guided source build. After installing prerequisites and extracting the ZIP, run `Install-Shruti.cmd` or follow the manual steps below.

This is a **Windows source prerelease**. Use an empty writable folder. Keep your old installation and personal settings separate.

## First run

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

## Evidence and limits

The release copy built on an existing Windows PC using cached, hash-checked archives. The Heart installer used cached model files and an existing Python environment. The guided build was tested with cached model files and the shortcut step was tested separately. The latest results across 49 desktop diagnostics and 41 backend tests passed, including synthetic voice, family routing, interruption logic and provider contracts.

A clean Windows installation, physical microphone performance, live cloud services, real message delivery, actual calls and human audibility were not verified for this candidate. It does not include a standalone installer, credentials, voice recordings, executable, models or dependency binaries. Review [configuration](CONFIGURATION.md) before enabling cloud services. External providers control terms, availability and charges.
