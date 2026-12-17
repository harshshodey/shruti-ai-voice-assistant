# Architecture

Shruti remains a C# Windows Forms application. Its source files are in the repository root to match the existing compiler script.

| Component | Source |
| --- | --- |
| Main form, input-to-reply orchestration, tray and safe action handlers | `Program.cs` |
| Original orb rendering and alpha-blended overlay | `AssistantOrb.cs`, `OrbOverlay.cs` |
| Physical Left Alt keyboard hook and chord filtering | `LeftAltHook.cs` |
| Vosk decoder, microphone PCM capture and buffering | `OfflineSpeech.cs` |
| Acoustic silence, turn ownership, interruption and follow-up policy | `ConversationLifecycle.cs`, `Program.cs` |
| Local llama.cpp process and bounded active-session memory | `LocalBrain.cs` |
| Gemini adapter and shared provider settings | `GeminiProvider.cs` |
| Optional OpenRouter loopback adapter | `OpenRouterProvider.cs` |
| MP3 streaming decoder, playback queue, drain and audio meter | `StreamingSpeech.cs` |
| Local HTTP companion, Gemini and Inworld streaming | `server/server.mjs` |
| Pinned free OpenRouter route and retry validation | `server/openrouter.mjs` |
| Desktop diagnostics and fixed public provider samples | `Diagnostics.cs`, `ProviderDiagnostics.cs` |
| Secure startup, pinned dependency setup and compilation | `Start-Shruti.ps1`, `setup.ps1`, `build.ps1` |

The pipeline is microphone PCM -> local Vosk -> one completed request -> explicitly selected brain -> complete answer -> local TTS endpoint -> local Heart MP3 or Inworld NDJSON/base64 MP3 -> incremental decode -> Windows output. The orb's speaking amplitude follows samples consumed by the audio device. A completed HTTP download is not treated as completed playback; the audio queue drains before follow-up timing begins.

Qwen runs as an owned llama.cpp CPU process on a random loopback port with its own generated authentication key. The app terminates only its owned process. This implementation does not depend on Ollama; Ollama should not be presented as an implemented alternative transport.

Cloud adapters call only the loopback companion. Provider credentials are supplied only to that server through launcher-created process environments. The backend sends Google header authentication or OpenRouter Bearer authentication and returns validated reply/action/query fields. External keys never enter a web frontend.

Active history contains whole user/assistant pairs. Cloud histories default to 24 pairs/60000 characters, with space reserved for the current request and instructions. Qwen retains its original four-pair/smaller budget. Failed or cancelled replies do not enter history; session-end clearing remains explicit.

Local HTTP access is limited to loopback, checked Host and desktop headers; browser requests are denied. Release hardening adds a per-launch session token so a caller cannot use the service merely by copying the public desktop header. This token is separate from provider credentials and is never committed or logged. Tests inject dependencies into an in-process server and do not need live credentials.

Original renderer, Vosk, audio and timing source are preserved. Changes to release scripts and backend access controls are documented separately from verified visual/conversation behavior.


## Unreleased wake path

`WakeListening.cs` uses an installed local System.Speech recognition grammar while hidden. `Program.cs` owns standby scheduling, the shared microphone semaphore, tray preference, cooldown and cancellation. It holds the same waveIn handle while handing post-wake PCM to `CaptureTurn`/Vosk; the conversation pipeline remains unchanged after that first input. `WakeDiagnostics.cs` provides deterministic and explicitly live modes. See [wake details](WAKE_WORD.md). No wake listener runs during an active conversation or Chloe playback.

## Unreleased conversation guards

`ConversationLifecycle.cs` separates accepted final speech from partial hypotheses. `OfflineSpeech.cs` exposes confidence for accepted Vosk words. `PlaybackEchoReference.cs` retains a bounded downsampled reference of actual rendered PCM; `StreamingSpeech.cs` compares microphone frames with the current playback/tail before `Program.cs` feeds them to recognition. Finalized distinct speech remains required for interruption. Session ownership is checked before async results alter the form or speak, and failed turns return to hidden standby with a tray error.

`QuantityFacts.cs` supplies limited computed duration facts to the local brain; complete answers and explicit conversions are validated before history/TTS. This does not make the model generally factual. `ConversationDiagnostics.cs` separates simulated failures, controlled echo, real model generation and fresh audio/device delivery. See [conversation reliability](CONVERSATION_FIXES.md).
