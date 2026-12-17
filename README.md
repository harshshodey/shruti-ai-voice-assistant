# Shruti AI Voice Assistant

[Download for Windows and see setup instructions](https://harshshodey.github.io/shruti-ai-voice-assistant/) | [First-time tutorial](https://harshshodey.github.io/shruti-ai-voice-assistant/guide.html) | [Voice commands](https://harshshodey.github.io/shruti-ai-voice-assistant/commands.html) | [Troubleshooting](https://harshshodey.github.io/shruti-ai-voice-assistant/help.html) | [Source preview](https://github.com/harshshodey/shruti-ai-voice-assistant/releases/tag/v1.0.0-rc.3)

<img src="docs/orb.png" width="140" alt="Shruti orb">

Shruti is an experimental personal AI voice assistant for Windows with a minimal floating, audio-reactive orb. Tap **Left Alt**, speak in English, and pause for about **three seconds**. Shruti generates a response and speaks it using **Heart** locally by default. Inworld Chloe is optional.

**Development-source status:** wake activation and transcription remain experimental; **Left Alt** or the tray's **Open Shruti** action is available. Publishing this source does not certify a stable Siri replacement. The user has confirmed WhatsApp calling on their laptop; matching every contact and every browser layout is not guaranteed. Message sending and automatic song playback are not verified. See [current validation and limits](docs/TESTING.md).

The orb appears for the conversation and hides after the follow-up window expires. There is no dashboard or transcript window. With headphones, speaking during an answer can interrupt it; Left Alt also interrupts immediately.

## Hands-free activation

Wake listening starts enabled. Say Hey Shruti, Hello Shruti or Okay Shruti. Turn it off in the tray for keyboard-only activation. See [wake setup and limitations](docs/WAKE_WORD.md). Human microphone/room acceptance remains unresolved. The development app opens one listening turn at startup so it is visible; an initial turn without recognizable request text closes after about twelve seconds and returns to standby.

## Windows setup preview

Use the [download page](https://harshshodey.github.io/shruti-ai-voice-assistant/) for online installation. The unsigned Windows setup executable installs private runtimes and builds from the embedded source. Read [setup, verification and removal](docs/SETUP.md) before installing. No Microsoft Store listing yet.

## Requirements for the manual source build

- Windows 10/11, x64, .NET Framework 4.8, Windows PowerShell 5.1 or later.
- Node.js 22 or later for the local companion server.
- A working microphone and audio output; headphones are recommended for interruption.
- Python 3.12 x64 for local Heart. Only the optional Chloe voice requires an Inworld account. Provider pricing and limits apply.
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

4. Run `python -I tools/setup_heart.py` with Python 3.12 x64. This downloads about 354 MB of voice files plus Python packages. See [voice setup](docs/HEART_VOICE.md).
5. Open `Start-Shruti.vbs`. Local wake listening starts automatically. Tap **Left Alt** to speak manually.

Qwen is selected by default in `brain-settings.json`. To explicitly use another brain, set `Provider` to `Gemini` or `OpenRouter` after reading [API configuration and privacy](docs/CONFIGURATION.md). Requests never automatically fall back to a different model or voice.

## Supported actions

Shruti can open Calculator, Notepad, your default browser, YouTube or ChatGPT; open a Google search; report local date/time; and call uniquely matched WhatsApp contacts through signed-in Chrome. Actions go through a fixed allowlist and current-request validation. Explicit WhatsApp send commands can send immediately. Email opens for review. Review [action examples](docs/ASSISTANT_ACTIONS.md) before using connected accounts. Browser launch acceptance does not establish that a page finished loading.

The development build also supports persistent one-time/daily/weekly alarms, recurring local reminders and one-time calendar draft files. See [commands, examples and limits](docs/ASSISTANT_ACTIONS.md). Calendar drafts require review and saving in a calendar app; direct cloud-calendar synchronization is not connected. Keep Windows awake and Shruti running for alarms to ring.

On the unreleased development branch, say **“Set a timer for fifteen minutes,” “How much time is left on my timer?”** or **“Cancel the timer.”** Up to twenty timers with different names can run while Shruti stays in the tray. Say “Set a tea timer for five minutes,” “Pause my tea timer,” “Resume my tea timer,” or “List my timers.” When it expires, Shruti requests a Windows notification and plays a locally generated beep, dismissible with any physical key and limited to thirty seconds. The countdown needs no new account or API. Its spoken confirmation uses the usual Chloe connection. Keep Shruti running; exiting or restarting clears the timer. Windows notification and sound preferences apply.

On the same development branch, say **“What’s the weather tomorrow in Nashik?”** or **“What’s the weather in Pune today?”** Shruti reads the city’s local forecast using [Open-Meteo](https://open-meteo.com/en/docs). It sends the city you name and the resolved coordinates to Open-Meteo; it does not use GPS or send the whole recording. If a name is ambiguous, try a city with its state or country. The forecast needs Internet access; the hosted free API is for [non-commercial use](https://open-meteo.com/en/terms).

The unreleased action path also accepts natural timer forms such as **“Hello Shruti, can you please set a timer for fifteen minutes?”** and **“Set a fifteen-minute timer.”** These execute the timer directly, bypassing the AI. Wake recognition and physical speech accuracy remain separate from command routing.

### Personal memory

Say **"Remember my course is BCA"**, **"Remember I prefer short answers"** or **"Remember my favourite programming language is Python"**. Start a new conversation and ask **"What am I studying?"** or **"Explain loops with an example."** Local Qwen gets selected relevant preferences. Its generated answers may vary. Use direct questions for exact recall.

- **Review** with "What do you remember about me?" This reads the profile aloud. Others nearby can hear it.
- **Update** with "Change my favourite colour to green". Saving a new value for an existing field replaces that value.
- **Remove** with "Forget my course". Saving or forgetting a fact also resets the current AI chat context.
- **Personalize** with "Remember I live in Pune", "Remember I go by Jay" and "Remember my favourite song is Imagine". Try "What's the weather tomorrow?", "Good morning" or "Play my favourite song". An explicit city overrides the saved one.

Supported details include name, nickname, city, birthday, college, course, year of study, goal, study goal, hobby, answer style, names of mother, father and best friend, and favourite colour, food, song, artist, movie, subject, sport or programming language. A saved birthday is a fact, not a scheduled reminder. Unsupported facts can go in local notes. Keep passwords, payment details and private codes out of voice commands.

The Windows account protects personal-memory.bin under %LOCALAPPDATA%\Shruti using DPAPI. Existing family-name records stay readable. Shruti saves selected facts rather than full conversations. It does not add the profile to Gemini or OpenRouter prompts. Cloud providers still receive requests directed to them. Weather requests share the city with Open-Meteo, music searches share the title with YouTube Music, and cloud speech can receive any text spoken aloud. Use the local Heart voice for private readback. Deleting a fact does not erase browser history or copies already sent to external services.

**“Open Spotify,” “Play [song] on Spotify,” “Open YouTube Music,”** and **“Play [song] on YouTube Music”** open the app or music search page. Plain “play [song]” defaults to YouTube Music. Search terms go to the selected service through a URL and may appear in browser history. Shruti does not yet click a result, authenticate a player, or verify playback, and says so. Calls, email sending and WhatsApp messaging remain unconnected; requesting them does not send anything.

## Release status

Read the [release candidate notes](docs/RC.md) for current checks and limitations.

### Historical verification on earlier builds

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


Unreleased conversation fixes and their verification limits are documented in [conversation reliability](docs/CONVERSATION_FIXES.md).

Local reminders accept “Remind me to water my plants on Wednesday at 9 AM”, “list my reminders” and “clear all reminders”. Use numeric times with AM or PM and today, tomorrow or a weekday. Reminders are encrypted in the current Windows account, persist across restarts and produce a Windows notification and system sound while Shruti is running. Overdue reminders are delivered when Shruti next runs. Windows notification settings can suppress their display. These reminders use your laptop timezone. Google Calendar synchronization and calls/messages require further integration. Reminder confirmations use the existing Chloe pipeline.

When a timer finishes, Shruti repeats a soft two-beep alarm and shows a notification. Press any physical key, click the notification, or choose Stop in the tray menu to silence it. The alarm ends automatically after 30 seconds. Keys continue to reach the active application. Windows sound volume and notification settings control audibility and visibility.

Recurring reminders support “Remind me every Thursday to water my plants”, “Make me a reminder for Wednesday that I have to water my plants”, and “Remind me to water my plants every month on the 15th”. An optional numeric time with AM/PM is supported. Without a time, the reminder is due at the start of that local day and is announced when Shruti is next running and idle. Missed recurring occurrences produce one catch-up announcement and then advance to the next future occurrence. Monthly dates past a month end use the last day of that month. Due announcements use Chloe and the orb, waiting until the current conversation ends. Text is sent to Inworld for speech. Windows login startup is not installed by this feature. Start Shruti to receive saved reminders. A notification remains available if speech fails.

To remove a particular reminder, say “Stop reminding me to water my plants” or “From now you do not have to remind me that I have to water my plants”. Matching ignores the introductory wording and letter case, while keeping the task itself specific. All schedules for the matching task and queued announcements are removed. Other tasks stay saved. Use “list my reminders” to check the exact task wording, or “clear all reminders” to remove all schedules.

Experimental WhatsApp audio calling uses the signed-in WhatsApp Web tab in Chrome. Say “Call Daniel on WhatsApp”. An explicit call request invokes Voice call directly after the exact selected chat and official page are verified. No extra confirmation phrase is required. Keep Chrome visible. Contact aliases may be defined in the private %LOCALAPPDATA%/Shruti/whatsapp-contacts.json file. Only explicit mappings apply, with no fuzzy name guessing. The handler reports button invocation separately from an established connection. Actual call connection remains unverified. Browser UI changes, microphone permissions and recognition errors can block calling.
The app prefers vosk-model-small-en-us-0.15 for real-time listening, leaving local Whisper to refine completed requests when installed. A larger Vosk model can be selected explicitly through the process environment variable SHRUTI_VOSK_MODEL=vosk-model-en-us-0.22-lgraph. Setup downloads the lightweight Apache-2.0 model. Live logs showed repeated microphone queue saturation with the larger model under load. A five-command synthesized comparison preserved timer/reminder routing and improved WhatsApp brand recognition, while one first name remained incorrect. Human microphone accuracy needs measurement. No browser extension or cloud recognition account is required.

Wake activation starts hidden and uses the installed Windows wake phrase recognizer, exact configured phrase matching and confidence checks. The experimental second Vosk verification stage was removed after it rejected real user wake phrases. Default greetings are Hey, Hello and Okay/OK Shruti. Real room false activation still needs calibration. Scheduled reminders may show the orb when due. The final WhatsApp audio-call action uses a physical mouse click on the verified button, with checks for Chrome foreground, official site, exact selected chat and unobstructed screen position. Outgoing-call UI is checked before reporting that WhatsApp started a call.

Optional local final transcription uses whisper.cpp b5907 and ggml-base.en.bin when runtime/whisper/Release/whisper-cli.exe and models/ggml-base.en.bin are present. Vosk still supplies live partials, silence detection and interruption. Completed microphone requests are refined through Whisper with local contact vocabulary hints, then routed to actions. Audio is piped in memory through stdin and text returns on stdout. No recording is written or uploaded for recognition. This adds CPU work and latency. Final transcription has a 60-second timeout and respects cancellation. Requests over ten minutes and already finalized interruption prefixes retain the existing Vosk text. Synthetic contact-name tests improved the first name with vocabulary hints, while the surname was still misspelled. This feature does not establish human microphone accuracy or a working connected call.

The local Windows development setup can use GPU-accelerated Whisper large-v3-turbo for final transcription. speech-settings.json selects ggml-large-v3-turbo-q5_0.bin; this requires the separate whisper.cpp CUDA runtime at runtime/whisper-cuda/Release and an NVIDIA GPU with adequate free memory. The previous CPU model remains installed; select ggml-base.en.bin to return to it. This changes final transcription, not wake recognition or the existing Vosk interruption detector. No microphone audio is uploaded for transcription. Names and accents can still be misrecognized; this is not a guarantee of perfect hearing. Downloaded runtime/model files are not bundled in Git.
