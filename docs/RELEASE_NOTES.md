# Shruti 0.1.0 prerelease

The first source release preserves the existing orb-based Windows assistant and adds documented, bounded cloud adapters, safe actions and reproducible dependency downloads.

The development machine completed five real OpenRouter responses through fresh Inworld TTS-2 Chloe, full decoded-audio delivery, actual audio-reactive speaking states, whole-turn follow-up memory and final hidden idle. Temporary service errors and latency were observed. These results do not certify every future request, account, microphone or speaker.

Local Qwen generation and an independent Vosk-recording -> Qwen -> fresh Chloe pipeline passed. During release validation the secured launcher also passed paced PCM/Vosk automatic silence submission and interruption, two-turn Qwen/Chloe follow-up, actual Notepad opening, actual microphone capture/release, and a separate real Gemini -> fresh Chloe -> complete Windows playback/orb check. These are distinct checks with limits described in [validation](VALIDATION.md). Gemini and the free OpenRouter route have had transient service failures; bounded retries do not guarantee reliability.

The release adds a random per-launch local session token and rejects unauthenticated calls before provider access. The actual protected server returned HTTP 401 to an unauthorized local request. All 38 backend tests and the Windows diagnostic checks passed. No external key is required for the mocked backend tests. Source/history and archive scans are release gates rather than a promise of a complete independent security audit.

Source archives exclude all model weights, dependencies, credentials, recordings and personal diagnostics. A Windows bootstrap binary archive, if provided, contains only Shruti's own executable/source/scripts/docs and still requires setup, external dependencies and configuration. It is unsigned and has not been validated on a clean Windows installation. It is not a portable/self-contained distribution.

Limitations: English recognition quality depends on the small Vosk model and device; headphones improve interruption; hosted services have their own terms, quotas and possible costs; OpenRouter's reviewed free model can expire; no arbitrary desktop automation/calls/filesystem changes are implemented. Public comparative service benchmarks and private test samples are not bundled.

