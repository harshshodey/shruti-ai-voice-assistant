# Voice and AI configuration

Never put keys into JSON, C#, JavaScript, HTML, public files or Git. Set Windows User environment variables through the account environment-variable dialog:

| Variable | Purpose |
| --- | --- |
| `INWORLD_API_KEY` | Required to generate the configured Chloe speech |
| `GEMINI_API_KEY` | Only used when Gemini is explicitly selected |
| `OPENROUTER_API_KEY` | Only used when OpenRouter is explicitly selected |

The launcher reads saved User values before its inherited process environment. Restart Shruti after changing them. The desktop does not receive external keys. `.env.example` contains empty placeholders and is not an automatic loader.

Change only `Provider` in `brain-settings.json` to `Qwen`, `Gemini` or `OpenRouter` after ending the active request. Qwen is the working default. There is no automatic fallback. A failed cloud request leaves that provider selected until you choose another.

- **Qwen:** local `qwen2.5-1.5b-instruct-q4_k_m.gguf` through the pinned llama.cpp executable. No cloud brain request; spoken text leaves the device for synthesis only if you select Inworld.
- **Gemini:** `gemini-3.8-flash`, Google's generateContent endpoint and structured output. Earlier live requests returned high-demand HTTP 503/timeouts; a separate real generation and fresh Chloe playback check passed during this release audit. A key, listing or past success alone does not guarantee future availability.
- **OpenRouter:** reviewed model `dots-studio/dots-3-note-preview:free`, endpoint `atlas-cloud/fp8`. The model is open-weight and was listed at zero prompt/completion token prices when reviewed. Requests pin that route, deny training-data collection, cap prompt/completion prices at zero, require structured output and disable fallback. Catalog expiration is 31 December 2026; future availability must be rechecked. Free-route access, quotas and account eligibility are controlled by the service, not by Shruti. No billing reload or credit purchase is configured.

Selecting a cloud brain sends recognized speech text, system instructions and included conversation history to that service. Raw microphone audio stays in Vosk's local recognition pipeline. OpenRouter/AtlasCloud may retain content: AtlasCloud's standard policy permits temporary retention up to seven days unless service-specific terms differ, and states no training of Atlas-hosted models on customer content without written authorization. This endpoint is not promised to have zero retention. The app does not change account logging/training opt-ins. See [OpenRouter data practices](https://openrouter.ai/docs/guides/privacy/data-collection), [provider routing](https://openrouter.ai/docs/guides/routing/provider-selection) and [AtlasCloud's policy](https://www.atlascloud.ai/data-retention).

The default voice is local [Heart](HEART_VOICE.md). To use cloud speech, set Provider to Inworld in voice-settings.json and restart via the launcher. Inworld uses `inworld-tts-2`, `Chloe`, `BALANCED`, MP3, speaking rate 1; automatic language detection is used by omitting the optional language field. Shruti instructs answers in English. It uses the streaming `voice:stream` endpoint and decodes `result.audioContent` chunks. No runtime fallback to Windows speech synthesis exists. Some explicit diagnostics use Windows speech only to generate synthetic recognition fixtures; that is not Chloe evidence.

`conversation-settings.json` retains a three-second detected-silence threshold. It is independent of the eight-second post-playback follow-up window. Changing model/voice latency does not change silence detection. Service generation time is additional; no three-second total response-time guarantee is made.

Hosted providers can change availability, pricing and limits. Use their current account dashboards and terms. Do not describe Inworld, Gemini or OpenRouter as free and unlimited.

