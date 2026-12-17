# Local wake feature validation — 17 October 2026

Unreleased branch: `feature/offline-wake-activation`. Public v0.1.0 and the original working application are preserved. No new release is published.

| Check | Actual evidence | Limit |
| --- | --- | --- |
| Windows x64 source build | Passed with the existing .NET Framework compiler | Existing development host, not a clean installation |
| Wake policy/native stream | Passed | Exact/normalized phrases, confidence and invalid inputs; bounded byte replay; SAPI short-read compatibility; cancellation joins an in-flight read before snapshot |
| Wake controls | Passed on the real form with injected PCM | Hidden standby; on/off/re-enable; no reads while off; manual activation transfers microphone ownership; no standby reads during active interaction; Stop releases capture |
| Device fault | Passed with an injected capture failure | Clear error, resource release, no AI request and delayed retry; physical unplug/permission revocation not performed |
| Offline acoustic fixtures | All three phrases passed | Actual installed Windows custom grammar -> actual Vosk; immediate question including its first word, long pause, long request's final words, negative/control sequence |
| Extended standby | Passed | A paced 32-second idle interval exercises repeated ring wraps and absolute boundary correctness |
| Actual hardware microphone | Passed | PCM delivered to the real local wake recognizer, canceled, disposed and reopened; no controlled human wake utterance was supplied |
| Real hands-free pipeline | Passed after final stream synchronization change | Synthetic wake/question PCM -> real offline grammar -> actual Vosk -> automatic submission -> configured Qwen -> fresh Inworld TTS-2 Chloe -> complete Windows output -> reactive orb -> hidden -> resumed wake listening |
| Output completion | Passed | Final live run delivered all 1,154,304 decoded PCM bytes with no underrun; this does not establish subjective audibility |
| Existing desktop diagnostics | Passed | Commands, three-second turn policy, playback drain, orb/Left Alt, Gemini/OpenRouter mock contracts |
| Existing backend suite | 38 passed | Mock providers/local HTTP; no claim that all cloud brains were retested |
| Codex transport | Latest connection hosts are chatgpt.com | Global localhost OpenAI override is absent; no Codex/router configuration was changed for this feature |

Input fixtures are generated in memory using Windows speech synthesis solely as test input. The assistant's actual answer uses fresh Chloe; no saved recording or alternative voice is used as live-answer evidence. No idle PCM or private transcript is saved/uploaded.

Windows en-US speech recognition is installed on this host. No custom wake model or extra library is distributed. An initial native-stream integration failure was fixed and regression-covered: SAPI queries stream length/position and treats a partial native read as EOF. The final stream fills requested reads, supports position queries and cancels/joins before handing buffered audio to Vosk.

Human pronunciation, background media/room noise, physical keyboard testing, subjective audibility and clean-machine installation remain pending. A synthetic sound-alike “hey shrew tea” also matched; thresholds do not eliminate homophones. This is an offline grammar-based first version, not speaker verification or a custom-trained wake model. Follow [the live test steps](WAKE_WORD.md#start-and-try-it) before approving any new release.

A separate extended-standby test exposed and fixed an audio-clock reset in repeated single-utterance recognition. Standby now uses one continuous recognition stream; rejected background speech is not forwarded into the question.
