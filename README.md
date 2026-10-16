# Shruti

Shruti is an experimental personal AI voice assistant for Windows with a minimal floating, audio-reactive orb. Tap **Left Alt**, speak in English, and pause for about **three seconds**. Shruti generates a response and speaks it using **Inworld TTS-2, Chloe**.

The orb appears for the conversation and hides after the follow-up window expires. There is no dashboard or transcript window. With headphones, speaking during an answer can interrupt it; Left Alt also interrupts immediately.

## Requirements

- Windows 10/11, x64, .NET Framework 4.8, Windows PowerShell 5.1 or later.
- Node.js 22 or later for the local companion server.
- A working microphone and audio output; headphones are recommended for interruption.
- An Inworld account and the configured TTS credential for Chloe. Account eligibility, pricing and rate limits are controlled by Inworld.
- For local answers, the pinned Qwen/llama.cpp files downloaded by setup. Optional Gemini and OpenRouter require their own accounts and keys.

Shruti's original source is MIT licensed. Third-party dependencies have separate licenses. Hosted voices and hosted AI services are not included in this license.

## Start on Windows

1. Download the source archive or clone this repository. Extract it into a normal writable folder.
2. Install the prerequisites above if needed. Review [setup and installation](docs/SETUP.md) before running downloads or scripts.
3. Open PowerShell in that folder and run:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\setup.ps1
   ```

   This bypass applies only to that process; it does not change the machine's execution-policy setting. Setup downloads checksum-pinned dependencies, including the local model, and builds `Shruti.exe`. It does not configure billing or buy API credits.

4. Search Windows for **Edit environment variables for your account**. Add `INWORLD_API_KEY` under User variables. Enter the credential only in that Windows dialog. Optional keys are `GEMINI_API_KEY` and `OPENROUTER_API_KEY`.
5. Restart any tools that were open when the variables changed. Open `Start-Shruti.vbs`, tap physical **Left Alt**, and speak.

Qwen is selected by default in `brain-settings.json`. To explicitly use another brain, set `Provider` to `Gemini` or `OpenRouter` after reading [API configuration and privacy](docs/CONFIGURATION.md). Requests never automatically fall back to a different model or voice.

## Supported actions

Shruti can open Calculator, Notepad, your default browser, YouTube or ChatGPT; open a Google search; and report local date/time. Actions go through a fixed allowlist and current-request validation. It cannot make calls, send messages, edit arbitrary files or run arbitrary model-generated shell commands. Browser launch acceptance does not establish that a page finished loading.

## What has actually been tested

The development machine completed a Windows build, automated backend/desktop checks, real local Qwen generation, and five actual OpenRouter answers spoken through newly generated Chloe audio. Windows output delivered all decoded audio, the orb reacted and the session returned to hidden idle. The OpenRouter test preserved all five turns. It also exposed temporary provider failures; retries are bounded and do not guarantee availability.

Gemini previously returned service-unavailable errors/timeouts, then passed a separate real answer -> fresh Chloe -> complete playback/orb check during release validation. That successful request does not guarantee future availability. Real microphone capture, deterministic interruption and safe Notepad execution also passed; details and limits are in [validation](docs/VALIDATION.md) and [testing](docs/TESTING.md). Some checks use synthetic recordings, mocks or simulated timing and are labeled accordingly. A clean Windows installation and every audio device have not been tested. This release is not a self-contained or portable application.

## Guides

- [Installation and build](docs/SETUP.md)
- [Voice, providers, limits and privacy](docs/CONFIGURATION.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Testing and acceptance](docs/TESTING.md)
- [Troubleshooting](docs/TROUBLESHOOTING.md)
- [Release notes](docs/RELEASE_NOTES.md)
- [Contributing](CONTRIBUTING.md), [security](SECURITY.md), [third-party notices](THIRD_PARTY_NOTICES.md)

Do not submit keys, microphone recordings, personal transcripts or diagnostic logs containing private information in public issues.

