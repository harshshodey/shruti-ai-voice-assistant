# Windows setup

On first launch, use **Next**, **Back** and **Finish** to explore Shruti. **Skip guide** also starts the app. Closing the first-run guide with X cancels startup. At any time after launch, right-click the pink orb near the clock and choose **Getting started** to replay the tutorial. Try Left Alt and say “Set a timer for ten seconds.” Wait three seconds. Press any key to silence it. Use Ctrl + Shift + F12 to check the recognized request.

## Online Windows setup

For a new installation on Windows 10/11 x64, use Windows PowerShell 5.1, built-in tar.exe, .NET Framework 4.8, 8 GB free disk space and internet. Download the unsigned preview from the [official releases](https://github.com/harshshodey/shruti-ai-voice-assistant/releases). Compare its SHA-256 digest with GitHub using Get-FileHash. If you cannot verify the file, do not run it. Leave Windows security protections enabled.

Open the setup EXE and choose **Install**. It extracts source into %LOCALAPPDATA%\Programs\ShrutiPreview, downloads verified models and private Python and Node.js runtimes, installs hash-locked wheels and builds the app. It does not change system PATH. Open **Shruti AI Voice Assistant** from Start or your desktop when finished. Existing shortcuts pointing to another installation stay unchanged.

This preview does not overwrite an existing folder. To retry after a failure or upgrade, exit Shruti and rename the existing ShrutiPreview folder as a backup. To remove, exit from the tray, remove only the shortcuts targeting that folder and delete that installation folder. The separate %LOCALAPPDATA%\Shruti folder holds your personal settings and data. Back it up before any manual removal.

## Manual source setup

Use x64 Windows 10/11 with .NET Framework 4.8, Windows PowerShell and Node.js 22+. A normal desktop account, microphone permission and working audio output are required. The manual build creates no Windows service or startup task. It does not need administrator access for normal operation.

For guided setup, install Python 3.12 x64 on PATH as well. Extract the entire ZIP into a permanent writable folder. Review and run `Install-Shruti.cmd`. This script builds the app locally, sets up Heart, PDF reading and document creation and creates Start menu and desktop shortcuts. Open **Shruti AI Voice Assistant** from either shortcut. Run `Create-Shortcuts.ps1` again if needed. You can also follow the manual steps below.

Review `setup.ps1`. It downloads pinned llama.cpp, Qwen model weights, Whisper CPU and base.en for wake verification, Vosk binaries/English model and NAudio packages over HTTPS and checks recorded SHA-256 hashes before extraction. The local Qwen weights alone exceed 1 GB; allow sufficient network traffic and disk space. Upstream downloads or checksums may become unavailable and must not be bypassed silently.

Run setup from PowerShell in the repository folder:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\setup.ps1
```

The switch applies to this process only. Review your organization's script policy before running downloaded scripts. Setup copies dependency files into this folder, creates `models`, `runtime` and `work`, then calls `build.ps1`. These generated files are ignored by Git.

For a dependency-only developer build without downloading model/runtime files:

```powershell
.\setup.ps1 -AudioDependenciesOnly
```

That mode builds the program but does not provide offline speech recognition or Qwen runtime/model files. It is suitable only for dependency-light tests or development. Do not describe it as a working full installation.

For default local speech, install Python 3.12 x64 and run `python -I tools/setup_heart.py` from the project folder before launch. Wake listening is enabled by default. Turn it off from the tray to use only Left Alt.

Only if selecting Inworld in voice-settings.json, configure `INWORLD_API_KEY` using the Windows User environment-variable dialog. The existing Inworld integration expects the complete provider-issued Base64 credential for HTTP Basic authentication. Do not add `Basic ` to the value yourself. Optional cloud-brain keys use their provider's normal key value. The `.env.example` file is a reference; the launcher does not automatically load `.env` files.

Exit existing Shruti instances and reopen `Start-Shruti.vbs` after changing credentials. Restart older development tools if needed. The launcher starts a hidden Node server and the Windows app, and shuts down its owned server when the app exits. `Start-Shruti.cmd` is useful for diagnosing launcher failures. Starting `Shruti.exe` directly without the launcher does not configure the backend.

Tap Left Alt, speak, then pause for three seconds. Headphones reduce speaker echo during interruption. The tray menu provides Stop, Exit, position, and optional local Last heard/Last answer views. No transcript is displayed during the normal orb interaction.

Build manually with `.\build.ps1` after setup. The script uses the Windows .NET Framework C# compiler, not a modern .NET project file. Its `DependencyDirectory` option can point to an existing local dependency folder for development; do not commit machine-specific paths.

Any binary archive supplied with this release still requires setup, Windows/.NET, Node and account configuration. No clean-machine/self-contained or installer claim is made.

