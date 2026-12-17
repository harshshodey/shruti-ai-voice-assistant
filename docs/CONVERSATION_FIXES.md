# Conversation reliability fixes (unreleased)

These changes stay on the local feature branch. Public v0.1.0 is unchanged.

## Diagnosed failures

The local event log recorded an Inworld stream completing, followed by the microphone monitor declaring a voice interruption and cancelling playback. That is evidence of local cancellation, not proof of a network timeout. Historical logs contain character counts rather than private transcripts, so the exact old spoken sentence cannot be reconstructed.

A rejected/empty Vosk final result previously left its partial hypothesis available for submission. Playback monitoring could also accept partial words as an interruption. In a controlled reproduction, Chloe's actual rendered audio entered the next turn through retained microphone frames and produced an extra answer. Rejected recognition could repeatedly extend the follow-up deadline. Old model callbacks and failed turns also needed stricter ownership and recovery checks.

The reported Windows refusal did not reproduce with clean text. There is no refusal rule for that question. Speech/history contamination and small-model variability remain possible explanations; neither is established as the cause of the historical refusal.

## Implementation

- Require accepted, nonempty final speech segments; discard rejected partial guesses. Enable Vosk word confidence and reject low-confidence final results.
- Require finalized, sufficiently confident distinct speech before interrupting Chloe. Retain a bounded window of non-echo speech energy across syllable gaps and allow the final recognition endpoint to arrive before freshness expires. Carry the accepted text directly into the interrupted turn, preserving opening words beyond the shorter pre-roll buffer.
- Compare microphone PCM with a bounded reference of the actual Windows playback samples, including a short playback tail. Require a strong match so independent voices are not discarded. Suppress matching echo before recognition, including retained pre-roll. Keep independent speech available for interruption.
- Keep the existing three-second utterance threshold and eight-second empty follow-up window. Rejected/noisy recognition cannot renew an empty follow-up forever.
- Check session ownership after asynchronous operations. Late cancelled answers cannot speak or hide a newer interaction.
- Return failed turns to hidden standby, with one truthful error available from the tray, instead of leaving a permanent thinking animation.
- Reject malformed, empty or non-completed local model responses. Detect an incomplete MP3 frame at EOF and retain the existing full playback-drain check.
- Clarify local Qwen instructions and recency for follow-ups. Ground simple duration quantities in locally computed arithmetic, with at most one same-provider corrective retry when an explicit conversion contradicts those facts. This is limited arithmetic validation, not a general fact checker. No example answer is hardcoded.

The orb renderer, keyboard hook, wake grammar, selected provider, voice configuration and normal startup scripts are preserved. No alternate voice or silent model fallback is added.

## Limits

The PCM comparison is conservative echo rejection, not full acoustic echo cancellation or speaker identification. Room reflections, speakers, accents, overlapping speech and low-confidence recognition still require human testing. Headphones remain useful. The small local Qwen model can make factual mistakes even with correct history and stronger instructions.

Windows device delivery verifies that decoded audio reaches the output device completely. Only a listener can confirm subjective audibility. Synthetic recognition fixtures and direct digital echo are not human microphone tests.

See [testing](TESTING.md) for reproducible diagnostics. Fixed public test prompts may be written to private diagnostic reports; normal event logs continue to exclude transcripts, recordings, credentials and provider response bodies.

## Verification status on 2026-10-17

The build, 38 mocked-backend tests, speech-validation/failure regressions, playback drain, orb/Left Alt, provider contracts and offline wake fixtures passed. Real local Qwen text tests handled the three reported questions and a contextual RAM follow-up. The controlled real-Vosk interruption test passed with opening words retained, a second actual Qwen answer and fresh Chloe playback. Direct feedback of actual generated Chloe PCM passed with one request, zero interruptions and no phantom reply.

The real-room microphone check FAILED: additional accepted input interrupted playback and created more turns, so the test did not finish naturally. The captured input's source has not been established; this must not be described as verified silence or as proof of either speaker echo or human speech. The app is not certified for the current room/speaker setup. No further real-room voice-generation retries should run without establishing quiet input. A separate no-playback ambient observation and human headphone/speaker comparisons are needed.

Earlier development runs found a wrong duration conversion, a GUI-only Windows definition and an irrelevant contextual follow-up. Those runs do not count as answer-quality passes. Arithmetic grounding, recency instructions and deterministic local generation were then checked separately. The small model remains capable of factual errors; keyword tests are not a general accuracy guarantee.

The final five-question run completed in one application conversation: weather forecast, Windows, 32 seconds, RAM and a contextual RAM example. Each exact generated answer was sent to fresh Inworld Chloe synthesis, and decoded PCM equalled device-delivered PCM in every case. Final injected silence produced no extra reply. The wake-to-Vosk-to-Qwen-to-fresh-Chloe test also completed, hid normally and resumed wake monitoring. Actual hardware capture/cancellation/reopening passed separately.

A ten-second ambient observation with NO Shruti AI/TTS/output captured 105 frames, 65 marked voiced, peak 12 percent, and two accepted segments totalling two words (maximum confidence 1.00). No transcript or recording was saved. Input existed independently of Shruti playback; high ASR confidence does not establish that a person addressed the assistant, and the observation does not establish whether the earlier room failure was echo, other speech or noise. Do not suppress valid short user questions or disable interruptions simply to turn this result green.

Final status: controlled lifecycle, complete live audio and wake regressions passed; real-room silent-follow-up acceptance FAILED and remains unresolved. Subjective audibility and human accent/keypress/room acceptance are unverified. The development app is left stopped to avoid repeated service requests from unidentified input. Test with headphones and a quiet room first, then compare speakers; keep this local branch unreleased until that check succeeds.

## Experimental source publication on 2026-11-21

The owner has authorized public source publication with these limitations disclosed. This supersedes the earlier hold on publishing the local branch; it does not certify the unresolved real-room/wake behavior. Current source adds timer actions, encrypted local name facts, weather and music opening/search. No new stable binary release is being claimed. The earlier statement that the app was left stopped describes that test session, not its current process state.

A fresh real three-second timer action, exact Chloe confirmation and complete Windows audio delivery passed on 2026-11-21, with no AI request and one expiry callback. Input was injected text. Physical speech, subjective audibility and visible notification delivery were not established by that check. The publication validation uses an isolated source copy, leaving the running development app untouched.
