# Release validation — 16 October 2026

Validation used an existing Windows x64 development machine with .NET Framework, Node.js 24.21.0, microphone, audio output and the developer's existing service accounts. No credits were purchased, automatic billing enabled or private recordings published. Generated test speech and reports remain outside the repository.

| Check | Actual result | Scope/limit |
| --- | --- | --- |
| Windows source build | Passed | Existing Windows/.NET compiler and dependencies |
| Pinned audio-dependency setup | Passed | Three fresh NuGet downloads verified by recorded SHA-256; no repeated model download |
| Backend tests | 38 passed | Local HTTP with mocked providers; includes session rejection, retry/error envelopes, privacy/price pinning, cancellation and audio streaming |
| Desktop diagnostic checks | Passed | Commands, Gemini/OpenRouter contracts, whole-pair history, three-second turn policy, playback-drain queue and orb/Alt gesture logic |
| Actual microphone | Passed | Device opened, PCM arrived, cancel released capture; no recording was saved |
| Local Qwen | Passed | Five actual public text prompts, plus live release pipeline/follow-up checks |
| Gemini | Passed on release audit | A real text request and a separate complete answer -> fresh Chloe -> output/orb check; earlier 503/timeouts remain a reliability limitation |
| OpenRouter | Passed | Five real public prompts with fresh Chloe/history, plus a separate successful single-answer check through the secured release launcher; one earlier answer needed bounded temporary-error retries |
| Fresh Inworld Chloe | Passed | New provider audio streams; no cached recording used as live speech evidence |
| Windows output | Passed | Complete decoded/delivered bytes and no playback fault; this does not itself certify human audibility |
| Interruption and follow-up | Passed deterministically | Paced synthetic PCM -> real Vosk -> automatic three-second submit -> Qwen -> fresh Chloe -> voice interruption -> second reply -> hidden; not a human acoustic test |
| Safe desktop task | Passed | Real Notepad handler, newly observed Notepad window, contextual Qwen follow-up and fresh voice |
| Protected backend | Passed | Actual launcher-created session; unauthorized local request returned HTTP 401 before provider access |
| Visual/timing preservation | Passed | Original orb, overlay, Left Alt, Vosk, lifecycle and timing source/settings matched the working baseline |
| Source secret scan | Passed before commit | Credential patterns plus private exact-value checks of the configured provider credentials, without printing values |
| Dependency/license review | Completed for distributed source | Existing MIT original-code license and third-party license texts retained; downloaded native dependencies/models excluded from packages |

Final reachable-history and package checks are repeated before publication. The standard-library release checker is not branded as Gitleaks or a complete third-party audit. The local private exact-value scanner is not committed because it reads the developer's Windows credential configuration.

The GitHub advisory query for NAudio 2.2.1 returned no listed advisories at review time. This is not a comprehensive vulnerability assessment of Windows, Node, model runtimes or every transitive dependency. Native/model components remain unmodified upstream downloads with their own maintenance and license obligations.

Human physical Left Alt/speech/accent/room acceptance and a clean-machine setup were not newly certified by these tests. Previous human feedback is not substituted for a current release hardware test. The release is marked experimental/prerelease; external-provider availability, free-tier access and future pricing remain outside the project's control.

No comparative service timings, raw generated answers, credential values, private logs or microphone recordings are included here. Do not extrapolate one successful test sequence into a guarantee that every provider request will succeed.
