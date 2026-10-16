# Troubleshooting

**Nothing appears:** Shruti starts hidden. Use physical Left Alt alone, not Right Alt/AltGr or an Alt shortcut. Check the tray icon. Start through `Start-Shruti.vbs`; `Start-Shruti.cmd` can expose launcher errors. Existing app/server processes can require Exit and restart.

**Microphone is not heard:** check Windows microphone privacy and input-device settings. The existing `MicrophoneDeviceId` setting uses `-1` for the default. Headphones help avoid speaker echo. The recognizer is the small English Vosk model; names and accents can be misrecognized. The tray Last heard view shows the in-memory recognized request only when selected.

**The answer starts slowly:** processing begins after detected silence; model generation and voice startup take additional time. Free cloud routes can queue, fail or time out. There are bounded retries, not an indefinite wait or hidden fallback. Choose local Qwen yourself if a cloud route is unavailable.

**No Chloe audio:** verify the Windows User `INWORLD_API_KEY`, restart the launcher, check provider account/voice access and audio output device/volume. Never paste the key into an issue. Missing local configuration is different from a remote provider error. Incomplete model output is deliberately rejected before speech.

**Gemini HTTP 503:** this can mean temporary model demand; it does not establish that the key is invalid. Check the sanitized Last error and actual provider status. Authentication/access errors are separate. Do not repeatedly create keys because of service overload.

**OpenRouter error after HTTP 200:** a request can receive HTTP success headers followed by a provider-error envelope. The backend reads that envelope, classifies the embedded error and retries only temporary conditions within the existing deadline. Permanent credentials/payment/privacy/model errors are not retried or bypassed.

**Missing model/dependency:** run the reviewed setup script. Do not disable checksum validation. If an upstream download changes, compare official metadata before updating the recorded hash. Setup/build need network and Windows/.NET prerequisites; source ZIPs do not contain model weights or libraries.

**Orb stays visible after an error:** recovery deliberately keeps it visible. Use Left Alt to retry or tray Stop to cancel/hide. The orb should not hide during active capture, generation or playback.

**Interruption is unreliable through speakers:** acoustic speaker echo is not full echo cancellation. Use headphones and test an ordinary spoken interruption. Hardware/room/accent conditions vary; synthetic fixture tests do not certify every real microphone setup.

Diagnostic logs are written under `%LOCALAPPDATA%\Shruti`. They are private local files and are excluded from releases. Inspect/sanitize them before sharing. Never post keys, recordings, transcripts or full provider response bodies publicly.

