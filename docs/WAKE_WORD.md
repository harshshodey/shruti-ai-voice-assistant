# Hands-free wake listening — release candidate

Run setup.ps1 to install Whisper CPU and base.en before testing. The **v0.1.0 release is unchanged and does not include it**. Source publication is not a claim of successful human wake recognition. Real laptop microphone attempts have repeatedly failed even while generated-speech fixtures passed; use Left Alt or the tray's Open Shruti action. Human acceptance is required before calling wake activation stable or shipping a verified binary release.

## Start and try it

Build with `build.ps1` if needed, then open **Start-Shruti.vbs** in this development folder. Use the launcher so the protected local server receives its credentials. Exit other Shruti instances first; the single-instance guard otherwise keeps the existing version running.

The development app opens one listening turn on startup; an empty turn closes after about twelve seconds. It stays hidden in subsequent standby. Configured wake phrases are **Hey Shruti**, **Hello Shruti**, **Hi Shruti**, **Okay Shruti** and **OK Shruti**. When the orb appears, ask a question, or say the phrase and question together. Pause for about three seconds after your question. The existing eight-second follow-up window remains: the orb hides once the interaction finishes, then local wake listening resumes after a 1.5-second cooldown. The empty-start timeout does not cap the length of a recognizable request, and a completed utterance needs no compulsory submission keypress.

Wear headphones for the first test. Repeat with “Hello Shruti, explain a variable,” a contextual follow-up and an interruption. Also try an unrelated conversation and “Hey Shirley”; neither should activate it. Actual accuracy depends on your pronunciation, room and microphone. A sound-alike such as “hey shrew tea” triggered the synthetic recognizer probe: confidence is not proof of intent or speaker identity. Other people, media and homophones can activate a grammar recognizer. Use the privacy control when needed.

## Privacy and controls

Right-click Shruti's existing notification-area icon (under Windows' hidden-icons arrow if necessary):

- **Wake listening: on (local standby)** means the offline wake listener is using the microphone.
- **Wake listening: on (waiting)** means enabled, but startup, cooldown or an active conversation is suspending standby detection.
- Click that item to turn wake listening **off** or back **on**. Off releases the standby microphone. The enabled preference is saved for your Windows account, so an explicit privacy choice survives restart. On a first launch it defaults to enabled.
- Disabling wake listening does not cancel an already active conversation. **Stop** cancels that conversation; if wake is enabled it resumes after cooldown. **Left Alt** remains the manual activation/interruption/early-submit fallback even when wake is off.
- **Exit** stops both wake and conversation capture and closes the companion server. Windows may continue to show a microphone indicator briefly while cancellation completes.

Standby PCM is processed only on this computer. It is neither saved as a recording nor sent to Qwen/Gemini/OpenRouter/Inworld. After activation, the recognized question follows the existing selected provider and privacy policy; only the optional Chloe voice sends answer text to Inworld. Diagnostic logs contain counts/state/confidence, not standby transcripts or PCM.

## Offline engine and settings

The existing small English Vosk model does **not** have “shruti” in its vocabulary, confirmed using `vosk_model_find_word`. A grammar cannot simply add an unknown pronunciation to that model. This version uses Windows' installed English **System.Speech/SAPI recognition engine** with a custom exact-phrase grammar only for waking. Vosk still recognizes the actual question. This is separate from speech synthesis: the default voice is Heart. Inworld Chloe is optional.

No library/model download, extra API key, paid wake service or cloud connection is required. The installed engine is a Windows component under its own terms, not a model redistributed under Shruti's MIT license. Tested on this Windows x64 host with the installed en-US recognizer. Machines without that recognizer get a clear tray error; Left Alt remains usable. Install the English speech-recognition language feature through Windows Settings and restart Shruti, or disable wake and use Left Alt. Voice Access alone is not evidence that the System.Speech recognizer is installed.

`wake-settings.json` defines `Enabled`, `Phrases`, `Culture`, `Confidence` (0.72 in this build), `WordConfidence` (0.65) and `CooldownSeconds` (1.5). Restart after editing it. Phrases must be two to five English words. The account's saved on/off preference overrides `Enabled` in the template. It is stored at `%LOCALAPPDATA%\Shruti\wake-settings.local.json`. Never package local settings.

Every accepted Windows wake candidate requires local Whisper verification, even after repeated high-confidence guesses. This can reject some real requests. Use Left Alt if the greeting is missed. The command and playback listening paths filter low-frequency rumble at 100 Hz. Music and nearby voices can still interfere.

To check this build, run `--conversation-listening-test` for signal and interruption checks and `--conversation-listening-voice-test` for generated speech with 45 Hz interference. Pass a separate report file path to each. The name fixtures depend on local spelling hints. Neither test places calls. Then try a real wake phrase followed by “List my alarms” and say “Stop” during a long reply. Check Ctrl+Shift+F12 for the recognized request.

The listener uses continuous recognition without an initial-silence timeout, keeping audio positions consistent across rejected phrases and long standby. It continuously uses the microphone and some CPU/RAM; it is not a tiny dedicated wake-word neural model. Cost depends on the installed Windows engine and hardware. Its own PCM ring is strictly bounded to eight seconds / 256 KiB; this is **not** a claim about total application or speech-engine memory. Qwen/Vosk retain their existing resource requirements. Disable wake to avoid standby capture/processing.

## Audio ownership and failures

One shared semaphore controls microphone ownership. SAPI reads the existing 16 kHz waveIn stream and never opens a second microphone. On a match, its time-stamped wake audio boundary is removed and every following buffered sample is replayed into Vosk; the same waveIn handle remains open until the question completes. A native read is canceled/joined before the PCM snapshot. The ring never silently drops a question if its boundary has expired: it reports a retry error.

Wake detection stops during listening, thinking, speaking, follow-up, recovery and screen lock. Existing Vosk interruption capture during Chloe is preserved; it is not a second wake listener. Cooldown follows hiding/canceling to reduce self-triggering. This is not acoustic echo cancellation. Microphone stalls now produce an error after five seconds without PCM. Wake startup/device failures use bounded retries (10 seconds, then 30 seconds, at most three failures); toggle off/on to retry after correcting the device/permission issue. No provider is called for a failed wake listener.

## Checks and evidence

After building, run these modes with a report path outside the source tree:

```powershell
.\Shruti.exe --wake-policy-test "$env:TEMP\shruti-wake-policy.txt"
.\Shruti.exe --wake-recognition-test "$env:TEMP\shruti-wake-recognition.txt"
.\Shruti.exe --wake-controls-test "$env:TEMP\shruti-wake-controls.txt"
.\Shruti.exe --wake-standby-rearm-test "$env:TEMP\shruti-wake-standby.txt"
.\Shruti.exe --wake-microphone-test "$env:TEMP\shruti-wake-microphone.txt"
.\Start-Shruti.ps1 -DiagnosticMode --wake-pipeline-live-test -DiagnosticReport "$env:TEMP\shruti-wake-pipeline.txt"
```

The policy check covers normalization, exact matches, false text triggers, thresholds, duplicate/active/cooldown gates, bounded PCM byte replay, native short-read compatibility and concurrent cancellation/snapshot. The controls check exercises the actual form's hidden standby, on/off/re-enable, manual activation and capture handoff using synthetic silence. The recognition check uses generated public speech through the real installed Windows recognizer and Vosk; it covers all three phrases, immediate questions, a long pause, a long question and a negative/control sequence. It does not certify a human accent.

The hardware check opens the actual microphone, feeds the local wake recognizer for six seconds, cancels/disposes and reopens the microphone. It saves no recording and calls no provider. The live pipeline check injects a fixed synthetic request, then requires the configured real brain, fresh Chloe generation, complete Windows audio delivery, actual audio-driven orb movement, hidden idle and resumed monitoring. Windows synthesis generates only the synthetic test **input**, never a replacement assistant answer. A person must still confirm real spoken wake accuracy and audibility.

Explicit SAPI pronunciations are used only with en-US because phone vocabularies differ by recognizer. Other installed English cultures retain dictionary pronunciations. Grammar loading is tested against each installed English engine; that does not establish acoustic recognition accuracy.
