# Changelog

## 1.0.0-rc.3

Windows online setup with private runtimes, SHA-256 verification and pinned Python wheels. Existing installations are left alone.

## 1.0.0-rc.2

First-run tutorial, Windows product metadata, pink orb window icons, secure startup from the executable, optional shortcuts and a guided build script. Added a public download page.

## 1.0.0-rc.1

Adds local Heart speech, wake listening, family contact aliases, scheduling, study tools and desktop actions. See [verification and limits](docs/RC.md).

## Unreleased — local wake feature branch

- Route natural timer forms and all configured wake prefixes to the timer handler rather than conversational advice.
- Add local Windows-account-encrypted mother/father/best-friend name storage, recall and deletion, excluded from AI history.
- Add Spotify/YouTube Music opening/search with truthful playback limitations and explicit unconnected-call/message responses.
- Add action-routing, encrypted-persistence, actual-Vosk timer and real countdown/fresh-Chloe diagnostics. These changes remain unreleased; human microphone acceptance is separate.

- Add offline Windows custom-grammar wake activation for Hey/Hello/Hi Shruti; keep Vosk for questions.
- Preserve immediate questions with bounded PCM replay and one microphone ownership gate.
- Add a persistent tray privacy toggle, active/playback/lock suppression, cooldown and bounded failure retries.
- Detect microphone stalls; retain Left Alt, the existing orb, timing, selected brain and Chloe voice.
- Add wake policy, native stream, controls, recognition, hardware and live-pipeline diagnostics. Not included in public v0.1.0; human acceptance pending.

### Conversation reliability fixes

- Discard unaccepted partial transcripts and require finalized confident speech for interruptions.
- Reject actual playback echo before Vosk, including pre-roll, and bound empty follow-up handling.
- Guard session ownership, restore standby after errors, reject incomplete local replies and MP3 frames.
- Improve local instructions, recent-context attention and general duration arithmetic grounding.
- Add controlled echo, timeout, stale-response, speech-validation and complete live playback diagnostics. See [details](docs/CONVERSATION_FIXES.md); human room/accent acceptance remains separate.

## 0.1.0 — 2026-10-16

First source release of Shruti's existing Windows Forms assistant.

- Original floating orb with idle, listening, thinking and actual-playback-driven speaking states.
- Physical Left Alt activation, local Vosk recognition and approximately three-second silence submission.
- Existing follow-up memory, interruption, playback drain and automatic hiding.
- Local Qwen through llama.cpp; optional Gemini and pinned OpenRouter configurations, without silent fallback.
- Server-only external credentials and streaming Inworld TTS-2 Chloe speech.
- Bounded provider retry/cancellation, including service errors embedded inside HTTP 200 responses.
- Fixed desktop action validation, public setup/documentation, release scanning and explicit integration-test limits.
- Per-launch local session authentication; Windows PowerShell and PowerShell 7 connection-probe compatibility.

This is a prerelease. Service availability and clean-machine compatibility remain external acceptance items.

